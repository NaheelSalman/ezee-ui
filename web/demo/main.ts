import '@angular/compiler';
import {Component, provideZonelessChangeDetection, signal} from '@angular/core';
import {bootstrapApplication} from '@angular/platform-browser';
import {EzeeDataGrid,createGridQuery,createHttpGridExporter} from '../dist/fesm2022/ezee-ui-angular.mjs';
import type {GridQuery,GridColumn} from '../dist/types/ezee-ui-angular.d.ts';
interface ExportCustomer{id:number;customer:string;note:string;amount:number;}
interface Customer {id:number;customerName:string;city:string;balance:number;active:boolean;password:string;}
const names=['Salma Khan','Hamza Tariq','Amna Shah','Adeel Noor','Fatima Ali','Omar Khan','Noor Hussain','Mariam Ahmed','Bilal Rizvi','Zainab Malik'];
const cities=['Karachi','Lahore','Dubai','Islamabad','Multan','Doha'];
const seed=():Customer[]=>Array.from({length:70},(_,i)=>({id:i+1,customerName:i===43?'Target Customer':names[i%names.length]+' '+String(i+1).padStart(2,'0'),city:cities[i%cities.length],balance:Math.round((1+(i*7.21)%120)*100)/100,active:i%4!==0,password:'sample-not-for-display'}));
@Component({
 selector:'ezee-demo',
 standalone:true,
 imports:[EzeeDataGrid],
 template:`
 <div class="shell">
 <aside><div class="brand">E<span>zee</span><small>UI</small></div><div class="nav-label">COMPONENTS</div><div class="nav-active">Data grid <span>01</span></div><div class="nav-item">Forms <span>Next</span></div><div class="nav-item">Overlays <span>Next</span></div><footer>MIT LICENSE<br/>Developer preview</footer></aside>
 <main><header class="heading"><div><span class="eyebrow">DATA DISPLAY / GRID</span><h1>Data grid, made Ezee.</h1><p>Bind your data. Everything else is optional.</p></div><span class="tag">DEVELOPMENT PREVIEW</span></header>
 <section class="sample"><span>YOUR ENTIRE TEMPLATE</span><code>{{exportMode() ? exportExample : remote() ? remoteExample : localExample}}</code></section>
 <section class="card"><div class="card-title"><div><h2>Customers</h2><p>{{exportMode() ? 'Real ASP.NET export job API. Excel and PDF with progress.' : remote() ? 'Synthetic HTTP API. Backend paging, search, sort and totals.' : 'Synthetic customer data. Auto-generated columns, search, sort and pagination.'}}</p></div><div class="actions"><button type="button" (click)="customers.set(seedRows())">Refresh dataset</button><button type="button" (click)="customers.set([])">Clear dataset</button><button type="button" (click)="custom.set(!custom()); remote.set(false);exportMode.set(false)">{{custom() ? 'Use defaults' : 'Customize columns'}}</button><button type="button" (click)="remote.set(!remote());custom.set(false);exportMode.set(false)">{{remote() ? 'Local data' : 'Remote data'}}</button><button type='button' (click)="exportMode.set(!exportMode());remote.set(false);custom.set(false)">{{exportMode() ? 'Local grid' : 'Export demo'}}</button>@if(exportMode()){<button type='button' (click)="exportFields.set(exportFields().length?[]:['customer'])">{{exportFields().length?'Disable export search':'Enable export search'}}</button>}</div></div>
 @if(exportMode()){<ezee-data-grid [source]="exportRows" [columns]="exportColumns" [globalSearchFields]="exportFields()" [query]="exportQuery" [pageSizes]="[1,2,5,10,25]" [exportClient]="exportClient"></ezee-data-grid>} @else if(remote()){<ezee-data-grid [source]="loadCustomers" [columns]="remoteColumns" [globalSearchFields]="globalFields"></ezee-data-grid>} @else if(custom()){<ezee-data-grid [data]="customers()" [columns]="customColumns" [hiddenColumns]="['city']" [selectable]="true" [rowKey]="key" [selection]="selected()" (selectionChange)="selected.set($event)"></ezee-data-grid>} @else {<ezee-data-grid [data]="customers()"></ezee-data-grid>}
 <div class="note">Inferred columns • Native table semantics • No caller-written header or row templates</div>
 </section>
 </main></div>`,
})
class Demo {
 customers=signal<Customer[]>([]);
 readonly localExample='<ezee-data-grid [data]="customers"></ezee-data-grid>';
 readonly remoteExample='<ezee-data-grid [source]="loadCustomers" [globalSearchFields]="globalFields" />';
 custom=signal(false);
 remote=signal(false);
 exportMode=signal(false);
 readonly exportExample='<ezee-data-grid [source]="exportRows" [exportClient]="exportClient" />';
 readonly exportFields=signal<readonly string[]>(['customer']);
 readonly exportQuery=createGridQuery({pageSize:2});
 readonly exportClient=createHttpGridExporter('/api/exports');
 readonly exportColumns:readonly GridColumn<ExportCustomer>[]=[
  {key:'id',header:'Id',value:r=>r.id,sortable:true},
  {key:'customer',header:'Customer',value:r=>r.customer,sortable:true,filterKind:'text',filterOperators:['equals','startsWith','contains']},
  {key:'note',header:'Note',value:r=>r.note.length>46?r.note.slice(0,46)+'…':r.note},
  {key:'amount',header:'Amount',value:r=>r.amount,sortable:true,filterKind:'number',filterOperators:['equals','greaterOrEqual','lessOrEqual','between']}
 ];
 exportRows=async(query:GridQuery,signal:AbortSignal)=>{
  const response=await fetch('/api/export-demo/rows?query='+encodeURIComponent(JSON.stringify(query)),{signal});
  if(!response.ok)throw Error('Synthetic backend unavailable.');
  return await response.json() as {items:ExportCustomer[];totalCount:number};
 };
 loadCustomers=async(query:GridQuery,signal:AbortSignal)=>{
  const params=new URLSearchParams({pageIndex:String(query.pageIndex),pageSize:String(query.pageSize),search:query.search,direction:query.direction,sortKey:query.sortKey??'',searchFields:JSON.stringify(query.searchFields),filters:JSON.stringify(query.filters)});
  const result=await fetch('/api/customers?'+params,{signal});
  if(!result.ok)throw new Error('Synthetic provider failed.');
  return await result.json() as {items:Customer[];totalCount:number};
 };
 selected=signal<readonly (string|number)[]>([]);
 key=(customer:Customer)=>customer.id;
 globalFields=['customerName','city'] as const;
 remoteColumns:readonly GridColumn<Customer>[]=[
 {key:'id',header:'Id',value:c=>c.id,sortable:true,filterKind:'number'},
 {key:'customerName',header:'Customer Name',value:c=>c.customerName,sortable:true,filterKind:'text',filterOperators:['startsWith','equals']},
 {key:'city',header:'City',value:c=>c.city,sortable:true,filterKind:'text',filterOperators:['startsWith','equals']},
 {key:'balance',header:'Balance',value:c=>c.balance,sortable:true,filterKind:'number'},
 {key:'active',header:'Active',value:c=>c.active,sortable:true,filterKind:'boolean',filterOperators:['isNull','isNotNull']}
 ];
 customColumns=[
  {key:'id',header:'Customer ID',value:(customer:Customer)=>customer.id,sortable:true},
  {key:'name',header:'Display Name',value:(customer:Customer)=>customer.customerName,sortable:true},
  {key:'city',header:'City',value:(customer:Customer)=>customer.city,sortable:true},
  {key:'amount',header:'USD Balance',value:(customer:Customer)=>'$'+customer.balance.toFixed(2),sortable:false}
 ];
 seedRows=seed;
 constructor(){setTimeout(()=>this.customers.set(seed()),50);}
}
bootstrapApplication(Demo,{providers:[provideZonelessChangeDetection()]}).catch(error=>{console.error(error);});
