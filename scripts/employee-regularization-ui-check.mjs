// Synthetic data boundaries; block all external requests and never change live employees.
import assert from "node:assert/strict"
import { pathToFileURL } from "node:url"
const { chromium } = await import(pathToFileURL(process.argv[2]).href)
const base = "http://127.0.0.1:3100"
const browser = await chromium.launch({ channel: "msedge", headless: true })
try {
  for (const scenario of ["regularization", "unknown", "mobile"]) {
    const context = await browser.newContext({ viewport: { width: scenario === "mobile" ? 390 : 1280, height: 900 } })
    try {
      const page = await context.newPage(), errors = [], requests = []
      page.on("pageerror", error => errors.push(error.message))
      const raw = JSON.stringify({ error: { message: scenario === "regularization" || scenario === "mobile"
        ? "LEAVE: Regularization can only be recorded by the employee employment-type transition."
        : "PRIVATE BACKEND ERROR", trace: "PRIVATE TRACE" } })
      await page.route("**/*", async route => {
        const url = new URL(route.request().url())
        if (/data-client|employee-service/.test(url.pathname)) requests.push(url.pathname)
        if (url.origin !== base) return route.abort()
        let body
        if (url.pathname === "/src/main.tsx") body = `
          import React from '/node_modules/.vite/deps/react.js';
          import ReactDOM from '/node_modules/.vite/deps/react-dom_client.js';
          import {SonnerProvider} from '/src/providers/sonner-provider.tsx';
          import {QueryProvider} from '/src/providers/query-provider.tsx';
          import {EmployeeFormDialog} from '/src/features/employees/employee-form-dialog.tsx';
          import '/src/index.css';
          window.__writes=[];
          const employee={a365_employeeid:'10000000-0000-0000-0000-000000000001',a365_firstname:'Test',a365_lastname:'Employee',a365_datehired:'2026-01-01',a365_employmentstatus:749910000,a365_employmenttype:749910100,a365_basicmonthlysalary:20000};
          function Harness(){const [open,setOpen]=React.useState(true);return React.createElement(QueryProvider,null,React.createElement(SonnerProvider,null,React.createElement(EmployeeFormDialog,{open,onOpenChange:setOpen,employee})));}
          ReactDOM.createRoot(document.getElementById('root')).render(React.createElement(Harness));`
        if (url.pathname === "/src/lib/power/data-client.ts") body = `
          async function write(table,...args){window.__writes.push({table,args});if(window.__writes.length===1)await new Promise(r=>window.__releaseSave=r);return window.__writes.length===1?{success:false,error:new Error(${JSON.stringify(raw)})}:{success:true,data:{a365_employeeid:'10000000-0000-0000-0000-000000000001'}};}
          export const dataClient={retrieveMultipleRecordsAsync:async()=>({success:true,data:[]}),updateRecordAsync:write,createRecordAsync:write};`
        if (url.pathname === "/src/features/leave/employee-leave-service.ts") body = "export const employeeLeaveService={sync:async()=>({year:2026})};"
        return body === undefined ? route.continue() : route.fulfill({ contentType: "text/javascript", body })
      })
      await page.goto(base)
      const dialog = page.getByRole("dialog")
      await dialog.waitFor()
      await dialog.getByLabel(/^First name/).fill("Corrected")
      const save = dialog.getByRole("button", { name: "Save changes", exact: true })
      await save.click()
      try { await page.waitForFunction(() => typeof window.__releaseSave === "function", undefined, { timeout: 5000 }) }
      catch (error) {
        console.error(scenario, errors, requests, await dialog.innerText(), await page.evaluate(() => ({ writes: window.__writes, invalid: [...document.querySelectorAll(":invalid")].map(el => ({ id: el.id, value: el.value, message: el.validationMessage })) })))
        throw error
      }
      assert(await save.isDisabled())
      await page.evaluate(() => window.__releaseSave())
      const expected = scenario === "regularization" || scenario === "mobile"
        ? "The employee's regularization could not be recorded. Your changes were not saved. Refresh the employee and try again."
        : "The employee save could not be confirmed. Refresh the employee list before retrying."
      await page.getByText(expected, { exact: true }).waitFor()
      assert(await dialog.isVisible())
      assert.equal(await dialog.getByLabel(/^First name/).inputValue(), "Corrected")
      assert.equal(await page.getByText(/PRIVATE TRACE|PRIVATE BACKEND ERROR|ErrorDetails/).count(), 0)
      assert.equal(await page.evaluate(() => window.__writes.length), 1)
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
      await save.click()
      await dialog.waitFor({ state: "hidden" })
      assert.equal(await page.evaluate(() => window.__writes.length), 2)
      assert.deepEqual(errors, [])
    } finally { await context.close() }
  }
  console.log("Passed 3 employee save browser scenarios: regularization, unknown failure and mobile; retained edits, pending guards and successful retry. No live writes.")
} finally { await browser.close() }
