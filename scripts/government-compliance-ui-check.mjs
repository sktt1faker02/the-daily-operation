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
    page.setDefaultNavigationTimeout(60000)
    page.on("pageerror", error => errors.push(error.message))
    const compiled = await (await context.request.get(`${base}/src/features/government-compliance/compliance-access.tsx`)).text()
    const routerModule = compiled.match(/\/node_modules\/\.vite\/deps\/react-router-dom\.js[^"'\s]*/)?.[0]
    assert.ok(routerModule)
    await page.addInitScript(() => { window.__gc = { employee: new URL(location.href).searchParams.get("employee") === "1", calls: [], evidence: [], notes: [], failSave: false, empty: false, missingChoices: false, amount: "7600.00", version: "1", paid: false } })
    await page.route("**/*", async route => {
      const url = new URL(route.request().url())
      if (url.origin !== base) return route.abort()
      let body
      if (url.pathname === "/src/main.tsx") body = `
        import React from '/node_modules/.vite/deps/react.js'; import ReactDOM from '/node_modules/.vite/deps/react-dom_client.js';
        import {MemoryRouter,Routes,Route} from '${routerModule}'; import {QueryProvider} from '/src/providers/query-provider.tsx';
        import Layout from '/src/pages/_layout.tsx'; import Page from '/src/pages/government-compliance.tsx'; import Month from '/src/pages/government-compliance-month.tsx';
        import {ComplianceOnly} from '/src/features/government-compliance/compliance-access.tsx'; import '/src/index.css';
        ReactDOM.createRoot(document.getElementById('root')).render(React.createElement(QueryProvider,null,
          React.createElement(MemoryRouter,{initialEntries:['/government-compliance']},React.createElement(Routes,null,
          React.createElement(Route,{element:React.createElement(Layout)},
          React.createElement(Route,{path:'/government-compliance',element:React.createElement(ComplianceOnly,null,React.createElement(Page))}),
          React.createElement(Route,{path:'/government-compliance/:year/:month',element:React.createElement(ComplianceOnly,null,React.createElement(Month))}),
          React.createElement(Route,{path:'/my-payroll',element:React.createElement('p',null,'Employee portal')}))))));`
      if (url.pathname === "/src/features/payroll/hooks/use-access-profile.ts") body = `export const useAccessProfile=()=>({isAdmin:!window.__gc.employee,ready:true,roleSettled:true,roleError:false,roleNames:[window.__gc.employee?'A365 - Payroll Employee':'A365 - Payroll Admin'],showMyPayroll:true});`
      if (url.pathname === "/src/hooks/use-power-context.ts") body = `export const usePowerContext=()=>({data:{user:{fullName:'Synthetic Admin'}}});`
      if (url.pathname === "/src/generated/services/AnnotationsService.ts") body = `export class AnnotationsService { static async getAll(){return {success:true,data:window.__gc.notes}} }`
      if (url.pathname === "/src/lib/power/data-client.ts") body = `
        const item=()=>({id:'11111111-1111-1111-1111-111111111111',version:window.__gc.version,name:'BIR / Test payment / 2026-12',year:2026,month:12,agency:749910000,paymentType:123,dueDate:'2026-12-20',amount:window.__gc.amount,status:window.__gc.paid?'paid':'pending',paymentDate:null,paidOn:null,paidBy:null,unlockedOn:null,unlockedBy:null,copiedFrom:null,ledgerId:null,ledgerAmount:null});
        export const dataClient={async createRecordAsync(){throw new Error('Native Notes CRUD must not be used for compliance uploads')},async executeAsync(input){
          const request=JSON.parse(input.dataverseRequest.parameters.body.Request),s=window.__gc;s.calls.push(request);let response;
          if(request.command==='complianceOptions')response={agencies:[{value:749910000,label:'BIR'}],paymentTypes:s.missingChoices?[]:[{value:123,label:'Test payment'}],maxEncodedFileBytes:5242880,blockedExtensions:'exe'};
          else if(request.command==='complianceMonths')response={rows:s.empty?[]:[{year:2026,month:12,count:1,paidCount:s.paid?1:0,total:s.amount??'0.00',paid:s.paid?s.amount:'0.00',pending:s.paid?'0.00':s.amount,unentered:s.amount===null?1:0}]};
          else if(request.command==='complianceList')response={rows:s.empty||(request.search&&!item().name.includes(request.search))?[]:[item()],next:null};
          else if(request.command==='complianceDelete'){s.empty=true;response={id:request.id}}
          else if(request.command==='complianceDeleteMonthPreview')response={count:s.empty?0:1,paidCount:s.paid?1:0,supported:true,workLimit:200,revision:s.version};
          else if(request.command==='complianceDeleteMonth'){s.empty=true;response={id:request.operationId,count:1,itemIds:[item().id]}}
          else if(request.command==='compliancePay'){s.paid=true;s.version=String(Number(s.version)+1);response={id:request.id}}
          else if(request.command==='complianceUnlock'){s.paid=false;s.version=String(Number(s.version)+1);response={id:request.id}}
          else if(request.command==='complianceDetail')response={item:item(),evidence:s.evidence.map(e=>({...e,fileReady:!!s.notes.length,fileName:s.notes[0]?.filename??null}))};
          else if(request.command==='complianceSave'){if(s.failSave){s.failSave=false;return {success:false,error:{message:'LEDGER: Synthetic save failed. Values retained.'}}}s.amount=request.amount||null;s.version=String(Number(s.version)+1);response={id:request.id??request.operationId}}
          else if(request.command==='complianceEvidenceAdd'){if(!s.evidence.some(e=>e.id===request.operationId))s.evidence=[...s.evidence,{id:request.operationId,version:'1',name:request.description,category:Number(request.evidenceCategory),referenceType:request.referenceType,url:request.url,fileReady:false,fileName:null,copiedFile:false}];response={id:request.id,evidenceId:request.operationId}}
          else if(request.command==='complianceUpload'){if(s.failUpload){s.failUpload=false;return {success:false,error:{message:'LEDGER: Upload rejected for this test.'}}}if(!s.notes.length)s.notes=[{annotationid:request.id,filename:request.fileName,mimetype:request.fileType,documentbody:request.fileBody}];response={id:request.id,evidenceId:request.id}}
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
    await page.getByRole("table", { name: "Government Compliance months" }).waitFor()
    const deleteMonth = page.getByRole('button', { name: 'Delete December 2026', exact: true })
    assert.equal(await deleteMonth.innerText(), '')
    await deleteMonth.click()
    await page.getByRole('dialog').getByText('1 active item(s) in December 2026.', { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === 'complianceDeleteMonth').length), 0)
    await page.getByRole('dialog').getByRole('button', { name: 'Cancel', exact: true }).click()
    await page.evaluate(() => { window.__gc.paid = true })
    await deleteMonth.click()
    await page.getByRole('dialog').getByText(/Open the month and unlock/).waitFor()
    assert.equal(await page.getByRole('dialog').getByRole('button', { name: 'Delete month', exact: true }).isDisabled(), true)
    await page.getByRole('dialog').getByRole('button', { name: 'Cancel', exact: true }).click()
    await page.evaluate(() => { window.__gc.paid = false })
    assert.equal(await page.getByRole("button", { name: /Archive/ }).count(), 0)
    await page.screenshot({ path: new URL(`months-${width}.png`, artifacts).pathname.replace(/^\/([A-Za-z]:)/, "$1"), fullPage: true })
    await page.getByRole("checkbox", { name: "Select December 2026", exact: true }).click()
    const [selectedWorkbook] = await Promise.all([page.waitForEvent("download"), page.getByRole("button", { name: "Export selected", exact: true }).click()])
    assert.equal(selectedWorkbook.suggestedFilename(), "Government-Compliance_Selected-Months.xlsx")
    await page.getByRole("link", { name: "December 2026", exact: true }).click()
    await page.getByRole("heading", { name: "December 2026", exact: true }).waitFor()
    const table = page.getByRole("table", { name: "Government Compliance items" })
    await table.waitFor()
    assert.equal(await page.getByText("Total amount", { exact: true }).count(), 0)
    assert.equal(await page.getByText("Monthly totals could not be loaded.", { exact: true }).count(), 0)
    assert.equal(await page.getByText(/^Paid items are read-only/).count(), 0)
    for (const title of ['Edit', 'Mark as Paid', 'Delete']) {
      const action = table.getByRole('button', { name: new RegExp('^' + title + ' ') })
      assert.equal(await action.innerText(), '')
      assert.equal(await action.getAttribute('title'), title)
    }
    if (width === 1280) assert.equal(await table.getByRole('columnheader', { name: 'Action', exact: true }).evaluate(element => element.getBoundingClientRect().right <= innerWidth), true, 'Desktop actions must fit in the viewport')
    assert.equal(await table.getByRole("columnheader").count(), 9)
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), true, `${width}px page must not overflow`)
    await page.screenshot({ path: new URL(`desktop-${width}.png`, artifacts).pathname.replace(/^\/([A-Za-z]:)/, "$1"), fullPage: true })
    await page.evaluate(() => { window.__gc.failSave = true })
    await page.getByRole("button", { name: /^Edit / }).click()
    const form = page.getByRole("dialog")
    assert.equal(await form.evaluate(element => element.contains(document.activeElement)), true)
    await form.getByLabel("Amount Due (PHP, optional)").fill("-100.25")
    await form.getByRole("button", { name: "Save item", exact: true }).click()
    await form.getByRole("alert").getByText("Synthetic save failed. Values retained.").waitFor()
    assert.equal(await form.getByLabel("Amount Due (PHP, optional)").inputValue(), "-100.25")
    await form.getByRole("button", { name: "Save item", exact: true }).click()
    await form.waitFor({ state: "hidden" })
    const [workbook] = await Promise.all([page.waitForEvent("download"), page.getByRole("button", { name: "Export", exact: true }).click()])
    assert.equal(workbook.suggestedFilename(), "Government-Compliance_2026-12.xlsx")
    await page.getByRole("textbox", { name: "Search compliance items" }).fill("missing-agency")
    await page.getByText("No matching compliance items", { exact: true }).waitFor()
    await page.getByRole("button", { name: "Clear search", exact: true }).click()
    await page.getByRole("button", { name: /^Mark as Paid / }).click()
    await page.getByRole("dialog").getByLabel("Actual payment date").fill("2026-12-15")
    await page.getByRole("dialog").getByRole("button", { name: "Cancel", exact: true }).click()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === "compliancePay").length), 0)
    for (const label of ["Source Document", "Confirmation Email Link", "Payment Receipt"]) {
      await page.getByRole("button", { name: new RegExp(`^${label} for`) }).click()
      await page.getByRole("dialog").getByRole("heading", { name: label, exact: true }).waitFor()
      assert.equal(await page.getByRole("dialog").getByLabel("Evidence category", { exact: true }).count(), 0)
      for (const footerLabel of ["Paid on", "Unlocked on", "Retained Ledger amount"]) assert.equal(await page.getByRole("dialog").getByText(footerLabel, { exact: true }).count(), 0)
      await page.getByRole("dialog").getByRole("button", { name: "Close", exact: true }).click()
    }
    await page.getByRole("button", { name: /^Source Document for/ }).click()
    const evidence = page.getByRole("dialog")
    await evidence.getByLabel("Evidence type").selectOption("file")
    await evidence.getByLabel("Evidence label").fill("Synthetic source PDF")
    await evidence.getByLabel("Attachment", { exact: true }).setInputFiles({ name: "synthetic.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF synthetic evidence") })
    await page.evaluate(() => { window.__gc.failUpload = true })
    await evidence.getByRole("button", { name: "Add evidence", exact: true }).click()
    await evidence.getByRole('alert').getByText(/Upload rejected: Upload rejected for this test/).waitFor()
    assert.equal(await evidence.getByLabel('Attachment', { exact: true }).evaluate(element => element.files[0].name), 'synthetic.pdf')
    await evidence.getByRole('button', { name: 'Check and retry evidence', exact: true }).click()
    await evidence.getByRole("button", { name: "Download synthetic.pdf", exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.evidence.length), 1)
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
    await page.getByRole("button", { name: /^Mark as Paid / }).click()
    await page.getByRole("dialog").getByLabel("Actual payment date").fill("2026-12-15")
    await page.getByRole("dialog").getByRole("button", { name: "Confirm Mark as Paid", exact: true }).click()
    await page.getByRole("button", { name: /^Unlock / }).waitFor()
    assert.equal(await page.getByRole("button", { name: /^Delete BIR/ }).count(), 0)
    await page.getByRole("button", { name: /^Unlock / }).click()
    await page.getByRole("dialog").getByRole("button", { name: "Confirm unlock", exact: true }).click()
    await page.getByRole("button", { name: /^Delete BIR/ }).click()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === 'complianceDelete').length), 0)
    await page.getByRole("dialog").getByRole("button", { name: "Delete item", exact: true }).click()
    await page.getByText("No compliance items for this month", { exact: true }).waitFor()
    await page.getByRole("link", { name: "Government Compliance", exact: true }).last().click()
    await page.getByText("No compliance months yet", { exact: true }).waitFor()
    // Fresh synthetic fixture: confirm deletion directly from the month overview.
    await page.goto(base)
    // Recover a saved incomplete reference without adding another reference.
    await page.evaluate(() => { window.__gc.evidence=[{id:'22222222-2222-2222-2222-222222222222',version:'1',name:'Existing incomplete file',category:749910000,referenceType:'file',url:null,fileReady:false,fileName:null,copiedFile:false}] })
    await page.getByRole('link', { name: 'December 2026', exact: true }).click()
    await page.getByRole('button', { name: /^Source Document for/ }).click()
    await page.getByRole('dialog').getByLabel('Retry attachment for Existing incomplete file', { exact: true }).setInputFiles({ name: 'recovered.docx', mimeType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', buffer: Buffer.from('Recovered synthetic file') })
    await page.getByRole('dialog').getByRole('button', { name: 'Retry upload', exact: true }).click()
    await page.getByRole('dialog').getByRole('button', { name: 'Download recovered.docx', exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.evidence.length), 1)
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command==='complianceEvidenceAdd').length), 0)
    await page.goto(base)
    await page.getByRole('button', { name: 'Delete December 2026', exact: true }).click()
    await page.getByRole('dialog').getByText('1 active item(s) in December 2026.', { exact: true }).waitFor()
    await page.getByRole('dialog').getByRole('button', { name: 'Delete month', exact: true }).click()
    await page.getByText('No compliance months yet', { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === 'complianceDeleteMonth').length), 1)
    // Refresh options by remounting through an employee/admin role switch.
    await page.goto(`${base}?employee=1`)
    await page.getByText("Employee portal", { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.length), 0)
    assert.equal(await page.getByRole("link", { name: "Government Compliance", exact: true }).count(), 0)
    assert.deepEqual(errors, [])
    checks.push(`${width}px: month/detail navigation, layout, retained signed save, Excel download, search, payment cancellation/confirmation, unlock, confirmed deletion, attachment upload/download/reference removal, confirmed copy, empty month/overview, employee denial`)
    await context.close()
  }
} finally { await browser.close() }
await writeFile(new URL("checks.json", artifacts), JSON.stringify({ syntheticOnly: true, checks }, null, 2))
console.log(`Passed Government Compliance browser checks: ${checks.join("; ")}. No live writes.`)
