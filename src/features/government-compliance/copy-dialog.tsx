import { useRef, useState } from "react"
import { useQuery } from "@tanstack/react-query"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { validateMonth } from "./rules"
import { useComplianceWrite } from "./use-compliance"
import type { Month } from "./types"

export function CopyDialog({ target, close }: { target: Month; close: () => void }) {
  const [source, setSource] = useState<Month>({ year: String(Number(target.month) === 1 ? Number(target.year) - 1 : Number(target.year)), month: String(Number(target.month) === 1 ? 12 : Number(target.month) - 1) })
  const [destination, setDestination] = useState(target), [reviewed, setReviewed] = useState<Month>(), [error, setError] = useState("")
  const operation = useRef(crypto.randomUUID()), busy = useRef(false)
  const preview = useQuery({ queryKey: ["government-compliance", "copy-preview", reviewed], queryFn: () => complianceService.preview(reviewed!), enabled: Boolean(reviewed), retry: false })
  const copy = useComplianceWrite(() => complianceService.copy(reviewed!, destination, preview.data!.revision, operation.current), destination)
  const uncertain = copy.error instanceof LedgerError && copy.error.uncertain
  return <Dialog open onOpenChange={open => { if (!open && !copy.isPending && !uncertain) close() }}><DialogContent>
    <DialogHeader><DialogTitle>Copy compliance month</DialogTitle><DialogDescription>Creates new pending items and independent evidence references. Original dates, amounts and prior evidence are carried over; payment metadata and Ledger links are cleared. Existing target items remain.</DialogDescription></DialogHeader>
    <fieldset disabled={copy.isPending || uncertain} className="space-y-3">
      <div><Label htmlFor="gc-copy-source">Source year/month</Label><Input id="gc-copy-source" type="month" value={`${source.year}-${source.month.padStart(2, "0")}`} onChange={e => { const [year, month] = e.target.value.split("-"); setSource({ year, month: String(Number(month)) }); setReviewed(undefined) }} /></div>
      <div><Label htmlFor="gc-copy-target">Target year/month</Label><Input id="gc-copy-target" type="month" value={`${destination.year}-${destination.month.padStart(2, "0")}`} onChange={e => { const [year, month] = e.target.value.split("-"); setDestination({ year, month: String(Number(month)) }) }} /></div>
      <Button variant="outline" disabled={preview.isFetching} onClick={() => { try { validateMonth(source); validateMonth(destination); if (source.year === destination.year && source.month === destination.month) throw new Error("Select a different target month."); setError(""); setReviewed({ ...source }); if (reviewed?.year === source.year && reviewed.month === source.month) void preview.refetch() } catch (failure) { setError((failure as Error).message) } }}>Preview copy</Button>
    </fieldset>
    {preview.isFetching && <p role="status">Loading source items…</p>}
    {preview.isError && <p role="alert">{preview.error.message}</p>}
    {reviewed && preview.data && <p>{preview.data.count ? `${preview.data.count} items and ${preview.data.evidenceCount} evidence references from ${reviewed.year}-${reviewed.month.padStart(2, "0")} will be copied to ${destination.year}-${destination.month.padStart(2, "0")}, all Pending Payment.` : "The source month is empty. Choose another month; nothing will be copied."}</p>}
    {preview.data && !preview.data.supported && <p role="alert">This copy exceeds the current server work limit of {preview.data.workLimit} items and evidence references. Nothing will be copied.</p>}
    {(error || copy.isError) && <p role="alert" className="text-destructive">{error || copy.error?.message}</p>}
    {uncertain && <p role="status">The result is uncertain. Retry this same copy to check its saved operation.</p>}
    <DialogFooter><Button variant="outline" disabled={copy.isPending || uncertain} onClick={close}>Cancel</Button><Button disabled={copy.isPending || preview.isFetching || !reviewed || !preview.data?.count || !preview.data.supported || (source.year === destination.year && source.month === destination.month)} onClick={async () => {
      if (busy.current) return
      try { validateMonth(destination); busy.current = true; setError(""); await copy.mutateAsync(); close() } catch (failure) { setError((failure as Error).message) } finally { busy.current = false }
    }}>{copy.isPending ? "Copying…" : uncertain ? "Check and retry copy" : "Confirm copy"}</Button></DialogFooter>
  </DialogContent></Dialog>
}
