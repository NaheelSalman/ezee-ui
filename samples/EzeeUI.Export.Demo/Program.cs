using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EzeeUI.Export;
using EzeeUI.Export.Demo;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using PdfSharp.Fonts;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.ListenLocalhost(5086));
builder.Services.AddAuthentication("demo").AddScheme<AuthenticationSchemeOptions, DemoAuthentication>("demo", _ => { });
builder.Services.AddAuthorization();
builder.Services.AddEzeeExports<DemoProvider>(x => { x.PdfFontFamily = "Demo Sans"; x.MaxJobs = 24; x.MaxJobsPerOwner = 12; x.MaxRows = 8; });
var font = Environment.GetEnvironmentVariable("EZEE_PDF_FONT") ??
    (OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "arial.ttf") : "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf");
GlobalFontSettings.FontResolver = new DemoFontResolver(font);
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapEzeeExports(p => p.FindFirstValue(ClaimTypes.NameIdentifier));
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
