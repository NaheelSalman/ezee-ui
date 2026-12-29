export type SortDirection='ascending'|'descending';
export type GridValueKind='text'|'number'|'date'|'boolean';
export type GridFilterOperator='contains'|'startsWith'|'equals'|'notEquals'|'greaterOrEqual'|'lessOrEqual'|'between'|'isNull'|'isNotNull';
export interface GridFilter {readonly columnKey:string;readonly kind:GridValueKind;readonly operation:GridFilterOperator;readonly value?:string;readonly secondValue?:string;}
export interface GridQuery { readonly pageIndex:number;readonly pageSize:number;readonly sortKey?:string;readonly direction:SortDirection;readonly search:string;readonly searchFields:readonly string[];readonly filters:readonly GridFilter[]; }
export interface GridPage<T> {readonly items:readonly T[];readonly totalCount:number;readonly query:GridQuery;}
export type GridKey=string|number;
const nullOps:readonly GridFilterOperator[]=['isNull','isNotNull'];
export const gridOperators:Readonly<Record<GridValueKind,readonly GridFilterOperator[]>>={
 text:['contains','startsWith','equals','notEquals',...nullOps],
 number:['equals','notEquals','greaterOrEqual','lessOrEqual','between',...nullOps],
 date:['equals','notEquals','greaterOrEqual','lessOrEqual','between',...nullOps],
 boolean:['equals',...nullOps]
};
function validKey(key:unknown):key is string{return typeof key==='string'&&!!key.trim()&&key.length<=128&&!['__proto__','constructor','prototype'].includes(key);}
function validateValue(kind:GridValueKind,value:unknown):asserts value is string{
 if(typeof value!=='string'||value.length>512)throw new RangeError('Missing or oversized filter value.');
 if(kind==='number'&&(!/^-?\d+(\.\d+)?$/.test(value)||!Number.isFinite(Number(value))))throw new RangeError('Invalid numeric filter.');
 if(kind==='date'){
  if(!/^\d{4}-\d{2}-\d{2}$/.test(value)||value.startsWith('0000'))throw new RangeError('Date filters use yyyy-MM-dd.');
  const parsed=new Date(value+'T00:00:00Z');
  if(Number.isNaN(parsed.valueOf())||parsed.toISOString().slice(0,10)!==value)throw new RangeError('Invalid date.');
 }
 if(kind==='boolean'&&value!=='true'&&value!=='false')throw new RangeError('Boolean filters use true or false.');
}
export function createGridFilter(input:GridFilter):GridFilter{
 if(!validKey(input.columnKey)||!Object.hasOwn(gridOperators,input.kind)||!gridOperators[input.kind].includes(input.operation))throw new RangeError('Invalid field, kind or operator.');
 if(nullOps.includes(input.operation)){
  if(input.value!==undefined||input.secondValue!==undefined)throw new RangeError('Null filters take no values.');
 }else{
  validateValue(input.kind,input.value);
  if(input.operation==='between'){
   validateValue(input.kind,input.secondValue);
   if(input.kind==='number'?Number(input.value)>Number(input.secondValue):input.value>input.secondValue)throw new RangeError('Range start must not exceed range end.');
  }else if(input.secondValue!==undefined)throw new RangeError('Unexpected second value.');
 }
 return Object.freeze({...input});
}
export function createGridQuery(input:Partial<GridQuery>={}):GridQuery{
 const q:GridQuery={pageIndex:0,pageSize:25,direction:'ascending',search:'',searchFields:[],filters:[],...input};
 if(!Number.isInteger(q.pageIndex)||q.pageIndex<0||!Number.isInteger(q.pageSize)||q.pageSize<1||q.pageSize>250||q.pageIndex*q.pageSize>2147483647)throw new RangeError('Invalid page index or size.');
 if(q.direction!=='ascending'&&q.direction!=='descending')throw new RangeError('Invalid sort direction.');
 if(q.sortKey!==undefined&&!validKey(q.sortKey))throw new RangeError('Invalid sort key.');
 if(typeof q.search!=='string'||q.search.length>512)throw new RangeError('Invalid search.');
 if(!Array.isArray(q.searchFields)||q.searchFields.length>16||q.searchFields.some(key=>!validKey(key))||new Set(q.searchFields).size!==q.searchFields.length)throw new RangeError('Invalid search fields.');
 if(!Array.isArray(q.filters)||q.filters.length>32||new Set(q.filters.map(f=>f.columnKey)).size!==q.filters.length)throw new RangeError('Invalid column filters.');
 const searchFields=Object.freeze([...q.searchFields].sort());
 const filters=Object.freeze(q.filters.map(createGridFilter).sort((a,b)=>a.columnKey<b.columnKey?-1:a.columnKey>b.columnKey?1:0));
 return Object.freeze({...q,searchFields,filters});
}
export function changePage(query:GridQuery,pageIndex:number):GridQuery{return createGridQuery({...query,pageIndex});}
export function changeSort(query:GridQuery,sortKey:string,direction:SortDirection):GridQuery{return createGridQuery({...query,sortKey,direction,pageIndex:0});}
export function changeSearch(query:GridQuery,search:string,searchFields:readonly string[]=query.searchFields):GridQuery{return createGridQuery({...query,search,searchFields,pageIndex:0});}
export function changeFilters(query:GridQuery,filters:readonly GridFilter[]):GridQuery{return createGridQuery({...query,filters,pageIndex:0});}
export function changePageSize(query:GridQuery,pageSize:number):GridQuery{return createGridQuery({...query,pageSize,pageIndex:0});}
export function pageCount(query:GridQuery,totalCount:number):number{if(!Number.isInteger(totalCount)||totalCount<0||totalCount>2147483647)throw new RangeError('Invalid total.');return Math.ceil(totalCount/query.pageSize);}
export function createGridPage<T>(items:readonly T[],totalCount:number,query:GridQuery):GridPage<T>{
 pageCount(query,totalCount);const bound=Math.min(query.pageSize,Math.max(0,totalCount-query.pageIndex*query.pageSize));
 if(items.length>bound)throw new RangeError('Page exceeds the query or total.');
 return Object.freeze({items:Object.freeze([...items]),totalCount,query});
}
