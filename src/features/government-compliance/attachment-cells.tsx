import { Button } from "@/components/ui/button"
import { TableCell } from "@/components/ui/table"
import { formatCurrency } from "@/lib/format"
import { evidenceGroups, evidenceUrl } from "./rules"
import { useComplianceDetail } from "./use-compliance"
import type { ComplianceItem, Evidence } from "./types"

export interface AttachmentSelection { itemId: string; evidenceId: string; name: string }

export function AttachmentCells({ item, view }: { item: ComplianceItem; view: (file: AttachmentSelection) => void }) {
  // One shared, cached metadata query per visible row, reused by all three cells
  // and the Edit dialog. File bytes are requested only when a file is clicked.
  const detail = useComplianceDetail(item.id)
  const cell = (category: number, label: string) => {
    const rows = detail.data?.evidence.filter(row => row.category === category) ?? []
    return <TableCell className="max-w-48 whitespace-normal">
      {detail.isPending ? <span role="status" className="text-xs text-muted-foreground">Loading…</span> : detail.isError ? <div className="space-y-1"><p className="text-xs text-destructive">Attachments unavailable</p>{category === evidenceGroups[0].value && <Button size="sm" variant="link" className="h-auto p-0" aria-label={`Retry attachments for ${item.name}`} onClick={() => void detail.refetch()}>Retry attachments</Button>}</div> : !rows.length ? <span className="text-muted-foreground" aria-label={`No ${label} attachment`}>—</span> : <ul className="space-y-1">{rows.map(row => <li key={row.id}><AttachmentLink row={row} label={label} itemId={item.id} view={view} /></li>)}</ul>}
    </TableCell>
  }
  return <>{cell(evidenceGroups[0].value, evidenceGroups[0].label)}<TableCell className="whitespace-nowrap text-right tabular-nums">{item.amount === null ? "Not entered" : formatCurrency(Number(item.amount))}</TableCell>{cell(evidenceGroups[1].value, evidenceGroups[1].label)}{cell(evidenceGroups[2].value, evidenceGroups[2].label)}</>
}

function AttachmentLink({ row, label, itemId, view }: { row: Evidence; label: string; itemId: string; view: (file: AttachmentSelection) => void }) {
  const name = row.fileName ?? row.name
  if (row.referenceType === "url") {
    const url = evidenceUrl(row.url ?? "")
    return url ? <a href={url} target="_blank" rel="noopener noreferrer" className="whitespace-normal break-all text-primary underline underline-offset-2">{name}<span className="sr-only"> ({label}, opens in a new tab)</span></a> : <span className="text-xs text-muted-foreground">Link unavailable</span>
  }
  return row.fileReady ? <button type="button" className="max-w-full whitespace-normal break-all text-left text-primary underline underline-offset-2 hover:text-primary/80 focus-visible:rounded-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring" aria-label={`View ${name} (${label})`} onClick={() => view({ itemId, evidenceId: row.id, name })}>{name}</button> : <span className="text-xs text-muted-foreground">{name} — upload incomplete. Use Edit to finish.</span>
}
