import {chromium} from 'playwright';
import assert from 'node:assert/strict';
import {createServer} from 'node:http';
import {readFile,mkdir} from 'node:fs/promises';
import {resolve} from 'node:path';
const root=resolve('dist-demo');
const server=createServer(async(req,res)=>{
 try{
 const path=req.url==='/'?'index.html':req.url==='/app.js'?'app.js':null;
 if(!path){res.writeHead(404).end();return;}
 res.setHeader('Content-Type',path.endsWith('.js')?'text/javascript':'text/html');
 res.end(await readFile(resolve(root,path)));
 }catch(e){res.writeHead(500).end('Failed to read synthetic fixture.');}
});
await new Promise(r=>server.listen(0,'127.0.0.1',r));
const executablePath=process.env.EZEE_CHROMIUM_PATH;
let browser;
const checks=[];
try{
 browser=await chromium.launch({headless:true,...(executablePath?{executablePath,args:['--no-sandbox']}:{})});
 const page=await browser.newPage({viewport:{width:1440,height:1050}});
 const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('http://127.0.0.1:'+server.address().port);
 const grid=page.locator('ezee-data-grid');
 await grid.getByRole('columnheader',{name:'Customer Name'}).waitFor();
 assert.deepEqual(await grid.locator('thead th').allTextContents().then(x=>x.map(y=>y.trim())),['Id','Customer Name','City','Balance','Active']);
 assert.equal(await grid.locator('tbody tr').count(),25);
 assert.equal(await grid.getByText('sample-not-for-display').count(),0);
 checks.push('one-line bind auto-generates 5 columns, 25 rows and ignores obvious secret field');
 await grid.getByRole('combobox').selectOption('10');
 await page.waitForFunction(()=>document.querySelectorAll('tbody tr').length===10);
 await grid.getByRole('button',{name:'Next',exact:true}).click();
 assert.equal(await grid.locator('tbody tr').first().locator('td').first().textContent(),'11');
 checks.push('page size and next-page controls operate without consumer wiring');
 await grid.getByRole('button',{name:'Id',exact:true}).click();
 await grid.getByRole('button',{name:'Id',exact:true}).click();
 assert.equal(await grid.locator('tbody tr').first().locator('td').first().textContent(),'70');
 checks.push('sort operates across complete dataset, not only visible page');
 const filter=grid.getByRole('searchbox');await filter.fill('Target Customer');await filter.press('Tab');
 await grid.getByText('Target Customer',{exact:true}).waitFor();
 assert.equal(await grid.locator('tbody tr').count(),1);
 checks.push('search finds a record outside current page');
 await filter.fill('nothing matches');await filter.press('Tab');
 await grid.getByText('No records found',{exact:true}).waitFor();
 checks.push('empty-result state works');
 await filter.fill('');await filter.press('Tab');await page.getByRole('button',{name:'Clear dataset'}).click();
 await grid.getByText('0 records',{exact:true}).waitFor();await page.getByRole('button',{name:'Refresh dataset'}).click();
 await grid.getByText('Page 1 of 7 • 70 records',{exact:true}).waitFor();
 checks.push('async data and empty/reload transitions preserve useful defaults');
 if(process.env.EZEE_SCREENSHOT){await mkdir(resolve(process.env.EZEE_SCREENSHOT,'..'),{recursive:true});await page.screenshot({path:process.env.EZEE_SCREENSHOT,fullPage:false});}
 await page.getByRole('button',{name:'Customize columns'}).click();
 await grid.getByRole('columnheader',{name:'USD Balance'}).waitFor();
 assert.deepEqual(await grid.locator('thead th').allTextContents().then(x=>x.map(y=>y.trim())),['Selection','Customer ID','Display Name','USD Balance']);
 assert.match((await grid.locator('tbody tr').first().locator('td').last().textContent())??'',/^\$\d+\.\d{2}$/);
 const first=grid.locator('tbody tr').first().getByRole('checkbox');
 await first.check();assert.equal(await first.isChecked(),true);
 await grid.getByRole('button',{name:'Next',exact:true}).click();await grid.getByRole('button',{name:'Previous',exact:true}).click();
 assert.equal(await grid.locator('tbody tr').first().getByRole('checkbox').isChecked(),true);
 checks.push('optional column schema, hidden field, formatter and stable selection work');
 assert.deepEqual(errors,[]);
 for(const c of checks)console.log('PASS '+c);
 console.log(checks.length+' browser checks passed; no page errors');
}finally{if(browser)await browser.close();await new Promise(r=>server.close(r));}
