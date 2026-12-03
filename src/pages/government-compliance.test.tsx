import { afterAll, beforeAll, beforeEach, describe, expect, it, vi } from "vitest"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { MemoryRouter, Route, Routes } from "react-router-dom"
import GovernmentCompliancePage from "./government-compliance"
import GovernmentComplianceMonthPage from "./government-compliance-month"
import { ComplianceOnly } from "@/features/government-compliance/compliance-access"
import { complianceService } from "@/features/government-compliance/compliance-service"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import type { ComplianceItem, ComplianceOptions } from "@/features/government-compliance/types"
vi.mock("@/features/government-compliance/compliance-service", () => ({ complianceService: { options: vi.fn(), months: vi.fn(), previewMonthDelete: vi.fn(), removeMonth: vi.fn(), list: vi.fn(), listForExport: vi.fn(), remove: vi.fn(), save: vi.fn(), pay: vi.fn(), unlock: vi.fn(), detail: vi.fn(), preview: vi.fn(), copy: vi.fn(), addEvidence: vi.fn(), removeEvidence: vi.fn(), upload: vi.fn(), download: vi.fn() } }))
const access = vi.hoisted(() => ({ roleSettled: true, roleError: false, roleNames: ["A365 - Payroll Admin"] }))
vi.mock("@/features/payroll/hooks/use-access-profile", () => ({ useAccessProfile: () => access }))
const options: ComplianceOptions = { agencies: [{ value: 749910000, label: "BIR" }], paymentTypes: [{ value: 123, label: "Owner's payment type" }], maxEncodedFileBytes: 5242880, blockedExtensions: "exe" }
const item: ComplianceItem = { id: "item1", version: "1", name: "BIR / Owner's payment type / 2026-12", year: 2026, month: 12, agency: 749910000, paymentType: 123, dueDate: "2026-12-20", amount: "7600.00", status: "pending", paymentDate: null, paidOn: null, paidBy: null, unlockedOn: null, unlockedBy: null, copiedFrom: null, ledgerId: null, ledgerAmount: null }
const summary = { year: 2026, month: 12, count: 1, paidCount: 0, total: "7600.00", pending: "7600.00", paid: "0.00", unentered: 0 }
const originalPointer = { scroll: Element.prototype.scrollIntoView, has: Element.prototype.hasPointerCapture, set: Element.prototype.setPointerCapture, release: Element.prototype.releasePointerCapture }
beforeAll(() => {
  Element.prototype.scrollIntoView = vi.fn(); Element.prototype.hasPointerCapture = vi.fn(() => false)
  Element.prototype.setPointerCapture = vi.fn(); Element.prototype.releasePointerCapture = vi.fn()
})
afterAll(() => {
  Element.prototype.scrollIntoView = originalPointer.scroll; Element.prototype.hasPointerCapture = originalPointer.has
  Element.prototype.setPointerCapture = originalPointer.set; Element.prototype.releasePointerCapture = originalPointer.release
})
function mount(path = "/government-compliance/2026/12") { return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 }, mutations: { retry: false } } })}><MemoryRouter initialEntries={[path]}><Routes><Route path="/government-compliance" element={<ComplianceOnly><GovernmentCompliancePage /></ComplianceOnly>} /><Route path="/government-compliance/:year/:month" element={<ComplianceOnly><GovernmentComplianceMonthPage /></ComplianceOnly>} /><Route path="/my-payroll" element={<p>Employee portal</p>} /></Routes></MemoryRouter></QueryClientProvider>) }
beforeEach(() => {
  vi.resetAllMocks(); Object.assign(access, { roleSettled: true, roleError: false, roleNames: ["A365 - Payroll Admin"] })
  vi.mocked(complianceService.options).mockResolvedValue(options); vi.mocked(complianceService.list).mockResolvedValue({ rows: [item], next: null }); vi.mocked(complianceService.detail).mockResolvedValue({ item, evidence: [] })
  vi.mocked(complianceService.months).mockResolvedValue({ rows: [summary] })
  vi.mocked(complianceService.previewMonthDelete).mockResolvedValue({ count: 1, paidCount: 0, supported: true, workLimit: 200, revision: "month-r1" })
  vi.mocked(complianceService.removeMonth).mockResolvedValue({ id: "operation", count: 1, itemIds: [item.id] })
})
describe("Government Compliance page", () => {
  it.each([
    { label: "Source Document", category: 749910000 },
    { label: "Confirmation Email Link", category: 749910001 },
    { label: "Payment Receipt", category: 749910002 },
  ])("uses the clicked $label column to filter and save evidence without a category selector", async ({ label, category }) => {
    const evidence = [749910000, 749910001, 749910002].map(value => ({ id: `evidence-${value}`, version: "1", name: `Existing ${value}`, category: value, referenceType: "url" as const, url: "https://example.com/evidence", fileReady: false, fileName: null, copiedFile: false }))
    vi.mocked(complianceService.detail).mockResolvedValue({ item, evidence })
    vi.mocked(complianceService.addEvidence).mockResolvedValue({ id: item.id, evidenceId: "new-evidence" })
    const user = userEvent.setup(); mount()
    await user.click(await screen.findByRole("button", { name: `${label} for ${item.name}` }))
    const dialog = screen.getByRole("dialog")
    expect(within(dialog).getByRole("heading", { name: label })).toBeVisible()
    expect(within(dialog).queryByLabelText("Evidence category")).not.toBeInTheDocument()
    expect(await within(dialog).findByText(`Existing ${category}`, { exact: true })).toBeVisible()
    for (const row of evidence.filter(row => row.category !== category)) expect(within(dialog).queryByText(row.name, { exact: true })).not.toBeInTheDocument()
    await user.type(within(dialog).getByLabelText("Evidence label"), "New link")
    await user.type(within(dialog).getByLabelText("Evidence URL"), "https://example.com/new")
    await user.click(within(dialog).getByRole("button", { name: "Add evidence" }))
    await waitFor(() => expect(complianceService.addEvidence).toHaveBeenCalledWith(item, category, "New link", "url", "https://example.com/new", expect.any(String)))
  })
  it.each([{ roleNames: ["A365 - Payroll Employee"] }, { roleNames: ["System Administrator"] }, { roleNames: [] }])("denies unauthorized role $roleNames before requesting data", ({ roleNames }) => {
    access.roleNames = roleNames; mount(); expect(screen.getByText("Employee portal")).toBeVisible(); expect(complianceService.list).not.toHaveBeenCalled()
  })
  it("renders the eight business columns, actual choices and paging", async () => {
    vi.mocked(complianceService.list).mockResolvedValue({ rows: [item], next: "next-page" }); const user = userEvent.setup(); mount()
    const table = await screen.findByRole("table", { name: "Government Compliance items" })
    expect(complianceService.months).not.toHaveBeenCalled()
    expect(screen.queryByText("Monthly totals could not be loaded.")).not.toBeInTheDocument()
    expect(screen.queryByText(/Paid items are read-only/)).not.toBeInTheDocument()
    for (const action of ["Edit", "Mark as Paid", "Delete"]) {
      const button = within(table).getByRole("button", { name: `${action} ${item.name}` })
      expect(button).toHaveAttribute("title", action)
      expect(button).toHaveTextContent(/^$/)
    }
    for (const name of ["Government Agency", "Payment Type", "Due Date", "Source Document", "Amount Due", "Confirmation Email Link", "Payment Receipt", "Status", "Action"]) expect(within(table).getByRole("columnheader", { name })).toBeVisible()
    expect(screen.getByText("Owner's payment type")).toBeVisible(); await user.click(screen.getByRole("button", { name: "Next" })); await waitFor(() => expect(complianceService.list).toHaveBeenLastCalledWith(expect.anything(), "next-page"))
  })
  it("shows missing choice setup, loading, empty and failed query retry states", async () => {
    vi.mocked(complianceService.options).mockResolvedValue({ ...options, paymentTypes: [] }); vi.mocked(complianceService.list).mockRejectedValueOnce(new Error("Compliance is unavailable")).mockResolvedValue({ rows: [], next: null }); const user = userEvent.setup(); mount()
    expect(screen.getByText("Loading compliance items…")).toBeVisible(); await screen.findByText("Payment Type setup required"); expect(screen.getByRole("button", { name: "Add item" })).toBeDisabled(); await user.click(await screen.findByRole("button", { name: "Retry month" })); expect(await screen.findByText("No compliance items for this month")).toBeVisible()
  })
  it("retains a failed signed amount save and does not impose a due month", async () => {
    vi.mocked(complianceService.save).mockRejectedValueOnce(new LedgerError("Refresh and review the item.")); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: /^Edit / })); const dialog = screen.getByRole("dialog")
    const amount = within(dialog).getByLabelText("Amount Due (PHP, optional)"); await user.clear(amount); await user.type(amount, "-100.25"); await user.click(within(dialog).getByRole("button", { name: "Save item" })); expect(await within(dialog).findByRole("alert")).toHaveTextContent("Refresh and review"); expect(amount).toHaveValue("-100.25"); expect(complianceService.save).toHaveBeenCalledWith(expect.objectContaining({ amount: "-100.25", dueDate: "2026-12-20" }), expect.any(String), item)
  })
  it("requires confirmation and actual payment date, and distinguishes blank from zero", async () => {
    const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: /^Mark as Paid / })); expect(complianceService.pay).not.toHaveBeenCalled(); await user.click(screen.getByRole("button", { name: "Confirm Mark as Paid" })); expect(screen.getByRole("alert")).toHaveTextContent("actual payment date"); await user.type(screen.getByLabelText("Actual payment date"), "2026-12-15"); await user.click(screen.getByRole("button", { name: "Confirm Mark as Paid" })); await waitFor(() => expect(complianceService.pay).toHaveBeenCalledWith(item, "2026-12-15", expect.any(String)))
  })
  it("blocks a blank payment without treating it as zero", async () => {
    vi.mocked(complianceService.list).mockResolvedValue({ rows: [{ ...item, amount: null }], next: null }); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: /^Mark as Paid / })); expect(screen.getByRole("button", { name: "Confirm Mark as Paid" })).toBeDisabled(); expect(screen.getByText(/Blank — enter/)).toBeVisible(); expect(complianceService.pay).not.toHaveBeenCalled()
  })
  it("keeps Paid evidence read-only and explains retained Ledger amount on Unlock", async () => {
    const paid = { ...item, status: "paid" as const, ledgerId: "ledger", ledgerAmount: "7600.00" }; vi.mocked(complianceService.list).mockResolvedValue({ rows: [paid], next: null }); vi.mocked(complianceService.detail).mockResolvedValue({ item: paid, evidence: [] }); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: /^View / })); expect(await screen.findByText("Paid — evidence is read-only until Unlock.")).toBeVisible(); expect(screen.queryByRole("button", { name: "Add evidence" })).not.toBeInTheDocument(); await user.click(screen.getByRole("button", { name: "Close" })); await user.click(screen.getByRole("button", { name: /^Unlock / })); expect(screen.getByText(/remains while you edit/)).toBeVisible(); expect(complianceService.unlock).not.toHaveBeenCalled()
  })
  it("keeps the chosen file and reuses the saved reference after a failed upload", async () => {
    vi.mocked(complianceService.addEvidence).mockResolvedValue({ id: item.id, evidenceId: "existing-evidence" })
    vi.mocked(complianceService.upload).mockRejectedValueOnce(new Error("Upload rejected: Select the original evidence reference. The evidence reference is saved; keep this file selected and retry.")).mockResolvedValue(undefined)
    const user = userEvent.setup(); mount()
    await user.click(await screen.findByRole("button", { name: /^Source Document for/ }))
    await user.selectOptions(await screen.findByLabelText("Evidence type"), "file")
    expect(screen.getByLabelText("Evidence type")).toHaveValue("file")
    await user.type(screen.getByLabelText("Evidence label"), "test")
    expect(screen.getByLabelText("Evidence label")).toHaveValue("test")
    const selectedFile = new File(["test"], "original.docx", { type: "application/vnd.openxmlformats-officedocument.wordprocessingml.document" })
    const attachment = screen.getByLabelText("Attachment") as HTMLInputElement
    await user.upload(attachment, selectedFile)
    expect(attachment.files?.[0]).toBe(selectedFile)
    // jsdom's native required-file validation does not see userEvent's FileList.
    // Playwright verifies native submission; submit here to exercise recovery.
    if (!attachment.form) throw new Error("Expected the evidence upload form")
    fireEvent.submit(attachment.form)
    await waitFor(() => expect(complianceService.upload).toHaveBeenCalledTimes(1))
    expect(await within(screen.getByRole("dialog")).findByRole("alert")).toHaveTextContent("Upload rejected")
    expect(attachment.files?.[0]).toBe(selectedFile)
    expect(screen.getByLabelText("Evidence label")).toHaveValue("test")
    const operation = vi.mocked(complianceService.addEvidence).mock.calls[0][5]
    await user.click(screen.getByRole("button", { name: "Check and retry evidence" }))
    await waitFor(() => expect(complianceService.upload).toHaveBeenCalledTimes(2))
    expect(complianceService.addEvidence).toHaveBeenLastCalledWith(item, expect.any(Number), "test", "file", "", operation)
    expect(complianceService.upload).toHaveBeenLastCalledWith("existing-evidence", selectedFile, options, expect.any(String))
  })
  it("confirms deletion, retains the item on failure and retries the same operation", async () => {
    vi.mocked(complianceService.remove).mockRejectedValueOnce(new Error("Refresh before deleting.")).mockResolvedValue({ id: item.id })
    const user = userEvent.setup(); mount()
    await user.click(await screen.findByRole("button", { name: `Delete ${item.name}` }))
    const dialog = screen.getByRole("dialog")
    expect(within(dialog).getByText(/does not reverse a payment/)).toBeVisible()
    expect(complianceService.remove).not.toHaveBeenCalled()
    await user.click(within(dialog).getByRole("button", { name: "Delete item" }))
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("Refresh before deleting")
    const operation = vi.mocked(complianceService.remove).mock.calls[0][1]
    await user.click(within(dialog).getByRole("button", { name: "Delete item" }))
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument())
    expect(complianceService.remove).toHaveBeenLastCalledWith(item, operation)
  })
  it("has no delete or edit action for a Paid item and permits confirmed Unlock", async () => {
    const paid = { ...item, status: "paid" as const }
    vi.mocked(complianceService.list).mockResolvedValue({ rows: [paid], next: null })
    const user = userEvent.setup(); mount()
    await user.click(await screen.findByRole("button", { name: /^Unlock / }))
    expect(screen.queryByRole("button", { name: `Delete ${item.name}` })).not.toBeInTheDocument()
    expect(screen.queryByRole("button", { name: /^Edit / })).not.toBeInTheDocument()
    await user.click(screen.getByRole("button", { name: "Confirm unlock" }))
    await waitFor(() => expect(complianceService.unlock).toHaveBeenCalledWith(paid, expect.any(String)))
  })
  it("searches on the server and resets the cursor, with a filtered-empty state", async () => {
    vi.mocked(complianceService.list).mockImplementation(async (_month, _cursor, search) => ({ rows: search ? [] : [item], next: search ? null : "second" }))
    const user = userEvent.setup(); mount()
    await user.click(await screen.findByRole("button", { name: "Next" }))
    await user.type(screen.getByRole("textbox", { name: "Search compliance items" }), "SSS")
    expect(await screen.findByText("No matching compliance items")).toBeVisible()
    expect(complianceService.list).toHaveBeenLastCalledWith({ year: "2026", month: "12" }, undefined, "SSS")
    expect(screen.getByRole("button", { name: "Previous" })).toBeDisabled()
  })
  it("requires copy preview, shows empty sources and confirms count before writing", async () => {
    vi.mocked(complianceService.preview).mockResolvedValueOnce({ count: 0, evidenceCount: 0, supported: true, workLimit: 200, revision: "r" }).mockResolvedValue({ count: 1, evidenceCount: 4, supported: true, workLimit: 200, revision: "r" }); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: "Copy month" })); await user.click(screen.getByRole("button", { name: "Preview copy" })); expect(await screen.findByText(/source month is empty/)).toBeVisible(); expect(screen.getByRole("button", { name: "Confirm copy" })).toBeDisabled(); await user.click(screen.getByRole("button", { name: "Preview copy" })); expect(await screen.findByText(/1 items and 4 evidence/)).toBeVisible(); expect(complianceService.copy).not.toHaveBeenCalled(); await user.click(screen.getByRole("button", { name: "Confirm copy" })); await waitFor(() => expect(complianceService.copy).toHaveBeenCalled())
  })
})

describe("Government Compliance month overview", () => {
  it("offers icon-only month deletion, previews the count, cancels without writes and removes the month after confirmation", async () => {
    const user = userEvent.setup(); mount("/government-compliance")
    const action = await screen.findByRole("button", { name: "Delete December 2026" })
    expect(action).toHaveTextContent(/^$/); expect(action).toHaveAttribute("title", "Delete month")
    await user.click(action)
    expect(await screen.findByText("1 active item(s) in December 2026.")).toBeVisible()
    expect(screen.getByRole("dialog")).toHaveTextContent("existing Ledger expenses are retained")
    expect(complianceService.removeMonth).not.toHaveBeenCalled()
    await user.click(screen.getByRole("button", { name: "Cancel" }))
    expect(complianceService.removeMonth).not.toHaveBeenCalled()
    await user.click(screen.getByRole("button", { name: "Delete December 2026" }))
    await waitFor(() => expect(screen.getByRole("button", { name: "Delete month" })).toBeEnabled())
    vi.mocked(complianceService.months).mockResolvedValue({ rows: [] })
    await user.click(screen.getByRole("button", { name: "Delete month" }))
    expect(await screen.findByText("No compliance months yet")).toBeVisible()
    expect(complianceService.removeMonth).toHaveBeenCalledWith({ year: "2026", month: "12" }, "month-r1", expect.any(String))
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument())
  })
  it("blocks whole-month deletion when a fresh preview finds Paid items", async () => {
    vi.mocked(complianceService.previewMonthDelete).mockResolvedValue({ count: 2, paidCount: 1, supported: true, workLimit: 200, revision: "r" })
    const user = userEvent.setup(); mount("/government-compliance")
    await user.click(await screen.findByRole("button", { name: "Delete December 2026" }))
    expect(await screen.findByRole("alert")).toHaveTextContent("unlock those items")
    expect(screen.getByRole("button", { name: "Delete month" })).toBeDisabled()
    expect(complianceService.removeMonth).not.toHaveBeenCalled()
  })
  it("recovers a failed preview without allowing unreviewed deletion", async () => {
    vi.mocked(complianceService.previewMonthDelete).mockRejectedValueOnce(new Error("Month review unavailable")).mockResolvedValue({ count: 0, paidCount: 0, supported: true, workLimit: 200, revision: "r" })
    const user = userEvent.setup(); mount("/government-compliance")
    await user.click(await screen.findByRole("button", { name: "Delete December 2026" }))
    expect(await screen.findByRole("alert")).toHaveTextContent("Month review unavailable")
    expect(screen.getByRole("button", { name: "Delete month" })).toBeDisabled()
    await user.click(screen.getByRole("button", { name: "Refresh preview" }))
    expect(await screen.findByText(/This month has no active items to delete/)).toBeVisible()
    expect(screen.getByRole("button", { name: "Delete month" })).toBeDisabled()
    expect(complianceService.removeMonth).not.toHaveBeenCalled()
  })
  it("retains an uncertain month deletion and checks the same operation on retry", async () => {
    vi.mocked(complianceService.removeMonth).mockRejectedValueOnce(new LedgerError("Deletion response uncertain", true)).mockResolvedValue({ id: "operation", count: 1, itemIds: [item.id] })
    const user = userEvent.setup(); mount("/government-compliance")
    await user.click(await screen.findByRole("button", { name: "Delete December 2026" }))
    await waitFor(() => expect(screen.getByRole("button", { name: "Delete month" })).toBeEnabled())
    await user.click(screen.getByRole("button", { name: "Delete month" }))
    expect(await screen.findByRole("alert")).toHaveTextContent("Deletion response uncertain")
    expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled()
    expect(screen.queryByRole("button", { name: "Refresh preview" })).not.toBeInTheDocument()
    const operation = vi.mocked(complianceService.removeMonth).mock.calls[0][2]
    await user.click(screen.getByRole("button", { name: "Check and retry delete month" }))
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument())
    expect(complianceService.removeMonth).toHaveBeenLastCalledWith({ year: "2026", month: "12" }, "month-r1", operation)
  })
  it("opens a month and returns to the overview", async () => {
    const user = userEvent.setup(); mount("/government-compliance")
    await user.click(await screen.findByRole("link", { name: "December 2026" }))
    expect(await screen.findByRole("heading", { name: "December 2026" })).toBeVisible()
    expect(screen.queryByText("Total amount")).not.toBeInTheDocument()
    await user.click(screen.getByRole("link", { name: "Government Compliance" }))
    expect(await screen.findByRole("table", { name: "Government Compliance months" })).toBeVisible()
  })
  it("filters and paginates months with page selection", async () => {
    vi.mocked(complianceService.months).mockResolvedValue({ rows: Array.from({ length: 8 }, (_, index) => ({ ...summary, month: 12 - index })) })
    const user = userEvent.setup(); mount("/government-compliance")
    await screen.findByRole("table", { name: "Government Compliance months" })
    expect(screen.getByText("Page 1 of 2")).toBeVisible()
    await user.click(screen.getByRole("checkbox", { name: "Select all months on this page" }))
    expect(screen.getByText("6 month(s) selected")).toBeVisible()
    await user.click(screen.getByRole("button", { name: "Next" }))
    expect(screen.getByText("Page 2 of 2")).toBeVisible()
    await user.click(screen.getByRole("combobox", { name: "Quarter" }))
    await user.click(screen.getByRole("option", { name: "Quarter 4 (Oct–Dec)" }))
    expect(screen.getByText("Page 1 of 1")).toBeVisible()
    expect(screen.queryByText("6 month(s) selected")).not.toBeInTheDocument()
    expect(screen.queryByRole("link", { name: "September 2026" })).not.toBeInTheDocument()
  })
  it("opens a month without writing a record", async () => {
    const user = userEvent.setup(); mount("/government-compliance")
    await user.click(screen.getByRole("button", { name: "New compliance month" }))
    await user.click(screen.getByRole("button", { name: "Open month" }))
    expect(await screen.findByRole("button", { name: "Add item" })).toBeVisible()
    expect(complianceService.save).not.toHaveBeenCalled()
  })
  it("denies invalid direct month URLs without requesting data", () => {
    mount("/government-compliance/2026/13")
    expect(screen.getByRole("heading", { name: "Invalid compliance month" })).toBeVisible()
    expect(complianceService.list).not.toHaveBeenCalled()
  })
  it("shows overview loading, failure, retry and empty states", async () => {
    vi.mocked(complianceService.months).mockRejectedValueOnce(new Error("Unavailable")).mockResolvedValue({ rows: [] })
    const user = userEvent.setup(); mount("/government-compliance")
    expect(screen.getByText("Loading compliance months…")).toBeVisible()
    await user.click(await screen.findByRole("button", { name: "Try again" }))
    expect(await screen.findByText("No compliance months yet")).toBeVisible()
  })
})
