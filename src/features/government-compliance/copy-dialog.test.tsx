import { beforeEach, expect, it, vi } from "vitest"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { fireEvent, render, screen, waitFor } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { CopyDialog } from "./copy-dialog"
import { complianceService } from "./compliance-service"

vi.mock("./compliance-service", () => ({ complianceService: { preview: vi.fn(), copy: vi.fn() } }))
const metadata = { count: 2, evidenceCount: 3, supported: true, workLimit: 200, revision: "source-r1" }
beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(complianceService.preview).mockResolvedValue(metadata)
  vi.mocked(complianceService.copy).mockResolvedValue({ id: "saved" })
})
function view() {
  const close = vi.fn()
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } })}><CopyDialog target={{ year: "2026", month: "12" }} close={close} /></QueryClientProvider>)
  return close
}

it("confirms directly without requiring a preview or opening the source month", async () => {
  const close = view()
  expect(screen.getByRole("button", { name: "Confirm copy" })).toBeEnabled()
  expect(complianceService.preview).not.toHaveBeenCalled()
  expect(complianceService.copy).not.toHaveBeenCalled()
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  await waitFor(() => expect(close).toHaveBeenCalledOnce())
  expect(complianceService.preview).toHaveBeenCalledExactlyOnceWith({ year: "2026", month: "11" })
  expect(complianceService.copy).toHaveBeenCalledExactlyOnceWith({ year: "2026", month: "11" }, { year: "2026", month: "12" }, "source-r1", expect.any(String))
  expect(screen.queryByText(/2 items and 3 evidence/)).not.toBeInTheDocument()
})

it("keeps source-read failures retryable and rejects empty or oversized direct copies", async () => {
  vi.mocked(complianceService.preview).mockRejectedValueOnce(new LedgerError("Source check unavailable", true))
    .mockResolvedValueOnce({ ...metadata, count: 0 }).mockResolvedValueOnce({ ...metadata, supported: false }).mockResolvedValue(metadata)
  const close = view()
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  expect(await screen.findByRole("alert")).toHaveTextContent("Source check unavailable")
  expect(screen.getByRole("button", { name: "Cancel" })).toBeEnabled()
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  expect(await screen.findByRole("alert")).toHaveTextContent("source month is empty")
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  expect(await screen.findByRole("alert")).toHaveTextContent("server work limit")
  expect(complianceService.copy).not.toHaveBeenCalled()
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  await waitFor(() => expect(close).toHaveBeenCalledOnce())
})

it.each([new LedgerError("Response uncertain", true), new Error("private copy failure")])("blocks duplicate submits and preserves the exact operation on uncertain retry (%#)", async failure => {
  let reject!: (error: Error) => void
  vi.mocked(complianceService.copy).mockImplementationOnce(() => new Promise((_resolve, rejectCopy) => { reject = rejectCopy })).mockResolvedValue({ id: "saved" })
  const close = view()
  await userEvent.dblClick(screen.getByRole("button", { name: "Confirm copy" }))
  expect(await screen.findByRole("button", { name: /Copying/ })).toBeDisabled()
  expect(screen.getByLabelText("Source year/month")).toBeDisabled()
  expect(complianceService.copy).toHaveBeenCalledOnce()
  reject(failure)
  expect(await screen.findByRole("button", { name: "Check and retry copy" })).toBeEnabled()
  expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled()
  expect(screen.queryByText("private copy failure")).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole("button", { name: "Check and retry copy" }))
  await waitFor(() => expect(close).toHaveBeenCalledOnce())
  expect(vi.mocked(complianceService.copy).mock.calls[1]).toEqual(vi.mocked(complianceService.copy).mock.calls[0])
  expect(complianceService.preview).toHaveBeenCalledOnce()
})

it("refreshes internal validation after a known stale-source rejection", async () => {
  vi.mocked(complianceService.copy).mockRejectedValueOnce(new LedgerError("The source month changed.", false)).mockResolvedValue({ id: "saved" })
  vi.mocked(complianceService.preview).mockResolvedValueOnce(metadata).mockResolvedValue({ ...metadata, revision: "source-r2" })
  const close = view()
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
    expect(await screen.findByRole("alert")).toHaveTextContent("Confirm copy again")
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  await waitFor(() => expect(close).toHaveBeenCalledOnce())
  expect(vi.mocked(complianceService.copy).mock.calls[1][2]).toBe("source-r2")
})

it("discards a prior month's optional preview when the source selection changes", async () => {
  vi.mocked(complianceService.preview).mockResolvedValueOnce(metadata).mockResolvedValue({ ...metadata, revision: "october-r1" })
  const close = view()
  await userEvent.click(screen.getByRole("button", { name: "Preview copy" }))
  expect(await screen.findByText(/2 items and 3 evidence/)).toBeVisible()
  fireEvent.change(screen.getByLabelText("Source year/month"), { target: { value: "2026-10" } })
  expect(screen.queryByText(/2 items and 3 evidence/)).not.toBeInTheDocument()
  expect(complianceService.preview).toHaveBeenCalledOnce()
  await userEvent.click(screen.getByRole("button", { name: "Confirm copy" }))
  await waitFor(() => expect(close).toHaveBeenCalledOnce())
  expect(complianceService.copy).toHaveBeenCalledWith({ year: "2026", month: "10" }, { year: "2026", month: "12" }, "october-r1", expect.any(String))
})
