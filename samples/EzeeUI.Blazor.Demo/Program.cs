using EzeeUI.Blazor.Demo.Components;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// Synthetic loopback demo only: no external credentials or configurable URL.
builder.Services.AddHttpClient("export-demo",client =>
{
    client.BaseAddress=new Uri("http://127.0.0.1:5086");
    client.DefaultRequestHeaders.Add("X-Demo-Owner","demo-alice");
});
var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
