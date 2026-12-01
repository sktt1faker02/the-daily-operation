import { useRef, useState } from "react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { validateItem } from "./rules"
import { useComplianceWrite } from "./use-compliance"
import type { ComplianceItem, ComplianceOptions, ItemValues, Month } from "./types"

export function ItemForm({ month, item, options, close }: { month: Month; item?: ComplianceItem; options: ComplianceOptions; close: () => void }) {
  const [values, setValues] = useState<ItemValues>({ ...month, agency: item ? String(item.agency) : "", paymentType: item ? String(item.paymentType) : "", dueDate: item?.dueDate ?? "", amount: item?.amount ?? "" })
  const [error, setError] = useState("")
  const operation = useRef(crypto.randomUUID()), busy = useRef(false)
  const save = useComplianceWrite((input: ItemValues) => complianceService.save(input, operation.current, item), month, item?.id, Boolean(item?.ledgerId))
  const uncertain = save.error instanceof LedgerError && save.error.uncertain
  const set = (key: keyof ItemValues, value: string) => setValues(current => ({ ...current, [key]: value }))
  return <Dialog open onOpenChange={open => { if (!open && !save.isPending && !uncertain) close() }}><DialogContent>
    <DialogHeader><DialogTitle>{item ? "Edit compliance item" : "Add compliance item"}</DialogTitle><DialogDescription>Saved to {month.year}-{month.month.padStart(2, "0")}. Due Date is entered independently. Amount may be blank while pending; payment requires an entered amount. After saving, use the item's evidence columns to add files or links.</DialogDescription></DialogHeader>
    <form className="space-y-4" aria-busy={save.isPending} onSubmit={async event => {
      event.preventDefault(); if (busy.current) return
      try { validateItem(values, options); busy.current = true; setError(""); await save.mutateAsync(values); close() } catch (failure) { setError((failure as Error).message) } finally { busy.current = false }
    }}>
      {error && <p role="alert" className="text-destructive">{error}</p>}
      <fieldset disabled={save.isPending || uncertain} className="space-y-4">
        <div><Label htmlFor="gc-agency">Government Agency</Label><select className="h-10 w-full rounded-md border bg-background px-3" id="gc-agency" required value={values.agency} onChange={e => set("agency", e.target.value)}><option value="">Select agency</option>{options.agencies.map(choice => <option key={choice.value} value={choice.value}>{choice.label}</option>)}</select></div>
        <div><Label htmlFor="gc-type">Payment Type</Label><select className="h-10 w-full rounded-md border bg-background px-3" id="gc-type" required value={values.paymentType} onChange={e => set("paymentType", e.target.value)}><option value="">Select payment type</option>{options.paymentTypes.map(choice => <option key={choice.value} value={choice.value}>{choice.label}</option>)}</select></div>
        <div><Label htmlFor="gc-due">Due Date</Label><Input id="gc-due" type="date" required value={values.dueDate} onChange={e => set("dueDate", e.target.value)} /></div>
        <div><Label htmlFor="gc-amount">Amount Due (PHP, optional)</Label><Input id="gc-amount" inputMode="decimal" value={values.amount} onChange={e => set("amount", e.target.value)} /><p className="mt-1 text-xs text-muted-foreground">Blank, zero and signed amounts are distinct. Up to two decimal places; no automatic calculation.</p></div>
      </fieldset>
      {uncertain && <p role="status">The result is uncertain. Retry these same values to check the saved operation.</p>}
      <DialogFooter><Button type="button" variant="outline" disabled={save.isPending || uncertain} onClick={close}>Cancel</Button><Button type="submit" disabled={save.isPending || !options.paymentTypes.length}>{save.isPending ? "Saving…" : uncertain ? "Check and retry save" : "Save item"}</Button></DialogFooter>
    </form>
  </DialogContent></Dialog>
}
