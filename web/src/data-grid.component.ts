import {Component, Input, Output, EventEmitter, ChangeDetectionStrategy, ChangeDetectorRef, OnDestroy, OnChanges, SimpleChanges, inject} from '@angular/core';
import {createGridQuery, pageCount, changePage, changeSort, changeSearch, changePageSize, changeFilters, createGridFilter, gridOperators} from './grid-query';
import type {GridQuery, GridKey, GridFilter, GridFilterOperator} from './grid-query';
import {inferColumns,localPage,displayCell} from './grid-local';
import type {GridColumn} from './grid-local';
import {GridRequestController} from './grid-source';
import {EzeeGridExport} from './grid-export.component';
import type {GridExportClient} from './grid-export';
import type {GridSource} from './grid-source';
export type {GridColumn} from './grid-local';
type FilterDraft={operation:GridFilterOperator|'';value:string;secondValue:string};

@Component({
 selector:'ezee-data-grid',
 standalone:true,
 imports:[EzeeGridExport],
 changeDetection:ChangeDetectionStrategy.OnPush,
 template: `
 <section class="grid" [attr.aria-busy]="isBusy">
 <header class="toolbar">
  <div class="search-tools">
   @if(searchFields.length){<label>Search <input type="search" [value]="searchDraft" [disabled]="busy" [attr.title]="'Search: '+searchFields.join(', ')" maxlength="512" (input)="search($event)" placeholder="Search text fields"/></label>}
   @if(filterColumns.length){<button type="button" [attr.aria-expanded]="showFilters" (click)="showFilters=!showFilters">Column filters @if(activeQuery.filters.length){({{activeQuery.filters.length}})}</button>}
  </div>
  @if(exportClient){<ezee-grid-export [client]="exportClient" [query]="activeQuery" [totalCount]="viewTotal" [disabled]="!canExport"></ezee-grid-export>}
  <label>Rows per page <select [value]="activeQuery.pageSize" [disabled]="isBusy" (change)="size($event)">
  @for (n of pageSizes;track n){<option [value]="n">{{n}}</option>}
  </select></label>
 </header>
 @if(displayError){<p class="error" role="alert">{{displayError}} @if(source && data===null){<button type="button" (click)="refresh()">Retry</button>}</p>}
 @if(showFilters&&filterColumns.length){
  <section class="filters" aria-label="Column filters">
   <div class="filter-list">
    @for(column of filterColumns;track column.key){
     <div class="filter-field">
      <label>{{column.header}}
       <select [attr.aria-label]="column.header+' operator'" [value]="draft(column).operation" (change)="setOperator(column,$event)">
        <option value="">No filter</option>
        @for(op of operators(column);track op){<option [value]="op">{{operatorLabel(op)}}</option>}
       </select>
      </label>
      @if(draft(column).operation&&draft(column).operation!=='isNull'&&draft(column).operation!=='isNotNull'){
       @if(column.filterKind==='boolean'){
        <select [attr.aria-label]="column.header+' filter value'" [value]="draft(column).value" (change)="setFilterValue(column,$event,false)"><option value="">Any</option><option value="true">Yes</option><option value="false">No</option></select>
       }@else{
        <input [type]="column.filterKind==='number'?'number':column.filterKind==='date'?'date':'text'" [attr.step]="column.filterKind==='number'?'any':null" [attr.aria-label]="column.header+' filter value'" [value]="draft(column).value" (input)="setFilterValue(column,$event,false)" placeholder="Any"/>
        @if(draft(column).operation==='between'){<input [type]="column.filterKind==='number'?'number':'date'" [attr.step]="column.filterKind==='number'?'any':null" [attr.aria-label]="column.header+' filter end'" [value]="draft(column).secondValue" (input)="setFilterValue(column,$event,true)" placeholder="Range end"/>}
       }
      }
     </div>
    }
   </div>
   @if(filterError){<p class="error" role="alert">{{filterError}}</p>}
   <div class="filter-actions"><button type="button" (click)="clearFilters()" [disabled]="busy">Clear filters</button><button class="apply" type="button" (click)="applyFilters()" [disabled]="busy">Apply filters</button></div>
  </section>
 }
 <div class="table-wrap" role="region" aria-label="Data grid records" tabindex="0">
 <table>
 <thead><tr>
 @if(canSelect){<th scope="col"><span class="sr-only">Selection</span></th>}
 @for (column of viewColumns;track column.key){
 <th scope="col" [attr.aria-sort]="sortLabel(column)">
 @if(column.sortable){<button type="button" (click)="sort(column.key)" [disabled]="isBusy">{{column.header}} @if(activeQuery.sortKey===column.key){<span aria-hidden="true">{{activeQuery.direction==='ascending'?'↑':'↓'}}</span>}</button>}@else { <span>{{column.header}}</span> }
 </th>}
 </tr></thead>
 <tbody>
 @for(row of viewRows;track trackRow(row,$index)){
 <tr>
 @if(canSelect){<td><input type="checkbox" [checked]="selection.includes(selectionKey(row))" [disabled]="isBusy" [attr.aria-label]="'Select row '+selectionKey(row)" (change)="toggle(selectionKey(row))"/></td>}
 @for(column of viewColumns;track column.key){<td>{{display(column.value(row))}}</td>}
 </tr>
 }@empty{<tr><td [attr.colspan]="emptyColspan">{{isBusy?'Loading records…':'No records found'}}</td></tr>}
 </tbody>
 </table>
 </div>
 <footer class="toolbar">
 <span aria-live="polite">{{status}}</span>
 <div class="pager"><button type="button" [disabled]="isBusy||activeQuery.pageIndex===0" (click)="page(activeQuery.pageIndex-1)">Previous</button>
 <button type="button" [disabled]="isBusy||activeQuery.pageIndex+1>=pages" (click)="page(activeQuery.pageIndex+1)">Next</button></div>
 </footer>
 </section>`,
 styles:[`
 :host{display:block;color:var(--cui-text,#182a42);font-family:system-ui,sans-serif}
 .grid{border:1px solid var(--cui-border,#d3dfed);border-radius:10px;background:var(--cui-surface,#fff);overflow:hidden}
 .toolbar{display:flex;gap:12px;align-items:center;justify-content:space-between;padding:12px 16px;flex-wrap:wrap}
 label{display:flex;align-items:center;gap:8px;font-size:14px}
 input,select,button{font:inherit;color:inherit}input[type=search],select,button{min-height:36px;border:1px solid var(--cui-border,#d3dfed);border-radius:6px;background:var(--cui-surface,#fff);padding:6px 10px}
 button{cursor:pointer}button:disabled{opacity:.5;cursor:default}button:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid var(--cui-focus,#2f68f0);outline-offset:2px}
 .search-tools,.pager{display:flex;align-items:center;gap:8px;flex-wrap:wrap}.filters{padding:12px 16px;border-block-start:1px solid var(--cui-border,#d3dfed);background:var(--cui-canvas,#f4f7fb)}.filter-list{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:12px}.filter-field{display:grid;gap:5px;align-content:start}.filter-field label{display:grid;gap:4px;font-size:12px;font-weight:600}.filter-field input{width:100%;border:1px solid var(--cui-border,#d3dfed);border-radius:6px;min-height:34px;padding:5px 8px;background:var(--cui-surface,#fff)}.filter-actions{display:flex;justify-content:flex-end;gap:8px;margin-top:10px}.apply{background:var(--cui-accent,#2457c5);border-color:var(--cui-accent,#2457c5);color:var(--cui-accent-text,#fff)}.table-wrap{overflow:auto}.table-wrap:focus-visible{outline:2px solid var(--cui-focus,#2f68f0);outline-offset:-2px}table{width:100%;border-collapse:collapse;font-size:14px;text-align:start}th,td{padding:10px 16px;border-block-start:1px solid var(--cui-border,#d3dfed);text-align:start;white-space:nowrap}th{background:var(--cui-canvas,#f4f7fb);font-weight:600}th button{border:0;background:transparent;padding:0;font-weight:600}.error{color:var(--cui-danger,#b42318);margin:8px 16px}
 .sr-only{position:absolute;width:1px;height:1px;padding:0;margin:-1px;overflow:hidden;clip:rect(0,0,0,0);white-space:nowrap;border:0}
 `]
})
export class EzeeDataGrid<T> implements OnChanges, OnDestroy {
 /** Complete in-memory dataset. Set this instead of rows for automatic local paging/filtering. */
 @Input() data:readonly T[]|null=null;
 /** Optional schema; defaults to inferred safe scalar fields. */
 @Input() columns:readonly GridColumn<T>[]|null=null;
 @Input() hiddenColumns:readonly string[]=[];
 /** Remote global search requires an approved field list; local defaults to inferred text fields. */
 @Input() globalSearchFields:readonly string[]|null=null;
 /** Controlled remote page. */
 @Input() rows:readonly T[]=[];
 /** Managed remote mode; supply only the provider, or controlled rows/query for greater control. */
 @Input() source:GridSource<T>|null=null;
 @Input() exportClient:GridExportClient|null=null;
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
 private managedQuery:GridQuery=createGridQuery();
 private managedRows:readonly T[]=[];
 private managedTotal=0;
 private managedKeys:readonly GridColumn<T>[]=[];
 private managedBusy=false;
 private managedError='';
 private controlledPending:string|null=null;
 private readonly loader=new GridRequestController<T>();
 private readonly cd=inject(ChangeDetectorRef);
 private searchTimer:ReturnType<typeof setTimeout>|null=null;
 private sequence=0;
 private destroyed=false;
 searchDraft='';
 showFilters=false;
 filterError='';
 private readonly filterDrafts=new Map<string,FilterDraft>();
 private filterSignature='';
 get searchFields():readonly string[]{
  const configured=this.globalSearchFields??(this.data!==null?this.viewColumns.filter(c=>c.searchable===true).map(c=>c.key):this.activeQuery.searchFields);
  return [...new Set(configured)].filter(k=>this.data===null||this.viewColumns.some(c=>c.key===k&&c.filterKind==='text')).slice(0,16);
 }
 get filterColumns():readonly GridColumn<T>[]{return this.data===null&&this.columns===null?[]:this.viewColumns.filter(c=>c.filterKind!==undefined&&this.operators(c).length>0);}
 operators(c:GridColumn<T>):readonly GridFilterOperator[]{if(!c.filterKind)return [];const available=gridOperators[c.filterKind];return c.filterOperators?available.filter(x=>c.filterOperators!.includes(x)):available;}
 draft(c:GridColumn<T>):FilterDraft{return this.filterDrafts.get(c.key)??{operation:this.operators(c).find(op=>op!=='isNull'&&op!=='isNotNull')??'',value:'',secondValue:''};}
 operatorLabel(op:GridFilterOperator):string{return {contains:'Contains',startsWith:'Starts with',equals:'Equals',notEquals:'Not equal',greaterOrEqual:'At least',lessOrEqual:'At most',between:'Between',isNull:'Is empty',isNotNull:'Is not empty'}[op];}
 setOperator(c:GridColumn<T>,event:Event):void{const op=(event.target as HTMLSelectElement).value as GridFilterOperator|'';if(op&&!this.operators(c).includes(op))return;const old=this.draft(c);this.filterDrafts.set(c.key,{operation:op,value:!op||op==='isNull'||op==='isNotNull'?'':old.value,secondValue:op==='between'?old.secondValue:''});}
 setFilterValue(c:GridColumn<T>,event:Event,second:boolean):void{const old=this.draft(c);this.filterDrafts.set(c.key,{...old,[second?'secondValue':'value']:(event.target as HTMLInputElement|HTMLSelectElement).value});}
 applyFilters():void{try{
  const result:GridFilter[]=[];
  for(const c of this.filterColumns){const d=this.draft(c);const operation=d.operation;
   if(!operation)continue;
   if(!this.operators(c).includes(operation))throw new Error('Operator not available.');
   if(operation==='isNull'||operation==='isNotNull'){result.push(createGridFilter({columnKey:c.key,kind:c.filterKind!,operation}));continue;}
   // Both blank means no filter; either half of a range is invalid.
   if(!d.value){if(operation==='between'&&d.secondValue)throw new Error('Range start required.');continue;}
   result.push(createGridFilter({columnKey:c.key,kind:c.filterKind!,operation,value:d.value,...(operation==='between'?{secondValue:d.secondValue}:{})}));
  }
  this.filterError='';this.request(changeFilters(this.activeQuery,result));
 }catch{this.filterError='Check the filter values and ranges.';}}
 clearFilters():void{this.filterDrafts.clear();this.filterError='';this.request(changeFilters(this.activeQuery,[]));}
 private syncFilterDrafts():void{const signature=JSON.stringify(this.activeQuery.filters);if(signature===this.filterSignature)return;this.filterSignature=signature;this.filterDrafts.clear();for(const filter of this.activeQuery.filters)this.filterDrafts.set(filter.columnKey,{operation:filter.operation,value:filter.value??'',secondValue:filter.secondValue??''});}
 viewColumns:readonly GridColumn<T>[]=[];
 viewRows:readonly T[]=[];
 viewTotal=0;
 activeQuery:GridQuery=createGridQuery();
 readonly display=displayCell;
 get isBusy():boolean{return this.busy||(this.source!==null&&this.data===null&&this.managedBusy);}
 get canExport():boolean{return !this.isBusy&&!this.displayError&&this.searchTimer===null&&!this.controlledPending&&this.searchDraft===this.activeQuery.search&&
  (!this.activeQuery.search&&!this.activeQuery.searchFields.length||JSON.stringify(this.activeQuery.searchFields)===JSON.stringify([...this.searchFields].sort()));}
 get displayError():string{return this.error||(this.source!==null&&this.data===null?this.managedError:'');}
 get canSelect():boolean{return this.selectable&&this.rowKey!==null;}
 get emptyColspan():number{return Math.max(1,this.viewColumns.length+(this.canSelect?1:0));}
 ngOnChanges(changes:SimpleChanges):void{
  if(changes['source']||changes['data']||changes['query']&&this.controlledPending===JSON.stringify(createGridQuery(this.query)))this.controlledPending=null;
  if(changes['source']||changes['data']){this.loader.reset();this.sequence++;this.managedRows=[];this.managedKeys=[];this.managedTotal=0;this.managedBusy=false;this.managedError='';this.clearSearchTimer();}
  if(this.data!==null&&changes['query'])this.localQuery=createGridQuery(this.query);
  if(this.data===null&&this.source!==null&&(changes['source']||changes['data']||changes['query']||changes['globalSearchFields'])){
   const allowlistOnly=changes['globalSearchFields']&&!changes['source']&&!changes['data']&&!changes['query'];
   const previous=allowlistOnly?this.managedQuery:this.query;
   const fields=this.globalSearchFields??this.query.searchFields;
   this.clearSearchTimer();
   this.managedQuery=allowlistOnly?changeSearch(previous,fields.length?previous.search:'',fields):createGridQuery({...previous,searchFields:fields});
   if(this.managedQuery.search&&this.managedQuery.searchFields.length===0)this.managedQuery=changeSearch(this.managedQuery,'',[]);
   this.searchDraft=this.managedQuery.search;
   void this.fetchManaged(this.managedQuery);
  }else this.recompute();
 }
 ngOnDestroy():void{this.destroyed=true;this.sequence++;this.clearSearchTimer();this.loader.reset();}
 private clearSearchTimer():void{if(this.searchTimer!==null){clearTimeout(this.searchTimer);this.searchTimer=null;}}
 private recompute():void{
  const managed=this.data===null&&this.source!==null;
  const source=this.data??(managed?this.managedRows:this.rows);
  const hidden=new Set(this.hiddenColumns);
  const inferred=managed?(this.managedKeys.length?this.managedKeys:inferColumns(source)):inferColumns(source);
  this.viewColumns=(this.columns??inferred).filter(c=>!hidden.has(c.key));
  if(this.data!==null){
   const fields=this.searchFields;
   if(JSON.stringify(this.localQuery.searchFields)!==JSON.stringify([...fields].sort()))
    this.localQuery=this.localQuery.search?changeSearch(this.localQuery,fields.length?this.localQuery.search:'',fields):createGridQuery({...this.localQuery,searchFields:fields});
   const result=localPage(this.data,this.viewColumns,this.localQuery);
   this.viewRows=result.items;this.viewTotal=result.totalCount;this.localQuery=result.query;this.activeQuery=result.query;
  }else if(managed){
   this.viewRows=this.managedRows;this.viewTotal=this.managedTotal;this.activeQuery=this.managedQuery;
  }else{
   this.viewRows=this.rows;this.viewTotal=this.totalCount;this.activeQuery=this.query;
  }
  this.syncFilterDrafts();
  if(this.searchTimer===null)this.searchDraft=this.activeQuery.search;
 }
 private async fetchManaged(query:GridQuery,force=false,reconciled=false):Promise<void>{
  const source=this.source;if(!source||this.data!==null||this.destroyed)return;
  const ownSequence=++this.sequence;
  this.managedQuery=query;this.managedBusy=true;this.managedError='';this.managedRows=[];this.recompute();this.cd.markForCheck();
  const result=await this.loader.load(source,query,force);
  if(this.destroyed||ownSequence!==this.sequence||this.source!==source||this.data!==null||result.state==='stale')return;
  if(result.state==='error'){this.managedError=result.message;this.managedBusy=false;this.managedTotal=0;this.recompute();this.cd.markForCheck();return;}
  const pages=pageCount(query,result.page.totalCount);
  if(!reconciled&&query.pageIndex>Math.max(0,pages-1)){await this.fetchManaged(changePage(query,Math.max(0,pages-1)),false,true);return;}
  this.managedRows=result.page.items;this.managedTotal=result.page.totalCount;
  if(!this.managedKeys.length)this.managedKeys=inferColumns(this.managedRows);
  this.managedBusy=false;this.recompute();this.cd.markForCheck();
 }
 refresh():void{if(this.source&&this.data===null)void this.fetchManaged(this.managedQuery,true);}
 get pages():number{return pageCount(this.activeQuery,this.viewTotal);}
 get status():string{return this.isBusy?'Loading…':this.viewTotal===0?'0 records':`Page ${this.activeQuery.pageIndex+1} of ${this.pages} • ${this.viewTotal} records`;}
 trackRow(row:T,index:number):unknown{return this.rowKey?this.rowKey(row):row!==null&&typeof row==='object'?row:index;}
 selectionKey(row:T):GridKey{return this.rowKey!(row);}
 sortLabel(column:GridColumn<T>):'none'|'ascending'|'descending'|null{return !column.sortable?null:this.activeQuery.sortKey===column.key?this.activeQuery.direction:'none';}
 private request(q:GridQuery):void{
  if(q.search&&this.searchFields.length===0){q=changeSearch(q,'',[]);}
  else if(JSON.stringify(q.searchFields)!==JSON.stringify([...this.searchFields].sort()))q=createGridQuery({...q,searchFields:this.searchFields});
  if(this.data!==null){this.localQuery=q;this.recompute();this.queryChange.emit(this.activeQuery);}
  else if(this.source!==null){this.queryChange.emit(q);void this.fetchManaged(q);}
  else {this.controlledPending=JSON.stringify(q)===JSON.stringify(createGridQuery(this.activeQuery))?null:JSON.stringify(q);this.queryChange.emit(q);}
 }
 sort(key:string):void{if(!this.busy)this.request(changeSort(this.activeQuery,key,this.activeQuery.sortKey===key&&this.activeQuery.direction==='ascending'?'descending':'ascending'));}
 page(index:number):void{if(!this.busy&&index>=0&&index<this.pages)this.request(changePage(this.activeQuery,index));}
 size(event:Event):void{if(!this.busy)this.request(changePageSize(this.activeQuery,Number((event.target as HTMLSelectElement).value)));}
 search(event:Event):void{
  if(this.busy)return;
  const value=(event.target as HTMLInputElement).value;
  this.searchDraft=value;this.clearSearchTimer();
  if(this.source!==null&&this.data===null){
   this.searchTimer=setTimeout(()=>{this.searchTimer=null;this.request(changeSearch(this.activeQuery,value,this.searchFields));},250);
  }else this.request(changeSearch(this.activeQuery,value,this.searchFields));
 }
 toggle(key:GridKey):void{if(!this.busy&&this.canSelect)this.selectionChange.emit(this.selection.includes(key)?this.selection.filter(x=>x!==key):[...this.selection,key]);}
}
