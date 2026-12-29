using System.Net.Http.Json;
using System.Text.Json;
using EzeeUI.Blazor;
using EzeeUI.Core;

namespace EzeeUI.Blazor.Demo;
public sealed record ExportCustomer(int Id,string Customer,string Note,int Amount);
public sealed class ExportDemoSource(HttpClient http) : IGridDataSource<ExportCustomer>
{
    public async Task<GridPage<ExportCustomer>> QueryAsync(GridQuery query,CancellationToken token)
    {
        var encoded=Uri.EscapeDataString(JsonSerializer.Serialize(query,HttpGridExportClient.WireOptions));
        var result=await http.GetFromJsonAsync<Rows>($"/api/export-demo/rows?query={encoded}",HttpGridExportClient.WireOptions,token)
            ?? throw new InvalidOperationException("Missing demo rows.");
        return new GridPage<ExportCustomer>(result.Items,result.TotalCount,query);
    }
    private sealed record Rows(ExportCustomer[] Items,int TotalCount);
}
