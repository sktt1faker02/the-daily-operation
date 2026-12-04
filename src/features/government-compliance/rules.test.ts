import { describe, expect, it } from "vitest"
import { evidenceUrl, manilaMonth, validateFile, validateItem } from "./rules"
import type { ComplianceOptions, ItemValues } from "./types"
const options: ComplianceOptions = { agencies: [{ value: 1, label: "BIR" }], paymentTypes: [{ value: 7, label: "Owner's configured type" }], maxEncodedFileBytes: 8, blockedExtensions: "exe;cmd" }
const item: ItemValues = { year: "2026", month: "12", agency: "1", paymentType: "7", dueDate: "2027-01-20", amount: "" }
describe("Government Compliance rules", () => {
  it.each(["eml", "csv", "xls", "xlsx", "doc", "docx", "pptx", "pdf", "jpg", "jpeg", "png"])("accepts .%s attachments when permitted by the environment", extension => {
    expect(() => validateFile(new File(["1"], `attachment.${extension}`), options)).not.toThrow()
    expect(() => validateFile(new File(["1"], `attachment.${extension}`), { ...options, blockedExtensions: extension })).toThrow(/blocked/)
  })
  it("defaults the list to the Manila month at the UTC boundary", () => {
    expect(manilaMonth(new Date("2026-11-30T16:00:00Z"))).toEqual({ year: "2026", month: "12" })
    expect(manilaMonth(new Date("2026-11-30T15:59:59Z"))).toEqual({ year: "2026", month: "11" })
  })
  it.each(["", "0", "-100.25", "1000000000", "-1000000000"])("allows entered pending amount %s without shifting the due date", amount => {
    expect(() => validateItem({ ...item, amount }, options)).not.toThrow()
    expect(item.dueDate).toBe("2027-01-20")
  })
  it.each(["1000000000.01", "-1000000000.01", "1.001", "1e3", "NaN"])("rejects unsupported amount %s without rounding", amount => expect(() => validateItem({ ...item, amount }, options)).toThrow())
  it("requires actual configured choices and a real date", () => {
    expect(() => validateItem(item, { ...options, paymentTypes: [] })).toThrow(/Payment Type/)
    expect(() => validateItem({ ...item, dueDate: "2026-02-30" }, options)).toThrow(/Due Date/)
  })
  it("rejects executable URLs and applies existing encoded attachment limits", () => {
    expect(evidenceUrl("javascript:alert(1)")).toBeNull()
    expect(evidenceUrl("https://example.com/file")).toBe("https://example.com/file")
    expect(() => validateFile(new File(["123456"], "email.eml"), options)).not.toThrow()
    expect(() => validateFile(new File(["1234567"], "email.eml"), options)).toThrow(/limit/)
    expect(() => validateFile(new File(["1"], "file.EXE"), options)).toThrow(/blocked/)
  })
})
