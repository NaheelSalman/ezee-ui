import {chromium} from 'playwright';
import assert from 'node:assert/strict';
import {createServer} from 'node:http';
import {readFile,mkdir} from 'node:fs/promises';
import {resolve} from 'node:path';
import {createGridQuery} from '../src/grid-query.ts';
import {matchesFilter} from '../src/grid-local.ts';
const root=resolve('dist-demo');
const names=['Salma Khan','Hamza Tariq','Amna Shah','Adeel Noor','Fatima Ali','Omar Khan','Noor Hussain','Mariam Ahmed','Bilal Rizvi','Zainab Malik'];
const cities=['Karachi','Lahore','Dubai','Islamabad','Multan','Doha'];
const customers=Array.from({length:70},(_,i)=>({id:i+1,customerName:i===43?'Target Customer':names[i%names.length]+' '+String(i+1).padStart(2,'0'),city:cities[i%cities.length],balance:Math.round((1+(i*7.21)%120)*100)/100,active:i%4!==0}));
const requests=[];let retryCount=0;
async function api(req,res){
 const u=new URL(req.url,'http://127.0.0.1');
 const page=Number(u.searchParams.get('pageIndex')),size=Number(u.searchParams.get('pageSize')),search=u.searchParams.get('search')??'',key=u.searchParams.get('sortKey')??'',direction=u.searchParams.get('direction')??'ascending';
 if(!Number.isInteger(page)||page<0||!Number.isInteger(size)||size<1||size>250||search.length>512||!['','id','customerName','city','balance','active'].includes(key)||!['ascending','descending'].includes(direction)){res.writeHead(400).end();return;}
 const globalAllowed=['customerName','city'];
 const columnTypes={id:'number',customerName:'text',city:'text',balance:'number',active:'boolean'};
 let query;
 try{query=createGridQuery({pageIndex:page,pageSize:size,search,sortKey:key||undefined,direction,searchFields:JSON.parse(u.searchParams.get('searchFields')??'[]'),filters:JSON.parse(u.searchParams.get('filters')??'[]')});
  if(search.trim()&&!query.searchFields.length||query.searchFields.some(f=>!globalAllowed.includes(f))||query.filters.some(f=>columnTypes[f.columnKey]!==f.kind))throw Error('Unauthorized query.');
 }catch{res.writeHead(400).end('Invalid or unauthorized query');return;}
 requests.push({page,size,search,key,direction,searchFields:query.searchFields,filters:query.filters});
 if(search==='slow')await new Promise(r=>setTimeout(r,600));
 if(res.destroyed)return;
 if(search==='retry'&&retryCount++===0){res.writeHead(503).end('Synthetic service error');return;}
 const items=search==='retry'?[{id:71,customerName:'Retry succeeded',city:'Karachi',balance:3,active:true}]:customers.filter(c=>(!search||query.searchFields.some(field=>String(c[field]).toLowerCase().startsWith(search.toLowerCase())))&&query.filters.every(f=>matchesFilter(c[f.columnKey],f)));
 if(key)items.sort((a,b)=>{const first=a[key],last=b[key];const result=typeof first==='number'&&typeof last==='number'?first-last:String(first).localeCompare(String(last));return direction==='descending'?-result:result;});
 res.setHeader('Content-Type','application/json');res.end(JSON.stringify({items:items.slice(page*size,(page+1)*size),totalCount:items.length}));
}
const server=createServer(async(req,res)=>{
 try{
 if(req.url?.startsWith('/api/customers?')){await api(req,res);return;}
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
 await grid.getByText('Page 2 of 7 • 70 records',{exact:true}).waitFor();
 assert.equal(await grid.locator('tbody tr').first().locator('td').first().textContent(),'11');
 checks.push('page size and next-page controls operate without consumer wiring');
 await grid.getByRole('button',{name:'Id',exact:true}).click();
 await grid.locator('th[aria-sort=ascending]').waitFor();
 await grid.getByRole('button',{name:'Id',exact:true}).click();
 await grid.locator('th[aria-sort=descending]').waitFor();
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
 await grid.getByRole('button',{name:'Column filters',exact:true}).click();
 await grid.getByRole('combobox',{name:'Balance operator'}).selectOption('greaterOrEqual');
 await grid.getByRole('spinbutton',{name:'Balance filter value'}).fill('90');
 await grid.getByRole('combobox',{name:'Active filter value'}).selectOption('true');
 await grid.getByRole('button',{name:'Apply filters'}).click();
 await grid.getByRole('button',{name:'Column filters (2)'}).waitFor();
 const localFiltered=await grid.locator('tbody tr').allTextContents();assert.ok(localFiltered.length>0);
 for(const row of await grid.locator('tbody tr').all()){assert.ok(Number(await row.locator('td').nth(3).textContent())>=90);assert.equal(await row.locator('td').nth(4).textContent(),'Yes');}
 checks.push('local typed numeric and boolean filters combine on separate columns');
 if(process.env.EZEE_FILTER_SCREENSHOT){await page.screenshot({path:process.env.EZEE_FILTER_SCREENSHOT,fullPage:false});}
 await grid.getByRole('button',{name:'Clear filters'}).click();
 await grid.getByText('Page 1 of 7 • 70 records',{exact:true}).waitFor();
 await grid.getByRole('button',{name:'Column filters',exact:true}).click();
 if(process.env.EZEE_SCREENSHOT){await mkdir(resolve(process.env.EZEE_SCREENSHOT,'..'),{recursive:true});await page.screenshot({path:process.env.EZEE_SCREENSHOT,fullPage:false});}
 await page.getByRole('button',{name:'Customize columns'}).click();
 await grid.getByRole('columnheader',{name:'USD Balance'}).waitFor();
 assert.deepEqual(await grid.locator('thead th').allTextContents().then(x=>x.map(y=>y.trim())),['Selection','Customer ID','Display Name','USD Balance']);
 assert.match((await grid.locator('tbody tr').first().locator('td').last().textContent())??'',/^\$\d+\.\d{2}$/);
 const first=grid.locator('tbody tr').first().getByRole('checkbox');
 await first.check();assert.equal(await first.isChecked(),true);
 await grid.getByRole('button',{name:'Next',exact:true}).click();await grid.getByText('Page 2 of 3 • 70 records',{exact:true}).waitFor();await grid.getByRole('button',{name:'Previous',exact:true}).click();await grid.getByText('Page 1 of 3 • 70 records',{exact:true}).waitFor();
 await grid.getByRole('checkbox',{name:'Select row 1',exact:true}).waitFor();assert.equal(await grid.getByRole('checkbox',{name:'Select row 1',exact:true}).isChecked(),true);
 checks.push('optional column schema, hidden field, formatter and stable selection work');
 await page.getByRole('button',{name:'Remote data'}).click();
 await grid.getByRole('columnheader',{name:'Customer Name'}).waitFor();
 await grid.getByText('Page 1 of 3 • 70 records',{exact:true}).waitFor();
 assert.equal(requests.length,1);
 await grid.getByRole('button',{name:'Next',exact:true}).click();
 await grid.getByText('Page 2 of 3 • 70 records',{exact:true}).waitFor();
 assert.equal(requests.length,2);
 assert.equal(await grid.locator('tbody tr').first().locator('td').first().textContent(),'26');
 checks.push('managed remote source makes exactly one HTTP request per page and supplies total');
 if(process.env.EZEE_REMOTE_SCREENSHOT){
  await grid.getByRole('combobox').selectOption('10');
  await grid.getByText('Page 1 of 7 • 70 records',{exact:true}).waitFor();
  await page.screenshot({path:process.env.EZEE_REMOTE_SCREENSHOT,fullPage:false});
 }
 const remoteFilter=grid.getByRole('searchbox');
 await remoteFilter.fill('slow');
 await page.waitForFunction(()=>document.querySelector('ezee-data-grid section')?.getAttribute('aria-busy')==='true');
 await remoteFilter.fill('Target Customer');
 await grid.getByText('Target Customer',{exact:true}).waitFor();
 await new Promise(r=>setTimeout(r,700));
 assert.equal(await grid.locator('tbody tr').count(),1);
 assert.equal(await grid.getByText('Target Customer',{exact:true}).count(),1);
 checks.push('remote filter debounced and out-of-order response cannot replace latest result');
 await remoteFilter.fill('retry');
 await grid.getByRole('alert').waitFor();
 await grid.getByRole('button',{name:'Retry',exact:true}).click();
 await grid.getByText('Retry succeeded',{exact:true}).waitFor();
 assert.equal(requests.filter(x=>x.search==='retry').length,2);
 checks.push('remote failure is sanitized and explicit retry recovers');
 await remoteFilter.fill('100');await grid.getByText('No records found',{exact:true}).waitFor();
 const globalRequest=requests.find(x=>x.search==='100');assert.deepEqual(globalRequest.searchFields,['city','customerName']);
 await remoteFilter.fill('');await grid.getByText(/70 records/).waitFor();
 await grid.getByRole('button',{name:'Column filters',exact:true}).click();
 await grid.getByRole('combobox',{name:'Balance operator'}).selectOption('between');
 await grid.getByRole('spinbutton',{name:'Balance filter value'}).fill('50');
 await grid.getByRole('spinbutton',{name:'Balance filter end'}).fill('60');
 await grid.getByRole('button',{name:'Apply filters'}).click();
 await grid.getByRole('button',{name:'Column filters (1)'}).waitFor();
 await page.waitForFunction(()=>document.querySelector('ezee-data-grid section')?.getAttribute('aria-busy')==='false');
 const last=requests.at(-1);assert.deepEqual(last.filters,[{columnKey:'balance',kind:'number',operation:'between',value:'50',secondValue:'60'}]);
 const remoteFiltered=await grid.locator('tbody tr').all();assert.ok(remoteFiltered.length>0);for(const row of remoteFiltered){const v=Number(await row.locator('td').nth(3).textContent());assert.ok(v>=50&&v<=60);}
 checks.push('remote global search allowlist and typed column range are enforced by synthetic API');
 assert.deepEqual(errors,[]);
 for(const c of checks)console.log('PASS '+c);
 console.log(checks.length+' browser checks passed; no page errors');
}finally{if(browser)await browser.close();await new Promise(r=>server.close(r));}
