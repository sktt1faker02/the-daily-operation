// Real page/layout/hooks/services. Synthetic platform boundary; external traffic
// is blocked. This never creates or reads live financial/document records.
import assert from "node:assert/strict"
import { pathToFileURL } from "node:url"
import { mkdir, writeFile } from "node:fs/promises"
const { chromium } = await import(pathToFileURL(process.argv[2]).href)
const base = "http://127.0.0.1:3104"
const artifacts = new URL("../artifacts/government-compliance.local/", import.meta.url)
await mkdir(artifacts, { recursive: true })
const browser = await chromium.launch({ channel: "msedge", headless: true })
const checks = []
try {
  for (const width of [1280, 390]) {
    const context = await browser.newContext({ viewport: { width, height: 1000 }, acceptDownloads: true })
    const page = await context.newPage(), errors = []
    page.on("pageerror", error => errors.push(error.message))
    const compiled = await (await context.request.get(`${base}/src/features/government-compliance/compliance-access.tsx`)).text()
    const routerModule = compiled.match(/\/node_modules\/\.vite\/deps\/react-router-dom\.js[^"'\s]*/)?.[0]
    assert.ok(routerModule)
    await page.addInitScript(() => { window.__gc = { employee: new URL(location.href).searchParams.get("employee") === "1", calls: [], evidence: [], notes: [], failSave: false, empty: false, missingChoices: false, amount: "7600.00", version: "1" } })
    await page.route("**/*", async route => {
      const url = new URL(route.request().url())
      if (url.origin !== base) return route.abort()
      let body
      if (url.pathname === "/src/main.tsx") body = `
        import React from '/node_modules/.vite/deps/react.js'; import ReactDOM from '/node_modules/.vite/deps/react-dom_client.js';
        import {MemoryRouter,Routes,Route} from '${routerModule}'; import {QueryProvider} from '/src/providers/query-provider.tsx';
        import Layout from '/src/pages/_layout.tsx'; import Page from '/src/pages/government-compliance.tsx';
        import {ComplianceOnly} from '/src/features/government-compliance/compliance-access.tsx'; import '/src/index.css';
        ReactDOM.createRoot(document.getElementById('root')).render(React.createElement(QueryProvider,null,
          React.createElement(MemoryRouter,{initialEntries:['/government-compliance']},React.createElement(Routes,null,
          React.createElement(Route,{element:React.createElement(Layout)},
          React.createElement(Route,{path:'/government-compliance',element:React.createElement(ComplianceOnly,null,React.createElement(Page))}),
          React.createElement(Route,{path:'/my-payroll',element:React.createElement('p',null,'Employee portal')}))))));`
      if (url.pathname === "/src/features/payroll/hooks/use-access-profile.ts") body = `export const useAccessProfile=()=>({isAdmin:!window.__gc.employee,ready:true,roleSettled:true,roleError:false,roleNames:[window.__gc.employee?'A365 - Payroll Employee':'A365 - Payroll Admin'],showMyPayroll:true});`
      if (url.pathname === "/src/hooks/use-power-context.ts") body = `export const usePowerContext=()=>({data:{user:{fullName:'Synthetic Admin'}}});`
      if (url.pathname === "/src/generated/services/AnnotationsService.ts") body = `export class AnnotationsService { static async getAll(){return {success:true,data:window.__gc.notes}} }`
      if (url.pathname === "/src/lib/power/data-client.ts") body = `
        const item=()=>({id:'11111111-1111-1111-1111-111111111111',version:window.__gc.version,name:'BIR / Test payment / 2026-12',year:2026,month:12,agency:749910000,paymentType:123,dueDate:'2026-12-20',amount:window.__gc.amount,status:'pending',paymentDate:null,paidOn:null,paidBy:null,unlockedOn:null,unlockedBy:null,copiedFrom:null,ledgerId:null,ledgerAmount:null});
        export const dataClient={async createRecordAsync(table,record){window.__gc.notes=[record];return {success:true,data:record}},async executeAsync(input){
          const request=JSON.parse(input.dataverseRequest.parameters.body.Request),s=window.__gc;s.calls.push(request);let response;
          if(request.command==='complianceOptions')response={agencies:[{value:749910000,label:'BIR'}],paymentTypes:s.missingChoices?[]:[{value:123,label:'Test payment'}],maxEncodedFileBytes:5242880,blockedExtensions:'exe'};
          else if(request.command==='complianceList')response={rows:s.empty?[]:[item()],next:null};
          else if(request.command==='complianceDetail')response={item:item(),evidence:s.evidence.map(e=>({...e,fileReady:!!s.notes.length,fileName:s.notes[0]?.filename??null}))};
          else if(request.command==='complianceSave'){if(s.failSave){s.failSave=false;return {success:false,error:{message:'LEDGER: Synthetic save failed. Values retained.'}}}s.amount=request.amount||null;s.version=String(Number(s.version)+1);response={id:request.id??request.operationId}}
          else if(request.command==='complianceEvidenceAdd'){s.evidence=[...s.evidence,{id:request.operationId,version:'1',name:request.description,category:Number(request.evidenceCategory),referenceType:request.referenceType,url:request.url,fileReady:false,fileName:null,copiedFile:false}];response={id:request.id,evidenceId:request.operationId}}
          else if(request.command==='complianceDownload')response={body:s.notes[0].documentbody,fileName:s.notes[0].filename,mimeType:s.notes[0].mimetype};
          else if(request.command==='complianceEvidenceRemove'){s.evidence=s.evidence.filter(e=>e.id!==request.itemId);response={id:request.id}}
          else if(request.command==='complianceCopyPreview')response={count:1,evidenceCount:s.evidence.length,supported:true,workLimit:200,revision:'one'};
          else if(request.command==='complianceCopy')response={id:request.operationId,count:1};
          else if(request.command==='operation')response={completed:false};
          else throw new Error('Unexpected synthetic command '+request.command);
          return {success:true,data:{Response:JSON.stringify(response)}};
        }};`
      if (body !== undefined) return route.fulfill({ status: 200, contentType: "text/javascript", body })
      return route.continue()
    })
    await page.goto(base)
    await page.getByRole("heading", { name: "Government Compliance", exact: true }).waitFor()
    const table = page.getByRole("table", { name: "Government Compliance items" })
    await table.waitFor()
    assert.equal(await table.getByRole("columnheader").count(), 9)
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), true, `${width}px page must not overflow`)
    await page.screenshot({ path: new URL(`desktop-${width}.png`, artifacts).pathname.replace(/^\/([A-Za-z]:)/, "$1"), fullPage: true })
    await page.evaluate(() => { window.__gc.failSave = true })
    await page.getByRole("button", { name: "Edit", exact: true }).click()
    const form = page.getByRole("dialog")
    assert.equal(await form.evaluate(element => element.contains(document.activeElement)), true)
    await form.getByLabel("Amount Due (PHP, optional)").fill("-100.25")
    await form.getByRole("button", { name: "Save item", exact: true }).click()
    await form.getByRole("alert").getByText("Synthetic save failed. Values retained.").waitFor()
    assert.equal(await form.getByLabel("Amount Due (PHP, optional)").inputValue(), "-100.25")
    await form.getByRole("button", { name: "Save item", exact: true }).click()
    await form.waitFor({ state: "hidden" })
    await page.getByRole("button", { name: "Mark as Paid", exact: true }).click()
    await page.getByRole("dialog").getByLabel("Actual payment date").fill("2026-12-15")
    await page.getByRole("dialog").getByRole("button", { name: "Cancel", exact: true }).click()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === "compliancePay").length), 0)
    await page.getByRole("button", { name: /^Source Document for/ }).click()
    const evidence = page.getByRole("dialog")
    await evidence.getByLabel("Evidence type").selectOption("file")
    await evidence.getByLabel("Evidence label").fill("Synthetic source PDF")
    await evidence.getByLabel("Attachment", { exact: true }).setInputFiles({ name: "synthetic.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF synthetic evidence") })
    await evidence.getByRole("button", { name: "Add evidence", exact: true }).click()
    await evidence.getByRole("button", { name: "Download synthetic.pdf", exact: true }).waitFor()
    const [download] = await Promise.all([page.waitForEvent("download"), evidence.getByRole("button", { name: "Download synthetic.pdf", exact: true }).click()])
    assert.equal(download.suggestedFilename(), "synthetic.pdf")
    await evidence.getByRole("button", { name: "Remove reference: Synthetic source PDF", exact: true }).click()
    await evidence.getByText(/No evidence in this category yet/).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.notes.length), 1)
    await page.keyboard.press("Escape")
    await page.getByRole("button", { name: "Copy month", exact: true }).click()
    await page.getByRole("dialog").getByRole("button", { name: "Preview copy", exact: true }).click()
    await page.getByRole("dialog").getByText(/1 items and 0 evidence references/).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === "complianceCopy").length), 0)
    await page.getByRole("dialog").getByRole("button", { name: "Confirm copy", exact: true }).click()
    await page.getByRole("dialog").waitFor({ state: "hidden" })
    await page.evaluate(() => { window.__gc.missingChoices = true; window.__gc.empty = true })
    await page.getByLabel("Year / Month").fill("2027-01")
    await page.getByText("No compliance items for this month", { exact: true }).waitFor()
    // Refresh options by remounting through an employee/admin role switch.
    await page.goto(`${base}?employee=1`)
    await page.getByText("Employee portal", { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.length), 0)
    assert.equal(await page.getByRole("link", { name: "Government Compliance", exact: true }).count(), 0)
    assert.deepEqual(errors, [])
    checks.push(`${width}px: layout, retained signed save, payment cancellation, attachment upload/download/reference removal, confirmed copy, empty month, employee denial`)
    await context.close()
  }
} finally { await browser.close() }
await writeFile(new URL("checks.json", artifacts), JSON.stringify({ syntheticOnly: true, checks }, null, 2))
console.log(`Passed Government Compliance browser checks: ${checks.join("; ")}. No live writes.`)
