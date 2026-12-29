import {Component, Input, Output, EventEmitter, ChangeDetectionStrategy} from '@angular/core';
import {createGridQuery, pageCount, changePage, changeSort, changeSearch, changePageSize} from './grid-query';
import type {GridQuery, GridKey} from './grid-query';

export interface GridColumn<T> { readonly key: string; readonly header: string; readonly value: (row:T) => string|number|null|undefined; readonly sortable?: boolean; }

@Component({
 selector:'ezee-data-grid',
 standalone:true,
 changeDetection:ChangeDetectionStrategy.OnPush,
 template: `
 <section class="grid" [attr.aria-busy]="busy">
 <header class="toolbar">
  <label>Filter <input type="search" [value]="query.search" [disabled]="busy" maxlength="512" (change)="search($event)" placeholder="Filter records"/></label>
  <label>Rows per page <select [value]="query.pageSize" [disabled]="busy" (change)="size($event)">
  @for (n of pageSizes;track n){<option [value]="n">{{n}}</option>}
  </select></label>
 </header>
 @if(error){<p class="error" role="alert">{{error}}</p>}
 <div class="table-wrap">
 <table>
 <thead><tr>
 @if(selectable){<th scope="col"><span class="sr-only">Selection</span></th>}
 @for (column of columns;track column.key){
 <th scope="col" [attr.aria-sort]="sortLabel(column)">
 @if(column.sortable){<button type="button" (click)="sort(column.key)" [disabled]="busy">{{column.header}} @if(query.sortKey===column.key){<span aria-hidden="true">{{query.direction==='ascending'?'↑':'↓'}}</span>}</button>}@else { <span>{{column.header}}</span> }
 </th>}
 </tr></thead>
 <tbody>
 @for(row of rows;track rowKey(row)){
 <tr>
 @if(selectable){<td><input type="checkbox" [checked]="selection.includes(rowKey(row))" [disabled]="busy" [attr.aria-label]="'Select row '+rowKey(row)" (change)="toggle(rowKey(row))"/></td>}
 @for(column of columns;track column.key){<td>{{column.value(row) ?? '—'}}</td>}
 </tr>
 }@empty{<tr><td [attr.colspan]="columns.length+(selectable?1:0)">{{busy?'Loading records…':'No records found'}}</td></tr>}
 </tbody>
 </table>
 </div>
 <footer class="toolbar">
 <span aria-live="polite">{{status}}</span>
 <div class="pager"><button type="button" [disabled]="busy||query.pageIndex===0" (click)="page(query.pageIndex-1)">Previous</button>
 <button type="button" [disabled]="busy||query.pageIndex+1>=pages" (click)="page(query.pageIndex+1)">Next</button></div>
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
export class EzeeDataGrid<T> {
 @Input({required:true}) columns: readonly GridColumn<T>[]=[];
 @Input({required:true}) rows: readonly T[]=[];
 @Input({required:true}) rowKey!: (row:T)=>GridKey;
 @Input() query:GridQuery=createGridQuery();
 @Input() totalCount=0;
 @Input() selectable=false;
 @Input() busy=false;
 @Input() error='';
 @Input() selection:readonly GridKey[]=[];
 @Input() pageSizes:readonly number[]=[10,25,50,100,250];
 @Output() queryChange=new EventEmitter<GridQuery>();
 @Output() selectionChange=new EventEmitter<readonly GridKey[]>();
 get pages():number{return pageCount(this.query,this.totalCount);}
 get status():string{return this.busy?'Loading…':this.totalCount===0?'0 records':`Page ${this.query.pageIndex+1} of ${this.pages} • ${this.totalCount} records`;}
 sortLabel(column:GridColumn<T>):'none'|'ascending'|'descending'|null{return !column.sortable?null:this.query.sortKey===column.key?this.query.direction:'none';}
 sort(key:string):void{if(!this.busy)this.queryChange.emit(changeSort(this.query,key,this.query.sortKey===key&&this.query.direction==='ascending'?'descending':'ascending'));}
 page(index:number):void{if(!this.busy&&index>=0&&index<this.pages)this.queryChange.emit(changePage(this.query,index));}
 size(event:Event):void{if(!this.busy)this.queryChange.emit(changePageSize(this.query,Number((event.target as HTMLSelectElement).value)));}
 search(event:Event):void{if(!this.busy)this.queryChange.emit(changeSearch(this.query,(event.target as HTMLInputElement).value));}
 toggle(key:GridKey):void{if(!this.busy&&this.selectable)this.selectionChange.emit(this.selection.includes(key)?this.selection.filter(x=>x!==key):[...this.selection,key]);}
}
