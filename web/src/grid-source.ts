import {createGridPage,createGridQuery} from './grid-query.ts';
import type {GridPage,GridQuery} from './grid-query.ts';

/** A caller-owned authorized provider; the signal is aborted when a newer query replaces the request. */
export type GridSource<T>=(query:GridQuery,signal:AbortSignal)=>PromiseLike<{items:readonly T[];totalCount:number}>;
export type GridLoadResult<T>={state:'applied';page:GridPage<T>}|{state:'stale'}|{state:'error';message:string};

function fingerprint(q:GridQuery):string{return JSON.stringify([q.pageIndex,q.pageSize,q.sortKey??null,q.direction,q.search,q.searchFields,q.filters]);}
/** One bounded query pipeline, independent of Angular or HTTP transport. */
export class GridRequestController<T>{
 private counter=0;
 private abort:AbortController|null=null;
 private pending:{source:GridSource<T>;key:string;promise:Promise<GridLoadResult<T>>}|null=null;
 private cache:{source:GridSource<T>;key:string;page:GridPage<T>}|null=null;
 load(source:GridSource<T>,input:GridQuery,force=false):Promise<GridLoadResult<T>>{
  const query=createGridQuery(input),key=fingerprint(query);
  if(!force&&this.pending?.source===source&&this.pending.key===key)return this.pending.promise;
  if(!force&&!this.pending&&this.cache?.source===source&&this.cache.key===key)return Promise.resolve({state:'applied',page:this.cache.page});
  this.abort?.abort();
  const controller=new AbortController();this.abort=controller;
  const generation=++this.counter;
  const promise=Promise.resolve().then(()=>{if(controller.signal.aborted)throw new Error('Aborted');return source(query,controller.signal);}).then<GridLoadResult<T>>(data=>{
   if(generation!==this.counter||controller.signal.aborted)return {state:'stale'};
   if(!data||!Array.isArray(data.items))throw new Error('Invalid page result.');
   const page=createGridPage(data.items,data.totalCount,query);
   this.cache={source,key,page};
   return {state:'applied',page};
  }).catch<GridLoadResult<T>>(()=>{
   if(generation!==this.counter||controller.signal.aborted)return {state:'stale'};
   this.cache=null;
   return {state:'error',message:'Could not load records. Try again.'};
  }).finally(()=>{if(generation===this.counter){this.pending=null;this.abort=null;}});
  this.pending={source,key,promise};
  return promise;
 }
 reset():void{this.counter++;this.abort?.abort();this.abort=null;this.pending=null;this.cache=null;}
}
