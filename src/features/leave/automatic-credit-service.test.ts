import { beforeEach, expect, it, vi } from "vitest"
import { A365_LeaveCommandService } from "@/generated/services/A365_LeaveCommandService"
import { automaticCreditService, creditBusinessDate } from "./automatic-credit-service"

vi.mock("@/generated/services/A365_LeaveCommandService", () => ({ A365_LeaveCommandService: { a365_LeaveCommand: vi.fn() } }))
const employeeId = "10000000-0000-0000-0000-000000000001"
const response = (value: unknown) => ({ success: true, data: { Response: JSON.stringify(value) } })
beforeEach(() => { vi.resetAllMocks(); vi.useRealTimers() })

it("uses the Manila date at a UTC month boundary", () => {
  vi.useFakeTimers(); vi.setSystemTime(new Date("2026-11-30T16:00:00Z"))
  expect(creditBusinessDate()).toBe("2026-12-01")
  vi.useRealTimers()
})
it("only sends identity for personal sync and checks the returned employee", async () => {
  vi.mocked(A365_LeaveCommandService.a365_LeaveCommand).mockResolvedValue(response({ employeeId, year: Number(creditBusinessDate().slice(0, 4)), eligible: true, VL: 4, SL: 5 }))
  await expect(automaticCreditService.personal(employeeId)).resolves.toEqual({ eligible: true })
  expect(A365_LeaveCommandService.a365_LeaveCommand).toHaveBeenCalledWith(JSON.stringify({ command: "autoPersonal", employeeId }))
  vi.mocked(A365_LeaveCommandService.a365_LeaveCommand).mockResolvedValue(response({ employeeId: "20000000-0000-0000-0000-000000000002", eligible: true, VL: 4, SL: 5 }))
  await expect(automaticCreditService.personal(employeeId)).rejects.toThrow("could not be verified")
})
it("validates progress and hides backend details", async () => {
  vi.mocked(A365_LeaveCommandService.a365_LeaveCommand).mockResolvedValue(response({ day: creditBusinessDate(), status: "completed", processed: 20 }))
  await expect(automaticCreditService.all()).resolves.toMatchObject({ processed: 20 })
  vi.mocked(A365_LeaveCommandService.a365_LeaveCommand).mockResolvedValue(response({ day: creditBusinessDate(), status: "completed", processed: -1 }))
  await expect(automaticCreditService.all()).rejects.toThrow("could not be verified")
  vi.mocked(A365_LeaveCommandService.a365_LeaveCommand).mockRejectedValue(new Error("private backend detail"))
  await expect(automaticCreditService.all()).rejects.toThrow("Leave balances could not be updated")
})
