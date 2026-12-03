import { useRef, useState } from "react"
import { useQuery } from "@tanstack/react-query"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { useDeleteComplianceMonth } from "./use-compliance"
import { monthLabel } from "./rules"
import type { DeleteMonthPreview, Month } from "./types"

export function DeleteComplianceMonthDialog({ month, close, deleted }: { month: Month; close: () => void; deleted: () => void }) {
  const [attempt, setAttempt] = useState<{ preview: DeleteMonthPreview; operationId: string }>()
  const [busy, setBusy] = useState(false)
  const submitting = useRef(false)
  const preview = useQuery({ queryKey: ["government-compliance", "delete-month-preview", month.year, month.month], queryFn: () => complianceService.previewMonthDelete(month), enabled: !attempt, retry: false, staleTime: 0, refetchOnWindowFocus: false, refetchOnReconnect: false })
  const mutation = useDeleteComplianceMonth(month)
  const uncertain = mutation.error instanceof LedgerError && mutation.error.uncertain
  const reviewed = attempt?.preview ?? preview.data
  return <Dialog open onOpenChange={open => { if (!open && !busy && !uncertain) close() }}><DialogContent>
    <DialogHeader><DialogTitle>Delete {monthLabel(month)}?</DialogTitle><DialogDescription>Remove this month and all its active items from the month list. Audit history, supporting evidence and existing Ledger expenses are retained. This does not reverse payments or remove Ledger expenses.</DialogDescription></DialogHeader>
    {preview.isFetching && <p role="status">Checking this month's items…</p>}
    {reviewed && !preview.isFetching && <p>{reviewed.count} active item(s) in {monthLabel(month)}.</p>}
    {reviewed && reviewed.paidCount > 0 && <p role="alert">This month contains {reviewed.paidCount} Paid item(s). Open the month and unlock those items before deleting the month.</p>}
    {reviewed?.count === 0 && <p role="status">This month has no active items to delete. Refresh the month list.</p>}
    {reviewed && !reviewed.supported && <p role="alert">This month exceeds the supported limit of {reviewed.workLimit} items for one deletion. No items will be deleted.</p>}
    {(preview.isError || mutation.isError) && <p role="alert" className="text-sm text-destructive">{mutation.error?.message ?? preview.error?.message}</p>}
    {uncertain && <p role="status">Keep this confirmation open and retry to check the same operation.</p>}
    {!uncertain && <Button variant="outline" disabled={busy || preview.isFetching} onClick={() => { mutation.reset(); setAttempt(undefined); void preview.refetch() }}>Refresh preview</Button>}
    <DialogFooter><Button variant="outline" disabled={busy || uncertain} onClick={close}>Cancel</Button><Button variant="destructive" disabled={busy || preview.isFetching || preview.isError || !reviewed?.count || Boolean(reviewed.paidCount) || !reviewed.supported} onClick={async () => {
      if (submitting.current || !reviewed) return
      const input = attempt ?? { preview: reviewed, operationId: crypto.randomUUID() }
      submitting.current = true; setBusy(true); setAttempt(input)
      try { await mutation.mutateAsync({ revision: input.preview.revision, operationId: input.operationId }); deleted(); close() }
      catch (failure) { if (!(failure instanceof LedgerError) || !failure.uncertain) setAttempt(undefined) }
      finally { submitting.current = false; setBusy(false) }
    }}>{busy ? "Deleting…" : uncertain ? "Check and retry delete month" : "Delete month"}</Button></DialogFooter>
  </DialogContent></Dialog>
}
