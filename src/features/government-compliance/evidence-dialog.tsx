import { useRef, useState } from "react"
import { useIsMutating } from "@tanstack/react-query"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { formatCurrency, formatDate } from "@/lib/format"
import { evidenceGroups, evidenceUrl, validateFile } from "./rules"
import { complianceService } from "./compliance-service"
import { useComplianceDetail, useComplianceWrite } from "./use-compliance"
import type { ComplianceItem, ComplianceOptions, Evidence, Month } from "./types"

function AddEvidence({ item, category, options, month, done }: { item: ComplianceItem; category: number; options: ComplianceOptions; month: Month; done: () => void }) {
  const [kind, setKind] = useState<"file" | "url">("url"), [name, setName] = useState(""), [url, setUrl] = useState(""), [file, setFile] = useState<File>(), [error, setError] = useState("")
  const [started, setStarted] = useState(false)
  const operation = useRef(crypto.randomUUID()), reviewed = useRef(item), busy = useRef(false)
  const uploadOperation = useRef(crypto.randomUUID())
  const mutation = useComplianceWrite(async () => {
    if (!name.trim()) throw new Error("Enter an evidence label.")
    if (kind === "url" && !evidenceUrl(url)) throw new Error("Enter a complete HTTP or HTTPS URL.")
    if (kind === "file") { if (!file) throw new Error("Choose a file."); validateFile(file, options) }
    setStarted(true)
    const result = await complianceService.addEvidence(reviewed.current, category, name, kind, url, operation.current)
    if (kind === "file" && file) await complianceService.upload(result.evidenceId, file, options, uploadOperation.current)
  }, month, item.id)
  return <form className="space-y-3 rounded-md border p-3" aria-busy={mutation.isPending} onSubmit={async event => {
    event.preventDefault(); if (busy.current) return
    if (!started) reviewed.current = item
    busy.current = true; setError(""); try { await mutation.mutateAsync(); done() } catch (failure) { setError((failure as Error).message); if (failure instanceof LedgerError && !failure.uncertain) setStarted(false) } finally { busy.current = false }
  }}>
    <h3 className="font-medium">Add evidence</h3>
    <fieldset disabled={mutation.isPending || started} className="space-y-3">
      <div><Label htmlFor="gc-evidence-kind">Evidence type</Label><select className="h-10 w-full rounded-md border bg-background px-3" id="gc-evidence-kind" value={kind} onChange={e => setKind(e.target.value as "file" | "url")}><option value="url">URL</option><option value="file">File</option></select></div>
      <div><Label htmlFor="gc-evidence-name">Evidence label</Label><Input id="gc-evidence-name" required maxLength={850} value={name} onChange={e => setName(e.target.value)} /></div>
      {kind === "url" ? <div><Label htmlFor="gc-evidence-url">Evidence URL</Label><Input key="url" id="gc-evidence-url" type="url" required value={url} onChange={e => setUrl(e.target.value)} /></div> : <div><Label htmlFor="gc-evidence-file">Attachment</Label><Input key="file" id="gc-evidence-file" type="file" required onChange={e => setFile(e.target.files?.[0])} /><p className="mt-1 text-xs text-muted-foreground">Saved in Dataverse. The current environment permits approximately {Math.floor(options.maxEncodedFileBytes * 3 / 4 / 1024).toLocaleString()} KB of file data after encoding; blocked file settings apply.</p></div>}
    </fieldset>
    {error && <p role="alert" className="text-destructive">{error}</p>}
    {started && mutation.isError && <p>The reference may already be saved. Keep these values and retry to recover the same upload.</p>}
    <Button type="submit" disabled={mutation.isPending}>{mutation.isPending ? "Saving evidence…" : started ? "Check and retry evidence" : "Add evidence"}</Button>
  </form>
}
function EvidenceRow({ row, item, month, options }: { row: Evidence; item: ComplianceItem; month: Month; options: ComplianceOptions }) {
  const operation = useRef(crypto.randomUUID())
  const remove = useComplianceWrite(() => complianceService.removeEvidence(item, row.id, operation.current), month, item.id)
  const [error, setError] = useState("")
  return <li className="space-y-2 rounded-md border p-3">
    <div className="flex flex-wrap items-center justify-between gap-2"><div><p className="font-medium">{row.name}</p>{row.copiedFile && <p className="text-xs text-muted-foreground">Carried over from original evidence.</p>}</div>
      {row.referenceType === "url" && evidenceUrl(row.url ?? "") ? <a href={evidenceUrl(row.url!)!} target="_blank" rel="noopener noreferrer" className="text-sm underline">Open link<span className="sr-only"> for {row.name} (opens in a new tab)</span></a> : row.fileReady ? <Button size="sm" variant="outline" onClick={async () => { try { setError(""); await complianceService.download(item.id, row.id) } catch (failure) { setError((failure as Error).message) } }}>Download {row.fileName}</Button> : <p role="status" className="text-sm">Upload incomplete. Retry with the original file or remove this reference.</p>}
      {item.status === "pending" && <Button size="sm" variant="outline" disabled={remove.isPending} onClick={async () => { try { await remove.mutateAsync() } catch { /* Error stays visible. */ } }}>{remove.isPending ? "Removing…" : `Remove reference: ${row.name}`}</Button>}
    </div>
    {(error || remove.isError) && <p role="alert" className="text-destructive">{error || remove.error?.message}</p>}
    {item.status === "pending" && row.referenceType === "file" && !row.fileReady && !row.copiedFile && <RetryUpload row={row} item={item} month={month} options={options} />}
  </li>
}
function RetryUpload({ row, item, month, options }: { row: Evidence; item: ComplianceItem; month: Month; options: ComplianceOptions }) {
  const [file, setFile] = useState<File>(), operation = useRef(crypto.randomUUID()), busy = useRef(false)
  const mutation = useComplianceWrite(async () => { if (!file) throw new Error("Choose the original file to retry this upload."); await complianceService.upload(row.id, file, options, operation.current) }, month, item.id)
  return <form className="space-y-2" onSubmit={async event => { event.preventDefault(); if (busy.current) return; busy.current = true; try { await mutation.mutateAsync() } catch { /* The error and chosen file remain available for retry. */ } finally { busy.current = false } }}>
    <Label htmlFor={`gc-retry-${row.id}`}>Retry attachment for {row.name}</Label><Input id={`gc-retry-${row.id}`} type="file" required disabled={mutation.isPending} onChange={event => setFile(event.target.files?.[0])} />
    {mutation.isError && <p role="alert" className="text-destructive">{mutation.error.message}</p>}
    <Button type="submit" variant="outline" size="sm" disabled={!file || mutation.isPending}>{mutation.isPending ? "Uploading…" : "Retry upload"}</Button>
  </form>
}
export function EvidenceDialog({ id, category, options, month, close }: { id: string; category: number; options: ComplianceOptions; month: Month; close: () => void }) {
  const detail = useComplianceDetail(id), [epoch, setEpoch] = useState(0)
  const saving = useIsMutating({ mutationKey: ["government-compliance", "write", month.year, month.month, id] }) > 0
  const item = detail.data?.item
  return <Dialog open onOpenChange={open => { if (!open && !saving) close() }}><DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-2xl">
    <DialogHeader><DialogTitle>{evidenceGroups.find(group => group.value === category)?.label ?? "Compliance evidence"}</DialogTitle><DialogDescription>{item?.name ?? "Loading item"}. Reference removal leaves the stored file and other months' references intact.</DialogDescription></DialogHeader>
    {detail.isPending && <p role="status">Loading evidence…</p>}
    {detail.isError && <div role="alert"><p>{detail.error.message}</p><Button variant="outline" onClick={() => void detail.refetch()}>Retry evidence</Button></div>}
    {detail.data && item && <>
      <dl className="grid grid-cols-2 gap-2 text-sm"><dt>Government Agency</dt><dd>{options.agencies.find(choice => choice.value === item.agency)?.label ?? "Choice unavailable"}</dd><dt>Payment Type</dt><dd>{options.paymentTypes.find(choice => choice.value === item.paymentType)?.label ?? "Choice unavailable"}</dd><dt>Due Date</dt><dd>{formatDate(item.dueDate)}</dd><dt>Amount Due</dt><dd>{item.amount === null ? "Not entered" : formatCurrency(Number(item.amount))}</dd><dt>Status</dt><dd>{item.status === "paid" ? "Paid" : "Pending Payment"}</dd><dt>List month</dt><dd>{item.year}-{String(item.month).padStart(2, "0")}</dd></dl>
      <ul className="space-y-2">{detail.data.evidence.filter(row => row.category === category).map(row => <EvidenceRow key={row.id} row={row} item={item} month={month} options={options} />)}</ul>
      {!detail.data.evidence.some(row => row.category === category) && <p>No evidence in this category yet.{item.status === "pending" ? " Add a file or URL below." : " Unlock this item to add evidence."}</p>}
      {item.copiedFrom && <p className="text-sm text-muted-foreground">Evidence was carried over from a prior item and does not confirm payment for this month.</p>}
      {item.status === "pending" ? <AddEvidence key={`${category}/${epoch}`} item={item} category={category} options={options} month={month} done={() => setEpoch(value => value + 1)} /> : <p>Paid — evidence is read-only until Unlock.</p>}
    </>}
  </DialogContent></Dialog>
}
