import { test } from 'node:test';
import assert from 'node:assert/strict';
import {createGridQuery,createGridPage,changePage,changeSearch,changeSort,changePageSize,pageCount} from './grid-query.ts';
const q=createGridQuery({pageIndex:3,pageSize:25,sortKey:'Name',direction:'descending',search:'milk'});
test('query change contracts',()=>{assert.equal(changePage(q,2).direction,'descending');assert.equal(changeSort(q,'Date','ascending').pageIndex,0);assert.equal(changeSearch(q,'fruit').pageIndex,0);assert.equal(changePageSize(q,50).pageIndex,0);});
test('page counts and result bounds',()=>{assert.equal(pageCount(q,85),4);assert.equal(createGridPage([1,2],85,q).items.length,2);assert.equal(pageCount(q,0),0);assert.throws(()=>createGridPage(Array(26).fill(1),200,q));assert.throws(()=>createGridPage([1,2],76,q));});
test('reject invalid or oversized input',()=>{assert.throws(()=>createGridQuery({pageIndex:-1}));assert.throws(()=>createGridQuery({pageSize:251}));assert.throws(()=>createGridQuery({pageIndex:2147483647,pageSize:250}));assert.throws(()=>createGridQuery({search:'x'.repeat(513)}));});

import {createGridFilter,changeFilters} from './grid-query.ts';
test('typed filters and explicit global text fields survive page changes; reject unsafe shapes',()=>{
 const q=createGridQuery({search:'Ali',searchFields:['customerName'],filters:[{columnKey:'balance',kind:'number',operation:'between',value:'10',secondValue:'99'}]});
 assert.deepEqual(changePage(q,2).searchFields,['customerName']);assert.deepEqual(changePage(q,2).filters,q.filters);
 assert.equal(changeFilters(changePage(q,3),[]).pageIndex,0);
 assert.throws(()=>createGridFilter({columnKey:'date',kind:'date',operation:'equals',value:'2025-02-29'}));
 assert.throws(()=>createGridFilter({columnKey:'balance',kind:'number',operation:'between',value:'50',secondValue:'10'}));
 assert.throws(()=>createGridQuery({searchFields:['x','x']}));
});
