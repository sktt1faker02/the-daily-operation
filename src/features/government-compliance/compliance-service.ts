import { dataClient } from "@/lib/power/data-client"
import { AnnotationsService } from "@/generated/services/AnnotationsService"
import { ledgerCommand, LedgerError } from "@/features/accounting/ledger/ledger-service"
import type { ComplianceDetail, ComplianceItem, ComplianceOptions, CompliancePage, CopyPreview, ItemValues, Month } from "./types"
import { validateFile } from "./rules"

async function write<T extends { id: string }>(request: Record<string, unknown>): Promise<T> {
  const verify = (result: T): T => {
    if (result?.id !== (request.id ?? request.operationId)) throw new LedgerError("The compliance result could not be confirmed. Retry the same operation.", true)
    return result
  }
  try { return verify(await ledgerCommand<T>(request)) } catch (error) {
    if (!(error instanceof LedgerError) || !error.uncertain) throw error
    const receipt = await ledgerCommand<{ completed: boolean; result?: T }>({ command: "operation", operationId: request.operationId })
    if (receipt.completed && receipt.result) return verify(receipt.result)
    throw error
  }
}
export const complianceService = {
  options: () => ledgerCommand<ComplianceOptions>({ command: "complianceOptions" }),
  list: (month: Month, cursor?: string) => ledgerCommand<CompliancePage>({ command: "complianceList", ...month, cursor }),
  detail: (id: string) => ledgerCommand<ComplianceDetail>({ command: "complianceDetail", id }),
  save: (values: ItemValues, operationId: string, item?: ComplianceItem) => write({ command: "complianceSave", ...values, operationId, id: item?.id, version: item?.version }),
  pay: (item: ComplianceItem, date: string, operationId: string) => write({ command: "compliancePay", id: item.id, version: item.version, date, operationId }),
  unlock: (item: ComplianceItem, operationId: string) => write({ command: "complianceUnlock", id: item.id, version: item.version, operationId }),
  preview: (source: Month) => ledgerCommand<CopyPreview>({ command: "complianceCopyPreview", sourceYear: source.year, sourceMonth: source.month }),
  copy: (source: Month, target: Month, revision: string, operationId: string) => write({ command: "complianceCopy", ...target, sourceYear: source.year, sourceMonth: source.month, revision, operationId }),
  addEvidence: (item: ComplianceItem, category: number, name: string, referenceType: "file" | "url", url: string, operationId: string) => write<{ id: string; evidenceId: string }>({ command: "complianceEvidenceAdd", id: item.id, version: item.version, evidenceCategory: String(category), description: name, referenceType, url, operationId }),
  removeEvidence: (item: ComplianceItem, evidenceId: string, operationId: string) => write({ command: "complianceEvidenceRemove", id: item.id, version: item.version, itemId: evidenceId, operationId }),
  async upload(evidenceId: string, file: File, options: ComplianceOptions): Promise<void> {
    validateFile(file, options)
    const bytes = new Uint8Array(await file.arrayBuffer())
    const segments: string[] = []
    for (let offset = 0; offset < bytes.length; offset += 32768) segments.push(String.fromCharCode(...bytes.subarray(offset, offset + 32768)))
    const body = btoa(segments.join(""))
    const existing = async () => {
      const result = await AnnotationsService.getAll({ filter: `_objectid_value eq ${evidenceId}`, select: ["annotationid", "documentbody", "filename"], top: 2 })
      if (!result.success) throw new Error("The existing upload could not be checked. Keep this file selected and retry.")
      if (!result.data?.length) return false
      if (result.data.length !== 1 || result.data[0].documentbody !== body || result.data[0].filename !== file.name) throw new Error("A different file is already saved to this reference. Refresh before continuing.")
      return true
    }
    if (await existing()) return
    // Actual polymorphic navigation property verified in live metadata. The
    // generated Notes model exposes only generic ObjectId, so use the shared
    // client boundary with the generated annotations data-source identity.
    const result = await dataClient.createRecordAsync<Record<string, unknown>, unknown>("annotations", {
      annotationid: evidenceId, subject: file.name, filename: file.name, mimetype: file.type || "application/octet-stream", isdocument: true, documentbody: body,
      "objectid_a365_complianceevidence@odata.bind": `/a365_complianceevidences(${evidenceId})`,
    })
    if (!result.success && !(await existing())) throw new Error("The upload did not complete. The evidence reference is saved; keep this file selected and retry.")
  },
  async download(itemId: string, evidenceId: string): Promise<void> {
    const result = await ledgerCommand<{ body: string; fileName: string; mimeType: string }>({ command: "complianceDownload", id: itemId, itemId: evidenceId })
    const binary = atob(result.body), bytes = Uint8Array.from(binary, character => character.charCodeAt(0))
    const url = URL.createObjectURL(new Blob([bytes], { type: result.mimeType || "application/octet-stream" }))
    const link = document.createElement("a"); link.href = url; link.download = result.fileName; link.click()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  },
}
