using EzeeUI.Core;
using EzeeUI.Export;

var query = new GridQuery(pageSize: 3).WithPage(2);
if (query.Offset != 6 || new GridPage<int>([1], 7, query).TotalCount != 7)
    throw new Exception("EzeeUI.Core package failed paging.");
if (typeof(EzeeUI.Blazor.EzeeDataGrid<int>).Assembly.GetName().Name != "EzeeUI.Blazor")
    throw new Exception("EzeeUI.Blazor package unavailable.");
if (new ExportRequest("xlsx", "current", query).Query.PageIndex != 2 || new ExportOptions().MaxRows < 1)
    throw new Exception("EzeeUI.Export package unavailable.");
#if WINDOWS
if (typeof(EzeeUI.Wpf.EzeeDataGrid).Assembly.GetName().Name != "EzeeUI.Wpf")
    throw new Exception("EzeeUI.Wpf package unavailable.");
#endif
Console.WriteLine("Ezee UI package consumption passed.");
