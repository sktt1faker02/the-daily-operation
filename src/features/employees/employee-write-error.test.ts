import { expect, it } from "vitest"
import { employeeWriteError } from "./employee-write-error"

it.each([
  "Regularization can only be recorded by the employee employment-type transition.",
  "Only a Probationary to Regular transition records a regularization month.",
  "Regularization requires a transactional employee transition image.",
])("explains a rejected regularization without exposing its trace: %s", message => {
  const raw = JSON.stringify({ error: { message: `LEAVE: ${message}`, trace: "PRIVATE EMPLOYEE DETAILS" } })
  expect(employeeWriteError(new Error(raw))).toBe("The employee's regularization could not be recorded. Your changes were not saved. Refresh the employee and try again.")
})

it.each([undefined, null, "PRIVATE BACKEND ERROR", { message: "PRIVATE BACKEND ERROR" }, new Error("PRIVATE BACKEND ERROR")])("hides unknown transport failures and advises checking the saved state", error => {
  expect(employeeWriteError(error)).toBe("The employee save could not be confirmed. Refresh the employee list before retrying.")
  expect(employeeWriteError(error, true)).toBe("The employee creation could not be confirmed. Refresh the employee list before retrying to avoid duplicates.")
})
