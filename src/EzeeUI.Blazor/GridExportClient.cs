using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EzeeUI.Core;

namespace EzeeUI.Blazor;

public sealed record GridExportRequest(string Format,string Scope,GridQuery Query,int? FromPage=null,int? ToPage=null);
public sealed record GridExportStatus(Guid Id,string Status,int RowsProcessed,int? TotalRows,string? Error);
public interface IGridExportClient
{
    Task<GridExportStatus> StartAsync(GridExportRequest request,CancellationToken token);
    Task<GridExportStatus> StatusAsync(Guid id,CancellationToken token);
    Task CancelAsync(Guid id,CancellationToken token);
    Task<Stream> DownloadAsync(Guid id,CancellationToken token);
}

/// <summary>HTTP client for EzeeUI.Export. Configure authenticated HttpClient in the host; don't pass credentials into the component.</summary>
public sealed class HttpGridExportClient(HttpClient http,string endpoint="/api/exports") : IGridExportClient
{
    public static JsonSerializerOptions WireOptions { get; }=new(JsonSerializerDefaults.Web)
    { Converters={new JsonStringEnumConverter(JsonNamingPolicy.CamelCase,false)} };
    public async Task<GridExportStatus> StartAsync(GridExportRequest request,CancellationToken token)
    {
        using var response=await http.PostAsJsonAsync(endpoint,request,WireOptions,token);
        response.EnsureSuccessStatusCode();
        return await ReadStatus(response,token);
    }
    public async Task<GridExportStatus> StatusAsync(Guid id,CancellationToken token)
    {
        using var response=await http.GetAsync($"{endpoint}/{id}",token);
        response.EnsureSuccessStatusCode();
        return await ReadStatus(response,token);
    }
    public async Task CancelAsync(Guid id,CancellationToken token)
    {
        using var response=await http.DeleteAsync($"{endpoint}/{id}",token);
        response.EnsureSuccessStatusCode();
    }
    public async Task<Stream> DownloadAsync(Guid id,CancellationToken token)
    {
        // The browser stream-reference workflow is intended for bounded previews. Protect circuit memory
        // from unbounded files even where the HTTP server omits Content-Length.
        using var response=await http.GetAsync($"{endpoint}/{id}/download",HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        const int maxBytes=64*1024*1024;
        if(response.Content.Headers.ContentLength>maxBytes)throw new InvalidOperationException("Export exceeds the preview download limit.");
        await using var input=await response.Content.ReadAsStreamAsync(token);
        var result=new MemoryStream();
        try
        {
            var buffer=new byte[64*1024];
            int read;
            while((read=await input.ReadAsync(buffer,token))>0)
            {
                if(result.Length+read>maxBytes)throw new InvalidOperationException("Export exceeds the preview download limit.");
                await result.WriteAsync(buffer.AsMemory(0,read),token);
            }
            result.Position=0;
            return result;
        }
        catch { await result.DisposeAsync(); throw; }
    }
    private static async Task<GridExportStatus> ReadStatus(HttpResponseMessage response,CancellationToken token) =>
        await response.Content.ReadFromJsonAsync<GridExportStatus>(WireOptions,token) ?? throw new InvalidOperationException("Missing export status.");
}
