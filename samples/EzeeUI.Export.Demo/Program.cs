using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;
using EzeeUI.Core;
using EzeeUI.Export;
using EzeeUI.Export.Demo;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using PdfSharp.Fonts;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.ListenLocalhost(5086));
builder.Services.AddAuthentication("demo").AddScheme<AuthenticationSchemeOptions, DemoAuthentication>("demo", _ => { });
builder.Services.AddAuthorization();
var maxRowsSetting = Environment.GetEnvironmentVariable("EZEE_EXPORT_DEMO_MAX_ROWS");
var maxRows = 8;
if (maxRowsSetting is not null && (!int.TryParse(maxRowsSetting, out maxRows) || maxRows < 1 || maxRows > 100))
    throw new InvalidOperationException("EZEE_EXPORT_DEMO_MAX_ROWS must be between 1 and 100.");
builder.Services.AddEzeeExports<DemoProvider>(x => { x.PdfFontFamily = "Demo Sans"; x.MaxJobs = 24; x.MaxJobsPerOwner = 12; x.MaxRows = maxRows; });
var font = Environment.GetEnvironmentVariable("EZEE_PDF_FONT") ??
    (OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "arial.ttf") : "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf");
GlobalFontSettings.FontResolver = new DemoFontResolver(font);
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapEzeeExports(p => p.FindFirstValue(ClaimTypes.NameIdentifier));
// This is the sample's read endpoint, not part of the generic export library.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
};
app.MapGet("/api/export-demo/rows", async (HttpContext context, IExportProvider provider) =>
{
    var owner = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (string.IsNullOrWhiteSpace(owner)) return Results.Forbid();
    var raw = context.Request.Query["query"];
    if (raw.Count != 1 || string.IsNullOrEmpty(raw[0]) || raw[0]!.Length > 16_384)
        return Results.BadRequest(new { error = "Missing or oversized grid query." });
    try
    {
        var query = JsonSerializer.Deserialize<GridQuery>(raw[0]!, json);
        if (query is null) return Results.BadRequest(new { error = "Missing grid query." });
        await using var reader = await provider.OpenAsync(owner, query, context.RequestAborted);
        var result = await reader.QueryAsync(query, context.RequestAborted);
        return Results.Ok(new
        {
            items = result.Items.Select(row => new
            {
                id = int.Parse(row.Cells[0], CultureInfo.InvariantCulture),
                customer = row.Cells[1],
                note = row.Cells[2],
                amount = int.Parse(row.Cells[3], CultureInfo.InvariantCulture)
            }),
            totalCount = result.TotalCount
        });
    }
    catch (ExportRejectedException ex) { return Results.BadRequest(new { error = ex.Message }); }
    catch (Exception ex) when (ex is JsonException or ArgumentException) { return Results.BadRequest(new { error = "Invalid grid query." }); }
}).RequireAuthorization();
app.Run();

// Synthetic-only authentication for a loopback-only demonstration. Never use this in a deployed app.
sealed class DemoAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder) :
    AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.Connection.RemoteIpAddress is not { } ip || !IPAddress.IsLoopback(ip) ||
            Request.Headers["X-Demo-Owner"].ToString() is not ("demo-alice" or "demo-bob"))
            return Task.FromResult(AuthenticateResult.Fail("Synthetic demo identity required."));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Request.Headers["X-Demo-Owner"].ToString())], Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
sealed class DemoFontResolver(string path) : IFontResolver
{
    public byte[] GetFont(string faceName) => File.ReadAllBytes(path);
    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new("demo-font");
}
