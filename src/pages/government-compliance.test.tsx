import { beforeEach, describe, expect, it, vi } from "vitest"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { render, screen, waitFor, within } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { MemoryRouter, Route, Routes } from "react-router-dom"
import GovernmentCompliancePage from "./government-compliance"
import { ComplianceOnly } from "@/features/government-compliance/compliance-access"
import { complianceService } from "@/features/government-compliance/compliance-service"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import type { ComplianceItem, ComplianceOptions } from "@/features/government-compliance/types"
vi.mock("@/features/government-compliance/compliance-service", () => ({ complianceService: { options: vi.fn(), list: vi.fn(), save: vi.fn(), pay: vi.fn(), unlock: vi.fn(), detail: vi.fn(), preview: vi.fn(), copy: vi.fn(), addEvidence: vi.fn(), removeEvidence: vi.fn(), upload: vi.fn(), download: vi.fn() } }))
const access = vi.hoisted(() => ({ roleSettled: true, roleError: false, roleNames: ["A365 - Payroll Admin"] }))
vi.mock("@/features/payroll/hooks/use-access-profile", () => ({ useAccessProfile: () => access }))
const options: ComplianceOptions = { agencies: [{ value: 749910000, label: "BIR" }], paymentTypes: [{ value: 123, label: "Owner's payment type" }], maxEncodedFileBytes: 5242880, blockedExtensions: "exe" }
const item: ComplianceItem = { id: "item1", version: "1", name: "BIR / Owner's payment type / 2026-12", year: 2026, month: 12, agency: 749910000, paymentType: 123, dueDate: "2026-12-20", amount: "7600.00", status: "pending", paymentDate: null, paidOn: null, paidBy: null, unlockedOn: null, unlockedBy: null, copiedFrom: null, ledgerId: null, ledgerAmount: null }
function mount() { return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 }, mutations: { retry: false } } })}><MemoryRouter initialEntries={["/government-compliance"]}><Routes><Route path="/government-compliance" element={<ComplianceOnly><GovernmentCompliancePage /></ComplianceOnly>} /><Route path="/my-payroll" element={<p>Employee portal</p>} /></Routes></MemoryRouter></QueryClientProvider>) }
beforeEach(() => {
  vi.resetAllMocks(); Object.assign(access, { roleSettled: true, roleError: false, roleNames: ["A365 - Payroll Admin"] })
  vi.mocked(complianceService.options).mockResolvedValue(options); vi.mocked(complianceService.list).mockResolvedValue({ rows: [item], next: null }); vi.mocked(complianceService.detail).mockResolvedValue({ item, evidence: [] })
})
describe("Government Compliance page", () => {
  it.each([{ roleNames: ["A365 - Payroll Employee"] }, { roleNames: ["System Administrator"] }, { roleNames: [] }])("denies unauthorized role $roleNames before requesting data", ({ roleNames }) => {
    access.roleNames = roleNames; mount(); expect(screen.getByText("Employee portal")).toBeVisible(); expect(complianceService.list).not.toHaveBeenCalled()
  })
  it("renders the eight business columns, actual choices and paging", async () => {
    vi.mocked(complianceService.list).mockResolvedValue({ rows: [item], next: "next-page" }); const user = userEvent.setup(); mount()
    const table = await screen.findByRole("table", { name: "Government Compliance items" })
    for (const name of ["Government Agency", "Payment Type", "Due Date", "Source Document", "Amount Due", "Confirmation Email Link", "Payment Receipt", "Status", "Action"]) expect(within(table).getByRole("columnheader", { name })).toBeVisible()
    expect(screen.getByText("Owner's payment type")).toBeVisible(); await user.click(screen.getByRole("button", { name: "Next" })); await waitFor(() => expect(complianceService.list).toHaveBeenLastCalledWith(expect.anything(), "next-page"))
  })
  it("shows missing choice setup, loading, empty and failed query retry states", async () => {
    vi.mocked(complianceService.options).mockResolvedValue({ ...options, paymentTypes: [] }); vi.mocked(complianceService.list).mockRejectedValueOnce(new Error("Compliance is unavailable")).mockResolvedValue({ rows: [], next: null }); const user = userEvent.setup(); mount()
    expect(screen.getByText("Loading compliance items…")).toBeVisible(); await screen.findByText("Payment Type setup required"); expect(screen.getByRole("button", { name: "Add item" })).toBeDisabled(); await user.click(await screen.findByRole("button", { name: "Retry month" })); expect(await screen.findByText("No compliance items for this month")).toBeVisible()
  })
  it("retains a failed signed amount save and does not impose a due month", async () => {
    vi.mocked(complianceService.save).mockRejectedValueOnce(new LedgerError("Refresh and review the item.")); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: "Edit" })); const dialog = screen.getByRole("dialog")
    const amount = within(dialog).getByLabelText("Amount Due (PHP, optional)"); await user.clear(amount); await user.type(amount, "-100.25"); await user.click(within(dialog).getByRole("button", { name: "Save item" })); expect(await within(dialog).findByRole("alert")).toHaveTextContent("Refresh and review"); expect(amount).toHaveValue("-100.25"); expect(complianceService.save).toHaveBeenCalledWith(expect.objectContaining({ amount: "-100.25", dueDate: "2026-12-20" }), expect.any(String), item)
  })
  it("requires confirmation and actual payment date, and distinguishes blank from zero", async () => {
    const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: "Mark as Paid" })); expect(complianceService.pay).not.toHaveBeenCalled(); await user.click(screen.getByRole("button", { name: "Confirm Mark as Paid" })); expect(screen.getByRole("alert")).toHaveTextContent("actual payment date"); await user.type(screen.getByLabelText("Actual payment date"), "2026-12-15"); await user.click(screen.getByRole("button", { name: "Confirm Mark as Paid" })); await waitFor(() => expect(complianceService.pay).toHaveBeenCalledWith(item, "2026-12-15", expect.any(String)))
  })
  it("blocks a blank payment without treating it as zero", async () => {
    vi.mocked(complianceService.list).mockResolvedValue({ rows: [{ ...item, amount: null }], next: null }); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: "Mark as Paid" })); expect(screen.getByRole("button", { name: "Confirm Mark as Paid" })).toBeDisabled(); expect(screen.getByText(/Blank — enter/)).toBeVisible(); expect(complianceService.pay).not.toHaveBeenCalled()
  })
  it("keeps Paid evidence read-only and explains retained Ledger amount on Unlock", async () => {
    const paid = { ...item, status: "paid" as const, ledgerId: "ledger", ledgerAmount: "7600.00" }; vi.mocked(complianceService.list).mockResolvedValue({ rows: [paid], next: null }); vi.mocked(complianceService.detail).mockResolvedValue({ item: paid, evidence: [] }); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: "View" })); expect(await screen.findByText("Paid — evidence is read-only until Unlock.")).toBeVisible(); expect(screen.queryByRole("button", { name: "Add evidence" })).not.toBeInTheDocument(); await user.click(screen.getByRole("button", { name: "Close" })); await user.click(screen.getByRole("button", { name: "Unlock" })); expect(screen.getByText(/remains while you edit/)).toBeVisible(); expect(complianceService.unlock).not.toHaveBeenCalled()
  })
  it("requires copy preview, shows empty sources and confirms count before writing", async () => {
    vi.mocked(complianceService.preview).mockResolvedValueOnce({ count: 0, evidenceCount: 0, supported: true, workLimit: 200, revision: "r" }).mockResolvedValue({ count: 1, evidenceCount: 4, supported: true, workLimit: 200, revision: "r" }); const user = userEvent.setup(); mount(); await user.click(await screen.findByRole("button", { name: "Copy month" })); await user.click(screen.getByRole("button", { name: "Preview copy" })); expect(await screen.findByText(/source month is empty/)).toBeVisible(); expect(screen.getByRole("button", { name: "Confirm copy" })).toBeDisabled(); await user.click(screen.getByRole("button", { name: "Preview copy" })); expect(await screen.findByText(/1 items and 4 evidence/)).toBeVisible(); expect(complianceService.copy).not.toHaveBeenCalled(); await user.click(screen.getByRole("button", { name: "Confirm copy" })); await waitFor(() => expect(complianceService.copy).toHaveBeenCalled())
  })
})
