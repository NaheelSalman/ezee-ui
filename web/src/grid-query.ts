export type SortDirection = 'ascending' | 'descending';
export interface GridQuery { readonly pageIndex: number; readonly pageSize: number; readonly sortKey?: string; readonly direction: SortDirection; readonly search: string; }
export interface GridPage<T> { readonly items: readonly T[]; readonly totalCount: number; readonly query: GridQuery; }
export type GridKey = string | number;

export function createGridQuery(input: Partial<GridQuery> = {}): GridQuery {
 const q: GridQuery = {pageIndex:0,pageSize:25,direction:'ascending',search:'',...input};
 if (!Number.isInteger(q.pageIndex)||q.pageIndex<0||!Number.isInteger(q.pageSize)||q.pageSize<1||q.pageSize>250||q.pageIndex*q.pageSize>2147483647)
  throw new RangeError('Invalid page index or size.');
 if(q.direction!=='ascending'&&q.direction!=='descending') throw new RangeError('Invalid sort direction.');
 if(q.sortKey!==undefined&&(typeof q.sortKey!=='string'||!q.sortKey.trim()||q.sortKey.length>128)) throw new RangeError('Invalid sort key.');
 if(typeof q.search!=='string'||q.search.length>512) throw new RangeError('Invalid search.');
 return Object.freeze(q);
}
export function changePage(query: GridQuery,pageIndex:number): GridQuery {return createGridQuery({...query,pageIndex});}
export function changeSort(query: GridQuery,sortKey:string,direction:SortDirection): GridQuery {return createGridQuery({...query,sortKey,direction,pageIndex:0});}
export function changeSearch(query: GridQuery,search:string): GridQuery {return createGridQuery({...query,search,pageIndex:0});}
export function changePageSize(query: GridQuery,pageSize:number): GridQuery {return createGridQuery({...query,pageSize,pageIndex:0});}
export function pageCount(query: GridQuery,totalCount:number):number {if(!Number.isInteger(totalCount)||totalCount<0||totalCount>2147483647)throw new RangeError('Invalid total.');return Math.ceil(totalCount/query.pageSize);}
export function createGridPage<T>(items:readonly T[],totalCount:number,query:GridQuery):GridPage<T>{
 pageCount(query,totalCount);
 const bound=Math.min(query.pageSize, Math.max(0,totalCount-query.pageIndex*query.pageSize));
 if(items.length>bound)throw new RangeError('Page exceeds the query or total.');
 return Object.freeze({items:Object.freeze([...items]),totalCount,query});
}
