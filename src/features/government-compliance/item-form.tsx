import { useRef, useState } from "react"
import { Download, FileText, Paperclip, RefreshCw, Trash2 } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { evidenceGroups, evidenceUrl, monthLabel } from "./rules"
import { useComplianceDetail, useComplianceWrite } from "./use-compliance"
import { createItemSaveAttempt, saveItemWithAttachments } from "./save-item-with-attachments"
import type { ItemSaveAttempt } from "./save-item-with-attachments"
import type { ComplianceItem, ComplianceOptions, ItemValues, Month } from "./types"

export function ItemForm({ month, item, options, close }: { month: Month; item?: ComplianceItem; options: ComplianceOptions; close: () => void }) {
  const [values, setValues] = useState<ItemValues>({ ...month, agency: item ? String(item.agency) : "", paymentType: item ? String(item.paymentType) : "", dueDate: item?.dueDate ?? "", amount: item?.amount ?? "" })
  const [error, setError] = useState("")
  const [removals, setRemovals] = useState<Record<number, boolean | undefined>>({})
  const [replacements, setReplacements] = useState<Record<number, boolean | undefined>>({})
  const [files, setFiles] = useState<Record<number, File | undefined>>({})
  const [submitted, setSubmitted] = useState(false), [saved, setSaved] = useState(false)
  const attempt = useRef<ItemSaveAttempt | undefined>(undefined), busy = useRef(false)
  const detail = useComplianceDetail(item?.id)
  const save = useComplianceWrite(async (input: ItemSaveAttempt) => {
    try { return await saveItemWithAttachments(input, options) } finally { setSaved(Boolean(input.savedId)) }
  }, month, item?.id, Boolean(item?.ledgerId))
  const uncertain = !saved && save.error instanceof LedgerError && save.error.uncertain
  const locked = save.isPending || submitted
  const evidence = detail.data?.evidence ?? []
  const paid = item?.status === "paid" || detail.data?.item.status === "paid"
  const unavailable = Boolean(item && (!detail.data || detail.isError))
  const set = (key: keyof ItemValues, value: string) => setValues(current => ({ ...current, [key]: value }))
  return <Dialog open onOpenChange={open => { if (!open && !save.isPending && !uncertain) close() }}><DialogContent className="flex max-h-[90dvh] flex-col gap-0 overflow-hidden p-0 sm:max-w-4xl">
    <DialogHeader className="shrink-0 border-b px-5 py-5 pr-12 text-left sm:px-6"><DialogTitle>{paid ? "View compliance item" : item ? "Edit compliance item" : "Add compliance item"}</DialogTitle><DialogDescription>{monthLabel(month)}. Update the details and attachments, then save your changes.</DialogDescription></DialogHeader>
    <form className="flex min-h-0 flex-col overflow-hidden" aria-busy={save.isPending} onSubmit={async event => {
      event.preventDefault(); if (busy.current) return
      if (!attempt.current && (unavailable || paid)) return
      try {
        attempt.current ??= createItemSaveAttempt(values, item, files, evidence, options, replacements, removals)
        busy.current = true; setSubmitted(true); setError(""); await save.mutateAsync(attempt.current); close()
      } catch (failure) {
        if (!attempt.current?.savedId && !(failure instanceof LedgerError && failure.uncertain)) { attempt.current = undefined; setSubmitted(false) }
        setError((failure as Error).message)
      } finally { busy.current = false }
    }}>
      <div className="min-h-0 space-y-4 overflow-y-auto p-5 sm:p-6">
      {error && <p role="alert" className="text-destructive">{error}</p>}
      {item && detail.isPending && <p role="status">Loading existing attachments…</p>}
      {item && detail.isError && <div role="alert"><p>Existing attachments could not be loaded. Retry before saving.</p><Button type="button" variant="outline" disabled={save.isPending} onClick={() => void detail.refetch()}>Retry attachments</Button></div>}
      <fieldset disabled={locked || paid} className="grid gap-6 md:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)]">
        <section aria-label="Compliance details" className="space-y-4">
          <div><h3 className="font-semibold">Compliance details</h3><p className="mt-1 text-sm text-muted-foreground">Enter the obligation and payment amount.</p></div>
          <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-1">
        <div><Label htmlFor="gc-agency">Government Agency</Label><select className="h-10 w-full rounded-md border bg-background px-3" id="gc-agency" required value={values.agency} onChange={e => set("agency", e.target.value)}><option value="">Select agency</option>{options.agencies.map(choice => <option key={choice.value} value={choice.value}>{choice.label}</option>)}</select></div>
        <div><Label htmlFor="gc-type">Payment Type</Label><select className="h-10 w-full rounded-md border bg-background px-3" id="gc-type" required value={values.paymentType} onChange={e => set("paymentType", e.target.value)}><option value="">Select payment type</option>{options.paymentTypes.map(choice => <option key={choice.value} value={choice.value}>{choice.label}</option>)}</select></div>
        <div><Label htmlFor="gc-due">Due Date</Label><Input id="gc-due" type="date" required value={values.dueDate} onChange={e => set("dueDate", e.target.value)} /></div>
        <div><Label htmlFor="gc-amount">Amount Due (PHP, optional)</Label><Input id="gc-amount" inputMode="decimal" value={values.amount} onChange={e => set("amount", e.target.value)} /><p className="mt-1 text-xs text-muted-foreground">Optional until payment. Zero and negative amounts are allowed; use up to two decimal places.</p></div>
          </div>
        </section>
        <section aria-label="Attachments" className="min-w-0 space-y-3">
          <div><h3 className="flex items-center gap-2 font-semibold"><Paperclip className="size-4" aria-hidden />Attachments</h3><p className="mt-1 text-sm text-muted-foreground">One file per field. Changes apply when you save.</p></div>
          {(!item || detail.data) && evidenceGroups.map(group => {
            const rows = evidence.filter(row => row.category === group.value)
            const retry = rows.length === 1 && rows[0].referenceType === "file" && !rows[0].fileReady && !rows[0].copiedFile
            const replacing = Boolean(replacements[group.value])
            const removing = Boolean(removals[group.value])
            return <div key={group.value} className="min-w-0 space-y-3 rounded-lg border p-3">
              <div className="flex items-start justify-between gap-2"><p className="text-sm font-medium">{group.label}</p><span className="shrink-0 text-xs text-muted-foreground">{removing ? "Removing" : replacing ? "Replacing" : rows.length ? rows.some(row => row.referenceType === "file" && !row.fileReady) ? "Incomplete" : "Saved" : "Optional"}</span></div>
              {rows.length > 0 && <ul className="space-y-2 text-sm">{rows.map(row => <li key={row.id}>
                <div className="flex items-start gap-2"><FileText className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden /><span className="min-w-0 flex-1 break-all leading-5">{row.fileName ?? row.name}</span>
                {row.referenceType === "url" && evidenceUrl(row.url ?? "") ? <a className="shrink-0 underline" href={evidenceUrl(row.url!)!} target="_blank" rel="noopener noreferrer">Open link<span className="sr-only"> for {row.name}</span></a> : row.fileReady ? <Button type="button" variant="ghost" size="icon" className="size-7 shrink-0" title="Download file" aria-label={`Download ${row.fileName}`} onClick={async () => { try { setError(""); await complianceService.download(item!.id, row.id) } catch (failure) { setError((failure as Error).message) } }}><Download className="size-4" aria-hidden /></Button> : null}</div>
                {row.copiedFile && <p className="mt-1 text-xs text-muted-foreground">Carried over from a prior item.</p>}
              </li>)}</ul>}
              {rows.length > 0 && <div className="flex flex-wrap gap-2">
                {replacing || removing ? <Button type="button" size="sm" variant="ghost" aria-label={`Keep current ${group.label} attachment`} onClick={() => { setRemovals(current => ({ ...current, [group.value]: false })); setReplacements(current => ({ ...current, [group.value]: false })); setFiles(current => ({ ...current, [group.value]: undefined })) }}>Keep current</Button> : <Button type="button" size="sm" variant="outline" aria-label={`Change ${group.label} attachment`} onClick={() => { setReplacements(current => ({ ...current, [group.value]: true })); setFiles(current => ({ ...current, [group.value]: undefined })) }}><RefreshCw className="size-3.5" aria-hidden />Change attachment</Button>}
                {!replacing && !removing && <Button type="button" size="sm" variant="ghost" aria-label={`Remove ${group.label} attachment`} onClick={() => { setRemovals(current => ({ ...current, [group.value]: true })); setFiles(current => ({ ...current, [group.value]: undefined })) }}><Trash2 className="size-3.5" aria-hidden />Remove</Button>}
              </div>}
              {!paid && !removing && (!rows.length || retry || replacing) && <div><Label className="sr-only" htmlFor={`gc-item-file-${group.value}`}>{group.label} attachment</Label><Input key={replacing ? "replace" : "upload"} id={`gc-item-file-${group.value}`} type="file" required={replacing} className="w-full min-w-0" onChange={event => setFiles(current => ({ ...current, [group.value]: event.target.files?.[0] }))} /></div>}
              {removing ? <p className="text-xs text-muted-foreground">The reference will be removed when you save. Stored file history is kept.</p> : replacing ? <p className="text-xs text-muted-foreground">{rows.length > 1 ? "Replaces all saved references in this field. " : ""}The current file stays available until its replacement is saved.</p> : retry ? <p className="text-xs text-muted-foreground">Select the original file to finish the upload, or choose Change attachment.</p> : !rows.length ? <p className="text-xs text-muted-foreground">No file attached.</p> : null}
            </div>
          })}
          <p className="text-xs leading-relaxed text-muted-foreground">Email, Office, CSV, PDF and images. Up to approximately {Math.floor(options.maxEncodedFileBytes * 3 / 4 / 1024).toLocaleString()} KB per file. File restrictions apply.</p>
        </section>
      </fieldset>
      {paid && <p role="status">Paid — unlock this item before editing details or attachments.</p>}
      {uncertain && <p role="status">The result is uncertain. Retry these same values to check the saved operation.</p>}
      {saved && save.isError && <p role="status">The item is saved, but some attachments are unfinished. Retry to continue with the selected files; completed uploads are kept. If you close, reselect unfinished files when you reopen the item.</p>}
      </div>
      <DialogFooter className="shrink-0 border-t bg-background px-5 py-4 sm:px-6"><Button type="button" variant="outline" disabled={save.isPending || uncertain} onClick={close}>{saved ? "Close" : "Cancel"}</Button><Button type="submit" disabled={save.isPending || (!submitted && (unavailable || paid)) || !options.paymentTypes.length}>{save.isPending ? "Saving…" : saved ? "Retry unfinished attachments" : uncertain ? "Check and retry save" : "Save item"}</Button></DialogFooter>
    </form>
  </DialogContent></Dialog>
}
