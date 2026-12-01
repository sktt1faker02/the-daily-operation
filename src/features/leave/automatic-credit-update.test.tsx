import { beforeEach, expect, it, vi } from "vitest"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { render, screen, waitFor } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { AutomaticCreditUpdate } from "./automatic-credit-update"
import { automaticCreditService, creditBusinessDate } from "./automatic-credit-service"

vi.mock("./automatic-credit-service", async original => ({
  ...await original<typeof import("./automatic-credit-service")>(),
  automaticCreditService: { all: vi.fn(), personal: vi.fn() },
}))
const employee = "10000000-0000-0000-0000-000000000001"
beforeEach(() => vi.resetAllMocks())
function view(employeeId?: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } })
  const invalidate = vi.spyOn(client, "invalidateQueries")
  render(<QueryClientProvider client={client}><AutomaticCreditUpdate employeeId={employeeId}><p>Updated balances</p></AutomaticCreditUpdate></QueryClientProvider>)
  return { client, invalidate }
}

it("waits for personal posting before reading balances and never requests all employees", async () => {
  let finish!: () => void
  vi.mocked(automaticCreditService.personal).mockImplementation(() => new Promise(resolve => { finish = () => resolve({ eligible: true }) }))
  const { invalidate } = view(employee)
  expect(screen.getByText("Updating leave credits…")).toBeVisible()
  expect(screen.queryByText("Updated balances")).not.toBeInTheDocument()
  await waitFor(() => expect(automaticCreditService.personal).toHaveBeenCalledWith(employee))
  finish()
  expect(await screen.findByText("Updated balances")).toBeVisible()
  expect(automaticCreditService.all).not.toHaveBeenCalled()
  expect(invalidate).toHaveBeenCalledWith({ queryKey: ["leave", "balances", employee, Number(creditBusinessDate().slice(0, 4))] })
})

it("blocks unconfirmed balances on failure and retries safely", async () => {
  vi.mocked(automaticCreditService.personal).mockRejectedValueOnce(new Error("private details")).mockResolvedValue({ eligible: true })
  view(employee)
  expect(await screen.findByRole("alert")).toHaveTextContent("Balances are not confirmed current")
  expect(screen.queryByText("private details")).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole("button", { name: "Retry leave update" }))
  expect(await screen.findByText("Updated balances")).toBeVisible()
})

it("shows durable admin progress and does not display stale balances as complete", async () => {
  vi.mocked(automaticCreditService.all).mockResolvedValueOnce({ day: creditBusinessDate(), status: "queued", processed: 10 })
    .mockResolvedValue({ day: creditBusinessDate(), status: "completed", processed: 15 })
  const { invalidate } = view()
  expect(await screen.findByText(/10 employee records checked/)).toBeVisible()
  expect(screen.queryByText("Updated balances")).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole("button", { name: "Retry pending update" }))
  expect(await screen.findByText("Updated balances")).toBeVisible()
  expect(automaticCreditService.all).toHaveBeenLastCalledWith(true, false)
  expect(invalidate).toHaveBeenCalledWith({ queryKey: ["leave", "balances"] })
})

it("exposes partial admin failure and resumes the saved job on explicit retry", async () => {
  vi.mocked(automaticCreditService.all).mockResolvedValueOnce({ day: creditBusinessDate(), status: "failed", processed: 10 })
    .mockResolvedValue({ day: creditBusinessDate(), status: "completed", processed: 15 })
  view()
  expect(await screen.findByRole("alert")).toBeVisible()
  await userEvent.click(screen.getByRole("button", { name: "Retry leave update" }))
  expect(await screen.findByText("Updated balances")).toBeVisible()
  expect(automaticCreditService.personal).not.toHaveBeenCalled()
})
