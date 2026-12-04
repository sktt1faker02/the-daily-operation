// Real page/layout/hooks/services. Synthetic platform boundary; external traffic
// is blocked. This never creates or reads live financial/document records.
import assert from "node:assert/strict"
import { pathToFileURL } from "node:url"
import { mkdir, readFile, writeFile } from "node:fs/promises"
const { chromium } = await import(pathToFileURL(process.argv[2]).href)
const base = "http://127.0.0.1:3104"
const artifacts = new URL("../artifacts/government-compliance.local/", import.meta.url)
await mkdir(artifacts, { recursive: true })
const browser = await chromium.launch({ channel: "msedge", headless: true })
const checks = []
const wordFixture = await readFile(new URL("../src/features/government-compliance/__fixtures__/word-preview.docx", import.meta.url))
function previewPdf() {
  const stream = 'BT /F1 12 Tf 20 60 Td (Synthetic attachment preview) Tj ET'
  const objects = ['<< /Type /Catalog /Pages 2 0 R >>', '<< /Type /Pages /Kids [3 0 R] /Count 1 >>', '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 120] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>', '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>', '<< /Length '+stream.length+' >>\nstream\n'+stream+'\nendstream']
  let result='%PDF-1.4\n';const offsets=[]
  objects.forEach((object,index)=>{offsets.push(Buffer.byteLength(result));result+=(index+1)+' 0 obj\n'+object+'\nendobj\n'})
  const xref=Buffer.byteLength(result)
  result+='xref\n0 6\n0000000000 65535 f \n'+offsets.map(offset=>String(offset).padStart(10,'0')+' 00000 n \n').join('')+'trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n'+xref+'\n%%EOF'
  return Buffer.from(result)
}
try {
  for (const width of [1280, 390]) {
    const context = await browser.newContext({ viewport: { width, height: width === 390 ? 844 : 1000 }, acceptDownloads: true })
    const page = await context.newPage(), errors = []
    page.setDefaultNavigationTimeout(60000)
    page.on("pageerror", error => errors.push(error.message))
    const compiled = await (await context.request.get(`${base}/src/features/government-compliance/compliance-access.tsx`, { timeout: 60000 })).text()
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
          else if(request.command==='complianceDetail')response={item:item(),evidence:s.evidence.map(e=>{const note=s.notes.find(n=>n.annotationid===e.id);return {...e,fileReady:!!note,fileName:note?.filename??null}})};
          else if(request.command==='complianceSave'){if(s.failSave){s.failSave=false;return {success:false,error:{message:'LEDGER: Synthetic save failed. Values retained.'}}}s.amount=request.amount||null;s.version=String(Number(s.version)+1);response={id:request.id??request.operationId}}
          else if(request.command==='complianceEvidenceAdd'){if(!s.evidence.some(e=>e.id===request.operationId)){if(request.version!==s.version)return {success:false,error:{message:'LEDGER: Refresh the item version.'}};s.evidence=[...s.evidence,{id:request.operationId,version:'1',name:request.description,category:Number(request.evidenceCategory),referenceType:request.referenceType,url:request.url,fileReady:false,fileName:null,copiedFile:false}];s.version=String(Number(s.version)+1);}response={id:request.id,evidenceId:request.operationId}}
          else if(request.command==='complianceUpload'){if(s.failUpload||s.failUploadName===request.fileName){s.failUpload=false;s.failUploadName=null;return {success:false,error:{message:'LEDGER: Upload rejected for this test.'}}}if(!s.notes.some(n=>n.annotationid===request.id)){s.notes=[...s.notes,{annotationid:request.id,filename:request.fileName,mimetype:request.fileType,documentbody:request.fileBody}];s.version=String(Number(s.version)+1);}response={id:request.id,evidenceId:request.id}}
          else if(request.command==='complianceEvidenceReplace'){
            s.replacements??={};if(s.replacements[request.operationId])response=s.replacements[request.operationId];else{
              const previous=s.evidence.filter(e=>e.category===Number(request.evidenceCategory));
              if(request.version!==s.version||request.revision!==previous.map(e=>e.id.toLowerCase()+':'+e.version).sort().join('|'))return {success:false,error:{message:'LEDGER: The attachments changed. Reopen and review.'}};
              if(s.failReplace){s.failReplace=false;return {success:false,error:{message:'LEDGER: Replacement rejected. Original file kept.'}}}
              s.retiredEvidence=[...(s.retiredEvidence??[]),...previous];s.evidence=s.evidence.filter(e=>e.category!==Number(request.evidenceCategory));
              s.evidence.push({id:request.operationId,version:'1',name:request.fileName,category:Number(request.evidenceCategory),referenceType:'file',url:null,fileReady:true,fileName:request.fileName,copiedFile:false});
              s.notes.push({annotationid:request.operationId,filename:request.fileName,mimetype:request.fileType,documentbody:request.fileBody});s.version=String(Number(s.version)+1);
              response={id:request.id,evidenceId:request.operationId};s.replacements[request.operationId]=response;
            }
          }
          else if(request.command==='complianceDownload'){const note=s.notes.find(n=>n.annotationid===request.itemId);response={body:note.documentbody,fileName:note.filename,mimeType:note.mimetype};}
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
    assert.equal(await table.getByRole('button',{name:'Open',exact:true}).count(),0)
    assert.equal(await table.locator('input[type="file"]').count(),0)
    await page.getByRole("button", { name: "Copy month", exact: true }).click()
    assert.equal(await page.getByRole("dialog").getByRole("button", { name: "Confirm copy", exact: true }).isEnabled(), true)
    if(width < 1000) {
      await page.getByRole("dialog").getByRole("button", { name: "Preview copy", exact: true }).click()
      await page.getByRole("dialog").getByText(/1 items and 0 evidence references/).waitFor()
    } else {
      assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === "complianceCopyPreview").length), 0)
    }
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
    await page.getByRole('button', { name: /^Edit / }).click()
    await page.getByRole('dialog').getByLabel('Source Document attachment', { exact: true }).setInputFiles({ name: 'recovered.docx', mimeType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', buffer: Buffer.from('Recovered synthetic file') })
    await page.getByRole('dialog').getByRole('button', { name: 'Save item', exact: true }).click()
    await page.getByRole('dialog').waitFor({state:'hidden'})
    await page.getByRole('button', { name: 'View recovered.docx (Source Document)', exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.evidence.length), 1)
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command==='complianceEvidenceAdd').length), 0)
    await page.goto(base)
    await page.getByRole('button', { name: 'Delete December 2026', exact: true }).click()
    await page.getByRole('dialog').getByText('1 active item(s) in December 2026.', { exact: true }).waitFor()
    await page.getByRole('dialog').getByRole('button', { name: 'Delete month', exact: true }).click()
    await page.getByText('No compliance months yet', { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(call => call.command === 'complianceDeleteMonth').length), 1)
    // Upload all three fields from Edit; a failed second file must not repeat
    // the item save or the first file. Fresh fixture, no live records.
    await page.goto(base)
    await page.getByRole('link', { name: 'December 2026', exact: true }).click()
    await page.getByRole('button', { name: /^Edit / }).click()
    const edit = page.getByRole('dialog')
    await edit.getByLabel('Source Document attachment', { exact: true }).setInputFiles({ name: 'Daily Ops - Government Compliance Reqs 1.docx', mimeType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', buffer: wordFixture })
    await edit.getByRole('button', { name: 'Cancel', exact: true }).click()
    assert.equal(await page.evaluate(() => window.__gc.calls.filter(c=>c.command==='complianceSave'||c.command==='complianceUpload').length), 0)
    await page.getByRole('button', { name: /^Edit / }).click()
    await edit.getByLabel('Source Document attachment', { exact: true }).setInputFiles({ name: 'Daily Ops - Government Compliance Reqs 1.docx', mimeType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', buffer: wordFixture })
    await edit.getByLabel('Confirmation Email Link attachment', { exact: true }).setInputFiles({ name: 'confirmation.eml', mimeType: 'message/rfc822', buffer: Buffer.from('Subject: Synthetic confirmation\r\n\r\nTest email') })
    await edit.getByLabel('Payment Receipt attachment', { exact: true }).setInputFiles({ name: 'receipt.png', mimeType: 'image/png', buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=','base64') })
    assert.equal(await edit.evaluate(element=>element.scrollWidth<=element.clientWidth+1), true, 'Edit dialog must not overflow horizontally')
    await page.screenshot({ path: new URL(`edit-attachments-${width}.png`, artifacts).pathname.replace(/^\/([A-Za-z]:)/, "$1"), fullPage: true, animations: "disabled" })
    await page.evaluate(()=>{window.__gc.failUploadName='confirmation.eml'})
    await edit.getByRole('button', { name: 'Save item', exact: true }).click()
    await edit.getByText(/The item is saved, but some attachments are unfinished/).waitFor()
    assert.equal(await edit.getByLabel('Confirmation Email Link attachment', { exact: true }).evaluate(input=>input.files[0].name), 'confirmation.eml')
    assert.equal(await edit.getByLabel('Confirmation Email Link attachment', { exact: true }).isDisabled(), true)
    await edit.getByRole('button', { name: 'Retry unfinished attachments', exact: true }).click()
    await edit.waitFor({ state: 'hidden' })
    const combined = await page.evaluate(()=>({saves:window.__gc.calls.filter(c=>c.command==='complianceSave').length,uploads:window.__gc.calls.filter(c=>c.command==='complianceUpload').map(c=>c.fileName),notes:window.__gc.notes.length,evidence:window.__gc.evidence.length}))
    assert.deepEqual(combined, { saves: 1, uploads: ['Daily Ops - Government Compliance Reqs 1.docx','confirmation.eml','confirmation.eml','receipt.png'], notes: 3, evidence: 3 })
    await page.getByRole('button', { name: /^Edit / }).click()
    for (const name of ['Daily Ops - Government Compliance Reqs 1.docx','confirmation.eml','receipt.png']) await edit.getByRole('button', { name: 'Download '+name, exact: true }).waitFor()
    assert.equal(await edit.locator('input[type="file"]').count(), 0)
    const [emailDownload] = await Promise.all([page.waitForEvent('download'),edit.getByRole('button',{name:'Download confirmation.eml',exact:true}).click()])
    assert.equal(emailDownload.suggestedFilename(),'confirmation.eml')
    await edit.getByRole('button',{name:'Cancel',exact:true}).click()
    await page.getByRole('button',{name:'View Daily Ops - Government Compliance Reqs 1.docx (Source Document)',exact:true}).waitFor()
    if(width===1280)assert.equal(await table.getByRole('columnheader',{name:'Action',exact:true}).evaluate(element=>element.getBoundingClientRect().right<=innerWidth),true,'Long filenames must not push desktop actions out of view')
    await table.evaluate(element=>{element.parentElement.scrollLeft=0})
    await page.screenshot({path:new URL(`filename-long-${width}.png`,artifacts).pathname.replace(/^\/([A-Za-z]:)/,'$1'),fullPage:true,animations:'disabled'})
    // A real DOCX renders its content locally; no external viewer is used.
    await page.getByRole('button',{name:'View Daily Ops - Government Compliance Reqs 1.docx (Source Document)',exact:true}).click()
    const word=page.getByRole('dialog')
    await word.getByRole('heading',{name:'Government Compliance Requirements',exact:true}).waitFor()
    await word.getByRole('cell',{name:'Attach one file',exact:true}).waitFor()
    assert.equal(await word.getByRole('link',{name:'Untrusted link label',exact:true}).count(),0)
    assert.equal(await word.locator('[role="document"] script,[role="document"] iframe').count(),0)
    await page.screenshot({path:new URL(`word-preview-${width}.png`,artifacts).pathname.replace(/^\/([A-Za-z]:)/,'$1'),fullPage:true,animations:'disabled'})
    const [wordDownload]=await Promise.all([page.waitForEvent('download'),word.getByRole('button',{name:'Download file',exact:true}).click()])
    assert.equal(wordDownload.suggestedFilename(),'Daily Ops - Government Compliance Reqs 1.docx')
    const downloadedWord=await readFile(await wordDownload.path())
    assert.deepEqual(downloadedWord,wordFixture,'Preview must preserve the original Word bytes')
    await word.getByRole('button',{name:'Close',exact:true}).last().click()
    // Change an existing attachment here, without leaving Edit.
    await page.getByRole('button', { name: /^Edit / }).click()
    await edit.getByRole('button',{name:'Change Source Document attachment',exact:true}).click()
    await edit.getByLabel('Source Document attachment',{exact:true}).setInputFiles({name:'replacement.pdf',mimeType:'application/pdf',buffer:previewPdf()})
    await edit.getByRole('button',{name:'Keep current Source Document attachment',exact:true}).click()
    assert.equal(await edit.getByLabel('Source Document attachment',{exact:true}).count(),0)
    await edit.getByRole('button',{name:'Change Source Document attachment',exact:true}).click()
    await edit.getByLabel('Source Document attachment',{exact:true}).setInputFiles({name:'replacement.pdf',mimeType:'application/pdf',buffer:previewPdf()})
    await edit.getByRole('button',{name:'Cancel',exact:true}).click()
    assert.equal(await page.evaluate(()=>window.__gc.calls.filter(c=>c.command==='complianceEvidenceReplace').length),0)
    assert.equal(await page.evaluate(()=>window.__gc.calls.filter(c=>c.command==='complianceSave').length),1)
    await page.getByRole('button', { name: /^Edit / }).click()
    await edit.getByRole('button',{name:'Change Source Document attachment',exact:true}).click()
    await edit.getByLabel('Source Document attachment',{exact:true}).setInputFiles({name:'replacement.pdf',mimeType:'application/pdf',buffer:previewPdf()})
    assert.equal(await edit.getByText('Daily Ops - Government Compliance Reqs 1.docx',{exact:true}).count(),1,'Current filename should appear once')
    if(width===1280){
      const detailsBox=await edit.getByRole('region',{name:'Compliance details',exact:true}).boundingBox(),filesBox=await edit.getByRole('region',{name:'Attachments',exact:true}).boundingBox();
      assert.ok(detailsBox&&filesBox&&detailsBox.x+detailsBox.width<=filesBox.x,'Desktop details and attachments should be side by side')
    }
    const headerBox=await edit.getByRole('heading',{name:'Edit compliance item',exact:true}).boundingBox(),saveBox=await edit.getByRole('button',{name:'Save item',exact:true}).boundingBox();
    assert.ok(headerBox&&saveBox&&headerBox.y>=0&&saveBox.y+saveBox.height<=(page.viewportSize()?.height??1000),'Header and footer must remain visible')
    assert.equal(await edit.evaluate(element=>element.scrollWidth<=element.clientWidth+1),true,'Replacement dialog must not overflow')
    await page.screenshot({path:new URL(`edit-replace-${width}.png`,artifacts).pathname.replace(/^\/([A-Za-z]:)/,'$1'),fullPage:true,animations:'disabled'})
    await page.evaluate(()=>{window.__gc.failReplace=true})
    await edit.getByRole('button',{name:'Save item',exact:true}).click()
    await edit.getByRole('alert').getByText('Replacement rejected. Original file kept.',{exact:true}).waitFor()
    assert.equal(await edit.getByText('Daily Ops - Government Compliance Reqs 1.docx',{exact:true}).count(),1)
    assert.equal(await page.evaluate(()=>window.__gc.notes.length),3)
    await edit.getByRole('button',{name:'Retry unfinished attachments',exact:true}).click()
    await edit.waitFor({state:'hidden'})
    assert.deepEqual(await page.evaluate(()=>({saves:window.__gc.calls.filter(c=>c.command==='complianceSave').length,replaces:window.__gc.calls.filter(c=>c.command==='complianceEvidenceReplace').length,active:window.__gc.evidence.length,retired:window.__gc.retiredEvidence.length,notes:window.__gc.notes.length,oldSaved:window.__gc.notes.some(n=>n.filename==='Daily Ops - Government Compliance Reqs 1.docx')})),{saves:2,replaces:2,active:3,retired:1,notes:4,oldSaved:true})
    await page.getByRole('button', { name: /^Edit / }).click()
    await edit.getByRole('button',{name:'Download replacement.pdf',exact:true}).waitFor()
    await edit.getByRole('button',{name:'Change Source Document attachment',exact:true}).waitFor()
    await edit.getByRole('button',{name:'Cancel',exact:true}).click()
    // The grid displays filenames; clicking is read-only and does not fetch
    // other file bodies. Office/email files offer a download in the preview.
    for(const [name,category] of [['replacement.pdf','Source Document'],['confirmation.eml','Confirmation Email Link'],['receipt.png','Payment Receipt']])await page.getByRole('button',{name:'View '+name+' ('+category+')',exact:true}).waitFor()
    assert.equal(await table.getByRole('button',{name:'Open',exact:true}).count(),0)
    assert.equal(await table.locator('input[type="file"]').count(),0)
    await page.screenshot({path:new URL(`filename-columns-${width}.png`,artifacts).pathname.replace(/^\/([A-Za-z]:)/,'$1'),fullPage:true,animations:'disabled'})
    const initialFileReads=await page.evaluate(()=>window.__gc.calls.filter(c=>c.command==='complianceDownload').length)
    await page.getByRole('button',{name:'View replacement.pdf (Source Document)',exact:true}).click()
    const preview=page.getByRole('dialog')
    await preview.getByTitle('Preview replacement.pdf',{exact:true}).waitFor()
    assert.equal(await page.evaluate(()=>window.__gc.calls.filter(c=>c.command==='complianceDownload').length),initialFileReads+1)
    assert.equal(await preview.locator('input[type="file"]').count(),0)
    assert.equal(await preview.getByRole('button',{name:/Change attachment|Remove|Upload|Add evidence/}).count(),0)
    await preview.getByRole('button',{name:'Close',exact:true}).last().click()
    await page.getByRole('button',{name:'View confirmation.eml (Confirmation Email Link)',exact:true}).click()
    await preview.getByText(/Preview is unavailable for this file type/).waitFor()
    const [columnEmail]=await Promise.all([page.waitForEvent('download'),preview.getByRole('button',{name:'Download file',exact:true}).click()])
    assert.equal(columnEmail.suggestedFilename(),'confirmation.eml')
    await preview.getByRole('button',{name:'Close',exact:true}).last().click()
    assert.equal(await page.evaluate(()=>window.__gc.calls.filter(c=>c.command==='complianceDownload').length),initialFileReads+2)
    await page.getByRole('button',{name:'View receipt.png (Payment Receipt)',exact:true}).click()
    await preview.getByRole('img',{name:'receipt.png',exact:true}).waitFor()
    await page.waitForFunction(()=>{const image=document.querySelector('[role="dialog"] img');return image?.complete&&image.naturalWidth>0})
    await preview.getByRole('button',{name:'Close',exact:true}).last().click()
    // Removing a reference is available in Edit and leaves the stored Note.
    await page.getByRole('button',{name:/^Edit /}).click()
    await edit.getByRole('button',{name:'Remove Payment Receipt attachment',exact:true}).click()
    await edit.getByRole('button',{name:'Save item',exact:true}).click()
    await edit.waitFor({state:'hidden'})
    await page.getByLabel('No Payment Receipt attachment',{exact:true}).waitFor()
    assert.equal(await page.evaluate(()=>window.__gc.notes.length),4)
    // Refresh options by remounting through an employee/admin role switch.
    await page.goto(`${base}?employee=1`)
    await page.getByText("Employee portal", { exact: true }).waitFor()
    assert.equal(await page.evaluate(() => window.__gc.calls.length), 0)
    assert.equal(await page.getByRole("link", { name: "Government Compliance", exact: true }).count(), 0)
    assert.deepEqual(errors, [])
    checks.push(`${width}px: month/detail navigation, layout, retained signed save, Excel download, search, payment cancellation/confirmation, unlock, confirmed deletion, filename cells, read-only PDF/image/Word preview, original Word download, Edit-only upload/removal, combined Edit attachments, staged replacement/cancellation, original preservation and retry, responsive fixed header/footer, email download, confirmed copy, empty month/overview, employee denial`)
    await context.close()
  }
} finally { await browser.close() }
await writeFile(new URL("checks.json", artifacts), JSON.stringify({ syntheticOnly: true, checks }, null, 2))
console.log(`Passed Government Compliance browser checks: ${checks.join("; ")}. No live writes.`)
