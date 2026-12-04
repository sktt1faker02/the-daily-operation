import { useState } from "react"
import type { ReactNode } from "react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Skeleton } from "@/components/ui/skeleton"
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table"
import { EmployeeRow } from "./conversion-employee-row"
import { useLeaveConversion } from "./use-leave-conversion"

export function ConversionEmployees({ year, heading, notice }: { year: number; heading: ReactNode; notice: ReactNode }) {
  const state = useLeaveConversion(year)
  const { query, page, index, editing, save, markPaid, paid, loadActive, unlock } = state
  const [confirmLoadOpen, setConfirmLoadOpen] = useState(false)
  const [confirmPaidOpen, setConfirmPaidOpen] = useState(false)
  const [confirmUnlockOpen, setConfirmUnlockOpen] = useState(false)
  const cannotLoad = !state.allowed || state.transaction?.paid !== false || state.dirty || Boolean(editing) || save.isPending || markPaid.isPending || unlock.isPending || loadActive.isPending || query.isError || query.isFetching || !page
  const cannotMarkPaid = !state.allowed || paid || state.transaction?.paid === undefined || state.dirty || Boolean(editing) || save.isPending || markPaid.isPending || unlock.isPending || loadActive.isPending || query.isError || query.isFetching || !page
  return <section aria-label="Employee conversions" className="space-y-6">
    <header className="flex flex-wrap items-start justify-between gap-4">{heading}<div role="group" aria-label="Leave conversion actions" className="ml-auto flex flex-wrap items-center justify-end gap-2">{!paid && <Button variant="outline" disabled={cannotLoad} onClick={() => { loadActive.reset(); setConfirmLoadOpen(true) }}>Load active employees</Button>}{state.dirty && <p role="status" className="text-sm text-muted-foreground">Unsaved changes</p>}{!paid && <Button variant="outline" disabled={!state.allowed || !state.dirty || Boolean(editing) || save.isPending || markPaid.isPending || unlock.isPending || loadActive.isPending || query.isError || query.isFetching} onClick={() => { if (window.confirm(`Save leave conversion for ${year}? This records conversion values without deducting credits or making payments.`)) save.mutate() }}>{save.isPending ? "Saving…" : "Save"}</Button>}<Button disabled={cannotMarkPaid} onClick={() => { markPaid.reset(); setConfirmPaidOpen(true) }}>{paid ? "Paid (locked)" : markPaid.isPending ? "Marking as paid…" : "Mark as paid"}</Button>
    {paid && <Button variant="destructive" disabled={!state.allowed || unlock.isPending || markPaid.isPending || query.isFetching || query.isError || state.dirty} onClick={() => { unlock.reset(); setConfirmUnlockOpen(true) }}>{unlock.isPending ? "Unlocking..." : "Unlock"}</Button>}
</div></header>
    {notice}
    <div className="space-y-3">
    {query.isPending && <div role="status" aria-label="Loading employee conversions"><Skeleton className="h-48 w-full" /></div>}
    <h2 className="text-lg font-semibold">Employees</h2>
    {query.isError && <div role="alert" className="space-y-3"><p>Unable to load saved employee conversions. Your edits are retained.</p><p>{query.error.message}</p><Button variant="outline" onClick={() => void query.refetch()}>Retry</Button></div>}
    {page && <><div className="rounded-md border"><Table aria-label="Employee conversions"><TableHeader><TableRow>{["Employee name", "Daily rate", paid ? "VL before conversion" : page.rows.some(row => (row.retainedVL ?? 0) > 0) ? "VL available for conversion" : "Available VL", "VL to convert (max. 5)", "Total amount to be paid", "Action"].map((header, i) => <TableHead key={header} className={i > 0 && i < 5 ? "text-right" : undefined}>{header}</TableHead>)}</TableRow></TableHeader><TableBody>
      {page.rows.map(row => <EmployeeRow key={row.id} row={row} editing={!paid && editing?.row.id === row.id} draft={paid ? undefined : editing?.row.id === row.id ? editing.values : state.drafts[row.id]?.values} disabled={!state.allowed || paid || loadActive.isPending || markPaid.isPending || save.isPending || Boolean(editing && editing.row.id !== row.id)} onEdit={() => state.edit(row)} onChange={values => state.setEditing(previous => previous && ({ ...previous, values }))} onDone={state.done} onCancel={() => state.setEditing(null)} />)}
      {!page.rows.length && <TableRow><TableCell colSpan={6} className="h-16 text-muted-foreground">No employees were recorded for this transaction.</TableCell></TableRow>}
    </TableBody></Table></div>
    <div className="flex flex-wrap items-center justify-between gap-3"><p role="status" className="text-sm text-muted-foreground">Page {index + 1}</p><div className="flex gap-2"><Button size="sm" variant="outline" disabled={loadActive.isPending || save.isPending || query.isFetching || Boolean(editing) || index === 0} onClick={() => state.setIndex(index - 1)}>Previous page</Button><Button size="sm" variant="outline" disabled={loadActive.isPending || save.isPending || query.isFetching || Boolean(editing) || (!query.hasNextPage && index >= query.data!.pages.length - 1)} onClick={() => void state.next()}>Next page</Button></div></div></>}
    {save.isError && <p role="alert" className="text-sm text-destructive">{save.error.message}</p>}
    {paid && state.dirty && <p role="alert" className="text-sm text-destructive">This year was marked paid. Your unsaved edits cannot be applied; the table shows the paid snapshot.</p>}
    {markPaid.isError && !confirmPaidOpen && <p role="alert" className="text-sm text-destructive">{markPaid.error.message}</p>}
    <Dialog open={confirmUnlockOpen} onOpenChange={open => { if (!unlock.isPending) setConfirmUnlockOpen(open) }}>
      <DialogContent className="sm:max-w-md" showCloseButton={!unlock.isPending} onEscapeKeyDown={event => { if (unlock.isPending) event.preventDefault() }} onInteractOutside={event => { if (unlock.isPending) event.preventDefault() }}>
        <DialogHeader><DialogTitle>Unlock leave conversion?</DialogTitle><DialogDescription>Reopen the {year} leave conversion for corrections. Existing ledger entries and amounts remain while you edit. Marking paid again replaces linked amounts, dates and categories, recreates deleted rows, and removes entries for employees excluded from the conversion. The VL deduction is also retained; re-payment applies only the difference. This is an audited action.</DialogDescription></DialogHeader>
        {unlock.isError && <p role="alert" className="text-sm text-destructive">{unlock.error.message}</p>}
        <DialogFooter><Button variant="outline" disabled={unlock.isPending} onClick={() => setConfirmUnlockOpen(false)}>Cancel</Button><Button disabled={unlock.isPending || !paid || query.isFetching || query.isError} onClick={() => unlock.mutate(undefined, { onSuccess: () => setConfirmUnlockOpen(false) })}>{unlock.isPending ? "Unlocking..." : "Unlock"}</Button></DialogFooter>
      </DialogContent>
    </Dialog>
    <Dialog open={confirmLoadOpen} onOpenChange={open => { if (!loadActive.isPending) setConfirmLoadOpen(open) }}>
      <DialogContent className="sm:max-w-md" showCloseButton={!loadActive.isPending} onEscapeKeyDown={event => { if (loadActive.isPending) event.preventDefault() }} onInteractOutside={event => { if (loadActive.isPending) event.preventDefault() }}>
        <DialogHeader><DialogTitle>Load active employees?</DialogTitle><DialogDescription>Add missing Active employees to the unpaid {year} conversion. Existing rows, chosen limits and saved rates are kept. This does not change leave credits or make a payment.</DialogDescription></DialogHeader>
        {loadActive.isError && <p role="alert" className="text-sm text-destructive">{loadActive.error.message}</p>}
        <DialogFooter><Button variant="outline" disabled={loadActive.isPending} onClick={() => setConfirmLoadOpen(false)}>Cancel</Button><Button disabled={cannotLoad} onClick={() => loadActive.mutate(undefined, { onSuccess: () => setConfirmLoadOpen(false) })}>{loadActive.isPending ? "Loading employees..." : "Load active employees"}</Button></DialogFooter>
      </DialogContent>
    </Dialog>
    <Dialog open={confirmPaidOpen} onOpenChange={open => { if (!markPaid.isPending) setConfirmPaidOpen(open) }}>
      <DialogContent className="sm:max-w-md" showCloseButton={!markPaid.isPending} onEscapeKeyDown={event => { if (markPaid.isPending) event.preventDefault() }} onInteractOutside={event => { if (markPaid.isPending) event.preventDefault() }}>
        <DialogHeader><DialogTitle>Mark this leave conversion Paid?</DialogTitle><DialogDescription>Records that the {year} leave conversion has been paid out. Payable days are rechecked against available VL, retained converted days and your saved limits. Inactive employees have no payout or ledger entry. This posts one Payroll ledger Debit per included employee, including zero amounts, dated today in Manila. Converted days are deducted from VL once; re-payment applies only the difference. Re-payment replaces linked ledger values, recreates deleted rows and removes excluded employees, changing the company balance. Payment, VL and ledger changes commit together. This records a payment made outside the app.</DialogDescription></DialogHeader>
        {markPaid.isError && <p role="alert" className="text-sm text-destructive">{markPaid.error.message}</p>}
        <DialogFooter><Button variant="outline" disabled={markPaid.isPending} onClick={() => setConfirmPaidOpen(false)}>Cancel</Button><Button disabled={cannotMarkPaid} onClick={() => markPaid.mutate(undefined, { onSuccess: () => setConfirmPaidOpen(false) })}>{markPaid.isPending ? "Marking as paid…" : "Mark as Paid"}</Button></DialogFooter>
      </DialogContent>
    </Dialog>
    <Dialog open={state.blocker.state === "blocked"} onOpenChange={open => { if (!open && state.blocker.state === "blocked") state.blocker.reset() }}><DialogContent><DialogHeader><DialogTitle>Leave without saving?</DialogTitle><DialogDescription>Your unsaved conversion changes will be discarded.</DialogDescription></DialogHeader><DialogFooter><Button variant="outline" onClick={() => { if (state.blocker.state === "blocked") state.blocker.reset() }}>Keep editing</Button><Button onClick={() => { if (state.blocker.state === "blocked") state.blocker.proceed() }}>Leave without saving</Button></DialogFooter></DialogContent></Dialog>
    </div>
  </section>
}
