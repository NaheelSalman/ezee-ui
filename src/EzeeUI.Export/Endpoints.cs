using System.Security.Claims;
using EzeeUI.Core;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace EzeeUI.Export;

public static class ExportEndpoints
{
    private sealed record WireQuery(int PageIndex = 0, int PageSize = 25, string? SortKey = null, SortDirection Direction = SortDirection.Ascending, string Search = "", string[]? SearchFields = null, GridFilter[]? Filters = null)
    {
        public GridQuery ToQuery() => new(PageIndex, PageSize, SortKey, Direction, Search, SearchFields, Filters);
    }
    private sealed record WireRequest(string Format, string Scope, WireQuery Query, int? FromPage = null, int? ToPage = null);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) } };
    public static IServiceCollection AddEzeeExports<TProvider>(this IServiceCollection services, Action<ExportOptions>? configure = null)
        where TProvider : class, IExportProvider
    {
        var options = new ExportOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddScoped<IExportProvider, TProvider>();
        services.AddSingleton<ExportService>();
        services.AddHostedService(sp => sp.GetRequiredService<ExportService>());
        return services;
    }

    /// <summary>Map one server-owned dataset. supply a stable subject + tenant key from verified claims.</summary>
    public static RouteGroupBuilder MapEzeeExports(this IEndpointRouteBuilder routes, Func<ClaimsPrincipal, string?> ownerKey, string prefix = "/api/exports")
    {
        var group = routes.MapGroup(prefix).RequireAuthorization();
        group.MapPost("", async (HttpContext context, ExportService service) =>
        {
            if (ownerKey(context.User) is not { Length: > 0 } owner) return Results.Forbid();
            try
            {
                // Export query is intentionally small; host should also enforce appropriate request limits.
                var request = await context.Request.ReadFromJsonAsync<WireRequest>(Json, context.RequestAborted);
                if (request?.Query is null) return Results.BadRequest(new { error = "Missing request." });
                var result = service.Start(owner, new ExportRequest(request.Format, request.Scope, request.Query.ToQuery(), request.FromPage, request.ToPage));
                return Results.Accepted(prefix + "/" + result.Id, result);
            }
            catch (ExportRejectedException ex) { return Results.BadRequest(new { error = ex.Message }); }
            catch (Exception ex) when (ex is JsonException or ArgumentException or BadHttpRequestException) { return Results.BadRequest(new { error = "Invalid export request." }); }
        });
        group.MapGet("/{id:guid}", (HttpContext context, ExportService service, Guid id) =>
        {
            if (ownerKey(context.User) is not { Length: > 0 } owner) return Results.Forbid();
            return service.Get(owner, id) is { } result ? Results.Ok(result) : Results.NotFound();
        });
        group.MapDelete("/{id:guid}", (HttpContext context, ExportService service, Guid id) =>
        {
            if (ownerKey(context.User) is not { Length: > 0 } owner) return Results.Forbid();
            return service.Cancel(owner, id) is { } result ? Results.Ok(result) : Results.NotFound();
        });
        group.MapGet("/{id:guid}/download", (HttpContext context, ExportService service, Guid id) =>
        {
            if (ownerKey(context.User) is not { Length: > 0 } owner) return Results.Forbid();
            if (service.Download(owner, id) is not { } file) return Results.NotFound();
            return Results.File(file.Stream, file.Format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf", "export." + file.Format);
        });
        return group;
    }
}
