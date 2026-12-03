import { useState } from "react"
import { Link, useParams } from "react-router-dom"
import { ArrowLeft, BadgeCheck, Copy, Eye, LockOpen, Pencil, Plus, Search, Trash2 } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Badge } from "@/components/ui/badge"
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table"
import { formatCurrency, formatDate } from "@/lib/format"
import { evidenceGroups, monthLabel, validateMonth } from "@/features/government-compliance/rules"
import { useComplianceList, useComplianceOptions } from "@/features/government-compliance/use-compliance"
import { ComplianceExportButton, DeleteComplianceDialog } from "@/features/government-compliance/compliance-actions"
import { ItemForm } from "@/features/government-compliance/item-form"
import { EvidenceDialog } from "@/features/government-compliance/evidence-dialog"
import { PaymentDialog } from "@/features/government-compliance/payment-dialog"
import { CopyDialog } from "@/features/government-compliance/copy-dialog"
import type { ComplianceItem, Month } from "@/features/government-compliance/types"

export default function GovernmentComplianceMonthPage() {
  const { year = "", month = "" } = useParams()
  try { validateMonth({ year, month }) } catch {
    return <div className="mx-auto max-w-7xl space-y-4 p-6"><h1 className="text-2xl font-semibold">Invalid compliance month</h1><Link to="/government-compliance" className="text-primary underline">Back to Government Compliance</Link></div>
  }
  return <ComplianceMonth key={`${year}-${month}`} month={{ year, month: String(Number(month)) }} />
}

export function ComplianceMonth({ month }: { month: Month }) {
  const [cursors, setCursors] = useState<(string | undefined)[]>([undefined])
  const [search, setSearch] = useState(""), [deleted, setDeleted] = useState<ComplianceItem>()
  const [form, setForm] = useState<ComplianceItem | "new">(), [evidence, setEvidence] = useState<{ id: string; category: number }>(), [payment, setPayment] = useState<{ item: ComplianceItem; unlock: boolean }>(), [copy, setCopy] = useState(false)
  const options = useComplianceOptions(), list = useComplianceList(month, cursors[cursors.length - 1], search)
  const ready = Boolean(options.data), configured = Boolean(options.data?.paymentTypes.length)
  const choice = (value: number, type: "agencies" | "paymentTypes") => options.data?.[type].find(option => option.value === value)?.label ?? "Choice unavailable"
  return <div className="mx-auto w-full max-w-7xl space-y-6 p-6">
    <Link to="/government-compliance" className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground"><ArrowLeft className="size-4" aria-hidden />Government Compliance</Link>
    <div className="flex flex-wrap items-start justify-between gap-3"><div><h1 className="text-2xl font-semibold tracking-tight">{monthLabel(month)}</h1><p className="mt-1 text-sm text-muted-foreground">Government obligations, payments and supporting evidence.</p></div><div className="flex flex-wrap gap-2"><Button disabled={!configured} onClick={() => setForm("new")}><Plus className="size-4" aria-hidden />Add item</Button><Button variant="outline" disabled={!ready} onClick={() => setCopy(true)}><Copy className="size-4" aria-hidden />Copy month</Button><ComplianceExportButton month={month} options={options.data} /></div></div>
    <div className="relative max-w-sm"><Label htmlFor="gc-search" className="sr-only">Search compliance items</Label><Search className="absolute left-3 top-2.5 size-4 text-muted-foreground" aria-hidden /><Input id="gc-search" className="pl-9" placeholder="Search agency or payment type…" value={search} maxLength={200} onChange={event => { setSearch(event.target.value); setCursors([undefined]) }} /></div>
    {options.isPending && <p role="status">Loading agency and payment type settings…</p>}
    {options.isError && <div role="alert" className="space-y-2"><p>{options.error.message}</p><Button variant="outline" onClick={() => void options.refetch()}>Retry settings</Button></div>}
    {options.data && !configured && <div role="status" className="rounded-md border p-4"><p className="font-medium">Payment Type setup required</p><p className="mt-1 text-sm text-muted-foreground">In Power Apps, open A365_DailyOperations → Government Compliance → Columns → Payment Type. Add your actual choices and publish. Then refresh settings here. No payment types have been seeded.</p><Button className="mt-3" variant="outline" onClick={() => void options.refetch()}>Refresh settings</Button></div>}
    {list.isPending && <p role="status">Loading compliance items…</p>}
    {list.isError && <div role="alert" className="space-y-2"><p>{list.error.message}</p><Button variant="outline" onClick={() => void list.refetch()}>Retry month</Button></div>}
    {list.data && !list.data.rows.length && <div className="rounded-md border border-dashed p-12 text-center"><h2 className="font-medium">{search ? "No matching compliance items" : "No compliance items for this month"}</h2><p className="mt-1 text-sm text-muted-foreground">{search ? "Try a different agency or payment type, or clear your search." : `Add an item or copy an existing month to begin.${!configured ? " Configure Payment Type choices before adding items." : ""}`}</p>{search && <Button className="mt-3" variant="outline" onClick={() => { setSearch(""); setCursors([undefined]) }}>Clear search</Button>}</div>}
    {list.data && list.data.rows.length > 0 && <div className="rounded-md border"><Table aria-label="Government Compliance items"><TableHeader><TableRow>{["Government Agency", "Payment Type", "Due Date", "Source Document", "Amount Due", "Confirmation Email Link", "Payment Receipt", "Status", "Action"].map(label => <TableHead key={label} className={label === "Amount Due" ? "whitespace-normal text-right" : "whitespace-normal"}>{label}</TableHead>)}</TableRow></TableHeader>
      <TableBody>{list.data.rows.map(item => <TableRow key={item.id}><TableCell>{choice(item.agency, "agencies")}</TableCell><TableCell>{choice(item.paymentType, "paymentTypes")}{item.copiedFrom && <span className="block text-xs text-muted-foreground">Copied from a prior item</span>}</TableCell><TableCell className="whitespace-nowrap">{formatDate(item.dueDate)}</TableCell><TableCell><Button variant="link" disabled={!ready} aria-label={`Source Document for ${item.name}`} onClick={() => setEvidence({ id: item.id, category: evidenceGroups[0].value })}>Open</Button></TableCell><TableCell className="whitespace-nowrap text-right tabular-nums">{item.amount === null ? "Not entered" : formatCurrency(Number(item.amount))}</TableCell><TableCell><Button variant="link" disabled={!ready} aria-label={`Confirmation Email Link for ${item.name}`} onClick={() => setEvidence({ id: item.id, category: evidenceGroups[1].value })}>Open</Button></TableCell><TableCell><Button variant="link" disabled={!ready} aria-label={`Payment Receipt for ${item.name}`} onClick={() => setEvidence({ id: item.id, category: evidenceGroups[2].value })}>Open</Button></TableCell><TableCell><Badge variant={item.status === "paid" ? "default" : "secondary"}>{item.status === "paid" ? "Paid" : "Pending Payment"}</Badge>{item.status === "pending" && item.ledgerId && <span className="mt-1 block text-xs text-muted-foreground">Reopened · Ledger retained</span>}</TableCell><TableCell><div className="inline-flex items-center gap-1 whitespace-nowrap">{item.status === "pending" ? <><Button size="icon" variant="ghost" title="Edit" aria-label={`Edit ${item.name}`} disabled={!configured} onClick={() => setForm(item)}><Pencil className="size-4" aria-hidden /></Button><Button size="icon" variant="ghost" title="Mark as Paid" aria-label={`Mark as Paid ${item.name}`} disabled={!ready} onClick={() => setPayment({ item, unlock: false })}><BadgeCheck className="size-4" aria-hidden /></Button><Button size="icon" variant="ghost" title="Delete" aria-label={`Delete ${item.name}`} onClick={() => setDeleted(item)}><Trash2 className="size-4 text-destructive" aria-hidden /></Button></> : <><Button size="icon" variant="ghost" title="View" aria-label={`View ${item.name}`} disabled={!ready} onClick={() => setEvidence({ id: item.id, category: evidenceGroups[0].value })}><Eye className="size-4" aria-hidden /></Button><Button size="icon" variant="ghost" title="Unlock" aria-label={`Unlock ${item.name}`} disabled={!ready} onClick={() => setPayment({ item, unlock: true })}><LockOpen className="size-4" aria-hidden /></Button></>}</div></TableCell></TableRow>)}</TableBody>
    </Table></div>}
    {list.data && <div className="flex items-center justify-between gap-3"><p className="text-sm text-muted-foreground">Page {cursors.length}</p><div className="flex gap-2"><Button variant="outline" disabled={cursors.length === 1 || list.isFetching} onClick={() => setCursors(current => current.slice(0, -1))}>Previous</Button><Button variant="outline" disabled={!list.data.next || list.isFetching} onClick={() => setCursors(current => [...current, list.data!.next!])}>Next</Button></div></div>}
    {options.data && form && <ItemForm month={month} item={form === "new" ? undefined : form} options={options.data} close={() => setForm(undefined)} />}
    {options.data && payment && <PaymentDialog item={payment.item} month={month} options={options.data} unlock={payment.unlock} close={() => setPayment(undefined)} />}
    {options.data && evidence && <EvidenceDialog {...evidence} month={month} options={options.data} close={() => setEvidence(undefined)} />}
    {copy && <CopyDialog target={month} close={() => setCopy(false)} />}
    {deleted && <DeleteComplianceDialog item={deleted} month={month} close={() => setDeleted(undefined)} onDeleted={() => { if ((list.data?.rows.length ?? 0) <= 1) setCursors(current => current.length > 1 ? current.slice(0, -1) : current) }} />}
  </div>
}
