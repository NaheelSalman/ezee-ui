using System.IO.Compression;
using System.Xml.Linq;
using EzeeUI.Core;
using EzeeUI.Wpf;

static void Check(bool condition,string message)
{
    if(!condition)throw new InvalidOperationException(message);
    Console.WriteLine("PASS "+message);
}
using var http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false}) {BaseAddress=new Uri("http://localhost:5086"),Timeout=TimeSpan.FromSeconds(15)};
http.DefaultRequestHeaders.Add("X-Demo-Owner","demo-alice");
var client=new WpfHttpExportClient(http,new Uri(http.BaseAddress,"/api/exports"));
using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(75));
var token=timeout.Token;
var query=new GridQuery(0,3,"amount",SortDirection.Descending,"Customer",new[] {"customer"},new[] {new GridFilter("amount",GridValueKind.Number,GridFilterOperator.GreaterOrEqual,"30")});
Check(WpfHttpExportClient.SerializeQuery(query).Contains("\"greaterOrEqual\""),"camel-case typed query contract");
try { new WpfHttpExportClient(http,new Uri("http://example.com/api/exports")); throw new ApplicationException("Unsafe endpoint accepted"); }
catch(ArgumentException) { Console.WriteLine("PASS non-loopback HTTP endpoint rejected"); }

async Task<WpfExportStatus> Complete(WpfExportRequest request)
{
    var state=await client.StartAsync(request,token);
    while(!state.IsTerminal){ await Task.Delay(80,token); state=await client.GetStatusAsync(state.Id,token); }
    Check(state.Status=="completed","backend completed "+request.Scope+" "+request.Format);
    return state;
}
var current=await Complete(new WpfExportRequest(WpfExportFormat.Xlsx,WpfExportScope.Current,query));
Check(current.RowsProcessed==3&&current.TotalRows==3,"real current page progress");
using var spreadsheet=new MemoryStream();
await client.DownloadAsync(current.Id,WpfExportFormat.Xlsx,spreadsheet,token);
spreadsheet.Position=0;
using(var zip=new ZipArchive(spreadsheet,ZipArchiveMode.Read,true))
{
    using var sheet=zip.GetEntry("xl/worksheets/sheet1.xml").Open();
    var xml=XDocument.Load(sheet);XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    var ids=xml.Descendants(ns+"row").Skip(1).Select(x=>x.Elements(ns+"c").First().Descendants(ns+"t").First().Value).ToArray();
    Check(ids.SequenceEqual(new[]{"9","8","7"}),"XLSX current page exact ID content");
}
var range=await Complete(new WpfExportRequest(WpfExportFormat.Xlsx,WpfExportScope.PageRange,query,2,3));
Check(range.RowsProcessed==4,"inclusive page range actual rows");
var all=await Complete(new WpfExportRequest(WpfExportFormat.Pdf,WpfExportScope.AllMatching,query));
Check(all.RowsProcessed==7,"all matching PDF actual rows");
using var pdf=new MemoryStream();await client.DownloadAsync(all.Id,WpfExportFormat.Pdf,pdf,token);
Check(pdf.ToArray().Take(4).SequenceEqual(new byte[]{37,80,68,70}),"actual PDF header");
var cancellation=await client.StartAsync(new WpfExportRequest(WpfExportFormat.Xlsx,WpfExportScope.AllMatching,query.WithPageSize(1)),token);
var cancelled=await client.CancelAsync(cancellation.Id,token);
Check(cancelled.Status=="cancelled","actual backend cancellation");
using var otherHttp=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=http.BaseAddress};
otherHttp.DefaultRequestHeaders.Add("X-Demo-Owner","demo-bob");
var other=new WpfHttpExportClient(otherHttp,new Uri(otherHttp.BaseAddress,"/api/exports"));
try { await other.GetStatusAsync(current.Id,token);throw new ApplicationException("Cross-owner job exposed");}
catch(InvalidOperationException){Console.WriteLine("PASS cross-owner status denied");}
