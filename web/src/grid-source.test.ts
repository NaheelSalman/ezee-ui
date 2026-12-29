import {test} from 'node:test';
import assert from 'node:assert/strict';
import {GridRequestController} from './grid-source.ts';
import {createGridQuery} from './grid-query.ts';
test('duplicate pending queries coalesce, successful query caches and explicit refresh refetches',async()=>{
 const ctl=new GridRequestController<number>(),q=createGridQuery();let calls=0;
 const provider=async()=>{calls++;return {items:[1],totalCount:1};};
 const a=ctl.load(provider,q),b=ctl.load(provider,q);assert.equal(a,b);
 assert.equal((await a).state,'applied');await b;assert.equal(calls,1);
 await ctl.load(provider,q);assert.equal(calls,1);await ctl.load(provider,q,true);assert.equal(calls,2);
});
test('obsolete responses are ignored even when the provider ignores cancellation',async()=>{
 const ctl=new GridRequestController<number>();const reqs:{signal:AbortSignal;resolve:(r:{items:number[];totalCount:number})=>void}[]=[];
 const provider=(_q:unknown,signal:AbortSignal)=>new Promise<{items:number[];totalCount:number}>(resolve=>reqs.push({signal,resolve}));
 const first=ctl.load(provider,createGridQuery({search:'old'}));await Promise.resolve();
 const second=ctl.load(provider,createGridQuery({search:'new'}));await Promise.resolve();
 assert.equal(reqs[0].signal.aborted,true);
 reqs[1].resolve({items:[2],totalCount:1});await second;
 reqs[0].resolve({items:[1],totalCount:1});assert.deepEqual(await first,{state:'stale'});
 const result=await ctl.load(provider,createGridQuery({search:'new'}));assert.equal(result.state,'applied');if(result.state==='applied')assert.deepEqual(result.page.items,[2]);
});
test('failure is sanitized, retry succeeds and invalid page payload is rejected',async()=>{
 const ctl=new GridRequestController<number>(),q=createGridQuery();let calls=0;
 const provider=async()=>{calls++;if(calls===1)throw new Error('Internal customer data or token');return {items:[1],totalCount:1};};
 assert.deepEqual(await ctl.load(provider,q),{state:'error',message:'Could not load records. Try again.'});
 assert.equal((await ctl.load(provider,q)).state,'applied');
 assert.equal((await ctl.load(async()=>({items:[1,2],totalCount:1}),q)).state,'error');
});
test('reset aborts and fences obsolete source; invalid input rejects before provider',async()=>{
 const ctl=new GridRequestController<number>();let resolve!: (r:{items:number[];totalCount:number})=>void;let token!:AbortSignal;
 const provider=(_q:unknown,signal:AbortSignal)=>new Promise<{items:number[];totalCount:number}>(r=>{token=signal;resolve=r;});
 const p=ctl.load(provider,createGridQuery());await Promise.resolve();ctl.reset();assert.equal(token.aborted,true);resolve({items:[],totalCount:0});assert.equal((await p).state,'stale');
 assert.throws(()=>ctl.load(provider,{...createGridQuery(),pageSize:500}));
});
