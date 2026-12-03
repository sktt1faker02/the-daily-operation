import { useEffect, useState, type ReactNode } from "react"
import { Loader2 } from "lucide-react"
import { useQuery, useQueryClient } from "@tanstack/react-query"
import { Button } from "@/components/ui/button"
import { automaticCreditService, creditBusinessDate } from "./automatic-credit-service"
import { CreditReadiness } from "./credit-readiness"

function CreditUpdateLoader({ queued, processed, fetching, onRetry }: { queued: boolean; processed: number; fetching: boolean; onRetry: () => void }) {
  const [delayed, setDelayed] = useState(false)
  useEffect(() => {
    if (!queued) return
    const timer = setTimeout(() => setDelayed(true), 60_000)
    return () => clearTimeout(timer)
  }, [queued])
  return <div role="status" aria-live="polite" aria-busy="true" className="mx-auto flex w-full max-w-7xl items-start gap-3 rounded-lg border border-primary/20 bg-primary/5 p-4 sm:p-5">
    <Loader2 className="mt-0.5 size-5 shrink-0 animate-spin text-primary motion-reduce:animate-none" aria-hidden />
    <div className="space-y-1">
      <p className="font-medium">Updating leave balances</p>
      <p className="text-sm text-muted-foreground">Syncing leave accruals. This may take a moment.</p>
      {queued && processed > 0 && <p className="text-sm text-muted-foreground">{processed} employee records checked.</p>}
      <p className="text-xs text-muted-foreground">You can view saved records while we finish. Processing continues if you leave this page.</p>
      {delayed && <div className="space-y-2 pt-2"><p className="text-sm">This is taking longer than usual. You can retry the pending update.</p><Button variant="outline" disabled={fetching} onClick={onRetry}>Retry pending update</Button></div>}
    </div>
  </div>
}

/** Gates balances and credit changes, while saved history remains readable.
 * Polling only observes the durable
 * admin job; it never performs work on behalf of the browser. */
export function AutomaticCreditUpdate({ employeeId, children }: { employeeId?: string; children: ReactNode }) {
  const client = useQueryClient()
  const [retry, setRetry] = useState(0)
  const day = creditBusinessDate()
  const queryKey = ["leave", "automatic-credits", employeeId ?? "all", day, retry] as const
  const query = useQuery({
    queryKey,
    queryFn: async () => {
      const prior = client.getQueryData<{ status: string }>(queryKey)
      const result = employeeId
        ? { status: "completed" as const, processed: 1, ...await automaticCreditService.personal(employeeId) }
        : await automaticCreditService.all(retry > 0 && prior === undefined, prior?.status === "queued")
      if (result.status === "completed") {
        const year = Number(day.slice(0, 4))
        await Promise.all([
          client.invalidateQueries({ queryKey: ["leave", "balances", ...(employeeId ? [employeeId, year] : [])] }),
          client.invalidateQueries({ queryKey: ["leave", "posting-preview", ...(employeeId ? [employeeId] : [])] }),
          client.invalidateQueries({ queryKey: ["leave", "conversion", "rows", year] }),
        ])
      }
      return result
    },
    retry: false,
    staleTime: 60_000,
    refetchOnMount: true,
    refetchOnWindowFocus: false,
    refetchInterval: query => query.state.data?.status === "queued" ? 3000 : false,
  })
  const failed = query.isError || query.data?.status === "failed"
  // A missing worker registration or failed platform job must not spin forever.
  // A user can requeue the saved cursor without repeating committed credits.
  const queued = query.data?.status === "queued"
  const ready = query.data?.status === "completed" && !failed && !query.isFetching
  return <>
  {failed ? <div className="mx-auto w-full max-w-7xl space-y-3 rounded-lg border border-destructive/30 bg-destructive/5 p-4" role="alert">
    <p>Leave balances could not be fully updated. Balances are not confirmed current. Saved leave records are available below; balances and credit changes remain unavailable. Retry, or contact your payroll administrator.</p>
    <Button variant="outline" disabled={query.isFetching} onClick={() => setRetry(value => value + 1)}>Retry leave update</Button>
  </div> : (queued || query.isPending || query.isFetching) && <CreditUpdateLoader key={`${day}-${retry}-${query.data?.processed ?? 0}`} queued={queued} processed={query.data?.processed ?? 0} fetching={query.isFetching} onRetry={() => setRetry(value => value + 1)} />}
  <CreditReadiness.Provider value={ready}>{children}</CreditReadiness.Provider>
  </>
}
