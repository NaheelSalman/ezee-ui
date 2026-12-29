import {createRequire} from "node:module";
import {mkdir,readFile} from "node:fs/promises";
import path from "node:path";
import assert from "node:assert/strict";
const require=createRequire(import.meta.url);
const {chromium}=require("playwright");
const base=process.env.EZEE_BLAZOR_URL||"http://127.0.0.1:5182";
const screenshots=process.env.EZEE_BLAZOR_SCREENSHOTS||"../../../docs/images";
const downloads=process.env.EZEE_BLAZOR_DOWNLOADS||"/tmp/ezee-blazor-downloads";
await mkdir(screenshots,{recursive:true});await mkdir(downloads,{recursive:true});
const browser=await chromium.launch({headless:true,executablePath:process.env.EZEE_CHROMIUM_PATH||undefined,args:["--no-sandbox","--disable-dev-shm-usage","--no-proxy-server"]});
const page=await browser.newPage({viewport:{width:1440,height:1080},deviceScaleFactor:1,acceptDownloads:true});
const errors=[];page.on("pageerror",err=>errors.push(err.message));page.on("console",msg=>{if(msg.type()==="error")errors.push(msg.text());});
async function text(locator,expected){await locator.filter({hasText:expected}).first().waitFor({state:"visible"});}
async function select(label,value){await page.getByLabel(label,{exact:true}).selectOption(value);}
async function fill(label,value){const input=page.getByLabel(label,{exact:true});await input.fill(value);await input.blur();}
async function status(expected){await text(page.locator(".ez-grid-status"),expected);}
async function firstId(id){await page.locator("tbody tr").first().locator("td").filter({hasText:new RegExp("^"+id+"$")}).waitFor();}
async function scope(name){await page.getByRole("radio",{name,exact:true}).check();}
async function generate(name,file){
  await page.getByRole("button",{name:"Generate export"}).click();
  await text(page.getByRole("status"),"Export ready");
  const download=page.waitForEvent("download");
  await page.getByRole("button",{name}).click();
  const item=await download;
  await item.saveAs(path.join(downloads,file));
  assert.ok((await readFile(path.join(downloads,file))).length>100);
}
try{
 await page.goto(base);await status("of 100 records");
 await page.getByRole("button",{name:"Filters (0)"}).click();
 await select("City filter","Equals");await fill("City value","Toronto");
 await select("Customer Id filter","Between");await fill("Customer Id value","20");await fill("Customer Id end value","28");
 await select("Joined filter","Between");await fill("Joined value","2026-01-20");await fill("Joined end value","2026-01-28");
 await select("Active filter","Equals");await select("Active value","false");
 await page.getByRole("button",{name:"Apply filters"}).click();await status("of 1 records");await firstId(20);
 await page.screenshot({path:path.join(screenshots,"ezee-blazor-typed-filters.png"),fullPage:true});
 await fill("Customer Id end value","1");await page.getByRole("button",{name:"Apply filters"}).click();await text(page.getByRole("alert"),"Check your filter values");
 await page.getByRole("button",{name:"Clear all filters"}).click();await status("of 100 records");
 console.log("PASS independent local text/number range/date range/boolean filters, validation, clear");
 await page.getByRole("link",{name:/Remote data/}).click();await status("of 100 records");
 await page.getByRole("button",{name:"Filters (0)"}).click();
 await select("Customer Id filter","Between");await fill("Customer Id value","90");await fill("Customer Id end value","100");
 await select("Active filter","Equals");await select("Active value","false");
 await page.getByRole("button",{name:"Apply filters"}).click();await status("of 3 records");await firstId(92);
 console.log("PASS typed remote provider query");
 await page.getByRole("link",{name:/Backend exports/}).click();await status("of 9 records");
 await page.getByRole("button",{name:"Filters (0)"}).click();
 await select("Amount filter","GreaterOrEqual");await fill("Amount value","30");
 await page.getByRole("button",{name:"Apply filters"}).click();await status("of 7 records");await firstId(3);
 await page.getByRole("button",{name:"Filters (1)"}).click();
 await page.getByRole("button",{name:"Next page"}).click();await firstId(6);await status("Showing 4–6 of 7 records");
 await page.getByRole("button",{name:"Export",exact:true}).click();
 await page.screenshot({path:path.join(screenshots,"ezee-blazor-export-options.png"),fullPage:false});
 await generate("Download Excel","current.xlsx");
 await scope("All matching records");await generate("Download Excel","all.xlsx");
 await scope("Page range");await fill("From page","2");await fill("Through page","3");
 await generate("Download Excel","range.xlsx");
 await page.screenshot({path:path.join(screenshots,"ezee-blazor-export-completed.png"),fullPage:false});
 console.log("PASS ASP.NET current/all/range XLSX downloads");
 await page.getByRole("button",{name:"Close export"}).click();
 await page.getByRole("button",{name:"Filters (1)"}).click();
 await page.getByRole("button",{name:"Clear all filters"}).click();await status("of 9 records");
 await page.getByRole("button",{name:"Filters (0)"}).click();
 await page.getByRole("button",{name:"Export",exact:true}).click();
 await scope("PDF report");await scope("All matching records");
 await generate("Download PDF","all.pdf");
 console.log("PASS ASP.NET PDF export");
 await page.getByRole("button",{name:"Close export"}).click();
 await page.getByRole("combobox",{name:"Rows per page"}).selectOption("1");await status("Showing 1–1 of 9 records");
 await page.getByRole("button",{name:"Export",exact:true}).click();await scope("Excel (.xlsx)");await scope("All matching records");
 await page.getByRole("button",{name:"Generate export"}).click();
 await page.getByRole("button",{name:"Cancel export"}).waitFor();
 await page.locator("progress[value][max=\"9\"]").waitFor();
 await page.screenshot({path:path.join(screenshots,"ezee-blazor-export-progress.png"),fullPage:false});
 await text(page.getByRole("status"),"Export ready");
 await page.getByRole("button",{name:"Generate export"}).click();
 await page.getByRole("button",{name:"Cancel export"}).click();
 await text(page.getByRole("status"),"Export cancelled");
 console.log("PASS actual backend progress and cancellation");
 await page.goto(base+"/exports?failStatusOnce=true");await status("of 9 records");
 await page.getByRole("button",{name:"Export",exact:true}).click();await scope("All matching records");
 await page.getByRole("button",{name:"Generate export"}).click();
 await text(page.getByRole("alert"),"Status connection lost");
 assert.equal(await page.getByRole("button",{name:"Generate export"}).count(),0);
 await page.getByRole("button",{name:"Retry status"}).click();
 await text(page.getByRole("status"),"Export ready");
 const retry=page.waitForEvent("download");await page.getByRole("button",{name:"Download Excel"}).click();
 await page.getByRole("button",{name:"Downloading…"}).waitFor();
 assert.ok(await page.getByRole("button",{name:"Generate export"}).isDisabled());
 const recovered=await retry;await recovered.saveAs(path.join(downloads,"recovered.xlsx"));
 console.log("PASS transient status loss retains job; retry downloads real completed artifact without a second submission");
 assert.deepEqual(errors,[]);
 console.log("All Blazor typed-filter + backend browser checks passed; no page or console errors.");
}finally{await browser.close();}
