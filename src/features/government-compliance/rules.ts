import { minorUnits, validDate } from "@/features/accounting/ledger/rules"
import type { ComplianceOptions, ItemValues, Month } from "./types"

export const evidenceGroups = [
  { value: 749910000, label: "Source Document" },
  { value: 749910001, label: "Confirmation Email Link" },
  { value: 749910002, label: "Payment Receipt" },
] as const

export function ledgerCategoryForAgency(label: string | undefined): string | null {
  if (label === "BIR") return "Taxes"
  return label && ["SSS", "PHIC / PhilHealth", "HDMF / Pag-IBIG"].includes(label) ? "Government Contributions" : null
}

export function manilaMonth(now = new Date()): Month {
  const parts = new Intl.DateTimeFormat("en", { timeZone: "Asia/Manila", year: "numeric", month: "numeric" }).formatToParts(now)
  return { year: parts.find(part => part.type === "year")!.value, month: parts.find(part => part.type === "month")!.value }
}
export function monthLabel(month: Month) {
  return new Intl.DateTimeFormat("en-PH", { month: "long", year: "numeric", timeZone: "UTC" }).format(new Date(`${month.year}-${month.month.padStart(2, "0")}-01T00:00:00Z`))
}
export function validateMonth(value: Month): void {
  if (!/^\d{4}$/.test(value.year) || Number(value.year) < 1900 || Number(value.year) > 9999 || !/^\d{1,2}$/.test(value.month) || Number(value.month) < 1 || Number(value.month) > 12) throw new Error("Select a valid year and month.")
}
export function validateItem(value: ItemValues, options: ComplianceOptions): void {
  validateMonth(value)
  if (!options.agencies.some(choice => String(choice.value) === value.agency)) throw new Error("Select Government Agency.")
  if (!options.paymentTypes.some(choice => String(choice.value) === value.paymentType)) throw new Error("Select a configured Payment Type.")
  if (!validDate(value.dueDate)) throw new Error("Enter a valid Due Date.")
  if (value.amount.trim()) minorUnits(value.amount)
}
export function evidenceUrl(value: string): string | null {
  try { const url = new URL(value); return ["http:", "https:"].includes(url.protocol) ? url.href : null } catch { return null }
}
export function validateFile(file: File, options: ComplianceOptions): void {
  if (Math.ceil(file.size / 3) * 4 > options.maxEncodedFileBytes) throw new Error("This file exceeds the environment's configured attachment limit.")
  if (options.blockedExtensions.toLowerCase().split(";").includes(file.name.split(".").pop()!.toLowerCase())) throw new Error("This file type is blocked by the environment's attachment settings.")
}
