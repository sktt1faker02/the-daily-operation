import { useState, type ReactNode } from "react"
import { useQuery, useQueryClient } from "@tanstack/react-query"
import { Button } from "@/components/ui/button"
import { automaticCreditService, creditBusinessDate } from "./automatic-credit-service"

/** Gates initial balance reads behind posting. Polling only observes the durable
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
    staleTime: 0,
    refetchOnMount: "always",
    refetchOnWindowFocus: false,
    refetchInterval: query => query.state.data?.status === "queued" ? 3000 : false,
  })
  const failed = query.isError || query.data?.status === "failed"
  // A missing worker registration or failed platform job must not spin forever.
  // A user can requeue the saved cursor without repeating committed credits.
  const queued = query.data?.status === "queued"
  const ready = query.data?.status === "completed"
  return <>
  {(failed || queued || query.isPending || query.isFetching) && <div className="space-y-3 rounded-md border p-4" role={failed ? "alert" : "status"} aria-busy={!failed}>
    <p>{failed ? "Leave balances could not be fully updated. Balances are not confirmed current. Retry, or contact your payroll administrator."
      : queued ? `Updating leave credits for eligible employees. ${query.data?.processed ?? 0} employee records checked. Processing continues if you leave this page.`
      : "Updating leave credits…"}</p>
    {(failed || queued) && <Button variant="outline" disabled={query.isFetching} onClick={() => setRetry(value => value + 1)}>{queued ? "Retry pending update" : "Retry leave update"}</Button>}
  </div>}
  {ready && <div hidden={failed}>{children}</div>}
  </>
}
