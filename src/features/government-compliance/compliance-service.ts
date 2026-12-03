import { ledgerCommand, LedgerError } from "@/features/accounting/ledger/ledger-service"
import type { ComplianceDetail, ComplianceItem, ComplianceMonthSummary, ComplianceOptions, CompliancePage, CopyPreview, DeleteMonthPreview, Evidence, ItemValues, Month } from "./types"
import { validateFile } from "./rules"

function uploadFailure(error: unknown): Error {
  // ledgerCommand exposes only intentional public server messages. Preserve an
  // ordinary Error here so AddEvidence keeps the original reference on retry.
  const description = error instanceof LedgerError && !error.uncertain ? `Upload rejected: ${error.message}` : "The upload result could not be confirmed."
  return new Error(`${description} The evidence reference is saved; keep this file selected and retry.`, { cause: error })
}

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
async function encodedFile(file: File): Promise<string> {
  const bytes = new Uint8Array(await file.arrayBuffer())
  const segments: string[] = []
  for (let offset = 0; offset < bytes.length; offset += 32768) segments.push(String.fromCharCode(...bytes.subarray(offset, offset + 32768)))
  return btoa(segments.join(""))
}
export const complianceService = {
  options: () => ledgerCommand<ComplianceOptions>({ command: "complianceOptions" }),
  months: () => ledgerCommand<{ rows: ComplianceMonthSummary[] }>({ command: "complianceMonths" }),
  list: (month: Month, cursor?: string, search?: string) => ledgerCommand<CompliancePage>({ command: "complianceList", ...month, cursor, ...(search ? { search } : {}) }),
  async listForExport(month: Month): Promise<ComplianceItem[]> {
    const items = new Map<string, ComplianceItem>()
    const cursors = new Set<string>()
    let cursor: string | undefined
    do {
      const page = await complianceService.list(month, cursor)
      for (const item of page.rows) {
        if (items.has(item.id)) throw new Error("The month changed while exporting. Refresh and retry the export.")
        items.set(item.id, item)
      }
      if (page.next && cursors.has(page.next)) throw new Error("The export could not finish paging. Refresh the month and retry.")
      cursor = page.next ?? undefined
      if (cursor) cursors.add(cursor)
    } while (cursor)
    return [...items.values()]
  },
  detail: (id: string) => ledgerCommand<ComplianceDetail>({ command: "complianceDetail", id }),
  save: (values: ItemValues, operationId: string, item?: ComplianceItem) => write({ command: "complianceSave", ...values, operationId, id: item?.id, version: item?.version }),
  pay: (item: ComplianceItem, date: string, operationId: string) => write({ command: "compliancePay", id: item.id, version: item.version, date, operationId }),
  unlock: (item: ComplianceItem, operationId: string) => write({ command: "complianceUnlock", id: item.id, version: item.version, operationId }),
  remove: (item: ComplianceItem, operationId: string) => write({ command: "complianceDelete", id: item.id, version: item.version, operationId }),
  previewMonthDelete: (month: Month) => ledgerCommand<DeleteMonthPreview>({ command: "complianceDeleteMonthPreview", ...month }),
  removeMonth: (month: Month, revision: string, operationId: string) => write<{ id: string; count: number; itemIds: string[] }>({ command: "complianceDeleteMonth", ...month, revision, operationId }),
  preview: (source: Month) => ledgerCommand<CopyPreview>({ command: "complianceCopyPreview", sourceYear: source.year, sourceMonth: source.month }),
  copy: (source: Month, target: Month, revision: string, operationId: string) => write({ command: "complianceCopy", ...target, sourceYear: source.year, sourceMonth: source.month, revision, operationId }),
  addEvidence: (item: ComplianceItem, category: number, name: string, operationId: string) => write<{ id: string; evidenceId: string }>({ command: "complianceEvidenceAdd", id: item.id, version: item.version, evidenceCategory: String(category), description: name, referenceType: "file", url: "", operationId }),
  removeEvidence: (item: ComplianceItem, evidenceId: string, operationId: string) => write({ command: "complianceEvidenceRemove", id: item.id, version: item.version, itemId: evidenceId, operationId }),
  async replaceEvidence(item: ComplianceItem, category: number, previous: Evidence[], file: File, options: ComplianceOptions, operationId: string): Promise<{ id: string; evidenceId: string }> {
    validateFile(file, options)
    const revision = previous.map(row => `${row.id.toLowerCase()}:${row.version}`).sort().join("|")
    return write({ command: "complianceEvidenceReplace", id: item.id, version: item.version, evidenceCategory: String(category), revision, operationId, fileName: file.name, fileType: file.type || "application/octet-stream", fileBody: await encodedFile(file) })
  },
  async upload(evidenceId: string, file: File, options: ComplianceOptions, operationId = crypto.randomUUID()): Promise<void> {
    validateFile(file, options)
    const body = await encodedFile(file)
    try {
      // Use the app's secured JSON command path. Native Notes CRUD is wrapped
      // in the player's failing $batch transport; the server creates the Note.
      await write({ command: "complianceUpload", id: evidenceId, operationId, fileName: file.name, fileType: file.type || "application/octet-stream", fileBody: body })
    } catch (error) { throw uploadFailure(error) }
  },
  async file(itemId: string, evidenceId: string): Promise<{ fileName: string; mimeType: string; blob: Blob }> {
    const result = await ledgerCommand<{ body: string; fileName: string; mimeType: string }>({ command: "complianceDownload", id: itemId, itemId: evidenceId })
    const binary = atob(result.body), bytes = Uint8Array.from(binary, character => character.charCodeAt(0))
    const mimeType = result.mimeType || "application/octet-stream"
    return { fileName: result.fileName, mimeType, blob: new Blob([bytes], { type: mimeType }) }
  },
  async download(itemId: string, evidenceId: string): Promise<void> {
    const file = await complianceService.file(itemId, evidenceId)
    const url = URL.createObjectURL(file.blob)
    const link = document.createElement("a"); link.href = url; link.download = file.fileName; link.click()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  },
}
