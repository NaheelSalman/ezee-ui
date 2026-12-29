using System;
using System.Linq;
using EzeeUI.Core;
int passed=0;
void Check(bool condition,string name){if(!condition)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
void Reject(Action action,string name){try{action();}catch(ArgumentException){Check(true,name);return;}throw new Exception("Expected rejection: "+name);}
var q=new GridQuery(3,25,"Name",SortDirection.Descending,"milk");
Check(q.Offset==75,"zero-based offset");
Check(q.WithSort("Date",SortDirection.Ascending).PageIndex==0,"sort resets page");
Check(q.WithSearch("fruit").PageIndex==0,"search resets page");
Check(q.WithPageSize(50).PageIndex==0,"size resets page");
Check(q.WithPage(2).Direction==SortDirection.Descending,"page retains direction");
var page=new GridPage<int>(Enumerable.Range(75,10),85,q);
Check(page.PageCount==4 && page.CanPrevious && !page.CanNext,"last page bounded");
Check(new GridPage<int>(Array.Empty<int>(),0,new GridQuery()).PageCount==0,"empty results");
Reject(()=>new GridQuery(-1),"negative index");
Reject(()=>new GridQuery(0,251),"oversized page");
Reject(()=>new GridQuery(int.MaxValue,250),"offset overflow");
Reject(()=>new GridPage<int>(Enumerable.Range(0,26),100,new GridQuery()),"out-of-contract page");
Reject(()=>new GridPage<int>(new[]{1,2},1,new GridQuery()),"out-of-contract total");
Check(GridColumnDefaults.ShouldInfer("CustomerName",typeof(string)) && GridColumnDefaults.ShouldInfer("Balance",typeof(decimal?)),"scalar and nullable column types");
Check(!GridColumnDefaults.ShouldInfer("PasswordHash",typeof(string)) && !GridColumnDefaults.ShouldInfer("ApiKey",typeof(string)),"obvious secret names excluded");
Check(!GridColumnDefaults.ShouldInfer("Orders",typeof(object[])) && !GridColumnDefaults.ShouldInfer("Details",typeof(object)),"complex types excluded by default");
Check(GridColumnDefaults.Humanize("HTTPStatusCode")=="HTTP Status Code" && GridColumnDefaults.Humanize("customer_name")=="Customer name","human-readable headers");
Console.WriteLine($"{passed} checks passed.");
