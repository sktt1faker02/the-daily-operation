import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { complianceService } from "./compliance-service"
import { ledgerKeys } from "@/features/accounting/ledger/use-ledger"
import type { Month } from "./types"

export const complianceKeys = {
  months: ["government-compliance", "months"] as const,
  options: ["government-compliance", "options"] as const,
  month: (month: Month) => ["government-compliance", "month", month.year, month.month] as const,
  detail: (id: string) => ["government-compliance", "detail", id] as const,
  file: (itemId: string, evidenceId: string) => ["government-compliance", "file", itemId, evidenceId] as const,
}
export function useComplianceOptions() { return useQuery({ queryKey: complianceKeys.options, queryFn: complianceService.options, retry: false }) }
export function useComplianceMonths() { return useQuery({ queryKey: complianceKeys.months, queryFn: complianceService.months, retry: false }) }
export function useComplianceList(month: Month, cursor?: string, search = "") { return useQuery({ queryKey: [...complianceKeys.month(month), cursor, search], queryFn: () => search ? complianceService.list(month, cursor, search) : complianceService.list(month, cursor), retry: false }) }
export function useComplianceDetail(id: string | undefined) { return useQuery({ queryKey: complianceKeys.detail(id ?? "new"), queryFn: () => {
  if (!id) throw new Error("Select a compliance item.")
  return complianceService.detail(id)
}, enabled: Boolean(id), retry: false }) }
export function useComplianceFile(itemId: string, evidenceId: string) { return useQuery({ queryKey: complianceKeys.file(itemId, evidenceId), queryFn: () => complianceService.file(itemId, evidenceId), retry: false, gcTime: 0, staleTime: Infinity, refetchOnWindowFocus: false }) }
export function useDeleteComplianceMonth(month: Month) {
  const client = useQueryClient()
  return useMutation({
    mutationKey: ["government-compliance", "write", month.year, month.month, "delete-month"],
    mutationFn: (input: { revision: string; operationId: string }) => complianceService.removeMonth(month, input.revision, input.operationId),
    retry: false,
    onSuccess: async result => { await Promise.all(result.itemIds.map(id => client.invalidateQueries({ queryKey: complianceKeys.detail(id) }))) },
    onSettled: async () => { await Promise.all([client.invalidateQueries({ queryKey: complianceKeys.months }), client.invalidateQueries({ queryKey: complianceKeys.month(month) })]) },
  })
}
export function useComplianceWrite<T>(action: (input: T) => Promise<unknown>, month: Month, id?: string, financial = false) {
  const client = useQueryClient()
  return useMutation({ mutationKey: ["government-compliance", "write", month.year, month.month, id ?? "month"], mutationFn: action, retry: false, onSettled: async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: complianceKeys.months }),
      client.invalidateQueries({ queryKey: complianceKeys.month(month) }),
      ...(id ? [client.invalidateQueries({ queryKey: complianceKeys.detail(id) })] : []),
      ...(financial ? [client.invalidateQueries({ queryKey: ledgerKeys.all })] : []),
    ])
  } })
}
