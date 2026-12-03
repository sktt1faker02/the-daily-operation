import { describe, expect, it, vi } from "vitest"
import { Workbook } from "exceljs"
import { complianceExportFileName, complianceTotals, createComplianceWorkbook } from "./compliance-export"
import { complianceService } from "./compliance-service"
import type { ComplianceItem, ComplianceOptions } from "./types"

vi.mock("@/features/accounting/ledger/ledger-service", () => ({ ledgerCommand: vi.fn(), LedgerError: class extends Error {} }))
const options: ComplianceOptions = { agencies: [{ value: 1, label: "BIR" }], paymentTypes: [{ value: 2, label: "Owner type" }], maxEncodedFileBytes: 0, blockedExtensions: "" }
const item: ComplianceItem = { id: "one", version: "1", name: "BIR", year: 2026, month: 12, agency: 1, paymentType: 2, dueDate: "2027-01-20", amount: "0.10", status: "pending", paymentDate: null, paidOn: null, paidBy: null, unlockedOn: null, unlockedBy: null, copiedFrom: null, ledgerId: null, ledgerAmount: null }

describe("compliance export", () => {
  it("totals centavos while preserving blank, zero and signed amounts", () => {
    expect(complianceTotals([item, { ...item, amount: "0.20" }, { ...item, amount: "-0.10", status: "paid" }, { ...item, amount: "0" }, { ...item, amount: null }])).toEqual({ total: 20, pending: 30, paid: -10, unentered: 1 })
  })
  it("writes actual choice labels, numeric zero/negative amounts and empty amounts to Excel", async () => {
    const blob = await createComplianceWorkbook([item, { ...item, amount: null }, { ...item, amount: "0" }, { ...item, amount: "-100.25", status: "paid" }], options)
    const bytes = await new Promise<ArrayBuffer>((resolve, reject) => { const reader = new FileReader(); reader.onload = () => resolve(reader.result as ArrayBuffer); reader.onerror = reject; reader.readAsArrayBuffer(blob) })
    const book = new Workbook()
    await book.xlsx.load(bytes)
    const sheet = book.worksheets[0]
    expect(sheet.getCell("C2").value).toBe("BIR")
    expect(sheet.getCell("D2").value).toBe("Owner type")
    expect(sheet.getCell("E2").value).toBe("2027-01-20")
    expect(sheet.getCell("F3").value).toBeNull()
    expect(sheet.getCell("F4").value).toBe(0)
    expect(sheet.getCell("F5").value).toBe(-100.25)
    expect(sheet.getCell("G5").value).toBe("Paid")
    expect(complianceExportFileName({ year: "2026", month: "2" })).toBe("Government-Compliance_2026-02.xlsx")
  })
  it("exports all server pages and fails instead of downloading partial results", async () => {
    const list = vi.spyOn(complianceService, "list")
    try {
      list.mockResolvedValueOnce({ rows: [item], next: "second" }).mockResolvedValueOnce({ rows: [{ ...item, id: "two" }], next: null })
      expect(await complianceService.listForExport({ year: "2026", month: "12" })).toHaveLength(2)
      expect(list).toHaveBeenLastCalledWith({ year: "2026", month: "12" }, "second")
      list.mockResolvedValueOnce({ rows: [item], next: "second" }).mockRejectedValueOnce(new Error("Unavailable"))
      await expect(complianceService.listForExport({ year: "2026", month: "12" })).rejects.toThrow("Unavailable")
      list.mockResolvedValueOnce({ rows: [item], next: "second" }).mockResolvedValueOnce({ rows: [item], next: null })
      await expect(complianceService.listForExport({ year: "2026", month: "12" })).rejects.toThrow("month changed")
      list.mockResolvedValueOnce({ rows: [item], next: "second" }).mockResolvedValueOnce({ rows: [{ ...item, id: "two" }], next: "second" })
      await expect(complianceService.listForExport({ year: "2026", month: "12" })).rejects.toThrow("finish paging")
    } finally { list.mockRestore() }
  })
})
