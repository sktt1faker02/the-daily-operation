import { useRef, useState } from "react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { formatCurrency } from "@/lib/format"
import { validDate } from "@/features/accounting/ledger/rules"
import { LedgerError } from "@/features/accounting/ledger/ledger-service"
import { complianceService } from "./compliance-service"
import { ledgerCategoryForAgency } from "./rules"
import { useComplianceWrite } from "./use-compliance"
import type { ComplianceItem, ComplianceOptions, Month } from "./types"

export function PaymentDialog({ item, month, options, unlock, close }: { item: ComplianceItem; month: Month; options: ComplianceOptions; unlock: boolean; close: () => void }) {
  const [date, setDate] = useState(""), [error, setError] = useState("")
  const operation = useRef(crypto.randomUUID()), busy = useRef(false)
  const mutation = useComplianceWrite(() => unlock ? complianceService.unlock(item, operation.current) : complianceService.pay(item, date, operation.current), month, item.id, true)
  const uncertain = mutation.error instanceof LedgerError && mutation.error.uncertain
  const agency = options.agencies.find(choice => choice.value === item.agency)?.label
  const category = ledgerCategoryForAgency(agency)
  return <Dialog open onOpenChange={open => { if (!open && !mutation.isPending && !uncertain) close() }}><DialogContent>
    <DialogHeader><DialogTitle>{unlock ? "Unlock compliance item?" : "Mark compliance item as Paid?"}</DialogTitle><DialogDescription>{item.name}. {unlock ? `The existing Ledger amount ${item.ledgerAmount === null ? "is unavailable" : formatCurrency(Number(item.ledgerAmount))} remains while you edit. Re-payment replaces the linked Ledger values.` : "This records a payment made outside the app. No payment or filing is submitted."}</DialogDescription></DialogHeader>
    {!unlock && <><p>Amount: <strong>{item.amount === null ? "Blank — enter an amount before marking Paid" : formatCurrency(Number(item.amount))}</strong></p><p>Ledger impact: one Debit in {category ?? "an unconfigured category — verify the agency setup before payment"}. Re-payment replaces manual edits to the linked amount, date and category, or recreates a deleted row.</p><div><Label htmlFor="gc-payment-date">Actual payment date</Label><Input id="gc-payment-date" type="date" value={date} disabled={mutation.isPending || uncertain} onChange={e => setDate(e.target.value)} /></div></>}
    {(error || mutation.isError) && <p role="alert" className="text-destructive">{error || mutation.error?.message}</p>}
    {uncertain && <p role="status">The result is uncertain. Check and retry this same operation.</p>}
    <DialogFooter><Button variant="outline" disabled={mutation.isPending || uncertain} onClick={close}>Cancel</Button><Button disabled={mutation.isPending || (!unlock && (item.amount === null || !category))} onClick={async () => {
      if (busy.current) return
      if (!unlock && !validDate(date)) { setError("Enter the actual payment date."); return }
      busy.current = true; setError(""); try { await mutation.mutateAsync(); close() } catch { /* Mutation error stays visible. */ } finally { busy.current = false }
    }}>{mutation.isPending ? "Saving…" : uncertain ? "Check and retry" : unlock ? "Confirm unlock" : "Confirm Mark as Paid"}</Button></DialogFooter>
  </DialogContent></Dialog>
}
