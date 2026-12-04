import { afterAll, beforeAll, beforeEach, describe, expect, it, vi } from "vitest"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { act, render, screen, waitFor, within } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import LeavePage from "./leave"
import { leaveService } from "@/features/leave/leave-service"
import type { LeavePage as PageData, LeaveRecord } from "@/features/leave/types"
import { AddLeaveDialog } from "@/features/leave/add-leave-dialog"
import { LeavePostingError, postingService } from "@/features/leave/posting-service"
import { automaticCreditService } from "@/features/leave/automatic-credit-service"

vi.mock("@/features/leave/automatic-credit-service", () => ({ automaticCreditService: { all: vi.fn() }, creditBusinessDate: () => "2026-12-01" }))

vi.mock("@/features/leave/posting-service", async importOriginal => ({
  ...await importOriginal<typeof import("@/features/leave/posting-service")>(),
  postingService: { preview: vi.fn(), submit: vi.fn(), notify: vi.fn(), deletionPreview: vi.fn(), deleteLeave: vi.fn() },
}))

const access = vi.hoisted(() => ({ isAdmin: true, roleSettled: true, roleError: false }))
vi.mock("@/features/payroll/hooks/use-access-profile", () => ({ useAccessProfile: () => access }))
vi.mock("@/features/leave/leave-service", () => ({ leaveService: { list: vi.fn(), balances: vi.fn(), detail: vi.fn(), searchEmployees: vi.fn() } }))

const employeeId = "10000000-0000-0000-0000-000000000001"
const recordId = "20000000-0000-0000-0000-000000000002"
const employee = { a365_employeeid: employeeId, a365_name: "Test Employee", a365_employeenumber: "TEST-01" }
const record: LeaveRecord = {
  a365_leaveid: recordId, a365_name: "Test leave", _a365_employee_value: employeeId,
  a365_leavetype: 749910002, a365_benefit: 749910000, a365_startdate: "2026-01-01T00:00:00+14:00", a365_enddate: "2026-01-01",
  a365_days: 1, a365_leavestatus: 749910001, a365_issuedon: "2026-01-01T00:00:00Z", a365_note: "Test note", a365_cancellationreason: "Test cancellation",
}
const emptyPage: PageData = { leaves: [], credits: [], conversions: [], employees: [] }
const originalScrollIntoView = Element.prototype.scrollIntoView
const originalHasPointerCapture = Element.prototype.hasPointerCapture
const originalSetPointerCapture = Element.prototype.setPointerCapture
const originalReleasePointerCapture = Element.prototype.releasePointerCapture

beforeAll(() => {
  // Browser APIs used by cmdk/Radix but absent from jsdom.
  vi.stubGlobal("ResizeObserver", class { observe() {} unobserve() {} disconnect() {} })
  Element.prototype.scrollIntoView = vi.fn()
  Element.prototype.hasPointerCapture = vi.fn(() => false)
  Element.prototype.setPointerCapture = vi.fn()
  Element.prototype.releasePointerCapture = vi.fn()
})
afterAll(() => {
  vi.unstubAllGlobals()
  Element.prototype.scrollIntoView = originalScrollIntoView
  Element.prototype.hasPointerCapture = originalHasPointerCapture
  Element.prototype.setPointerCapture = originalSetPointerCapture
  Element.prototype.releasePointerCapture = originalReleasePointerCapture
})

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } })
  return render(<QueryClientProvider client={client}><LeavePage /></QueryClientProvider>)
}

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(automaticCreditService.all).mockResolvedValue({ day: "2026-12-01", status: "completed", processed: 1 })
  Object.assign(access, { isAdmin: true, roleSettled: true, roleError: false })
  vi.mocked(leaveService.list).mockResolvedValue(emptyPage)
  vi.mocked(leaveService.searchEmployees).mockResolvedValue({ rows: [employee], next: undefined })
  vi.mocked(leaveService.balances).mockResolvedValue({ VL: 7.5, SL: 5, movements: 5 })
  vi.mocked(leaveService.detail).mockResolvedValue({ record, employees: [employee], actors: new Map() })
  vi.mocked(postingService.preview).mockImplementation(async values => {
    const balances = await leaveService.balances(values.employee?.a365_employeeid ?? "", 2026)
    const complete = Boolean(values.startDate && values.endDate && values.leaveType && values.benefit)
    return { policyVersion: "2026-10-22.1", periodStart: "2026-04-01", periodEnd: "2027-03-31", ...balances, pendingVL: 0, pendingSL: 0,
      allocationVersion: 1, paidDays: complete ? (values.benefit === "749910000" ? 1 : 0) : null, unpaidDays: complete ? (values.benefit === "749910001" ? 1 : 0) : null, allocation: null, days: complete ? 1 : null, benefit: complete ? Number(values.benefit) : null, pool: complete ? "VL" : null }
  })
  vi.mocked(postingService.submit).mockResolvedValue({ record: { ...record, a365_leavestatus: 749910000 }, notification: "accepted" })
  vi.mocked(postingService.deletionPreview).mockResolvedValue({ restoredDays: 1, pool: "VL", creditPeriod: "2026-04-01", year: 2026 })
  vi.mocked(postingService.deleteLeave).mockResolvedValue(undefined)
})

describe("Leave access boundary", () => {
  it("loads existing records when automatic credits fail without enabling credit changes", async () => {
    vi.mocked(automaticCreditService.all).mockRejectedValue(new Error("Unknown Leave command"))
    vi.mocked(leaveService.list).mockResolvedValue({ ...emptyPage, leaves: [record], employees: [employee] })
    renderPage()
    expect(await screen.findByRole("alert")).toHaveTextContent("Saved leave records are available")
    expect(await screen.findByRole("button", { name: "View Test leave" })).toBeEnabled()
    expect(screen.getByRole("button", { name: "Delete Test leave" })).toBeDisabled()
    expect(screen.getByRole("button", { name: "Add Leave" })).toBeDisabled()
    expect(screen.getByRole("button", { name: "Refresh balance" })).toBeDisabled()
    expect(leaveService.balances).not.toHaveBeenCalled()
    expect(postingService.submit).not.toHaveBeenCalled()
  })
  it.each([
    { isAdmin: false, roleSettled: true, roleError: false, message: "Leave access denied" },
    { isAdmin: true, roleSettled: true, roleError: true, message: "Unable to verify Leave access" },
    { isAdmin: true, roleSettled: false, roleError: false, message: "Checking Leave access…" },
  ])("does not mount data-dependent screens for $message", state => {
    Object.assign(access, state)
    renderPage()
    expect(screen.getByText(state.message)).toBeVisible()
    expect(leaveService.list).not.toHaveBeenCalled()
    expect(leaveService.balances).not.toHaveBeenCalled()
    expect(leaveService.searchEmployees).not.toHaveBeenCalled()
    expect(screen.queryByRole("button", { name: "Add Leave" })).not.toBeInTheDocument()
    expect(screen.queryByRole("button", { name: "Refresh balance" })).not.toBeInTheDocument()
  })
})

describe("Add Leave modal", () => {
  async function openModal() {
    const user = userEvent.setup()
    renderPage()
    await user.click(await screen.findByRole("button", { name: "Add Leave" }))
    return { user, dialog: screen.getByRole("dialog", { name: "Add Leave" }) }
  }

  async function completeForm(user: ReturnType<typeof userEvent.setup>, dialog: HTMLElement) {
    await user.click(within(dialog).getByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Test Employee/ }))
    await user.type(within(dialog).getByLabelText("Start Date"), "2026-10-23")
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("2026-10-23")
    await user.click(within(dialog).getByRole("combobox", { name: "Leave Type" }))
    await user.click(screen.getByRole("option", { name: "General Leave" }))
    await user.click(within(dialog).getByRole("combobox", { name: "Benefit" }))
    await user.click(screen.getByRole("option", { name: "Paid" }))
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
  }

  it.each([
    { type: "749910000", label: "VL", pool: "VL" },
    { type: "749910001", label: "SL", pool: "SL" },
    { type: "749910002", label: "General Leave", pool: "VL" },
  ])("previews and submits half-day $label without AM/PM", async ({ type, label, pool }) => {
    const { user, dialog } = await openModal()
    await completeForm(user, dialog)
    await user.click(within(dialog).getByRole("combobox", { name: "Leave Type" }))
    await user.click(screen.getByRole("option", { name: label }))
    vi.mocked(postingService.preview).mockImplementation(async values => ({ policyVersion: "2026-10-22.1", periodStart: "2026-04-01", periodEnd: "2027-01-04", VL: 4, SL: 5, pendingVL: 0, pendingSL: 0, allocationVersion: 1,
      days: values.halfDay ? 0.5 : 1, benefit: 749910000, pool: values.leaveType === "749910001" ? "SL" : "VL", paidDays: values.halfDay ? 0.5 : 1, unpaidDays: 0, allocation: null }))
    await user.click(within(dialog).getByRole("combobox", { name: "Leave duration" }))
    await user.click(screen.getByRole("option", { name: `Half day (0.5 ${pool} credit)` }))
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
    expect(within(dialog).getByLabelText("End Date")).toHaveAttribute("readonly")
    await user.clear(within(dialog).getByLabelText("Start Date"))
    await user.type(within(dialog).getByLabelText("Start Date"), "2026-10-26")
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("2026-10-26")
    expect(within(dialog).queryByRole("combobox", { name: /AM|PM/ })).not.toBeInTheDocument()
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
    await user.click(within(dialog).getByRole("button", { name: "Submit" }))
    await waitFor(() => expect(postingService.submit).toHaveBeenCalledWith(expect.objectContaining({ halfDay: true, leaveType: type, startDate: "2026-10-26", endDate: "2026-10-26" }), expect.any(String), { paidDays: 0.5, unpaidDays: 0 }, expect.any(Function)))
    await user.click(screen.getByRole("button", { name: "Add Leave" }))
    const reopened = screen.getByRole("dialog", { name: "Add Leave" })
    await user.click(within(reopened).getByRole("combobox", { name: "Leave Type" }))
    expect(screen.queryByRole("option", { name: "Emergency" })).not.toBeInTheDocument()
    await user.click(screen.getByRole("option", { name: "General Leave" }))
    expect(within(reopened).getByRole("combobox", { name: "Leave duration" })).toHaveTextContent("Full day")
  })

  it("previews an explicit half-paid full day and keeps that split unchanged for uncertain retry", async () => {
    const { user, dialog } = await openModal()
    await completeForm(user, dialog)
    vi.mocked(postingService.preview).mockImplementation(async values => {
      const paidDays = values.manualPaidDays !== undefined ? Number(values.manualPaidDays) : 1
      return { policyVersion: "2026-10-22.1", periodStart: "2026-01-01", periodEnd: "2026-12-31", VL: 7.5, SL: 5, pendingVL: 0, pendingSL: 0,
        allocationVersion: 1, days: 1, benefit: paidDays === 1 ? 749910000 : 749910002, pool: "VL", paidDays, unpaidDays: 1 - paidDays,
        allocation: [{ date: values.startDate, paidDays, unpaidDays: 1 - paidDays }] }
    })
    await user.click(within(dialog).getByRole("checkbox", { name: "Specify paid/unpaid split" }))
    expect(within(dialog).getByRole("button", { name: "Submit" })).toBeDisabled()
    await user.type(within(dialog).getByLabelText("Paid days", { exact: true }), "0.5")
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
    expect(within(dialog).queryByLabelText("Calculated leave days")).not.toBeInTheDocument()
    vi.mocked(postingService.submit).mockRejectedValueOnce(new LeavePostingError("The save outcome is uncertain.", true))
    await user.click(within(dialog).getByRole("button", { name: "Submit" }))
    await within(dialog).findByRole("alert")
    expect(within(dialog).getByLabelText("Paid days", { exact: true })).toBeDisabled()
    expect(within(dialog).getByLabelText("Paid days", { exact: true })).toHaveValue("0.5")
    await user.click(within(dialog).getByRole("button", { name: "Retry Submit" }))
    await waitFor(() => expect(postingService.submit).toHaveBeenCalledTimes(2))
    const calls = vi.mocked(postingService.submit).mock.calls
    expect(calls[0].slice(0, 3)).toEqual(calls[1].slice(0, 3))
    expect(calls[1][0]).toMatchObject({ manualPaidDays: "0.5", halfDay: false })
    expect(calls[1][2]).toEqual({ paidDays: 0.5, unpaidDays: 0.5 })
  })

  it("blocks invalid manual input and clears the split when switching to Unpaid", async () => {
    const { user, dialog } = await openModal()
    await completeForm(user, dialog)
    await user.click(within(dialog).getByRole("checkbox", { name: "Specify paid/unpaid split" }))
    await user.type(within(dialog).getByLabelText("Paid days", { exact: true }), "-0.5")
    expect(within(dialog).getByRole("alert")).toHaveTextContent("Enter Paid days")
    expect(within(dialog).getByRole("button", { name: "Submit" })).toBeDisabled()
    await user.click(within(dialog).getByRole("combobox", { name: "Benefit" }))
    await user.click(screen.getByRole("option", { name: "Unpaid" }))
    expect(within(dialog).queryByLabelText("Paid days", { exact: true })).not.toBeInTheDocument()
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
    expect(vi.mocked(postingService.preview).mock.lastCall?.[0].manualPaidDays).toBeUndefined()
    await user.click(within(dialog).getByRole("button", { name: "Cancel" }))
    expect(postingService.submit).not.toHaveBeenCalled()
  })

  it("submits the server's four-paid/one-unpaid split while keeping only Paid and Unpaid as inputs", async () => {
    vi.mocked(postingService.preview).mockResolvedValue({ policyVersion: "2026-10-22.1", periodStart: "2026-04-01", periodEnd: "2027-01-04", VL: 4, SL: 5, pendingVL: 0, pendingSL: 0, allocationVersion: 1,
      days: 5, benefit: 749910002, pool: "VL", paidDays: 4, unpaidDays: 1,
      allocation: [26, 27, 28, 29, 30].map((date, index) => ({ date: `2026-10-${date}`, paidDays: index < 4 ? 1 : 0, unpaidDays: index < 4 ? 0 : 1 })) })
    const { user, dialog } = await openModal()
    await completeForm(user, dialog)
    expect(within(dialog).queryByText(/Benefit: Partially Paid/)).not.toBeInTheDocument()
    expect(within(dialog).queryByText(/will be deducted|Unpaid dates:/)).not.toBeInTheDocument()
    await user.click(within(dialog).getByRole("combobox", { name: "Benefit" }))
    expect(screen.queryByRole("option", { name: "Partially Paid" })).not.toBeInTheDocument()
    await user.keyboard("{Escape}")
    await user.click(within(dialog).getByRole("button", { name: "Submit" }))
    await waitFor(() => expect(postingService.submit).toHaveBeenCalledWith(expect.any(Object), expect.any(String), { paidDays: 4, unpaidDays: 1 }, expect.any(Function)))
  })

  it("posts only after valid server preview, refreshes the list and closes on confirmed commit even when email fails", async () => {
    vi.mocked(postingService.submit).mockResolvedValue({ record: { ...record, a365_leavestatus: 749910000 }, notification: "failed" })
    const { user, dialog } = await openModal()
    await completeForm(user, dialog)
    await user.click(within(dialog).getByRole("button", { name: "Submit" }))
    await waitFor(() => expect(screen.queryByRole("dialog", { name: "Add Leave" })).not.toBeInTheDocument())
    expect(postingService.submit).toHaveBeenCalledOnce()
    expect(leaveService.list).toHaveBeenCalledTimes(2)
  })

  it("keeps an uncertain request unchanged and reuses its operation identity on retry", async () => {
    vi.mocked(postingService.submit).mockRejectedValueOnce(new LeavePostingError("The save outcome is uncertain.", true))
    const { user, dialog } = await openModal()
    await completeForm(user, dialog)
    await user.click(within(dialog).getByRole("button", { name: "Submit" }))
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("The save outcome is uncertain")
    expect(within(dialog).getByLabelText("Note (optional)")).toBeDisabled()
    expect(within(dialog).getByRole("button", { name: "Cancel" })).toBeDisabled()
    await user.keyboard("{Escape}")
    expect(dialog).toBeVisible()
    await user.click(within(dialog).getByRole("button", { name: "Retry Submit" }))
    await waitFor(() => expect(postingService.submit).toHaveBeenCalledTimes(2))
    expect(vi.mocked(postingService.submit).mock.calls[0][1]).toBe(vi.mocked(postingService.submit).mock.calls[1][1])
  })

  it("opens labelled fields and an employee-specific picker without an All employees option", async () => {
    const { user, dialog } = await openModal()
    for (const name of ["Leave Type", "Benefit"]) expect(within(dialog).getByRole("combobox", { name })).toBeVisible()
    expect(within(dialog).getByLabelText("Start Date")).toBeVisible()
    expect(within(dialog).getByLabelText("End Date")).toBeVisible()
    expect(within(dialog).getByRole("button", { name: "Submit" })).toBeDisabled()
    expect(within(dialog).queryByText(/Monday–Friday workdays|Internal note, up to/)).not.toBeInTheDocument()
    expect(within(dialog).getByLabelText("Note (optional)")).toHaveAttribute("maxlength", "2000")
    await user.click(within(dialog).getByRole("combobox", { name: "Employee" }))
    expect(await screen.findByRole("option", { name: /Test Employee/ })).toBeVisible()
    expect(screen.queryByRole("option", { name: "All employees" })).not.toBeInTheDocument()
  })

  it("Cancel closes without submitting and reopening creates a fresh form", async () => {
    const { user, dialog } = await openModal()
    await user.type(within(dialog).getByLabelText("Note (optional)"), "Unsaved note")
    await user.type(within(dialog).getByLabelText("Start Date"), "2026-10-23")
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("2026-10-23")
    expect(within(dialog).getByLabelText("End Date")).not.toHaveAttribute("readonly")
    await user.clear(within(dialog).getByLabelText("End Date"))
    await user.type(within(dialog).getByLabelText("End Date"), "2026-10-26")
    expect(within(dialog).getByLabelText("Start Date")).toHaveValue("2026-10-23")
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("2026-10-26")
    await user.clear(within(dialog).getByLabelText("Start Date"))
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("")
    await user.type(within(dialog).getByLabelText("Start Date"), "2026-10-27")
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("2026-10-27")
    await user.click(within(dialog).getByRole("button", { name: "Cancel" }))
    expect(screen.queryByRole("dialog", { name: "Add Leave" })).not.toBeInTheDocument()
    expect(leaveService.balances).not.toHaveBeenCalled()
    await user.click(screen.getByRole("button", { name: "Add Leave" }))
    const reopened = screen.getByRole("dialog", { name: "Add Leave" })
    expect(within(reopened).getByLabelText("Note (optional)")).toHaveValue("")
    expect(within(reopened).getByLabelText("Start Date")).toHaveValue("")
    expect(within(reopened).getByLabelText("End Date")).toHaveValue("")
  })

  it("shows balances and period without hints and preserves the Unpaid submission", async () => {
    const preview = vi.mocked(postingService.preview).getMockImplementation()!
    vi.mocked(postingService.preview).mockImplementation(async values => ({ ...await preview(values), pendingVL: 1, pendingSL: 2 }))
    const { user, dialog } = await openModal()
    await user.click(within(dialog).getByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Test Employee/ }))
    expect(await within(dialog).findByText("7.50 days")).toBeVisible()
    expect(within(dialog).getByText("5.00 days")).toBeVisible()
    expect(within(dialog).getByText(/Balance period: Apr 1, 2026/)).toBeVisible()
    expect(within(dialog).queryByText(/Includes credits due to post/)).not.toBeInTheDocument()
    await user.type(within(dialog).getByLabelText("Start Date"), "2026-10-23")
    expect(within(dialog).getByLabelText("End Date")).toHaveValue("2026-10-23")
    await user.click(within(dialog).getByRole("combobox", { name: "Leave Type" }))
    await user.click(screen.getByRole("option", { name: "General Leave" }))
    await user.click(within(dialog).getByRole("combobox", { name: "Benefit" }))
    await user.click(screen.getByRole("option", { name: "Paid" }))
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
    await user.click(within(dialog).getByRole("combobox", { name: "Benefit" }))
    await user.click(screen.getByRole("option", { name: "Unpaid" }))
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Submit" })).toBeEnabled())
    expect(within(dialog).queryByText(/Benefit: Unpaid|No credits will be deducted/)).not.toBeInTheDocument()
    await user.click(within(dialog).getByRole("button", { name: "Submit" }))
    await waitFor(() => expect(postingService.submit).toHaveBeenCalledWith(expect.objectContaining({ benefit: "749910001" }), expect.any(String), { paidDays: 0, unpaidDays: 1 }, expect.any(Function)))
  })

  it("retains entries and blocks submission when balance reads fail", async () => {
    vi.mocked(leaveService.balances).mockRejectedValueOnce(new Error("Sensitive response"))
    const { user, dialog } = await openModal()
    await user.type(within(dialog).getByLabelText("Note (optional)"), "Keep this note")
    await user.click(within(dialog).getByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Test Employee/ }))
    expect(await within(dialog).findByText(/Employee credits are unavailable/)).toBeVisible()
    expect(within(dialog).queryByText("0.00 days")).not.toBeInTheDocument()
    expect(within(dialog).queryByText("Sensitive response")).not.toBeInTheDocument()
    expect(within(dialog).getByLabelText("Note (optional)")).toHaveValue("Keep this note")
    expect(within(dialog).getByRole("button", { name: "Submit" })).toBeDisabled()
    await user.click(within(dialog).getByRole("button", { name: "Retry employee credits" }))
    expect(await within(dialog).findByText("7.50 days")).toBeVisible()
  })

  it("shows a reversed-date error without clearing the form", async () => {
    const { user, dialog } = await openModal()
    await user.type(within(dialog).getByLabelText("Start Date"), "2026-10-23")
    await user.clear(within(dialog).getByLabelText("End Date"))
    await user.type(within(dialog).getByLabelText("End Date"), "2026-10-22")
    expect(within(dialog).getByRole("alert")).toHaveTextContent("End Date cannot precede Start Date.")
    expect(within(dialog).getByLabelText("Start Date")).toHaveValue("2026-10-23")
    expect(within(dialog).getByRole("button", { name: "Submit" })).toBeDisabled()
  })

  it("does not replace the selected employee's credits with an older employee response", async () => {
    let completeFirst!: (value: { VL: number; SL: number; movements: number }) => void
    const pending = new Promise<{ VL: number; SL: number; movements: number }>(resolve => { completeFirst = resolve })
    const second = { ...employee, a365_employeeid: "30000000-0000-0000-0000-000000000003", a365_name: "Second Employee" }
    vi.mocked(leaveService.searchEmployees).mockResolvedValue({ rows: [employee, second], next: undefined })
    vi.mocked(leaveService.balances).mockImplementation(id => id === employeeId ? pending : Promise.resolve({ VL: 2, SL: 3, movements: 2 }))
    const { user, dialog } = await openModal()
    await user.click(within(dialog).getByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Test Employee/ }))
    expect(within(dialog).getByRole("status", { name: "Loading employee credits" })).toBeVisible()
    await user.click(within(dialog).getByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Second Employee/ }))
    expect(await within(dialog).findByText("2.00 days")).toBeVisible()
    await act(async () => completeFirst({ VL: 99, SL: 99, movements: 1 }))
    expect(within(dialog).queryByText("99.00 days")).not.toBeInTheDocument()
    expect(within(dialog).getByText("2.00 days")).toBeVisible()
  })

  it("rechecks access on a programmatic submit and retains entered values", async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } })
    render(<QueryClientProvider client={client}><AddLeaveDialog open onOpenChange={vi.fn()} /></QueryClientProvider>)
    const user = userEvent.setup()
    await user.type(screen.getByLabelText("Note (optional)"), "Keep this")
    Object.assign(access, { roleError: true })
    // Exercise the native submit event even though the UI button is disabled.
    act(() => (screen.getByRole("form", { name: "Add Leave form" }) as HTMLFormElement).requestSubmit())
    expect(screen.getByRole("alert")).toHaveTextContent("Your Leave access could not be verified")
    expect(screen.getByLabelText("Note (optional)")).toHaveValue("Keep this")
  })
})

describe("Leave workspace", () => {
  it("confirms deletion, restores the reviewed credits and refreshes the records", async () => {
    const user = userEvent.setup()
    vi.mocked(leaveService.list).mockResolvedValue({ ...emptyPage, leaves: [record], employees: [employee] })
    vi.mocked(postingService.deleteLeave).mockImplementation(async () => { vi.mocked(leaveService.list).mockResolvedValue(emptyPage) })
    renderPage()
    const trash = await screen.findByRole("button", { name: "Delete Test leave" })
    expect(trash).toHaveAttribute("title", "Delete leave")
    expect(within(await screen.findByRole("table", { name: "Leave records" })).queryByText("Details")).not.toBeInTheDocument()
    await user.click(trash)
    const dialog = screen.getByRole("dialog", { name: "Delete leave record?" })
    expect(await within(dialog).findByText(/1 VL days will be restored/)).toBeVisible()
    expect(within(dialog).getByText(/Existing payroll entries and finalized payslips will not be recalculated/)).toBeVisible()
    expect(postingService.deleteLeave).not.toHaveBeenCalled()
    await user.click(within(dialog).getByRole("button", { name: "Delete leave" }))
    await waitFor(() => expect(postingService.deleteLeave).toHaveBeenCalledWith(record, 1))
    expect(await screen.findByText(/No leave records match/)).toBeVisible()
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument()
  })
  it("keeps confirmation cancellable without writing and blocks unavailable credit checks", async () => {
    const user = userEvent.setup()
    vi.mocked(leaveService.list).mockResolvedValue({ ...emptyPage, leaves: [record], employees: [employee] })
    renderPage()
    await user.click(await screen.findByRole("button", { name: "Delete Test leave" }))
    let dialog = screen.getByRole("dialog", { name: "Delete leave record?" })
    await user.click(within(dialog).getByRole("button", { name: "Cancel" }))
    expect(postingService.deleteLeave).not.toHaveBeenCalled()
    vi.mocked(postingService.deletionPreview).mockRejectedValue(new LeavePostingError("Credit history needs review.", false))
    await user.click(screen.getByRole("button", { name: "Delete Test leave" }))
    dialog = screen.getByRole("dialog", { name: "Delete leave record?" })
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("Credit history needs review.")
    expect(within(dialog).getByRole("button", { name: "Delete leave" })).toBeDisabled()
    expect(postingService.deleteLeave).not.toHaveBeenCalled()
  })
  it("keeps a failed deletion retryable without duplicating a pending submit", async () => {
    const user = userEvent.setup()
    vi.mocked(leaveService.list).mockResolvedValue({ ...emptyPage, leaves: [record], employees: [employee] })
    let finish!: () => void
    vi.mocked(postingService.deleteLeave).mockRejectedValueOnce(new LeavePostingError("Deletion outcome is uncertain. Retry.", true))
      .mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
    renderPage()
    await user.click(await screen.findByRole("button", { name: "Delete Test leave" }))
    const dialog = screen.getByRole("dialog", { name: "Delete leave record?" })
    const confirm = within(dialog).getByRole("button", { name: "Delete leave" })
    await waitFor(() => expect(confirm).toBeEnabled())
    await user.click(confirm)
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("Deletion outcome is uncertain")
    await user.click(confirm)
    expect(await within(dialog).findByRole("button", { name: /Deleting/ })).toBeDisabled()
    expect(within(dialog).getByRole("button", { name: "Cancel" })).toBeDisabled()
    await user.keyboard("{Escape}")
    expect(dialog).toBeVisible()
    expect(postingService.deleteLeave).toHaveBeenCalledTimes(2)
    await act(async () => { finish() })
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument())
  })
  it("shows loading and verified empty states with clearly unavailable posting actions", async () => {
    vi.mocked(leaveService.list).mockReturnValue(new Promise(() => {}))
    const view = renderPage()
    expect(await screen.findByRole("status", { name: "Loading leave records" })).toBeVisible()
    expect(screen.queryByText("Admins record leave directly.")).not.toBeInTheDocument()
    expect(screen.queryByRole("button", { name: /issue leave/i })).not.toBeInTheDocument()
    view.unmount()
    vi.mocked(leaveService.list).mockResolvedValue(emptyPage)
    renderPage()
    expect(await screen.findByText(/No leave records match/)).toBeVisible()
    expect(screen.queryByText(/Select an employee to view/)).not.toBeInTheDocument()
    expect(leaveService.balances).not.toHaveBeenCalled()
    const user = userEvent.setup()
    await user.click(await screen.findByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Test Employee/ }))
    expect(await screen.findByRole("region", { name: "Leave balances" })).toBeVisible()
  })
  it("shows a safe retryable error without backend details", async () => {
    vi.mocked(leaveService.list).mockRejectedValueOnce(new Error("Sensitive backend response"))
    renderPage()
    expect(await screen.findByRole("alert")).toHaveTextContent("Unable to load leave records")
    expect(screen.queryByText("Sensitive backend response")).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole("button", { name: "Retry records" }))
    expect(await screen.findByText(/No leave records match/)).toBeVisible()
  })
  it("keeps the remaining filters and applies the year without search or status restrictions", async () => {
    const user = userEvent.setup()
    renderPage()
    await screen.findByRole("table", { name: "Leave records" })
    await user.clear(screen.getByRole("spinbutton", { name: "Year" }))
    await user.type(screen.getByRole("spinbutton", { name: "Year" }), "2025")
    expect(screen.queryByRole("searchbox", { name: "Search record name" })).not.toBeInTheDocument()
    expect(screen.queryByRole("combobox", { name: "Status" })).not.toBeInTheDocument()
    for (const name of ["Employee", "Leave type", "Benefit"]) expect(screen.getByRole("combobox", { name })).toBeVisible()
    await user.click(screen.getByRole("button", { name: "Apply filters" }))
    await waitFor(() => expect(leaveService.list).toHaveBeenLastCalledWith(expect.objectContaining({ year: 2025, search: "", status: "all" }), undefined))
    expect(screen.queryByRole("tab", { name: "Credit History" })).not.toBeInTheDocument()
    expect(leaveService.list).toHaveBeenLastCalledWith(expect.objectContaining({ section: "leave" }), undefined)
  })
  it("loads next/previous pages and opens an accessible historical details dialog", async () => {
    const user = userEvent.setup()
    vi.mocked(leaveService.list).mockImplementation(async (_filters, cursor) => cursor
      ? { ...emptyPage, leaves: [{ ...record, a365_leaveid: "30000000-0000-0000-0000-000000000003", a365_name: "Second record" }], employees: [employee] }
      : { ...emptyPage, leaves: [record], employees: [employee], next: "second" })
    renderPage()
    const table = await screen.findByRole("table", { name: "Leave records" })
    expect(within(table).getAllByRole("columnheader").map(cell => cell.textContent)).toEqual(["Employee", "Type", "Benefit", "Dates", "Days", "Action"])
    expect(within(within(table).getAllByRole("row")[1]).getAllByRole("cell")).toHaveLength(6)
    await user.click(await screen.findByRole("button", { name: "View Test leave" }))
    const dialog = await screen.findByRole("dialog", { name: "Leave details" })
    expect(await within(dialog).findByText("Test note")).toBeVisible()
    expect(within(dialog).getByText("Test cancellation")).toBeVisible()
    expect(within(dialog).getAllByText("Jan 1, 2026")).toHaveLength(2)
    await user.keyboard("{Escape}")
    await user.click(screen.getByRole("button", { name: "Next page" }))
    expect(await screen.findByRole("button", { name: "View Second record" })).toBeVisible()
    expect(leaveService.list).toHaveBeenLastCalledWith(expect.anything(), "second")
    await user.click(screen.getByRole("button", { name: "Previous page" }))
    expect(await screen.findByRole("button", { name: "View Test leave" })).toBeVisible()
  })
  it("shows unavailable balances after a read error, and only shows zero for verified empty history", async () => {
    const user = userEvent.setup()
    vi.mocked(leaveService.balances).mockRejectedValueOnce(new Error("Permission denied"))
    renderPage()
    await user.click(await screen.findByRole("combobox", { name: "Employee" }))
    await user.click(await screen.findByRole("option", { name: /Test Employee/ }))
    expect(await screen.findByText(/Balances unavailable/)).toBeVisible()
    expect(screen.queryByText("0")).not.toBeInTheDocument()
    vi.mocked(leaveService.balances).mockResolvedValueOnce({ VL: 0, SL: 0, movements: 0 })
    await user.click(screen.getByRole("button", { name: "Retry balances" }))
    expect(await screen.findByRole("region", { name: "Leave balances" })).toBeVisible()
    expect(screen.queryByText(/recorded movements|No recorded credit movements/)).not.toBeInTheDocument()
    expect(screen.getByRole("region", { name: "Leave balances" })).toBeVisible()
  })
})
