// Local synthetic platform boundary only. Run Vite on 3100; pass the installed
// Playwright module path. No requests leave localhost; no real records change.
import assert from "node:assert/strict"
import { pathToFileURL } from "node:url"
const { chromium } = await import(pathToFileURL(process.argv[2]).href)
const browser = await chromium.launch({ channel: "msedge", headless: true })
const base = "http://127.0.0.1:3100"
const employeeId = "10000000-0000-0000-0000-000000000001"
let checks = 0
async function scenario({ admin = false, failed = false, width = 1280 } = {}) {
  const context = await browser.newContext({ viewport: { width, height: 900 } })
  const page = await context.newPage(); const requests = []; const errors = []
  let attempts = 0
  page.on("pageerror", error => errors.push(error.message))
  await page.exposeFunction("automaticCreditBoundary", async raw => {
    const request = JSON.parse(raw); requests.push(request)
    const result = value => ({ success: true, data: { Response: JSON.stringify(value) } })
    const parts = new Intl.DateTimeFormat("en", { timeZone: "Asia/Manila", year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(new Date())
    const part = type => parts.find(value => value.type === type).value
    const day = `${part("year")}-${part("month")}-${part("day")}`
    if (admin) {
      assert.ok(["autoAll", "autoStatus", "autoRetry"].includes(request.command))
      if (request.command === "autoAll") return result({ day, status: "queued", processed: 10 })
      if (failed && request.command === "autoStatus") return result({ day, status: "failed", processed: 10 })
      return result({ day, status: "completed", processed: 20 })
    }
    assert.equal(request.employeeId, employeeId)
    if (request.command === "autoPersonal") {
      if (failed && attempts++ === 0) return { success: false, error: { message: "PRIVATE FAILURE" } }
      return result({ employeeId, year: Number(part("year")), eligible: true, VL: 4, SL: 5 })
    }
    assert.ok(["myCredits", "myLeaves"].includes(request.command))
    return result({ employeeId, employeeName: "Test Employee", rows: request.command === "myCredits" ? [
      { a365_leavecredittransactionid: "20000000-0000-0000-0000-000000000002", _a365_employee_value: employeeId, a365_year: request.year, a365_creditpool: 749910000, a365_days: 4 },
    ] : [] })
  })
  await page.route("**/*", route => {
    const url = new URL(route.request().url()); if (url.origin !== base) return route.abort()
    let body
    if (url.pathname === "/src/features/payroll/hooks/use-access-profile.ts") body = `export const useAccessProfile=()=>({isAdmin:${admin},ready:true,showMyPayroll:true,roleSettled:true,roleError:false,roleNames:[${JSON.stringify(admin ? "A365 - Payroll Admin" : "A365 - Payroll Employee")}]});`
    if (url.pathname === "/src/hooks/use-power-context.ts") body = `export const powerContextQueryKey=['power','context'];export const usePowerContext=()=>({data:{user:{fullName:'Test User'}}});`
    if (url.pathname === "/src/generated/services/WhoAmIService.ts") body = `export const WhoAmIService={WhoAmI:async()=>({success:true,data:{UserId:'30000000-0000-0000-0000-000000000003'}})};`
    if (url.pathname === "/src/features/employees/employee-service.ts") body = `export const employeeService={getBySystemUserId:async()=>({a365_employeeid:'${employeeId}',a365_name:'Test Employee'})};`
    if (url.pathname === "/src/generated/services/A365_LeaveCommandService.ts") body = `export const A365_LeaveCommandService={a365_LeaveCommand:window.automaticCreditBoundary};`
    if (url.pathname === "/src/features/leave/leave-service.ts") body = `export const buildLeaveFilter=()=>'';export const leaveService={list:async()=>({leaves:[],credits:[],conversions:[],employees:[]}),searchEmployees:async()=>({rows:[]})};`
    return body ? route.fulfill({ contentType: "text/javascript", body }) : route.continue()
  })
  await page.goto(`${base}/${admin ? "leave" : "leave-history"}`, { timeout: 60000 })
  return { context, page, requests, errors }
}
try {
  for (const width of [1280, 390]) {
    let run = await scenario({ width, failed: true })
    await run.page.getByRole("button", { name: "Retry leave update" }).waitFor().catch(async error => { console.error({ errors: run.errors, requests: run.requests, text: await run.page.locator("body").innerText() }); throw error })
    await run.page.getByRole("table", { name: "Leave records" }).waitFor()
    assert.ok(run.requests.some(request => request.command === "myLeaves"))
    assert.ok(!run.requests.some(request => request.command === "myCredits"))
    assert.equal(await run.page.getByRole("region", { name: "Leave balances" }).count(), 0)
    assert.equal(await run.page.getByText("PRIVATE FAILURE").count(), 0)
    await run.page.getByRole("button", { name: "Retry leave update" }).click()
    await run.page.getByRole("region", { name: "Leave balances" }).getByText("4", { exact: false }).first().waitFor()
    assert.equal(run.requests.filter(request => request.command === "autoPersonal").length, 2)
    assert.equal(await run.page.getByRole("button",{name:"Sync leave credits"}).count(),0)
    assert.equal(await run.page.getByText(/Based on all .* recorded movements/).count(),0)
    assert.ok(run.requests.every(request => request.employeeId === employeeId))
    assert.deepEqual(run.errors, []); checks++; await run.context.close()
    run = await scenario({ admin: true, width })
    await run.page.getByText(/10 employee records checked/).waitFor()
    assert.equal(await run.page.getByRole("status").filter({hasText:"Updating leave balances"}).count(), 1)
    assert.equal(await run.page.getByRole("alert").count(), 0)
    assert.equal(await run.page.getByRole("button", {name:"Retry pending update"}).count(), 0)
    await run.page.getByRole("button", { name: "Add Leave" }).waitFor()
    await run.page.waitForFunction(() => ![...document.querySelectorAll("button")].find(button => button.textContent === "Add Leave")?.disabled)
    assert.deepEqual(run.requests.map(request => request.command), ["autoAll", "autoStatus"])
    assert.deepEqual(run.errors, []); checks++; await run.context.close()
  }
  const run = await scenario({ admin: true, failed: true })
  await run.page.getByRole("button", { name: "Retry leave update" }).waitFor()
  await run.page.getByRole("table", { name: "Leave records" }).waitFor()
  assert.equal(await run.page.getByRole("heading", { name: "Leave Management" }).count(), 1)
  assert.equal(await run.page.getByRole("button", { name: "Add Leave" }).isDisabled(), true)
  assert.equal(await run.page.getByRole("button", { name: "Refresh balance", exact: true }).isDisabled(), true)
  await run.page.getByRole("button", { name: "Retry leave update" }).click()
  await run.page.getByRole("heading", { name: "Leave Management" }).waitFor()
  assert.ok(run.requests.some(request => request.command === "autoRetry"))
  assert.deepEqual(run.errors, []); checks++; await run.context.close()
  console.log(`Passed ${checks} automatic leave browser scenarios: personal scope, admin progress, retry, safe errors and mobile.`)
} finally { await browser.close() }
