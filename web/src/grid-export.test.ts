import {test} from 'node:test';
import assert from 'node:assert/strict';
import {createGridQuery} from './grid-query.ts';
import {createExportRequest,decodeJob,createHttpGridExporter} from './grid-export.ts';
test('export scope captures immutable search/sort/filter query; page range is one-based inclusive',()=>{
 const q=createGridQuery({pageIndex:2,pageSize:10,search:'Ali',searchFields:['customer'],sortKey:'id',direction:'descending',filters:[{columnKey:'amount',kind:'number',operation:'greaterOrEqual',value:'5'}]});
 for(const scope of ['current','allMatching'] as const){const r=createExportRequest('xlsx',scope,q,45);assert.deepEqual(r.query,q);assert.equal(r.fromPage,undefined);}
 const r=createExportRequest('pdf','pageRange',q,45,2,4);assert.equal(r.fromPage,2);assert.equal(r.toPage,4);assert.deepEqual(r.query.filters,q.filters);
 assert.throws(()=>createExportRequest('pdf','pageRange',q,45,0,2));assert.throws(()=>createExportRequest('pdf','pageRange',q,45,2,6));assert.throws(()=>createExportRequest('pdf','pageRange',q,45,4,2));
});
test('job status validates actual counts and redacts provider errors',()=>{
 assert.deepEqual(decodeJob({id:'abc',status:'running',rowsProcessed:4,totalRows:10,error:null}),{id:'abc',status:'running',rowsProcessed:4,totalRows:10,error:null});
 assert.equal(decodeJob({id:'abc',status:'failed',rowsProcessed:4,totalRows:10,error:'private query error'}).error,'Export failed. Please try again.');
 assert.throws(()=>decodeJob({id:'abc',status:'running',rowsProcessed:20,totalRows:10}));
 assert.throws(()=>decodeJob({id:'../bad',status:'queued',rowsProcessed:0,totalRows:null}));
});
test('HTTP exporter sends exact snapshot and checks status/download paths',async()=>{
 const calls:{url:string;init:RequestInit|undefined}[]=[];
 const fetcher=async(input:RequestInfo|URL,init?:RequestInit)=>{calls.push({url:String(input),init});if(String(input).endsWith('/download'))return new Response(new Blob(['file']));return Response.json({id:'job123',status:'completed',rowsProcessed:2,totalRows:2,error:null});};
 const client=createHttpGridExporter('/api/exports',fetcher as typeof fetch),signal=new AbortController().signal;
 const request=createExportRequest('pdf','pageRange',createGridQuery({pageSize:2}),4,1,2);
 await client.start(request,signal);await client.status('job123',signal);await client.cancel('job123',signal);assert.equal(await (await client.download('job123',signal)).text(),'file');
 assert.deepEqual(JSON.parse(String(calls[0].init?.body)),request);
 assert.deepEqual(calls.map(c=>c.url),['/api/exports','/api/exports/job123','/api/exports/job123','/api/exports/job123/download']);
});
