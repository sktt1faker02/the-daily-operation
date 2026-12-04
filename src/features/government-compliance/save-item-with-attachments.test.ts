import { beforeEach, describe, expect, it, vi } from "vitest"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { createItemSaveAttempt, saveItemWithAttachments } from "./save-item-with-attachments"
import type { ComplianceItem, ComplianceOptions, Evidence, ItemValues } from "./types"

vi.mock("./compliance-service", () => ({ complianceService: { save: vi.fn(), detail: vi.fn(), addEvidence: vi.fn(), upload: vi.fn(), replaceEvidence: vi.fn(), removeEvidence: vi.fn() } }))
const options: ComplianceOptions = { agencies: [{ value: 1, label: "BIR" }], paymentTypes: [{ value: 2, label: "Configured" }], maxEncodedFileBytes: 5242880, blockedExtensions: "exe" }
const values: ItemValues = { year: "2026", month: "12", agency: "1", paymentType: "2", dueDate: "2026-12-20", amount: "" }
const item: ComplianceItem = { id: "saved-item", version: "1", name: "Item", year: 2026, month: 12, agency: 1, paymentType: 2, dueDate: values.dueDate, amount: null, status: "pending", paymentDate: null, paidOn: null, paidBy: null, unlockedOn: null, unlockedBy: null, copiedFrom: null, ledgerId: null, ledgerAmount: null }
const evidence: Evidence = { id: "unfinished", version: "1", category: 749910000, referenceType: "file", name: "Original", url: null, fileReady: false, fileName: null, copiedFile: false }
beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(complianceService.save).mockResolvedValue({ id: item.id })
  vi.mocked(complianceService.detail).mockImplementation(async () => ({ item: { ...item, version: crypto.randomUUID() }, evidence: [] }))
  vi.mocked(complianceService.addEvidence).mockImplementation(async (_item, category) => ({ id: item.id, evidenceId: `evidence-${category}` }))
})
describe("save compliance item and attachments", () => {
  it("retries only unfinished removals with their exact operation snapshots", async () => {
    vi.mocked(complianceService.removeEvidence).mockResolvedValueOnce({ id: item.id }).mockRejectedValueOnce(new LedgerError("Removal uncertain", true)).mockResolvedValue({ id: item.id })
    const previous = [evidence, { ...evidence, id: "receipt", category: 749910002 }]
    const attempt = createItemSaveAttempt(values, item, {}, previous, options, {}, { 749910000: true, 749910002: true })
    await expect(saveItemWithAttachments(attempt, options)).rejects.toThrow("Removal uncertain")
    await saveItemWithAttachments(attempt, options)
    expect(complianceService.save).toHaveBeenCalledTimes(1)
    const calls = vi.mocked(complianceService.removeEvidence).mock.calls
    expect(calls).toHaveLength(3)
    expect(calls[1]).toEqual(calls[2])
    expect(calls.filter(([, id]) => id === evidence.id)).toHaveLength(1)
    expect(complianceService.upload).not.toHaveBeenCalled()
  })
  it("stages a replacement and skips it on retry after a later file fails", async () => {
    vi.mocked(complianceService.upload).mockRejectedValueOnce(new Error("Next upload failed")).mockResolvedValue(undefined)
    const previous = { ...evidence, fileReady: true }
    const replacement = new File(["b"], "replacement.png")
    const attempt = createItemSaveAttempt(values, item, { 749910000: replacement, 749910001: new File(["a"], "email.eml") }, [previous], options, { 749910000: true })
    expect(complianceService.replaceEvidence).not.toHaveBeenCalled()
    await expect(saveItemWithAttachments(attempt, options)).rejects.toThrow("Next upload failed")
    await saveItemWithAttachments(attempt, options)
    expect(complianceService.save).toHaveBeenCalledTimes(1)
    expect(complianceService.replaceEvidence).toHaveBeenCalledTimes(1)
    expect(complianceService.replaceEvidence).toHaveBeenCalledWith(expect.objectContaining({ id: item.id }), evidence.category, [previous], replacement, options, attempt.uploads[0].referenceOperation)
    expect(complianceService.addEvidence).toHaveBeenCalledTimes(1)
  })
  it.each([true, false])("retains a failed replacement snapshot for uncertain=%s", async uncertain => {
    vi.mocked(complianceService.replaceEvidence).mockRejectedValueOnce(new LedgerError("Replacement failed", uncertain)).mockResolvedValue({ id: item.id, evidenceId: "replacement" })
    const attempt = createItemSaveAttempt(values, item, { 749910000: new File(["b"], "replacement.png") }, [{ ...evidence, fileReady: true, copiedFile: true }], options, { 749910000: true })
    await expect(saveItemWithAttachments(attempt, options)).rejects.toThrow("Replacement failed")
    await saveItemWithAttachments(attempt, options)
    const calls = vi.mocked(complianceService.replaceEvidence).mock.calls
    expect(calls[0][0].version === calls[1][0].version).toBe(uncertain)
    expect(calls[0].slice(1)).toEqual(calls[1].slice(1))
    expect(complianceService.save).toHaveBeenCalledTimes(1)
    expect(complianceService.upload).not.toHaveBeenCalled()
    expect(complianceService.addEvidence).not.toHaveBeenCalled()
  })
  it("requires a selected replacement file before saving", () => {
    expect(() => createItemSaveAttempt(values, item, {}, [evidence], options, { 749910000: true })).toThrow(/Choose a replacement file/)
    expect(complianceService.save).not.toHaveBeenCalled()
  })
  it("saves a new item first and uses the latest parent version for each of its three files", async () => {
    const files = { 749910000: new File(["a"], "source.xlsx"), 749910001: new File(["b"], "email.eml"), 749910002: new File(["c"], "receipt.png") }
    const attempt = createItemSaveAttempt(values, undefined, files, [], options)
    await saveItemWithAttachments(attempt, options)
    expect(complianceService.save).toHaveBeenCalledWith(values, attempt.operation, undefined)
    expect(complianceService.upload).toHaveBeenCalledTimes(3)
    expect(vi.mocked(complianceService.save).mock.invocationCallOrder[0]).toBeLessThan(vi.mocked(complianceService.addEvidence).mock.invocationCallOrder[0])
    const reviewedVersions = vi.mocked(complianceService.addEvidence).mock.calls.map(([parent]) => parent.version)
    expect(new Set(reviewedVersions).size).toBe(3)
    expect(vi.mocked(complianceService.addEvidence).mock.calls.map(([, , name]) => name)).toEqual(["source.xlsx", "email.eml", "receipt.png"])
    expect(attempt.uploads.every(upload => upload.complete)).toBe(true)
  })
  it("retries only the unfinished file with the same reference and upload operation after partial success", async () => {
    vi.mocked(complianceService.upload).mockResolvedValueOnce(undefined).mockRejectedValueOnce(new Error("Upload failed")).mockResolvedValue(undefined)
    const attempt = createItemSaveAttempt(values, item, { 749910000: new File(["a"], "source.pdf"), 749910001: new File(["b"], "email.eml") }, [], options)
    await expect(saveItemWithAttachments(attempt, options)).rejects.toThrow("Upload failed")
    expect(attempt.savedId).toBe(item.id)
    await saveItemWithAttachments(attempt, options)
    expect(complianceService.save).toHaveBeenCalledTimes(1)
    expect(complianceService.addEvidence).toHaveBeenCalledTimes(2)
    const calls = vi.mocked(complianceService.upload).mock.calls
    expect(calls).toHaveLength(3)
    expect(calls[1]).toEqual(calls[2])
    expect(calls.filter(([id]) => id === "evidence-749910000")).toHaveLength(1)
  })
  it("preserves exact save inputs and operation identity when the item result is uncertain", async () => {
    vi.mocked(complianceService.save).mockRejectedValueOnce(new LedgerError("Uncertain", true)).mockResolvedValue({ id: item.id })
    const attempt = createItemSaveAttempt(values, undefined, {}, [], options)
    await expect(saveItemWithAttachments(attempt, options)).rejects.toThrow("Uncertain")
    await saveItemWithAttachments(attempt, options)
    expect(vi.mocked(complianceService.save).mock.calls[0]).toEqual(vi.mocked(complianceService.save).mock.calls[1])
  })
  it.each([true, false])("handles an uncertain=%s reference response without repeating the item save", async uncertain => {
    vi.mocked(complianceService.addEvidence).mockRejectedValueOnce(new LedgerError("Reference failed", uncertain)).mockResolvedValue({ id: item.id, evidenceId: "saved-reference" })
    const attempt = createItemSaveAttempt(values, item, { 749910000: new File(["a"], "source.pdf") }, [], options)
    await expect(saveItemWithAttachments(attempt, options)).rejects.toThrow("Reference failed")
    await saveItemWithAttachments(attempt, options)
    expect(complianceService.save).toHaveBeenCalledTimes(1)
    const calls = vi.mocked(complianceService.addEvidence).mock.calls
    expect(calls[0][3]).toBe(calls[1][3])
    expect(calls[0][0].version === calls[1][0].version).toBe(uncertain)
  })
  it("retries an existing incomplete original attachment without creating another reference", async () => {
    const attempt = createItemSaveAttempt(values, item, { 749910000: new File(["a"], "original.csv") }, [evidence], options)
    await saveItemWithAttachments(attempt, options)
    expect(complianceService.addEvidence).not.toHaveBeenCalled()
    expect(complianceService.upload).toHaveBeenCalledWith("unfinished", expect.objectContaining({ name: "original.csv" }), options, expect.any(String))
  })
  it("validates every selected file and occupied category before any item is saved", () => {
    expect(() => createItemSaveAttempt(values, item, { 749910000: new File(["a"], "source.pdf"), 749910002: new File(["a"], "blocked.exe") }, [], options)).toThrow(/blocked/)
    expect(() => createItemSaveAttempt(values, item, { 749910000: new File(["a"], "source.pdf") }, [{ ...evidence, fileReady: true }], options)).toThrow(/already has evidence/)
    expect(() => createItemSaveAttempt(values, item, { 749910000: new File(["a"], "source.pdf") }, [{ ...evidence, copiedFile: true }], options)).toThrow(/already has evidence/)
    expect(complianceService.save).not.toHaveBeenCalled()
  })
})
