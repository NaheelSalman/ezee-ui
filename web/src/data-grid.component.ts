import {Component, Input, Output, EventEmitter, ChangeDetectionStrategy, OnChanges, SimpleChanges} from '@angular/core';
import {createGridQuery, pageCount, changePage, changeSort, changeSearch, changePageSize} from './grid-query';
import type {GridQuery, GridKey} from './grid-query';
import {inferColumns,localPage,displayCell} from './grid-local';
import type {GridColumn} from './grid-local';
export type {GridColumn} from './grid-local';

@Component({
 selector:'ezee-data-grid',
 standalone:true,
 changeDetection:ChangeDetectionStrategy.OnPush,
 template: `
 <section class="grid" [attr.aria-busy]="busy">
 <header class="toolbar">
  <label>Filter <input type="search" [value]="activeQuery.search" [disabled]="busy" maxlength="512" (change)="search($event)" placeholder="Filter records"/></label>
  <label>Rows per page <select [value]="activeQuery.pageSize" [disabled]="busy" (change)="size($event)">
  @for (n of pageSizes;track n){<option [value]="n">{{n}}</option>}
  </select></label>
 </header>
 @if(error){<p class="error" role="alert">{{error}}</p>}
 <div class="table-wrap">
 <table>
 <thead><tr>
 @if(canSelect){<th scope="col"><span class="sr-only">Selection</span></th>}
 @for (column of viewColumns;track column.key){
 <th scope="col" [attr.aria-sort]="sortLabel(column)">
 @if(column.sortable){<button type="button" (click)="sort(column.key)" [disabled]="busy">{{column.header}} @if(activeQuery.sortKey===column.key){<span aria-hidden="true">{{activeQuery.direction==='ascending'?'↑':'↓'}}</span>}</button>}@else { <span>{{column.header}}</span> }
 </th>}
 </tr></thead>
 <tbody>
 @for(row of viewRows;track trackRow(row,$index)){
 <tr>
 @if(canSelect){<td><input type="checkbox" [checked]="selection.includes(selectionKey(row))" [disabled]="busy" [attr.aria-label]="'Select row '+selectionKey(row)" (change)="toggle(selectionKey(row))"/></td>}
 @for(column of viewColumns;track column.key){<td>{{display(column.value(row))}}</td>}
 </tr>
 }@empty{<tr><td [attr.colspan]="emptyColspan">{{busy?'Loading records…':'No records found'}}</td></tr>}
 </tbody>
 </table>
 </div>
 <footer class="toolbar">
 <span aria-live="polite">{{status}}</span>
 <div class="pager"><button type="button" [disabled]="busy||activeQuery.pageIndex===0" (click)="page(activeQuery.pageIndex-1)">Previous</button>
 <button type="button" [disabled]="busy||activeQuery.pageIndex+1>=pages" (click)="page(activeQuery.pageIndex+1)">Next</button></div>
 </footer>
 </section>`,
 styles:[`
 :host{display:block;color:var(--cui-text,#182a42);font-family:system-ui,sans-serif}
 .grid{border:1px solid var(--cui-border,#d3dfed);border-radius:10px;background:var(--cui-surface,#fff);overflow:hidden}
 .toolbar{display:flex;gap:12px;align-items:center;justify-content:space-between;padding:12px 16px;flex-wrap:wrap}
 label{display:flex;align-items:center;gap:8px;font-size:14px}
 input,select,button{font:inherit;color:inherit}input[type=search],select,button{min-height:36px;border:1px solid var(--cui-border,#d3dfed);border-radius:6px;background:var(--cui-surface,#fff);padding:6px 10px}
 button{cursor:pointer}button:disabled{opacity:.5;cursor:default}button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--cui-focus,#2f68f0);outline-offset:2px}
 .pager{display:flex;gap:8px}.table-wrap{overflow:auto}table{width:100%;border-collapse:collapse;font-size:14px;text-align:start}th,td{padding:10px 16px;border-block-start:1px solid var(--cui-border,#d3dfed);text-align:start;white-space:nowrap}th{background:var(--cui-canvas,#f4f7fb);font-weight:600}th button{border:0;background:transparent;padding:0;font-weight:600}.error{color:var(--cui-danger,#b42318);margin:8px 16px}
 .sr-only{position:absolute;width:1px;height:1px;padding:0;margin:-1px;overflow:hidden;clip:rect(0,0,0,0);white-space:nowrap;border:0}
 `]
})
export class EzeeDataGrid<T> implements OnChanges {
 /** Complete in-memory dataset. Set this instead of rows for automatic local paging/filtering. */
 @Input() data:readonly T[]|null=null;
 /** Optional schema; defaults to inferred safe scalar fields. */
 @Input() columns:readonly GridColumn<T>[]|null=null;
 @Input() hiddenColumns:readonly string[]=[];
 /** Controlled remote page. */
 @Input() rows:readonly T[]=[];
 @Input() rowKey:((row:T)=>GridKey)|null=null;
 @Input() query:GridQuery=createGridQuery();
 @Input() totalCount=0;
 @Input() selectable=false;
 @Input() busy=false;
 @Input() error='';
 @Input() selection:readonly GridKey[]=[];
 @Input() pageSizes:readonly number[]=[10,25,50,100,250];
 @Output() queryChange=new EventEmitter<GridQuery>();
 @Output() selectionChange=new EventEmitter<readonly GridKey[]>();
 private localQuery:GridQuery=createGridQuery();
 viewColumns:readonly GridColumn<T>[]=[];
 viewRows:readonly T[]=[];
 viewTotal=0;
 activeQuery:GridQuery=createGridQuery();
 readonly display=displayCell;
 get canSelect():boolean{return this.selectable&&this.rowKey!==null;}
 get emptyColspan():number{return Math.max(1,this.viewColumns.length+(this.canSelect?1:0));}
 ngOnChanges(changes:SimpleChanges):void{
  if(this.data!==null&&changes['query'])this.localQuery=createGridQuery(this.query);
  this.recompute();
 }
 private recompute():void{
  const source=this.data??this.rows;
  const hidden=new Set(this.hiddenColumns);
  this.viewColumns=this.columns===null?inferColumns(source,this.hiddenColumns):this.columns.filter(c=>!hidden.has(c.key));
  if(this.data!==null){
   const result=localPage(this.data,this.viewColumns,this.localQuery);
   this.viewRows=result.items;this.viewTotal=result.totalCount;this.localQuery=result.query;this.activeQuery=result.query;
  }else{
   this.viewRows=this.rows;this.viewTotal=this.totalCount;this.activeQuery=this.query;
  }
 }
 get pages():number{return pageCount(this.activeQuery,this.viewTotal);}
 get status():string{return this.busy?'Loading…':this.viewTotal===0?'0 records':`Page ${this.activeQuery.pageIndex+1} of ${this.pages} • ${this.viewTotal} records`;}
 trackRow(row:T,index:number):unknown{return this.rowKey?this.rowKey(row):row!==null&&typeof row==='object'?row:index;}
 selectionKey(row:T):GridKey{return this.rowKey!(row);}
 sortLabel(column:GridColumn<T>):'none'|'ascending'|'descending'|null{return !column.sortable?null:this.activeQuery.sortKey===column.key?this.activeQuery.direction:'none';}
 private request(q:GridQuery):void{
  if(this.data!==null){this.localQuery=q;this.recompute();this.queryChange.emit(this.activeQuery);}
  else this.queryChange.emit(q);
 }
 sort(key:string):void{if(!this.busy)this.request(changeSort(this.activeQuery,key,this.activeQuery.sortKey===key&&this.activeQuery.direction==='ascending'?'descending':'ascending'));}
 page(index:number):void{if(!this.busy&&index>=0&&index<this.pages)this.request(changePage(this.activeQuery,index));}
 size(event:Event):void{if(!this.busy)this.request(changePageSize(this.activeQuery,Number((event.target as HTMLSelectElement).value)));}
 search(event:Event):void{if(!this.busy)this.request(changeSearch(this.activeQuery,(event.target as HTMLInputElement).value));}
 toggle(key:GridKey):void{if(!this.busy&&this.canSelect)this.selectionChange.emit(this.selection.includes(key)?this.selection.filter(x=>x!==key):[...this.selection,key]);}
}
