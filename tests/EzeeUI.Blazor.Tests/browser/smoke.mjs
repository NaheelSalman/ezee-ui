import { createRequire } from "node:module";
import { mkdir } from "node:fs/promises";
import path from "node:path";
import assert from "node:assert/strict";

const require = createRequire(import.meta.url);
const { chromium } = require("playwright");
const base = process.env.EZEE_BLAZOR_URL || "http://127.0.0.1:5182";
const screenshots = process.env.EZEE_BLAZOR_SCREENSHOTS || "../../../docs/images";
await mkdir(screenshots,{recursive:true});
const browser=await chromium.launch({headless:true,executablePath:process.env.EZEE_CHROMIUM_PATH||undefined,args:["--no-sandbox","--disable-dev-shm-usage","--no-proxy-server"]});
const page=await browser.newPage({viewport:{width:1440,height:1080},deviceScaleFactor:1});
const errors=[];
page.on("pageerror",err=>errors.push(err.message));
page.on("console",msg=>{if(msg.type()==="error")errors.push(msg.text());});
let checks=0;
async function check(label,fn){await fn();checks++;console.log("PASS "+label);}
async function waitText(locator,text){await locator.filter({hasText:text}).first().waitFor({state:"visible"});}
async function gridReady(label){const g=page.getByRole("table",{name:label,exact:true});await g.waitFor();await g.locator("tbody tr td").first().waitFor();return g;}
async function search(value){const input=page.getByRole("searchbox",{name:"Search"});await input.fill(value);await input.blur();}
async function firstId(grid,id){await grid.locator("tbody tr").first().locator("td").filter({hasText:new RegExp("^"+id+"$")}).waitFor();}
try{
 await page.goto(base,{waitUntil:"domcontentloaded"});
 const grid=await gridReady("Customers");
 await check("one-line local grid auto-generates safe scalar headers",async()=>{
   const headers=await grid.locator("th").allTextContents();
   assert.ok(headers.some(h=>h.includes("Customer Name")));
   assert.ok(!headers.some(h=>h.includes("Password")));
   assert.equal(await grid.locator("tbody tr").count(),25);
   await waitText(page.locator(".ez-grid-status"),"of 100 records");
 });
 await check("page two contains the next 25 rows",async()=>{
   await page.getByRole("button",{name:"Next page"}).click();await firstId(grid,26);
 });
 await check("sort orders all 100 rows, not just visible page",async()=>{
   const sort=grid.getByRole("button",{name:/Net Total/});await sort.click();await sort.click();await firstId(grid,100);
 });
 await check("global local search finds a record outside the initial page",async()=>{
   await search("Customer 091");await firstId(grid,91);await waitText(page.locator(".ez-grid-status"),"of 1 records");
   assert.equal(await grid.locator("tbody tr").count(),1);
 });
 await check("empty search, clear and refresh",async()=>{
   await search("not-present");await waitText(grid.locator("tbody"),"No matching records");
   await search("");await firstId(grid,100);
   await page.getByRole("button",{name:"Clear dataset"}).click();await waitText(grid.locator("tbody"),"No matching records");
   await page.getByTestId("refresh").click();await firstId(grid,100);
 });
 await check("custom formatted columns and selection persist across paging and refresh",async()=>{
   await page.getByRole("button",{name:"Customize columns"}).click();
   const custom=await gridReady("Customized customers");
   await waitText(custom.locator("tbody"),"$38.37");
   await custom.getByRole("checkbox",{name:"Select row 1",exact:true}).check();
   await page.getByRole("button",{name:"Next page"}).click();await firstId(custom,26);
   await page.getByRole("button",{name:"Previous page"}).click();await firstId(custom,1);
   assert.ok(await custom.getByRole("checkbox",{name:"Select row 1",exact:true}).isChecked());
   await page.getByTestId("refresh").click();
   assert.ok(await custom.getByRole("checkbox",{name:"Select row 1",exact:true}).isChecked());
   await page.getByRole("button",{name:"Use automatic columns"}).click();
 });
 const preview=await gridReady("Customers");
 await page.getByRole("combobox",{name:"Rows per page"}).selectOption("10");
 await firstId(preview,1);assert.equal(await preview.locator("tbody tr").count(),10);
 await page.screenshot({path:path.join(screenshots,"ezee-blazor.png"),fullPage:false});
 await check("real asynchronous provider paging and configured remote search",async()=>{
   await page.getByRole("link",{name:/Remote data/}).click();
   const remote=await gridReady("Remote customers");await firstId(remote,1);
   await page.getByRole("button",{name:"Next page"}).click();await firstId(remote,26);
   await search("Customer 100");await firstId(remote,100);
   await search("Customer 077");await firstId(remote,77);
   await search("");await firstId(remote,1);
   await page.getByRole("combobox",{name:"Rows per page"}).selectOption("10");
   await waitText(page.locator(".ez-grid-status"),"Showing 1–10 of 100 records");
   await firstId(remote,1);assert.equal(await remote.locator("tbody tr").count(),10);
   await page.screenshot({path:path.join(screenshots,"ezee-blazor-remote.png"),fullPage:false});
 });
 await check("native form validation and reusable toggle/button",async()=>{
   await page.getByRole("link",{name:/Form controls/}).click();
   await page.getByLabel("Display name").fill("");
   await page.getByRole("button",{name:"Save preferences"}).click();
   await waitText(page.locator(".validation-message"),"required");
   await page.getByLabel("Display name").fill("Verified workspace");
   await page.getByLabel("Region").selectOption("Asia");
   await page.getByLabel("Daily quota").fill("55");
   const toggle=page.getByRole("switch",{name:"Enable notifications"});assert.ok(await toggle.isChecked());await toggle.uncheck();assert.ok(!(await toggle.isChecked()));
   await page.getByRole("button",{name:"Save preferences"}).click();
   await waitText(page.getByRole("status"),"saved locally");
   await page.screenshot({path:path.join(screenshots,"ezee-blazor-forms.png"),fullPage:false});
 });
 assert.deepEqual(errors,[]);
 console.log(checks+" browser checks passed; no page or console errors.");
}finally{await browser.close();}
