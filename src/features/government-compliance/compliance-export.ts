import type { ComplianceItem, ComplianceOptions, Month } from "./types"
import { minorUnits } from "@/features/accounting/ledger/rules"

/** Totals use integer centavos and explicitly account for unentered amounts. */
export function complianceTotals(items: ComplianceItem[]) {
  return items.reduce((total, item) => {
    if (item.amount === null) total.unentered++
    else {
      const amount = minorUnits(item.amount)
      total.total += amount
      total[item.status] += amount
      if (![total.total, total.paid, total.pending].every(Number.isSafeInteger)) throw new Error("This export is too large to total accurately. Export fewer months.")
    }
    return total
  }, { total: 0, paid: 0, pending: 0, unentered: 0 })
}

export async function createComplianceWorkbook(items: ComplianceItem[], options: ComplianceOptions): Promise<Blob> {
  const { Workbook } = await import("exceljs")
  const workbook = new Workbook()
  const sheet = workbook.addWorksheet("Government Compliance")
  sheet.columns = [
    { header: "Year", key: "year", width: 10 },
    { header: "Month", key: "month", width: 10 },
    { header: "Government Agency", key: "agency", width: 24 },
    { header: "Payment Type", key: "paymentType", width: 30 },
    { header: "Due Date", key: "dueDate", width: 16 },
    { header: "Amount Due (PHP)", key: "amount", width: 22 },
    { header: "Status", key: "status", width: 22 },
    { header: "Payment Date", key: "paymentDate", width: 16 },
    { header: "Paid On (UTC)", key: "paidOn", width: 28 },
    { header: "Reopened", key: "reopened", width: 14 },
  ]
  for (const item of items) {
    sheet.addRow({ ...item,
      agency: options.agencies.find(choice => choice.value === item.agency)?.label ?? "Choice unavailable",
      paymentType: options.paymentTypes.find(choice => choice.value === item.paymentType)?.label ?? "Choice unavailable",
      amount: item.amount === null ? null : minorUnits(item.amount) / 100,
      status: item.status === "paid" ? "Paid" : "Pending Payment",
      reopened: item.status === "pending" && item.ledgerId ? "Yes" : "No",
    })
  }
  sheet.getColumn("amount").numFmt = '#,##0.00;[Red](#,##0.00);0.00'
  sheet.getRow(1).font = { bold: true }
  sheet.views = [{ state: "frozen", ySplit: 1 }]
  sheet.autoFilter = { from: "A1", to: "J1" }
  const totals = complianceTotals(items)
  const summary = workbook.addWorksheet("Summary")
  summary.columns = [{ header: "Summary", key: "label", width: 32 }, { header: "Value", key: "value", width: 24 }]
  for (const [label, value] of [["Total amount (PHP)", totals.total / 100], ["Pending payment (PHP)", totals.pending / 100], ["Paid (PHP)", totals.paid / 100], ["Items without entered amount", totals.unentered]] as const) summary.addRow({ label, value })
  summary.getColumn("value").numFmt = "#,##0.00"
  summary.getCell("B5").numFmt = "0"
  summary.getRow(1).font = { bold: true }
  const bytes = await workbook.xlsx.writeBuffer()
  return new Blob([new Uint8Array(bytes)], { type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" })
}

export function complianceExportFileName(month: Month) {
  return `Government-Compliance_${month.year}-${month.month.padStart(2, "0")}.xlsx`
}

export function downloadComplianceWorkbook(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob)
  const link = document.createElement("a")
  link.href = url
  link.download = filename
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
