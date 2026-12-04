/** Return reviewed guidance only; Dataverse errors may contain private traces. */
export function employeeWriteError(error: unknown, creating = false): string {
  const message = typeof error === "string" ? error :
    error && typeof error === "object" && "message" in error && typeof error.message === "string" ? error.message : ""
  if ([
    "LEAVE: Regularization can only be recorded by the employee employment-type transition.",
    "LEAVE: Only a Probationary to Regular transition records a regularization month.",
    "LEAVE: Regularization requires a transactional employee transition image.",
  ].some(text => message.includes(text))) {
    return "The employee's regularization could not be recorded. Your changes were not saved. Refresh the employee and try again."
  }
  return creating
    ? "The employee creation could not be confirmed. Refresh the employee list before retrying to avoid duplicates."
    : "The employee save could not be confirmed. Refresh the employee list before retrying."
}
