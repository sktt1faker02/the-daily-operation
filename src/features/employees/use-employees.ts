/**
 * TanStack Query hooks for employee data. Presentation components use these
 * hooks; they never call the service or Dataverse directly.
 */
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { employeeService } from "./employee-service"
import { EmploymentStatus, type EmployeeFormValues } from "./types"
import { toast } from "sonner"
import { employeeLeaveService } from "@/features/leave/employee-leave-service"

export type EmployeeStatusFilter = "all" | "active" | "inactive"

export const employeeKeys = {
  all: ["employees"] as const,
  lists: () => [...employeeKeys.all, "list"] as const,
  list: (filter: EmployeeStatusFilter) => [...employeeKeys.lists(), filter] as const,
  detail: (id: string) => [...employeeKeys.all, "detail", id] as const,
}

function filterToOData(filter: EmployeeStatusFilter): string | undefined {
  switch (filter) {
    case "active":
      return `a365_employmentstatus eq ${EmploymentStatus.Active}`
    case "inactive":
      return `a365_employmentstatus ne ${EmploymentStatus.Active}`
    case "all":
    default:
      return undefined
  }
}

export function useEmployees(filter: EmployeeStatusFilter = "all") {
  return useQuery({
    queryKey: employeeKeys.list(filter),
    queryFn: () => employeeService.list({ filter: filterToOData(filter) }),
  })
}

export function useCreateEmployee() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (values: EmployeeFormValues) => employeeService.create(values),
    onSuccess: async employee => {
      queryClient.invalidateQueries({ queryKey: employeeKeys.lists() })
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["leave", "automatic-credits", "all"] }),
        queryClient.invalidateQueries({ queryKey: ["leave", "automatic-credits", employee.a365_employeeid] }),
      ])
      try {
        const result = await employeeLeaveService.sync(employee.a365_employeeid)
        await Promise.all([
          queryClient.invalidateQueries({ queryKey: ["leave", "balances", employee.a365_employeeid, result.year] }),
          queryClient.invalidateQueries({ queryKey: ["leave", "conversion", "rows", result.year] }),
          queryClient.invalidateQueries({ queryKey: ["leave", "conversion", "years"] }),
        ])
      } catch (error) {
        // Employee creation already committed. Keep it successful so retrying
        // leave setup never creates a second employee.
        toast.error("Employee created; leave setup needs retry.", { description: error instanceof Error ? error.message : "Reopen Leave Management to retry automatic credits." })
      }
    },
  })
}

export function useUpdateEmployee() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, values }: { id: string; values: EmployeeFormValues }) =>
      employeeService.update(id, values),
    onSuccess: async (_data, variables) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["leave", "automatic-credits", "all"] }),
        queryClient.invalidateQueries({ queryKey: ["leave", "automatic-credits", variables.id] }),
      ])
      try {
        await employeeLeaveService.sync(variables.id)
      } catch (error) {
        toast.error("Employee updated; leave setup needs retry.", { description: error instanceof Error ? error.message : "Reopen Leave Management to retry automatic credits." })
      }
      queryClient.invalidateQueries({ queryKey: employeeKeys.lists() })
      queryClient.invalidateQueries({ queryKey: employeeKeys.detail(variables.id) })
      queryClient.invalidateQueries({ queryKey: ["leave", "employee-picker"] })
      queryClient.invalidateQueries({ queryKey: ["leave", "balances", variables.id] })
      queryClient.invalidateQueries({ queryKey: ["leave", "posting-preview", variables.id] })
      queryClient.invalidateQueries({ queryKey: ["leave", "list"] })
      queryClient.invalidateQueries({ queryKey: ["leave", "detail"] })
      queryClient.invalidateQueries({ queryKey: ["leave", "conversion", "rows"] })
    },
  })
}
