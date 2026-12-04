import { useRef, useState } from "react"
import { FileDown, Loader2 } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { complianceService } from "./compliance-service"
import { complianceExportFileName, createComplianceWorkbook, downloadComplianceWorkbook } from "./compliance-export"
import { useComplianceWrite } from "./use-compliance"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { monthLabel } from "./rules"
import type { ComplianceItem, ComplianceOptions, Month } from "./types"

export function ComplianceExportButton({ month, options, items, iconOnly = false }: { month: Month; options?: ComplianceOptions; items?: ComplianceItem[]; iconOnly?: boolean }) {
  const busy = useRef(false)
  const [pending, setPending] = useState(false), [error, setError] = useState("")
  return <div className="space-y-2">
    <Button variant={iconOnly ? "ghost" : "outline"} size={iconOnly ? "icon" : "default"} disabled={!options || pending} aria-label={iconOnly ? `Export ${monthLabel(month)}` : "Export"} onClick={async () => {
      if (busy.current || !options) return
      busy.current = true; setPending(true); setError("")
      try {
        const rows = items ?? await complianceService.listForExport(month)
        if (!rows.length) throw new Error("No compliance items to export. Add an item first.")
        const blob = await createComplianceWorkbook(rows, options)
        downloadComplianceWorkbook(blob, complianceExportFileName(month))
      } catch (failure) { setError(failure instanceof Error ? failure.message : "Unable to export. Please retry.") }
      finally { busy.current = false; setPending(false) }
    }}>{pending ? <Loader2 className="size-4 animate-spin" aria-hidden /> : <FileDown className="size-4" aria-hidden />}{!iconOnly && (pending ? "Exporting…" : "Export")}</Button>
    {error && <p role="alert" className="max-w-sm text-sm text-destructive">{error}</p>}
  </div>
}

export function DeleteComplianceDialog({ item, month, close, onDeleted }: { item: ComplianceItem; month: Month; close: () => void; onDeleted: () => void }) {
  const operation = useRef(crypto.randomUUID()), busy = useRef(false)
  const mutation = useComplianceWrite(() => complianceService.remove(item, operation.current), month, item.id)
  const uncertain = mutation.error instanceof LedgerError && mutation.error.uncertain
  return <Dialog open onOpenChange={open => { if (!open && !mutation.isPending && !uncertain) close() }}><DialogContent>
    <DialogHeader><DialogTitle>Delete compliance item?</DialogTitle><DialogDescription>
      Remove {item.name} from the active monthly list. Its audit history, supporting evidence and any existing Ledger expense are retained. This does not reverse a payment or remove a Ledger expense. Paid items must be unlocked first.
    </DialogDescription></DialogHeader>
    {mutation.isError && <p role="alert" className="text-sm text-destructive">{mutation.error.message}</p>}
    <DialogFooter><Button variant="outline" disabled={mutation.isPending || uncertain} onClick={close}>Cancel</Button><Button variant="destructive" disabled={mutation.isPending || item.status === "paid"} onClick={async () => {
      if (busy.current) return
      busy.current = true
      try { await mutation.mutateAsync(); onDeleted(); close() } catch { /* Keep error and the reviewed item visible for retry. */ } finally { busy.current = false }
    }}>{mutation.isPending ? "Deleting…" : uncertain ? "Check and retry delete" : "Delete item"}</Button></DialogFooter>
  </DialogContent></Dialog>
}
