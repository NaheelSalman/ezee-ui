using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using EzeeUI.Core;

namespace EzeeUI.Wpf.Gallery
{
    /// <summary>Local typed-filter demonstration and a separate loopback-only real backend grid/export example.</summary>
    public sealed class ParityWindow : Window
    {
        readonly HttpClient _client;
        readonly TabControl _tabs;
        readonly EzeePagedDataGrid _local, _remote;
        readonly WpfHttpExportClient _export;
        readonly DemoHttpDataSource _demoSource;
        readonly LocalOrder[] _orders;

        public ParityWindow()
        {
            Title = "Ezee UI — typed filters and backend exports"; Width = 1050; Height = 760; MinWidth = 820; MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/EzeeUI.Wpf;component/Themes/Light.xaml") });
            SetResourceReference(BackgroundProperty, "EzeeUI.Canvas"); SetResourceReference(ForegroundProperty, "EzeeUI.Text");
            var root = new DockPanel { Margin = new Thickness(24) };
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
            head.Children.Add(Text("Grid filters & backend export", 26, true));
            head.Children.Add(Text("Native typed forms • exact successful query snapshots • actual server jobs", 13, false));
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
            _tabs = new TabControl();
            _orders = Enumerable.Range(1, 30).Select(i => new LocalOrder("EZ-" + i, i % 2 == 0 ? "Alpha" : "Beta", 10m * i, new DateTime(2026,12,(i%28)+1), i % 3 == 0, i % 4 == 0 ? null : "Reference " + i)).ToArray();
            _local = new EzeePagedDataGrid { ItemsSource = _orders, PageSize = 8, SearchFields = new[] { nameof(LocalOrder.Customer) }, Margin = new Thickness(0,12,0,0) };
            _tabs.Items.Add(new TabItem { Header = "Local typed filters", Content = Panel("Filter text, amounts, dates and switches using a native typed dialog. All active criteria are ANDed before paging.", _local) });
            // Explicit synthetic demo identity scoped to the known loopback backend; never use this header in deployed apps.
            _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri("http://localhost:5086"), Timeout = TimeSpan.FromSeconds(30) };
            _client.DefaultRequestHeaders.Add("X-Demo-Owner", "demo-alice");
            _export = new WpfHttpExportClient(_client, new Uri(_client.BaseAddress, "/api/exports"));
            _demoSource = new DemoHttpDataSource(_client);
            var source = new WpfGridSource<DemoRow>(_demoSource, new[]
            {
                new WpfGridField(nameof(DemoRow.Id), "id", "ID", GridValueKind.Number, true, false),
                new WpfGridField(nameof(DemoRow.Customer), "customer", "Customer", GridValueKind.Text, true, true, new[] { GridFilterOperator.Equals, GridFilterOperator.StartsWith, GridFilterOperator.Contains }),
                new WpfGridField(nameof(DemoRow.Note), "note", "Note", GridValueKind.Text, false, false),
                new WpfGridField(nameof(DemoRow.Amount), "amount", "Amount", GridValueKind.Number, true, false, new[] { GridFilterOperator.Equals, GridFilterOperator.GreaterOrEqual, GridFilterOperator.LessOrEqual, GridFilterOperator.Between })
            });
            _remote = new EzeePagedDataGrid { PageSize = 3, SearchFields = new[] { "customer" }, RemoteSource = source, ExportClient = _export, Margin = new Thickness(0,12,0,0) };
            _remote.NativeGrid.AutoGeneratingColumn += (_, e) =>
            {
                if (e.Column is DataGridTextColumn text)
                {
                    text.ElementStyle = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis) } };
                    text.MaxWidth = e.PropertyName == nameof(DemoRow.Note) ? 360 : 180;
                }
            };
            var remotePanel = Panel("Real ASP.NET loopback sample at localhost:5086. Start samples/EzeeUI.Export.Demo before opening this tab. Customer is the only globally searchable field. Export uses the same server query.", _remote);
            var refresh = new EzeeButton { Content = "Refresh backend", Margin = new Thickness(0,6,0,0), HorizontalAlignment = HorizontalAlignment.Left };
            refresh.Click += (_,__) => _remote.Refresh(); DockPanel.SetDock(refresh,Dock.Top); remotePanel.Children.Insert(1,refresh);
            _tabs.Items.Add(new TabItem { Header = "Remote grid / export", Content = remotePanel });
            _tabs.SelectedIndex = 0; root.Children.Add(_tabs); Content = root;
            Closed += (_, __) => _client.Dispose();
        }

        static TextBlock Text(string value, double size, bool bold)
        {
            var block = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0,0,0,6) };
            block.SetResourceReference(TextBlock.ForegroundProperty, "EzeeUI.Text");
            return block;
        }
        static DockPanel Panel(string caption, EzeePagedDataGrid grid)
        {
            var panel = new DockPanel { Margin = new Thickness(16) };
            var text = Text(caption,13,false); DockPanel.SetDock(text,Dock.Top); panel.Children.Add(text); panel.Children.Add(grid);
            return panel;
        }
        public sealed record LocalOrder(string OrderNumber, string Customer, decimal Amount, DateTime CreatedDate, bool Approved, string Note);
        public sealed record DemoRow(int Id, string Customer, string Note, int Amount);
        public sealed class DemoPayload
        {
            public DemoPayload() { }
            public DemoRow[] Items { get; set; }
            public int TotalCount { get; set; }
        }
        sealed class DemoHttpDataSource(HttpClient client) : IGridDataSource<DemoRow>
        {
            public string LastFailure { get; private set; } = "";
            public async Task<GridPage<DemoRow>> QueryAsync(GridQuery query, CancellationToken token)
            {
                try
                {
                    var uri = "/api/export-demo/rows?query=" + Uri.EscapeDataString(WpfHttpExportClient.SerializeQuery(query));
                    using var response = await client.GetAsync(uri, token);
                    response.EnsureSuccessStatusCode();
                    var payload = JsonSerializer.Deserialize<DemoPayload>(await response.Content.ReadAsStringAsync(token), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    var result = new GridPage<DemoRow>(payload?.Items ?? throw new InvalidOperationException("Missing result."), payload.TotalCount, query);
                    LastFailure = "";
                    return result;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception ex) { LastFailure = ex.GetType().Name + (ex is HttpRequestException http && http.StatusCode.HasValue ? " HTTP " + (int)http.StatusCode.Value : ""); throw; }
            }
        }

        static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException("Parity smoke failed: " + message); }
        static IEnumerable<T> FindControls<T>(DependencyObject root) where T : DependencyObject
        {
            if (root is T match) yield return match;
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                foreach (var child in FindControls<T>(VisualTreeHelper.GetChild(root,i))) yield return child;
        }
        static void Capture(Window window, string fileName)
        {
            var visual = (FrameworkElement)window.Content;
            visual.UpdateLayout();
            var w = (int)Math.Ceiling(visual.ActualWidth); var h = (int)Math.Ceiling(visual.ActualHeight);
            Check(w > 380 && h > 240, "native window visual laid out");
            var image = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); image.Render(visual);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(fileName); encoder.Save(file);
        }

        public async Task RunSmokeAsync(string output)
        {
            Directory.CreateDirectory(output); var exports = Path.Combine(output, "downloads"); Directory.CreateDirectory(exports);
            _tabs.SelectedIndex = 0; UpdateLayout();
            Check(_local.TotalCount == 30, "local initial page");
            // Exercise the actual modal date filter UI, not just the programmatic evaluator.
            var filterDialog = new GridFilterDialog(_local.Fields, Array.Empty<GridFilter>(), this);
            Exception modalError = null;
            _ = Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                try
                {
                    filterDialog.UpdateLayout();
                    var field = FindControls<ComboBox>(filterDialog).First(c => AutomationProperties.GetName(c) == "Column to filter");
                    field.SelectedItem = _local.Fields.First(f => f.Key == nameof(LocalOrder.CreatedDate));
                    var operation = FindControls<ComboBox>(filterDialog).First(c => AutomationProperties.GetName(c) == "Filter operator");
                    operation.SelectedValue = GridFilterOperator.Between;
                    filterDialog.UpdateLayout();
                    var dates = FindControls<DatePicker>(filterDialog).ToArray(); Check(dates.Length == 2, "native date-range editors");
                    dates[0].SelectedDate = new DateTime(2026,12,10); dates[1].SelectedDate = new DateTime(2026,12,22);
                    FindControls<Button>(filterDialog).First(b => b.Content as string == "Add / update filter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    filterDialog.UpdateLayout();
                    Capture(filterDialog, Path.Combine(output,"wpf-typed-filter.png"));
                    FindControls<Button>(filterDialog).First(b => b.Content as string == "Apply filters").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                catch (Exception ex) { modalError = ex; filterDialog.DialogResult = false; }
            }));
            var accepted = filterDialog.ShowDialog();
            if (modalError != null) throw modalError;
            Check(accepted == true && filterDialog.Result.Single().Kind == GridValueKind.Date, "native filter apply");
            _local.ApplyFilters(filterDialog.Result);
            Check(_local.TotalCount == _orders.Count(o=>o.CreatedDate>=new DateTime(2026,12,10)&&o.CreatedDate<=new DateTime(2026,12,22)), "date range filtering");

            var filters = new[]
            {
                new GridFilter(nameof(LocalOrder.Customer), GridValueKind.Text, GridFilterOperator.Equals, "Alpha"),
                new GridFilter(nameof(LocalOrder.Amount), GridValueKind.Number, GridFilterOperator.Between, "40", "240"),
                new GridFilter(nameof(LocalOrder.CreatedDate), GridValueKind.Date, GridFilterOperator.GreaterOrEqual, "2026-12-10"),
                new GridFilter(nameof(LocalOrder.Approved), GridValueKind.Boolean, GridFilterOperator.Equals, "true")
            };
            var expected = _orders.Count(o=>o.Customer=="Alpha"&&o.Amount>=40&&o.Amount<=240&&o.CreatedDate>=new DateTime(2026,12,10)&&o.Approved);
            _local.ApplyFilters(filters);
            Check(expected > 0 && _local.TotalCount == expected && _local.PageIndex == 0 && _local.QuerySnapshot.Filters.Count == 4, "typed AND filters reset page and snapshot");
            _local.ApplyFilters(new[] { new GridFilter(nameof(LocalOrder.Note), GridValueKind.Text, GridFilterOperator.IsNull) });
            Check(_local.TotalCount == _orders.Count(o=>o.Note == null), "null filter");
            _local.ApplyFilters(Array.Empty<GridFilter>());
            _local.SearchText = "300"; Check(_local.TotalCount == 0, "global search excludes numeric fields");
            _local.SearchText = ""; _local.ApplyFilters(filters); Capture(this,Path.Combine(output,"wpf-local-filtered-grid.png"));

            _tabs.SelectedIndex = 1; UpdateLayout();
            // TabControl realizes the new content asynchronously; process Loaded before requesting a remote page.
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            Check(_remote.IsLoaded, "remote tab realized before requesting data");
            _remote.Refresh(); await _remote.PendingQuery;
            Check(_remote.QuerySnapshot != null && _remote.TotalCount == 9 && _remote.VisibleItems.Cast<DemoRow>().Count() == 3,
                $"real HTTP remote page (loaded={_remote.IsLoaded}, count={_remote.TotalCount}, busy={_remote.Busy}, snapshot={_remote.QuerySnapshot != null}, source error={_demoSource.LastFailure})");
            _remote.SearchText = "Customer 1"; _remote.SearchText = "Customer"; await _remote.PendingQuery;
            Check(_remote.QuerySnapshot.Search == "Customer" && _remote.TotalCount == 9 && _remote.QuerySnapshot.SearchFields.SequenceEqual(new[] { "customer" }), "latest remote query and explicit search allowlist");
            _remote.ApplyFilters(new[] { new GridFilter("amount", GridValueKind.Number, GridFilterOperator.GreaterOrEqual, "30") });
            _remote.SortBy("amount", SortDirection.Descending); await _remote.PendingQuery;
            var snapshot = _remote.QuerySnapshot;
            Check(snapshot != null && _remote.TotalCount == 7 && _remote.VisibleItems.Cast<DemoRow>().First().Amount == 90, "remote backend filters and sort");
            Check(snapshot.Filters.Single().ColumnKey == "amount" && snapshot.SortKey == "amount" && snapshot.SearchFields.SequenceEqual(new[] { "customer" }), "exact remote export snapshot");
            try { _remote.ApplyFilters(new[] { new GridFilter("note",GridValueKind.Text,GridFilterOperator.Contains,"Order") }); throw new InvalidOperationException("Unauthorized filter accepted."); }
            catch (ArgumentException) { }
            Capture(this,Path.Combine(output,"wpf-remote-grid.png"));

            Guid completed;
            var current = new GridExportDialog(_export,snapshot,_remote.TotalCount,this); current.Show();
            await current.StartAsync(new WpfExportRequest(WpfExportFormat.Xlsx,WpfExportScope.Current,snapshot));
            Check(current.CurrentStatus?.Status == "completed" && current.CurrentStatus.RowsProcessed == 3 && current.CurrentStatus.TotalRows == 3, "actual current-page export rows");
            current.UpdateLayout(); Capture(current,Path.Combine(output,"wpf-export-completed.png"));
            var xlsx=Path.Combine(exports,"current.xlsx"); await current.DownloadToAsync(xlsx); Check(ReadXlsxIds(xlsx).SequenceEqual(new[] {"9","8","7"}), "XLSX current-page rows match grid"); completed=current.JobId.Value; current.Close();

            var all = new GridExportDialog(_export,snapshot,_remote.TotalCount,this); all.Show();
            await all.StartAsync(new WpfExportRequest(WpfExportFormat.Pdf,WpfExportScope.AllMatching,snapshot));
            Check(all.CurrentStatus?.Status=="completed"&&all.CurrentStatus.RowsProcessed==7,"actual all-matching PDF rows");
            var pdf=Path.Combine(exports,"matching.pdf"); await all.DownloadToAsync(pdf);
            Check(File.ReadAllBytes(pdf).Take(4).SequenceEqual(new byte[] { 37,80,68,70 })&&new FileInfo(pdf).Length>200,"real PDF artifact"); all.Close();

            var range = new GridExportDialog(_export,snapshot,_remote.TotalCount,this); range.Show();
            await range.StartAsync(new WpfExportRequest(WpfExportFormat.Xlsx,WpfExportScope.PageRange,snapshot,2,3));
            Check(range.CurrentStatus?.Status=="completed"&&range.CurrentStatus.RowsProcessed==4,"inclusive range actual rows");
            var rangeFile=Path.Combine(exports,"range.xlsx"); await range.DownloadToAsync(rangeFile);
            Check(ReadXlsxIds(rangeFile).SequenceEqual(new[] {"6","5","4","3"}),"inclusive page range XLSX contents"); range.Close();

            _remote.PageSize=1; await _remote.PendingQuery; var cancelSnapshot=_remote.QuerySnapshot;
            var cancel = new GridExportDialog(_export,cancelSnapshot,_remote.TotalCount,this); cancel.Show();
            var running=cancel.StartAsync(new WpfExportRequest(WpfExportFormat.Xlsx,WpfExportScope.AllMatching,cancelSnapshot));
            for(var i=0;i<100 && !cancel.JobId.HasValue;i++) { if(running.IsCompleted)break; await Task.Delay(15); }
            Check(cancel.JobId.HasValue,"backend job ID before cancellation"); await cancel.CancelAsync(); await running;
            Check(cancel.CurrentStatus?.Status=="cancelled","actual server cancellation"); cancel.Close();

            using var bob=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false }) { BaseAddress=new Uri("http://localhost:5086") };
            bob.DefaultRequestHeaders.Add("X-Demo-Owner","demo-bob");
            var other=new WpfHttpExportClient(bob,new Uri(bob.BaseAddress,"/api/exports"));
            try { await other.GetStatusAsync(completed,CancellationToken.None); throw new ApplicationException("Cross-owner job exposed."); }
            catch(InvalidOperationException) { }
            File.WriteAllText(Path.Combine(output,"parity-smoke.txt"),"PASS: native typed date filter modal, all four local filter types, null handling, indexed text allowlist contract, latest remote ASP.NET query, XLSX current and page range content, all-matching PDF, real server cancellation, cross-owner denial, native visual captures.");
        }

        static string[] ReadXlsxIds(string file)
        {
            using var zip=ZipFile.OpenRead(file);
            var sheet=zip.GetEntry("xl/worksheets/sheet1.xml")??throw new InvalidOperationException("Missing workbook sheet.");
            using var stream=sheet.Open(); var document=XDocument.Load(stream);
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            return document.Descendants(ns+"row").Skip(1).Select(r=>r.Elements(ns+"c").First().Descendants(ns+"t").First().Value).ToArray();
        }
    }
}
