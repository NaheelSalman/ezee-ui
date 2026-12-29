using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using EzeeUI.Core;
using Microsoft.Win32;

namespace EzeeUI.Wpf
{
    /// <summary>Backend-controlled export job over a frozen successful grid query. No timer-based progress simulation.</summary>
    public sealed class GridExportDialog : Window
    {
        readonly IWpfExportClient _client;
        readonly GridQuery _query;
        readonly int _pageCount;
        readonly EzeeComboBox _format = new(), _scope = new();
        readonly EzeeNumberBox _from = new(), _to = new();
        readonly StackPanel _range = new();
        readonly ProgressBar _progress = new() { Height = 13, Margin = new Thickness(0, 12, 0, 7) };
        readonly TextBlock _status = GridDialogTheme.Text("Choose export format and scope.", 14, true);
        readonly TextBlock _detail = GridDialogTheme.Text("No job has started.", 12);
        readonly EzeeButton _start, _cancel, _resume, _download;
        bool _polling, _cancelling, _downloading, _starting;
        WpfExportFormat _jobFormat;
        public Guid? JobId => CurrentStatus?.Id;
        public WpfExportStatus CurrentStatus { get; private set; }
        public GridQuery Snapshot => _query;

        public GridExportDialog(IWpfExportClient client, GridQuery query, int totalCount, Window owner = null)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _query = query ?? throw new ArgumentNullException(nameof(query));
            if (totalCount < 0) throw new ArgumentOutOfRangeException(nameof(totalCount));
            _pageCount = totalCount == 0 ? 0 : (int)(((long)totalCount + query.PageSize - 1) / query.PageSize);
            Title = "Export grid"; Width = 565; MinWidth = 465; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
            GridDialogTheme.Apply(this, owner);
            var root = new StackPanel { Margin = new Thickness(22) };
            root.Children.Add(GridDialogTheme.Text("Export matching data", 23, true));
            root.Children.Add(GridDialogTheme.Text("The backend uses the exact successful grid query; XLSX/PDF files are created by a real server job."));
            root.Children.Add(GridDialogTheme.Text($"Matching rows: {totalCount:N0}   •   Current page: {query.PageIndex + 1}   •   Page size: {query.PageSize}", 13, true));
            root.Children.Add(GridDialogTheme.Text("File format", 13, true));
            _format.ItemsSource = new[] { WpfExportFormat.Xlsx, WpfExportFormat.Pdf };
            _format.SelectedIndex = 0;
            AutomationProperties.SetName(_format, "Export file format"); root.Children.Add(_format);
            root.Children.Add(GridDialogTheme.Text("Export scope", 13, true));
            _scope.ItemsSource = new[]
            {
                new ScopeChoice(WpfExportScope.Current, "Current page"),
                new ScopeChoice(WpfExportScope.AllMatching, "All matching rows"),
                new ScopeChoice(WpfExportScope.PageRange, "Inclusive page range")
            };
            _scope.DisplayMemberPath = nameof(ScopeChoice.Label); _scope.SelectedValuePath = nameof(ScopeChoice.Value);
            AutomationProperties.SetName(_scope, "Export scope");
            _scope.SelectionChanged += (_, __) => _range.Visibility = Scope == WpfExportScope.PageRange ? Visibility.Visible : Visibility.Collapsed;
            root.Children.Add(_scope);
            _range.Margin = new Thickness(0, 9, 0, 8);
            _range.Children.Add(GridDialogTheme.Text("From page (inclusive)", 12, true));
            _from.Minimum = 1; _from.Maximum = Math.Max(1, _pageCount); _from.Value = 1; _from.InputLabel = "First export page";
            _range.Children.Add(_from);
            _range.Children.Add(GridDialogTheme.Text("Through page (inclusive)", 12, true));
            _to.Minimum = 1; _to.Maximum = Math.Max(1, _pageCount); _to.Value = Math.Max(1, _pageCount); _to.InputLabel = "Last export page";
            _range.Children.Add(_to); root.Children.Add(_range); _scope.SelectedIndex = 0;

            AutomationProperties.SetName(_progress, "Backend export row progress");
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            root.Children.Add(_progress); root.Children.Add(_status); root.Children.Add(_detail);
            var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            _start = GridDialogTheme.Button("Start export", async (_, __) =>
            {
                try
                {
                    await StartAsync(new WpfExportRequest((WpfExportFormat)_format.SelectedItem, Scope, _query,
                        Scope == WpfExportScope.PageRange ? (int?)_from.Value : null, Scope == WpfExportScope.PageRange ? (int?)_to.Value : null));
                }
                catch (ArgumentException ex) { _status.Text = ex.Message; }
            }, true);
            _cancel = GridDialogTheme.Button("Cancel job", async (_, __) => await CancelAsync());
            _resume = GridDialogTheme.Button("Retry status", async (_, __) => await ResumeAsync());
            _download = GridDialogTheme.Button("Download", async (_, __) => await ChooseDownloadAsync(), true);
            actions.Children.Add(_start); actions.Children.Add(_cancel); actions.Children.Add(_resume); actions.Children.Add(_download);
            actions.Children.Add(GridDialogTheme.Button("Close", (_, __) => Close())); root.Children.Add(actions);
            Content = root; UpdateButtons();
        }

        sealed class ScopeChoice
        {
            internal ScopeChoice(WpfExportScope value, string label) { Value = value; Label = label; }
            public WpfExportScope Value { get; }
            public string Label { get; }
        }
        WpfExportScope Scope => _scope.SelectedValue is WpfExportScope scope ? scope : WpfExportScope.Current;

        /// <summary>Starts exactly one new backend job using this dialog's frozen grid snapshot, then polls real status.</summary>
        public async Task StartAsync(WpfExportRequest request)
        {
            if (request == null || !WpfGridQuery.Equals(request.Query, _query)) throw new ArgumentException("Export must use the displayed grid query snapshot.");
            if (request.Scope == WpfExportScope.PageRange &&
                (_pageCount == 0 || request.ToPage.GetValueOrDefault() > _pageCount))
                throw new ArgumentException("Page range exceeds matching pages.");
            if (_starting || _polling || _cancelling || _downloading || CurrentStatus != null && !CurrentStatus.IsTerminal) return;
            CurrentStatus = null; _jobFormat = request.Format;
            _format.SelectedItem = request.Format; _scope.SelectedValue = request.Scope;
            if (request.FromPage.HasValue) _from.Value = request.FromPage.Value;
            if (request.ToPage.HasValue) _to.Value = request.ToPage.Value;
            _starting = true; _progress.IsIndeterminate = true; _status.Text = "Requesting export…"; _detail.Text = "Waiting for the backend to accept the job.";
            UpdateButtons();
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
                    ApplyStatus(await _client.StartAsync(request, timeout.Token));
            }
            catch (Exception) { _progress.IsIndeterminate = false; _status.Text = "Export start could not be confirmed."; _detail.Text = "No automatic retry was sent; check access/connectivity before starting another job."; }
            finally { _starting = false; UpdateButtons(); }
            if (CurrentStatus != null && !CurrentStatus.IsTerminal) await ResumeAsync();
        }

        /// <summary>Polls an existing non-terminal job. A transport failure retains the job ID for explicit retry/cancel.</summary>
        public async Task ResumeAsync()
        {
            if (_starting || _polling || CurrentStatus == null || CurrentStatus.IsTerminal) return;
            _polling = true; UpdateButtons();
            var id = CurrentStatus.Id;
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10)))
                {
                    while (CurrentStatus != null && !CurrentStatus.IsTerminal)
                    {
                        await Task.Delay(400, timeout.Token);
                        if (CurrentStatus.IsTerminal) break;
                        ApplyStatus(await _client.GetStatusAsync(id, timeout.Token));
                    }
                }
            }
            catch (Exception)
            {
                if (CurrentStatus != null && !CurrentStatus.IsTerminal)
                {
                    _progress.IsIndeterminate = false; _status.Text = "Job status unavailable.";
                    _detail.Text = "The server may still be processing. Retry status or request cancellation explicitly.";
                }
            }
            finally { _polling = false; UpdateButtons(); }
        }

        public async Task CancelAsync()
        {
            if (_cancelling || CurrentStatus == null || CurrentStatus.IsTerminal) return;
            _cancelling = true; UpdateButtons();
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
                    ApplyStatus(await _client.CancelAsync(CurrentStatus.Id, timeout.Token));
                if (CurrentStatus != null && !CurrentStatus.IsTerminal && !_polling)
                    await ResumeAsync();
            }
            catch (Exception) { _status.Text = "Cancellation not confirmed."; _detail.Text = "Retry status or cancellation; a server job may still be running."; }
            finally { _cancelling = false; UpdateButtons(); }
        }

        void ApplyStatus(WpfExportStatus next)
        {
            if (next == null) throw new InvalidOperationException("Missing backend status.");
            if (CurrentStatus != null)
            {
                if (next.Id != CurrentStatus.Id) throw new InvalidOperationException("Backend returned wrong job.");
                // A poll in flight may race cancellation. Do not regress actual row progress or terminal state.
                if (CurrentStatus.IsTerminal || next.RowsProcessed < CurrentStatus.RowsProcessed ||
                    CurrentStatus.Status == "running" && next.Status == "queued") return;
            }
            CurrentStatus = next;
            _progress.IsIndeterminate = !next.IsTerminal && (!next.TotalRows.HasValue || next.TotalRows.Value == 0);
            _progress.Maximum = Math.Max(1, next.TotalRows.GetValueOrDefault());
            _progress.Value = next.Status == "completed" && next.TotalRows == 0 ? 1 : next.RowsProcessed;
            _status.Text = next.Status == "completed" ? "Export completed — ready to download"
                : next.Status == "cancelled" ? "Export cancelled by server"
                : next.Status == "failed" ? "Export failed"
                : next.Status == "queued" ? "Queued at backend"
                : next.TotalRows.HasValue && next.RowsProcessed == next.TotalRows.Value ? "Finalizing document…" : "Backend writing rows…";
            _detail.Text = next.TotalRows.HasValue ? $"{next.RowsProcessed:N0} / {next.TotalRows.Value:N0} rows actually written." : "Total rows not known yet.";
            if (next.Status == "failed" && !string.IsNullOrWhiteSpace(next.Error)) _detail.Text += " " + next.Error;
            UpdateButtons();
        }

        void UpdateButtons()
        {
            var busy = _starting || _polling || _cancelling || _downloading;
            var active = CurrentStatus != null && !CurrentStatus.IsTerminal;
            _start.IsEnabled = !busy && !active; _cancel.IsEnabled = active && !_cancelling; _resume.IsEnabled = active && !_polling && !_cancelling && !_starting;
            _download.IsEnabled = !busy && CurrentStatus?.Status == "completed";
            _format.IsEnabled = _scope.IsEnabled = _from.IsEnabled = _to.IsEnabled = !busy && !active;
        }

        async Task ChooseDownloadAsync()
        {
            if (CurrentStatus?.Status != "completed") return;
            var extension = _jobFormat == WpfExportFormat.Xlsx ? "xlsx" : "pdf";
            var picker = new SaveFileDialog { FileName = "export." + extension, DefaultExt = "." + extension, Filter = extension.ToUpperInvariant() + " file|*." + extension, AddExtension = true, OverwritePrompt = true };
            if (picker.ShowDialog(this) != true) return;
            try { await DownloadToAsync(picker.FileName, File.Exists(picker.FileName)); }
            catch (Exception) { _status.Text = "Download failed."; _detail.Text = "No partial output was retained. Check access or disk space and retry."; }
        }

        /// <summary>Download a completed backend job to a caller-approved path using a temporary sibling and atomic final placement.</summary>
        public async Task DownloadToAsync(string destination, bool overwrite = false)
        {
            if (CurrentStatus?.Status != "completed" || _downloading || _polling || _starting || _cancelling)
                throw new InvalidOperationException("A completed export is required.");
            destination = Path.GetFullPath(destination);
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
            _downloading = true; _status.Text = "Downloading completed artifact…"; UpdateButtons();
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3)))
                {
                    await _client.DownloadAsync(CurrentStatus.Id, _jobFormat, file, timeout.Token);
                    await file.FlushAsync(timeout.Token);
                    if (file.Length == 0) throw new InvalidOperationException("Empty artifact returned.");
                }
                if (overwrite && File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
                _status.Text = "Export downloaded."; _detail.Text = Path.GetFileName(destination);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
                _downloading = false; UpdateButtons();
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_starting || _polling || _cancelling || _downloading)
            { e.Cancel = true; _detail.Text = "Wait for the current operation or cancel the backend job."; }
            else if (CurrentStatus != null && !CurrentStatus.IsTerminal)
                e.Cancel = MessageBox.Show(this, "The server job may still be active. Close without cancelling it?", "Export still active", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes;
            base.OnClosing(e);
        }
    }
}
