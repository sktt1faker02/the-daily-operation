import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { complianceService } from "./compliance-service"
import { ledgerKeys } from "@/features/accounting/ledger/use-ledger"
import type { Month } from "./types"

export const complianceKeys = {
  options: ["government-compliance", "options"] as const,
  month: (month: Month) => ["government-compliance", "month", month.year, month.month] as const,
  detail: (id: string) => ["government-compliance", "detail", id] as const,
}
export function useComplianceOptions() { return useQuery({ queryKey: complianceKeys.options, queryFn: complianceService.options, retry: false }) }
export function useComplianceList(month: Month, cursor?: string) { return useQuery({ queryKey: [...complianceKeys.month(month), cursor], queryFn: () => complianceService.list(month, cursor), retry: false }) }
export function useComplianceDetail(id: string) { return useQuery({ queryKey: complianceKeys.detail(id), queryFn: () => complianceService.detail(id), retry: false }) }
export function useComplianceWrite<T>(action: (input: T) => Promise<unknown>, month: Month, id?: string, financial = false) {
  const client = useQueryClient()
  return useMutation({ mutationKey: ["government-compliance", "write", month.year, month.month, id ?? "month"], mutationFn: action, retry: false, onSettled: async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: complianceKeys.month(month) }),
      ...(id ? [client.invalidateQueries({ queryKey: complianceKeys.detail(id) })] : []),
      ...(financial ? [client.invalidateQueries({ queryKey: ledgerKeys.all })] : []),
    ])
  } })
}
