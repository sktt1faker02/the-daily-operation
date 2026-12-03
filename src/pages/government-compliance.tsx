import { useMemo, useRef, useState } from "react"
import { Link, useNavigate } from "react-router-dom"
import { Building2, ChevronLeft, ChevronRight, FileDown, Plus, Trash2 } from "lucide-react"
import { getCoreRowModel, getPaginationRowModel, useReactTable, type ColumnDef } from "@tanstack/react-table"
import { Button } from "@/components/ui/button"
import { Checkbox } from "@/components/ui/checkbox"
import { Badge } from "@/components/ui/badge"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select"
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table"
import { formatCurrency } from "@/lib/format"
import { useComplianceMonths, useComplianceOptions } from "@/features/government-compliance/use-compliance"
import { ComplianceExportButton } from "@/features/government-compliance/compliance-actions"
import { DeleteComplianceMonthDialog } from "@/features/government-compliance/delete-month-dialog"
import { manilaMonth, monthLabel, validateMonth } from "@/features/government-compliance/rules"
import { complianceService } from "@/features/government-compliance/compliance-service"
import { createComplianceWorkbook, downloadComplianceWorkbook } from "@/features/government-compliance/compliance-export"
import type { ComplianceItem, ComplianceMonthSummary, Month } from "@/features/government-compliance/types"

const columns: ColumnDef<ComplianceMonthSummary>[] = [{ id: "month" }]
const monthFor = (row: ComplianceMonthSummary): Month => ({ year: String(row.year), month: String(row.month) })
const keyFor = (row: ComplianceMonthSummary) => `${row.year}-${row.month}`
const routeFor = (row: ComplianceMonthSummary) => `/government-compliance/${row.year}/${row.month}`

export default function GovernmentCompliancePage() {
  const months = useComplianceMonths(), options = useComplianceOptions(), navigate = useNavigate()
  const [year, setYear] = useState("all"), [quarter, setQuarter] = useState("all"), [selected, setSelected] = useState<string[]>([])
  const [open, setOpen] = useState(false), [newMonth, setNewMonth] = useState<Month>(manilaMonth), [formError, setFormError] = useState("")
  const [exporting, setExporting] = useState(false), [exportError, setExportError] = useState("")
  const [deleting, setDeleting] = useState<ComplianceMonthSummary>()
  const busy = useRef(false)
  const rows = useMemo(() => (months.data?.rows ?? []).filter(row => (year === "all" || String(row.year) === year) && (quarter === "all" || Math.ceil(row.month / 3) === Number(quarter))), [months.data, year, quarter])
  const years = [...new Set((months.data?.rows ?? []).map(row => row.year))].sort((a, b) => b - a)
  const table = useReactTable({ data: rows, columns, getCoreRowModel: getCoreRowModel(), getPaginationRowModel: getPaginationRowModel(), initialState: { pagination: { pageSize: 6 } } })
  const visible = table.getRowModel().rows.map(row => keyFor(row.original))
  const targets = rows.filter(row => selected.includes(keyFor(row)))
  const allSelected = visible.length > 0 && visible.every(id => selected.includes(id))
  const changeFilter = (set: (value: string) => void, value: string) => { set(value); setSelected([]); table.setPageIndex(0) }
  return <div className="mx-auto w-full max-w-7xl space-y-6 p-6">
    <div className="flex flex-wrap items-center justify-between gap-4">
      <div className="flex items-center gap-3"><span className="grid size-10 place-items-center rounded-lg bg-primary/10 text-primary"><Building2 className="size-5" aria-hidden /></span><div><h1 className="text-2xl font-semibold tracking-tight">Government Compliance</h1><p className="text-sm text-muted-foreground">Create and manage monthly government obligations.</p></div></div>
      <Button onClick={() => { setFormError(""); setOpen(true) }}><Plus className="size-4" aria-hidden />New compliance month</Button>
    </div>
    <div className="flex flex-wrap items-center gap-3">
      <Label id="gc-year-label">Year</Label><Select value={year} onValueChange={value => changeFilter(setYear, value)}><SelectTrigger aria-labelledby="gc-year-label" className="w-32"><SelectValue /></SelectTrigger><SelectContent><SelectItem value="all">All years</SelectItem>{years.map(value => <SelectItem key={value} value={String(value)}>{value}</SelectItem>)}</SelectContent></Select>
      <Label id="gc-quarter-label">Quarter</Label><Select value={quarter} onValueChange={value => changeFilter(setQuarter, value)}><SelectTrigger aria-labelledby="gc-quarter-label" className="w-48"><SelectValue /></SelectTrigger><SelectContent><SelectItem value="all">All quarters</SelectItem>{["Jan–Mar", "Apr–Jun", "Jul–Sep", "Oct–Dec"].map((label, index) => <SelectItem key={label} value={String(index + 1)}>Quarter {index + 1} ({label})</SelectItem>)}</SelectContent></Select>
    </div>
    {options.isError && <div role="alert" className="space-y-2"><p>Export settings could not be loaded.</p><Button variant="outline" onClick={() => void options.refetch()}>Retry settings</Button></div>}
    {months.isPending && <div role="status" className="rounded-md border p-6">Loading compliance months…</div>}
    {months.isError && <div role="alert" className="space-y-3 rounded-md border border-dashed p-6"><p>Unable to load compliance months.</p><p className="text-sm text-muted-foreground">{months.error.message}</p><Button variant="outline" onClick={() => void months.refetch()}>Try again</Button></div>}
    {months.data && !rows.length && <div className="space-y-3 rounded-md border border-dashed p-12 text-center"><h2 className="font-medium">{months.data.rows.length ? "No months match these filters" : "No compliance months yet"}</h2><p className="text-sm text-muted-foreground">{months.data.rows.length ? "Choose another year or quarter." : "Open a month, then add an item or copy a previous month's obligations."}</p><Button onClick={() => setOpen(true)}><Plus className="size-4" aria-hidden />New compliance month</Button></div>}
    {months.data && rows.length > 0 && <div className="space-y-3">
      {targets.length > 0 && <div className="flex flex-wrap items-center gap-3"><span className="text-sm text-muted-foreground">{targets.length} month(s) selected</span><Button variant="outline" disabled={!options.data || exporting} onClick={async () => {
        if (busy.current || !options.data) return
        busy.current = true; setExporting(true); setExportError("")
        try {
          const items: ComplianceItem[] = []
          for (const target of targets) items.push(...await complianceService.listForExport(monthFor(target)))
          const blob = await createComplianceWorkbook(items, options.data)
          downloadComplianceWorkbook(blob, "Government-Compliance_Selected-Months.xlsx")
        } catch (failure) { setExportError(failure instanceof Error ? failure.message : "Unable to export. Please retry.") }
        finally { busy.current = false; setExporting(false) }
      }}><FileDown className="size-4" aria-hidden />{exporting ? "Exporting…" : "Export selected"}</Button></div>}
      {exportError && <p role="alert" className="text-sm text-destructive">{exportError}</p>}
      <div className="rounded-md border"><Table aria-label="Government Compliance months"><TableHeader><TableRow>
        <TableHead className="w-10"><Checkbox aria-label="Select all months on this page" checked={allSelected ? true : visible.some(id => selected.includes(id)) ? "indeterminate" : false} onCheckedChange={checked => setSelected(current => checked ? [...new Set([...current, ...visible])] : current.filter(id => !visible.includes(id)))} /></TableHead>
        <TableHead>Month</TableHead><TableHead className="text-right">Items</TableHead><TableHead className="text-right">Amount Due</TableHead><TableHead>Status</TableHead><TableHead className="w-28 text-center">Action</TableHead>
      </TableRow></TableHeader><TableBody>{table.getRowModel().rows.map(({ original: row }) => <TableRow key={keyFor(row)} className="cursor-pointer" onClick={() => navigate(routeFor(row))}>
        <TableCell onClick={event => event.stopPropagation()}><Checkbox aria-label={`Select ${monthLabel(monthFor(row))}`} checked={selected.includes(keyFor(row))} onCheckedChange={checked => setSelected(current => checked ? [...new Set([...current, keyFor(row)])] : current.filter(id => id !== keyFor(row)))} /></TableCell>
        <TableCell className="font-medium"><Link className="text-primary hover:underline" to={routeFor(row)} onClick={event => event.stopPropagation()}>{monthLabel(monthFor(row))}</Link></TableCell>
        <TableCell className="text-right tabular-nums">{row.count}</TableCell><TableCell className="text-right tabular-nums">{formatCurrency(Number(row.total))}{row.unentered > 0 && <span className="block text-xs text-muted-foreground">{row.unentered} not entered</span>}</TableCell>
        <TableCell><Badge variant={row.paidCount === row.count ? "default" : "secondary"}>{row.paidCount === row.count ? "Paid" : "Pending Payment"}</Badge><span className="mt-1 block text-xs text-muted-foreground">{row.paidCount} of {row.count} paid</span></TableCell>
        <TableCell onClick={event => event.stopPropagation()}><div className="flex items-center justify-center gap-1"><ComplianceExportButton month={monthFor(row)} options={options.data} iconOnly /><Button variant="ghost" size="icon" title="Delete month" aria-label={`Delete ${monthLabel(monthFor(row))}`} className="text-destructive" onClick={() => setDeleting(row)}><Trash2 className="size-4" aria-hidden /></Button></div></TableCell>
      </TableRow>)}</TableBody></Table></div>
      <div className="flex items-center justify-end gap-4"><p className="text-sm text-muted-foreground">Page {table.getState().pagination.pageIndex + 1} of {table.getPageCount()}</p><div className="flex gap-1"><Button variant="outline" size="sm" disabled={!table.getCanPreviousPage()} onClick={() => table.previousPage()}><ChevronLeft className="size-4" aria-hidden />Previous</Button><Button variant="outline" size="sm" disabled={!table.getCanNextPage()} onClick={() => table.nextPage()}>Next<ChevronRight className="size-4" aria-hidden /></Button></div></div>
    </div>}
    {deleting && <DeleteComplianceMonthDialog month={monthFor(deleting)} close={() => setDeleting(undefined)} deleted={() => { setSelected(current => current.filter(id => id !== keyFor(deleting))); if (visible.length === 1) table.setPageIndex(Math.max(0, table.getState().pagination.pageIndex - 1)) }} />}
    {open && <Dialog open onOpenChange={setOpen}><DialogContent><DialogHeader><DialogTitle>New compliance month</DialogTitle><DialogDescription>Choose a month, then add items or copy an existing month. A saved month appears in the list once it contains an item.</DialogDescription></DialogHeader><form className="space-y-4" onSubmit={event => {
      event.preventDefault()
      try { validateMonth(newMonth); navigate(`/government-compliance/${newMonth.year}/${Number(newMonth.month)}`) } catch (failure) { setFormError((failure as Error).message) }
    }}><div><Label htmlFor="gc-new-month">Year / Month</Label><Input id="gc-new-month" type="month" required min="1900-01" max="9999-12" value={`${newMonth.year}-${newMonth.month.padStart(2, "0")}`} onChange={event => { if (!event.target.value) return; const [nextYear, nextMonth] = event.target.value.split("-"); setNewMonth({ year: nextYear, month: nextMonth }) }} /></div>{formError && <p role="alert">{formError}</p>}<DialogFooter><Button type="button" variant="outline" onClick={() => setOpen(false)}>Cancel</Button><Button type="submit">Open month</Button></DialogFooter></form></DialogContent></Dialog>}
  </div>
}
