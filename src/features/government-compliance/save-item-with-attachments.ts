import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { evidenceGroups, validateFile, validateItem } from "./rules"
import type { ComplianceItem, ComplianceOptions, Evidence, ItemValues } from "./types"

export interface ItemAttachmentUpload {
  category: number
  file: File
  referenceOperation: string
  uploadOperation: ReturnType<Crypto["randomUUID"]>
  evidenceId?: string
  reviewedItem?: ComplianceItem
  complete: boolean
  previous?: Evidence[]
}

// A single form submission keeps its operation identities and progress until
// completion. A retry must not save the item again or repeat finished uploads.
export interface ItemSaveAttempt {
  operation: string
  values: ItemValues
  item?: ComplianceItem
  savedId?: string
  uploads: ItemAttachmentUpload[]
  removals: { evidenceId: string; operation: string; reviewedItem?: ComplianceItem; complete: boolean }[]
}

export function createItemSaveAttempt(values: ItemValues, item: ComplianceItem | undefined, files: Record<number, File | undefined>, evidence: Evidence[], options: ComplianceOptions, replacements: Record<number, boolean | undefined> = {}, removals: Record<number, boolean | undefined> = {}): ItemSaveAttempt {
  validateItem(values, options)
  const uploads = evidenceGroups.flatMap(group => {
    const file = files[group.value]
    if (removals[group.value] && (file || replacements[group.value])) throw new Error(`Choose either removal or replacement for ${group.label}.`)
    if (!file) {
      if (replacements[group.value]) throw new Error(`Choose a replacement file for ${group.label}, or select Keep current.`)
      return []
    }
    validateFile(file, options)
    const existing = evidence.filter(row => row.category === group.value)
    const retry = existing.length === 1 && existing[0].referenceType === "file" && !existing[0].fileReady && !existing[0].copiedFile
    const replace = existing.length > 0 && replacements[group.value]
    if (existing.length && !retry && !replace) throw new Error(`${group.label} already has evidence. Choose Change attachment to replace it.`)
    return [{ category: group.value, file, referenceOperation: crypto.randomUUID(), uploadOperation: crypto.randomUUID(), evidenceId: retry && !replace ? existing[0].id : undefined, previous: replace ? existing.map(row => ({ ...row })) : undefined, complete: false }]
  })
  return { operation: crypto.randomUUID(), values: { ...values }, item, uploads, removals: evidence.filter(row => removals[row.category]).map(row => ({ evidenceId: row.id, operation: crypto.randomUUID(), complete: false })) }
}

export async function saveItemWithAttachments(attempt: ItemSaveAttempt, options: ComplianceOptions): Promise<{ id: string }> {
  if (!attempt.savedId) attempt.savedId = (await complianceService.save(attempt.values, attempt.operation, attempt.item)).id
  for (const removal of attempt.removals) {
    if (removal.complete) continue
    removal.reviewedItem ??= (await complianceService.detail(attempt.savedId)).item
    try {
      await complianceService.removeEvidence(removal.reviewedItem, removal.evidenceId, removal.operation)
      removal.complete = true
    } catch (failure) {
      if (failure instanceof LedgerError && !failure.uncertain) removal.reviewedItem = undefined
      throw failure
    }
  }
  for (const upload of attempt.uploads) {
    if (upload.complete) continue
    if (upload.previous) {
      upload.reviewedItem ??= (await complianceService.detail(attempt.savedId)).item
      try {
        await complianceService.replaceEvidence(upload.reviewedItem, upload.category, upload.previous, upload.file, options, upload.referenceOperation)
        upload.complete = true
      } catch (failure) {
        if (failure instanceof LedgerError && !failure.uncertain) upload.reviewedItem = undefined
        throw failure
      }
      continue
    }
    if (!upload.evidenceId) {
      upload.reviewedItem ??= (await complianceService.detail(attempt.savedId)).item
      try {
        upload.evidenceId = (await complianceService.addEvidence(upload.reviewedItem, upload.category, upload.file.name, upload.referenceOperation)).evidenceId
      } catch (failure) {
        // A rejected transaction may be refreshed. An uncertain transaction must
        // retain its exact reviewed values so its receipt can be replayed safely.
        if (failure instanceof LedgerError && !failure.uncertain) upload.reviewedItem = undefined
        throw failure
      }
    }
    await complianceService.upload(upload.evidenceId, upload.file, options, upload.uploadOperation)
    upload.complete = true
  }
  return { id: attempt.savedId }
}
