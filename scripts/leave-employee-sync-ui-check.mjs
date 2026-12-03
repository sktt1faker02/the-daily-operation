// Balance-card removal regression; synthetic reads only, external requests blocked.
import assert from "node:assert/strict"
import { pathToFileURL } from "node:url"
const { chromium } = await import(pathToFileURL(process.argv[2]).href)
const base = "http://127.0.0.1:3100"
const id = "10000000-0000-0000-0000-000000000001"
const browser = await chromium.launch({ channel: "msedge", headless: true })
try {
  for (const scenario of ["current", "historical", "mobile"]) {
    const context = await browser.newContext({ viewport: { width: scenario === "mobile" ? 390 : 1280, height: 900 } })
    try {
      const page = await context.newPage(), errors = []
      page.on("pageerror", error => errors.push(error.message))
      await page.route("**/*", async route => {
        const url = new URL(route.request().url())
        if (url.origin !== base) return route.abort()
        let body
        if (url.pathname === "/src/main.tsx") body = `
          import React from '/node_modules/.vite/deps/react.js';
          import ReactDOM from '/node_modules/.vite/deps/react-dom_client.js';
          import {QueryProvider} from '/src/providers/query-provider.tsx';
          import {LeaveBalances} from '/src/features/leave/leave-balances.tsx';
          import {currentCreditYear} from '/src/features/leave/employee-leave-service.ts';
          import '/src/index.css';window.__syncs=[];
          ReactDOM.createRoot(document.getElementById('root')).render(React.createElement(QueryProvider,null,React.createElement(LeaveBalances,{employeeId:'${id}',year:currentCreditYear()-${scenario === "historical" ? 1 : 0}})));`
        if(url.pathname === "/src/features/leave/leave-service.ts") body=`export const buildLeaveFilter=()=>'';export const leaveService={balances:async()=>({VL:4.5,SL:3,movements:68})};`
        return body === undefined ? route.continue() : route.fulfill({ contentType: "application/javascript", body })
      })
      await page.goto(base)
      await page.getByRole("region",{name:"Leave balances"}).waitFor()
      assert.equal(await page.getByRole("button",{name:"Sync leave credits"}).count(),0)
      assert.equal(await page.getByText(/Based on all|recorded movements/).count(),0)
      assert.equal(await page.getByRole("button",{name:"Refresh balances"}).isEnabled(),true)
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true)
      assert.deepEqual(errors, [])
    } finally { await context.close() }
  }
  console.log("Passed 3 balance-card removal browser scenarios: current year, historical year and mobile. No live writes.")
} finally { await browser.close() }
