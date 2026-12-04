import { A365_LeaveCommandService } from "@/generated/services/A365_LeaveCommandService"
import { requireGuid } from "./rules"

export interface CreditProgress {
  day: string
  status: "queued" | "completed" | "failed"
  processed: number
}

export function creditBusinessDate() {
  const parts = new Intl.DateTimeFormat("en", { timeZone: "Asia/Manila", year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(new Date())
  const value = (type: Intl.DateTimeFormatPartTypes) => parts.find(part => part.type === type)!.value
  return `${value("year")}-${value("month")}-${value("day")}`
}

async function command(request: Record<string, unknown>) {
  try {
    const result = await A365_LeaveCommandService.a365_LeaveCommand(JSON.stringify(request))
    if (!result.success || typeof result.data?.Response !== "string") throw new Error()
    const data: unknown = JSON.parse(result.data.Response)
    if (!data || typeof data !== "object" || Array.isArray(data)) throw new Error()
    return data as Record<string, unknown>
  } catch {
    throw new Error("Leave balances could not be updated. Please retry or contact your payroll administrator.")
  }
}

export const automaticCreditService = {
  async personal(employeeId: string) {
    const id = requireGuid(employeeId)
    const result = await command({ command: "autoPersonal", employeeId: id })
    if (result.employeeId !== id || result.year !== Number(creditBusinessDate().slice(0, 4)) || typeof result.eligible !== "boolean" ||
      ["VL", "SL"].some(key => typeof result[key] !== "number" || !Number.isFinite(result[key]))) throw new Error("Your updated leave balance could not be verified. Please retry.")
    return { eligible: result.eligible }
  },
  async all(retry = false, statusOnly = false): Promise<CreditProgress> {
    const result = await command({ command: statusOnly ? "autoStatus" : retry ? "autoRetry" : "autoAll" })
    if (result.day !== creditBusinessDate() || !["queued", "completed", "failed"].includes(String(result.status)) ||
      !Number.isSafeInteger(result.processed) || Number(result.processed) < 0) throw new Error("The leave update progress could not be verified. Please retry.")
    return result as unknown as CreditProgress
  },
}
