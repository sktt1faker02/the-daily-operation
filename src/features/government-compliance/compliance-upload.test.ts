import { beforeEach, describe, expect, it, vi } from "vitest"
import { complianceService } from "./compliance-service"
import { dataClient } from "@/lib/power/data-client"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import type { ComplianceOptions } from "./types"

vi.mock("@/lib/power/data-client", () => ({ dataClient: { executeAsync: vi.fn(), createRecordAsync: vi.fn() } }))
const options: ComplianceOptions = { agencies: [], paymentTypes: [], maxEncodedFileBytes: 5242880, blockedExtensions: "exe" }
const id = "67918c51-dc3a-4675-bd2d-3be9c87e13c8", operation = "b7cb0d89-c190-45b9-9cf6-b5c437d1fcf8"
function file() {
  const value = new File(["test"], "original.docx", { type: "application/vnd.openxmlformats-officedocument.wordprocessingml.document" })
  Object.defineProperty(value, "arrayBuffer", { value: async () => new TextEncoder().encode("test").buffer })
  return value
}
const success = (result: unknown) => ({ success: true, data: { Response: JSON.stringify(result) } })
type ApiRequest = { dataverseRequest: { parameters: { operationName: string; body: { Request: string } } } }
function requests() { return vi.mocked(dataClient.executeAsync).mock.calls.map(([input]) => JSON.parse((input as ApiRequest).dataverseRequest.parameters.body.Request) as Record<string, unknown>) }
beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(dataClient.executeAsync).mockResolvedValue(success({ id }))
})
describe("compliance attachment upload", () => {
  it("reads the chosen file through the authorized parent/reference boundary for preview", async () => {
    vi.mocked(dataClient.executeAsync).mockResolvedValue(success({ body: "dGVzdA==", fileName: "receipt.png", mimeType: "image/png" }))
    const result = await complianceService.file(id, operation)
    expect(requests()).toEqual([{ command: "complianceDownload", id, itemId: operation }])
    expect(result.fileName).toBe("receipt.png")
    expect(result.blob.size).toBe(4)
    expect(result.blob.type).toBe("image/png")
  })
  it("sends replacement bytes with the exact reviewed reference versions through the secured command", async () => {
    const detail = { id, version: "2" } as import("./types").ComplianceItem
    const previous = [{ id: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", version: "4" }, { id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", version: "3" }] as import("./types").Evidence[]
    await complianceService.replaceEvidence(detail, 749910000, previous, file(), options, operation)
    expect(requests()).toEqual([expect.objectContaining({ command: "complianceEvidenceReplace", id, version: "2", operationId: operation, revision: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa:3|bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb:4", fileName: "original.docx", fileBody: "dGVzdA==" })])
    expect(dataClient.createRecordAsync).not.toHaveBeenCalled()
  })
  it("uses the secured command path with the chosen bytes and existing reference, without native Notes CRUD", async () => {
    await complianceService.upload(id, file(), options, operation)
    expect(requests()).toEqual([expect.objectContaining({ command: "complianceUpload", id, operationId: operation, fileName: "original.docx", fileBody: "dGVzdA==" })])
    expect((vi.mocked(dataClient.executeAsync).mock.calls[0][0] as ApiRequest).dataverseRequest.parameters.operationName).toBe("a365_LedgerCommand")
    expect(dataClient.createRecordAsync).not.toHaveBeenCalled()
  })
  it("shows a safe rejection and keeps it as an upload error rather than resetting evidence creation", async () => {
    vi.mocked(dataClient.executeAsync).mockResolvedValue({ success: false, data: {}, error: new Error('private GUID LEDGER: Upload only to an active original file reference.\nprivate stack') })
    const failure: unknown = await complianceService.upload(id, file(), options, operation).catch(error => error)
    if (!(failure instanceof Error)) throw new Error("Expected an upload rejection")
    expect(failure).not.toBeInstanceOf(LedgerError)
    expect(failure.message).toContain("Upload rejected: Upload only to an active original file reference.")
    expect(failure.message).toContain("keep this file selected and retry")
    expect(failure.message).not.toMatch(/private|GUID|stack/)
  })
  it("keeps uncertain platform errors safe and checks the operation receipt", async () => {
    vi.mocked(dataClient.executeAsync).mockResolvedValueOnce({ success: false, data: {}, error: new Error("private token and stack, code 0x80040220") }).mockResolvedValueOnce(success({ completed: false }))
    const failure: unknown = await complianceService.upload(id, file(), options, operation).catch(error => error)
    if (!(failure instanceof Error)) throw new Error("Expected an uncertain upload")
    expect(failure.message).toContain("could not be confirmed")
    expect(failure.message).not.toMatch(/private|token|stack/)
    expect(requests()[1]).toEqual({ command: "operation", operationId: operation })
  })
  it.each(["rejected", "thrown"])("recovers a committed upload after a %s response and retains the retry identity", async mode => {
    if (mode === "thrown") vi.mocked(dataClient.executeAsync).mockRejectedValueOnce(new Error("Network disconnected"))
    else vi.mocked(dataClient.executeAsync).mockResolvedValueOnce({ success: false, data: {}, error: new Error("Network disconnected") })
    vi.mocked(dataClient.executeAsync).mockResolvedValueOnce(success({ completed: true, result: { id } }))
    await complianceService.upload(id, file(), options, operation)
    await complianceService.upload(id, file(), options, operation)
    expect(requests().filter(request => request.command === "complianceUpload").every(request => request.operationId === operation && request.id === id)).toBe(true)
    expect(requests()).toHaveLength(3)
    expect(dataClient.createRecordAsync).not.toHaveBeenCalled()
  })
})
