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

// Test-gallery adapter only. Every actual job, subsequent status, cancel, and file is from ASP.NET.
public sealed class FailFirstStatusClient(IGridExportClient inner) : IGridExportClient
{
    private bool _fail=true;
    public Task<GridExportStatus> StartAsync(GridExportRequest request,CancellationToken token)=>inner.StartAsync(request,token);
    public Task<GridExportStatus> StatusAsync(Guid id,CancellationToken token)
    {
        if(_fail){_fail=false;throw new HttpRequestException("Synthetic one-time transport failure.");}
        return inner.StatusAsync(id,token);
    }
    public Task CancelAsync(Guid id,CancellationToken token)=>inner.CancelAsync(id,token);
    public async Task<Stream> DownloadAsync(Guid id,CancellationToken token)
    {
        // A bounded test delay gives the browser time to assert the in-flight download state.
        await Task.Delay(400,token);
        return await inner.DownloadAsync(id,token);
    }
}
