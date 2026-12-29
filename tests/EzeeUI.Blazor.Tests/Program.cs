using EzeeUI.Blazor;
using EzeeUI.Core;
using System.ComponentModel;

int checks = 0;
void Check(bool condition,string message)
{
    if (!condition) throw new Exception(message);
    Console.WriteLine("PASS " + message);
    checks++;
}
var data = Enumerable.Range(1,100).Select(i => new TestRow(i,$"Customer {i:000}",i*1.5m,i%3==0,i%5==0?null:i,"skip",new object(),new DateTime(2026,1,1).AddDays(i-1))).ToArray();
var columns = GridModel<TestRow>.ResolveColumns();
Check(columns.Select(c => c.Key).SequenceEqual(new[]{"Id","CustomerName","NetTotal","Active","Rank","Joined"}),"auto-infer scalar fields; exclude sensitive, complex and Browsable(false)");
Check(columns.Single(c => c.Key=="CustomerName").Header=="Customer Name","humanized header");
Check(columns.Single(c => c.Key=="Active").Text(data[2])=="Yes","boolean display");
Check(!GridModel<TestRow>.ResolveColumns(hiddenColumns:new[]{"nettotal"}).Any(c=>c.Key=="NetTotal"),"case-insensitive hidden fields");
var first=GridModel<TestRow>.LocalPage(data,columns,new GridQuery());
Check(first.Items.Count==25&&first.TotalCount==100&&first.Items[0].Id==1,"initial local page");
var second=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(1,25));
Check(second.Items[0].Id==26&&second.Items[^1].Id==50,"page 2");
var descending=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(0,10,"NetTotal",SortDirection.Descending));
Check(descending.Items[0].Id==100&&descending.Items[^1].Id==91,"sort full dataset before page");
var filtered=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(0,10,null,SortDirection.Ascending,"Customer 091"));
Check(filtered.Items.Count==1&&filtered.Items[0].Id==91&&filtered.TotalCount==1,"search beyond visible page");
var numericSearch=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(0,10,null,SortDirection.Ascending,"1.5"));
Check(numericSearch.TotalCount==0,"global search does not scan numeric values");
var restrictedSearch=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(0,10,null,SortDirection.Ascending,"Customer 091"),["Id"]);
Check(restrictedSearch.TotalCount==0,"global search respects explicit text-field allowlist");
var clamped=GridModel<TestRow>.LocalPage(data.Take(2),columns,new GridQuery(5,10));
Check(clamped.Query.PageIndex==0&&clamped.Items.Count==2,"clamp after dataset shrinks");
var empty=GridModel<TestRow>.LocalPage([],columns,new GridQuery(0,10));
Check(empty.PageCount==0&&empty.Items.Count==0,"empty dataset");
var nullable=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(0,100,"Rank",SortDirection.Descending));
Check(nullable.Items[^1].Rank is null&&nullable.Items[0].Rank==99,"missing values last descending");
var custom=new[]{new GridColumn<TestRow>("name","Name",r=>r.CustomerName),new GridColumn<TestRow>("net","Net",r=>r.NetTotal){Formatter=v=>"$"+v}};
Check(GridModel<TestRow>.ResolveColumns(custom)[1].Text(data[0]).StartsWith("$"),"explicit column formatter");
Check(GridModel<TestRow>.SameQuery(new GridQuery(2,10,"Id"),new GridQuery(2,10,"Id")),"query equality");
Check(!GridModel<TestRow>.SameQuery(new GridQuery(2,10,"Id"),new GridQuery(3,10,"Id")),"query inequality");
try{GridModel<TestRow>.ResolveColumns([custom[0],custom[0]]);throw new Exception("duplicate key accepted");}catch(ArgumentException){checks++;Console.WriteLine("PASS duplicate keys rejected");}
var compound=new GridQuery(0,25,search:"Customer",searchFields:["CustomerName"],filters:[
    new GridFilter("NetTotal",GridValueKind.Number,GridFilterOperator.Between,"30","45"),
    new GridFilter("Active",GridValueKind.Boolean,GridFilterOperator.Equals,"true"),
    new GridFilter("Joined",GridValueKind.Date,GridFilterOperator.GreaterOrEqual,"2026-01-21")
]);
var matches=GridModel<TestRow>.LocalPage(data,columns,compound);
Check(matches.Items.Select(x=>x.Id).SequenceEqual(new[]{21,24,27,30}),"typed number/date/boolean filters AND with text search");
var nulls=GridModel<TestRow>.LocalPage(data,columns,new GridQuery(filters:[new GridFilter("Rank",GridValueKind.Number,GridFilterOperator.IsNull)]));
Check(nulls.TotalCount==20,"typed null filter");
Check(!GridModel<TestRow>.SameQuery(compound,compound.WithFilters([])),"query equality includes typed filters");
Check(!GridModel<TestRow>.SameQuery(compound,compound.WithSearch("Customer",[])),"query equality includes global allowlist fields");
try{GridModel<TestRow>.LocalPage(data,columns,new GridQuery(filters:[new GridFilter("Address",GridValueKind.Text,GridFilterOperator.Contains,"a")]));throw new Exception("Hidden field accepted");}
catch(ArgumentException){checks++;Console.WriteLine("PASS unsupported field rejected");}
Console.WriteLine($"{checks} Blazor model checks passed.");
record TestRow(int Id,string CustomerName,decimal NetTotal,bool Active,int? Rank,string PasswordHash,object Address,DateTime Joined)
{
    [Browsable(false)] public string InternalNote => "hidden";
}
