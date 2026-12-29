import {changePage, createGridPage, pageCount} from './grid-query.ts';
import type {GridPage,GridQuery,GridFilter,GridValueKind,GridFilterOperator} from './grid-query.ts';
export type GridCellValue=string|number|boolean|null|undefined;
export interface GridColumn<T> {readonly key:string; readonly header:string; readonly value:(row:T)=>GridCellValue; readonly sortable?:boolean;readonly filterKind?:GridValueKind;readonly searchable?:boolean;readonly filterOperators?:readonly GridFilterOperator[];}
const maxInferredColumns=32, maxSchemaRows=250;
const nonFieldKeys=new Set(['__proto__','constructor','prototype']);
export function columnHeader(key:string):string{
 const words=key.replace(/([A-Z]+)([A-Z][a-z])/g,'$1 $2').replace(/([a-z0-9])([A-Z])/g,'$1 $2').replace(/[_-]+/g,' ').trim();
 return words ? words[0].toUpperCase()+words.slice(1) : key;
}
function privateLike(key:string):boolean{
 const n=key.replace(/[^a-z0-9]/gi,'').toLowerCase();
 return /password|passphrase|secret|accesstoken|refreshtoken|apikey|authorization|privatekey|credential/.test(n)||n==='token'||n==='pwd';
}
function readOwn(row:unknown,key:string):GridCellValue{
 if(typeof row!=='object'||row===null)return undefined;
 const d=Object.getOwnPropertyDescriptor(row,key);
 if(!d||!('value' in d))return undefined;
 const v:unknown=d.value;
 if(v==null||typeof v==='string'||typeof v==='boolean')return v as GridCellValue;
 if(typeof v==='number')return Number.isFinite(v)?v:undefined;
 if(v instanceof Date && Number.isFinite(v.getTime()))return v.toISOString();
 return undefined;
}
/** Infer columns from a bounded sample of authorized DTO rows. This is display convenience, not an access-control boundary. */
export function inferColumns<T>(rows:readonly T[], hidden:readonly string[]=[]):readonly GridColumn<T>[]{
 const excluded=new Set(hidden);
 const keys=new Map<string,GridValueKind|undefined>();
 for(const row of rows.slice(0,maxSchemaRows)){
  if(typeof row!=='object'||row===null)continue;
  for(const key of Object.keys(row)){
   if(keys.size>=maxInferredColumns)break;
   if(!key||key.length>128||excluded.has(key)||nonFieldKeys.has(key)||privateLike(key))continue;
   const d=Object.getOwnPropertyDescriptor(row,key);
   if(d&&'value' in d&&(d.value===null||readOwn(row,key)!==undefined)){
    const v=d.value;
    const kind:GridValueKind|undefined=v===null?undefined:typeof v==='boolean'?'boolean':typeof v==='number'?'number':v instanceof Date?'date':'text';
    if(!keys.has(key))keys.set(key,kind);
    else if(kind!==undefined&&keys.get(key)===undefined)keys.set(key,kind);
    else if(kind!==undefined&&keys.get(key)!==kind)keys.set(key,'text');
   }
  }
  if(keys.size>=maxInferredColumns)break;
 }
 return Array.from(keys,([key,kind])=>({key,header:columnHeader(key),value:(row:T)=>readOwn(row,key),sortable:true,filterKind:kind??'text',searchable:kind==='text'}));
}
export function displayCell(v:GridCellValue):string{return v==null?'—':typeof v==='boolean'?(v?'Yes':'No'):String(v);}
const collator=new Intl.Collator(undefined,{numeric:true,sensitivity:'base'});
function compare(a:GridCellValue,b:GridCellValue,direction:GridQuery['direction']):number{
 if(a==null)return b==null?0:1;
 if(b==null)return -1;
 const c=typeof a==='number'&&typeof b==='number'?a-b:typeof a==='boolean'&&typeof b==='boolean'?Number(a)-Number(b):collator.compare(String(a),String(b));
 return direction==='descending'?-c:c;
}
/** Typed, explicit comparison. Nulls never satisfy non-null value conditions. */
export function matchesFilter(value:GridCellValue,filter:GridFilter):boolean{
 if(filter.operation==='isNull')return value==null;
 if(filter.operation==='isNotNull')return value!=null;
 if(value==null)return false;
 const raw=filter.value!;
 if(filter.kind==='text'){
  const a=String(value).toLocaleLowerCase(),b=raw.toLocaleLowerCase();
  return filter.operation==='contains'?a.includes(b):filter.operation==='startsWith'?a.startsWith(b):filter.operation==='equals'?a===b:filter.operation==='notEquals'?a!==b:false;
 }
 if(filter.kind==='boolean')return typeof value==='boolean'&&value===(raw==='true');
 let a:number|string,b:number|string,c:number|string|undefined;
 if(filter.kind==='number'){
  if(typeof value!=='number'||!Number.isFinite(value))return false;
  a=value;b=Number(raw);c=filter.secondValue===undefined?undefined:Number(filter.secondValue);
 }else{
  if(typeof value!=='string'||!/^\d{4}-\d{2}-\d{2}(?:T|$)/.test(value))return false;
  a=value.slice(0,10);b=raw;c=filter.secondValue;
 }
 switch(filter.operation){
  case 'equals':return a===b;case 'notEquals':return a!==b;case 'greaterOrEqual':return a>=b;case 'lessOrEqual':return a<=b;
  case 'between':return c!==undefined&&a>=b&&a<=c;default:return false;
 }
}
/** Search explicit text fields only, apply typed column filters, then sort/page the complete local dataset. */
export function localPage<T>(data:readonly T[],columns:readonly GridColumn<T>[],query:GridQuery):GridPage<T>{
 const needle=query.search.trim().toLocaleLowerCase();
 const fields=columns.filter(c=>query.searchFields.length?query.searchFields.includes(c.key):c.searchable===true);
 const byKey=new Map(columns.map(c=>[c.key,c]));
 let filtered=Array.from(data).filter(row=>{
  if(needle&&!fields.some(c=>{const v=c.value(row);return typeof v==='string'&&v.toLocaleLowerCase().includes(needle);}))return false;
  return query.filters.every(f=>{const c=byKey.get(f.columnKey);return !!c&&c.filterKind===f.kind&&matchesFilter(c.value(row),f);});
 });
 const sort=columns.find(c=>c.key===query.sortKey&&c.sortable!==false);
 if(sort)filtered=filtered.map((row,index)=>({row,index,value:sort.value(row)}))
  .sort((a,b)=>compare(a.value,b.value,query.direction)||a.index-b.index).map(x=>x.row);
 const pages=pageCount(query,filtered.length);
 const next=changePage(query,Math.min(query.pageIndex,Math.max(0,pages-1)));
 const offset=next.pageIndex*next.pageSize;
 return createGridPage(filtered.slice(offset,offset+next.pageSize),filtered.length,next);
}
