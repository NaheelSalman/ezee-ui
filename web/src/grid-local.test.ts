import {test} from 'node:test';
import assert from 'node:assert/strict';
import {inferColumns,localPage,columnHeader,displayCell} from './grid-local.ts';
import {createGridQuery} from './grid-query.ts';
test('auto-discovery is sparse, bounded, readable, excludes complex and obvious secret fields',()=>{
 const a=[{customerName:'Ali',net_total:90,details:{company:'A'},password:'secret',active:true},{customerName:'Sara',referenceNo:'A1',net_total:null,active:false}];
 const cols=inferColumns(a);
 assert.deepEqual(cols.map(c=>c.key),['customerName','net_total','active','referenceNo']);
 assert.deepEqual(cols.map(c=>c.header),['Customer Name','Net total','Active','Reference No']);
 assert.equal(cols[3].value(a[0]),undefined);
 assert.equal(displayCell(cols[2].value(a[0])),'Yes');
 assert.deepEqual(inferColumns(a,['net_total']).map(c=>c.key),['customerName','active','referenceNo']);
 assert.equal(columnHeader('HTTPStatusCode'),'HTTP Status Code');
});
test('own getters are never invoked by inference and malformed rows are safe',()=>{
 let called=0;
 const row=Object.create({inherited:'secret'});Object.defineProperty(row,'danger',{enumerable:true,get(){called++;throw Error('getter');}});row.name='Test';row['__proto__']={};
 assert.deepEqual(inferColumns([null,row]).map(c=>c.key),['name']);
 assert.equal(called,0);
});
test('local filtering and sorting affect whole dataset, not visible page',()=>{
 const data=Array.from({length:70},(_,i)=>({id:i+1,name:i===43?'Target':'Customer '+(i+1)}));
 const cols=inferColumns(data);
 let result=localPage(data,cols,createGridQuery({pageSize:10,sortKey:'id',direction:'descending'}));
 assert.equal(result.items[0].id,70);assert.equal(result.totalCount,70);
 result=localPage(data,cols,createGridQuery({pageSize:10,pageIndex:4,search:'target'}));
 assert.equal(result.items[0].id,44);assert.equal(result.totalCount,1);assert.equal(result.query.pageIndex,0);
 assert.equal(data[0].id,1);
});
test('nulls sort last in either direction, sort ties stable, no source mutation',()=>{
 const rows=[{a:3,id:'x'},{a:null,id:'z'},{a:2,id:'y'},{a:3,id:'w'}];
 const result=localPage(rows,inferColumns(rows),createGridQuery({sortKey:'a',direction:'descending'}));
 assert.deepEqual(result.items.map(r=>r.id),['x','w','y','z']);assert.deepEqual(rows.map(r=>r.id),['x','z','y','w']);
});
test('empty dataset is valid, inference cap predictable',()=>{
 assert.deepEqual(inferColumns([]),[]);
 assert.equal(localPage([],[],createGridQuery({pageIndex:8})).query.pageIndex,0);
 assert.equal(inferColumns([Object.fromEntries(Array.from({length:60},(_,i)=>['field'+i,i]))]).length,32);
});

test('global search uses configured text fields only; numeric and boolean fields require typed filters',()=>{
 const rows=[{name:'Match',city:'Karachi',balance:100,active:true},{name:'Other',city:'Match',balance:10,active:false},{name:'Other2',city:'Lahore',balance:100,active:true}];
 const cols=inferColumns(rows);
 assert.equal(localPage(rows,cols,createGridQuery({search:'100'})).totalCount,0);
 assert.equal(localPage(rows,cols,createGridQuery({search:'Match',searchFields:['name']})).totalCount,1);
 assert.equal(localPage(rows,cols,createGridQuery({filters:[{columnKey:'balance',kind:'number',operation:'greaterOrEqual',value:'50'},{columnKey:'active',kind:'boolean',operation:'equals',value:'true'}]})).totalCount,2);
 assert.equal(localPage(rows,cols,createGridQuery({filters:[{columnKey:'balance',kind:'number',operation:'between',value:'5',secondValue:'50'}]})).totalCount,1);
});
