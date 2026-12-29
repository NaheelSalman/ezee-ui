using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    /// <summary>One-line native grid for bounded local DTOs or an explicit authorized remote data source.</summary>
    public sealed class EzeePagedDataGrid : UserControl
    {
        readonly EzeeDataGrid _grid;
        readonly PageBar _pager;
        readonly ComboBox _size;
        readonly TextBox _search;
        readonly TextBlock _notice;
        readonly EzeeButton _filterButton, _exportButton;
        LocalGridView _local;
        INotifyCollectionChanged _observable;
        IReadOnlyList<WpfGridField> _fields = new WpfGridField[0];
        string _sortKey;
        SortDirection _sortDirection = SortDirection.Ascending;
        bool _ready, _syncing;
        int _page;
        CancellationTokenSource _request;
        Task _pending = Task.CompletedTask;

        public EzeePagedDataGrid()
        {
            _grid = new EzeeDataGrid { HeadersVisibility = DataGridHeadersVisibility.Column, SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow };
            AutomationProperties.SetName(_grid, "Data results");
            _grid.Sorting += SortColumn;
            _grid.AutoGeneratingColumn += MapRemoteColumn;
            _grid.SetBinding(DataGrid.SelectedItemProperty, new Binding(nameof(SelectedItem)) { Source = this, Mode = BindingMode.TwoWay });
            _pager = new PageBar { Margin = new Thickness(0, 12, 0, 0) };
            _pager.PageRequested += (_, args) => GoToPage(args.PageIndex);
            _size = new EzeeComboBox { MinWidth = 70, Margin = new Thickness(7, 0, 0, 0) };
            AutomationProperties.SetName(_size, "Rows per page");
            _size.SelectionChanged += (_, __) => { if (_ready && !_syncing && _size.SelectedItem is int n) SetCurrentValue(PageSizeProperty, n); };
            _search = new EzeeTextBox { MinWidth = 100, MaxLength = 512, Margin = new Thickness(7, 0, 5, 0) };
            AutomationProperties.SetName(_search, "Search authorized displayed text columns");
            _search.SetBinding(TextBox.TextProperty, new Binding(nameof(SearchText)) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, Delay = 220 });
            var clear = new EzeeButton { Content = "Clear", Padding = new Thickness(9, 5, 9, 5) };
            clear.Click += (_, __) => { SetCurrentValue(SearchTextProperty, ""); _search.Focus(); };
            _filterButton = new EzeeButton { Content = "Filters", Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(5, 0, 0, 0) };
            _filterButton.Click += (_, __) => OpenFilters();
            _exportButton = new EzeeButton { Content = "Export", Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(5, 0, 0, 0), Visibility = Visibility.Collapsed };
            _exportButton.Click += (_, __) => OpenExport();
            // A delayed search binding may still contain newer text than the displayed successful query.
            // Do not let a click export the previous page while the visible search edit is pending.
            _search.TextChanged += (_, __) => { if (_ready) UpdateActions(); };
            var tools = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            tools.Children.Add(new TextBlock { Text = "Search", VerticalAlignment = VerticalAlignment.Center });
            tools.Children.Add(_search); tools.Children.Add(clear); tools.Children.Add(_filterButton); tools.Children.Add(_exportButton);
            var sizeGroup = new StackPanel { Orientation = Orientation.Horizontal };
            sizeGroup.Children.Add(new TextBlock { Text = "Rows", VerticalAlignment = VerticalAlignment.Center }); sizeGroup.Children.Add(_size);
            var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(sizeGroup, Dock.Right); toolbar.Children.Add(sizeGroup); toolbar.Children.Add(tools);
            _notice = new TextBlock { Margin = new Thickness(0, 6, 0, 6), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            AutomationProperties.SetLiveSetting(_notice, AutomationLiveSetting.Polite);
            var panel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(toolbar, Dock.Top); panel.Children.Add(toolbar);
            DockPanel.SetDock(_notice, Dock.Top); panel.Children.Add(_notice);
            DockPanel.SetDock(_pager, Dock.Bottom); panel.Children.Add(_pager);
            panel.Children.Add(_grid);
            Content = panel;
            Loaded += (_, __) => { AttachSource(); Rebuild(); };
            Unloaded += (_, __) => { DetachSource(); CancelQuery(); };
            _ready = true;
            SyncSize(); Rebuild();
        }

        public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty RemoteSourceProperty = DependencyProperty.Register(nameof(RemoteSource), typeof(IWpfGridSource), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty SearchFieldsProperty = DependencyProperty.Register(nameof(SearchFields), typeof(IEnumerable<string>), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty HiddenColumnsProperty = DependencyProperty.Register(nameof(HiddenColumns), typeof(IEnumerable<string>), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(nameof(SearchText), typeof(string), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, QueryChanged), v => v is string s && s.Length <= 512);
        public static readonly DependencyProperty FiltersProperty = DependencyProperty.Register(nameof(Filters), typeof(IReadOnlyList<GridFilter>), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, QueryChanged));
        public static readonly DependencyProperty PageSizeProperty = DependencyProperty.Register(nameof(PageSize), typeof(int), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata(25, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, QueryChanged), v => (int)v >= 1 && (int)v <= 250);
        public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
        public static readonly DependencyProperty HumanizeHeadersProperty = DependencyProperty.Register(nameof(HumanizeHeaders), typeof(bool), typeof(EzeePagedDataGrid), new PropertyMetadata(true, SourceChanged));
        public static readonly DependencyProperty ExportClientProperty = DependencyProperty.Register(nameof(ExportClient), typeof(IWpfExportClient), typeof(EzeePagedDataGrid), new PropertyMetadata(null, ExportChanged));
        static readonly DependencyPropertyKey TotalCountPropertyKey = DependencyProperty.RegisterReadOnly(nameof(TotalCount), typeof(int), typeof(EzeePagedDataGrid), new PropertyMetadata(0));
        static readonly DependencyPropertyKey PageIndexPropertyKey = DependencyProperty.RegisterReadOnly(nameof(PageIndex), typeof(int), typeof(EzeePagedDataGrid), new PropertyMetadata(0));
        static readonly DependencyPropertyKey QuerySnapshotPropertyKey = DependencyProperty.RegisterReadOnly(nameof(QuerySnapshot), typeof(GridQuery), typeof(EzeePagedDataGrid), new PropertyMetadata(null));
        static readonly DependencyPropertyKey BusyPropertyKey = DependencyProperty.RegisterReadOnly(nameof(Busy), typeof(bool), typeof(EzeePagedDataGrid), new PropertyMetadata(false));
        public static readonly DependencyProperty TotalCountProperty = TotalCountPropertyKey.DependencyProperty;
        public static readonly DependencyProperty PageIndexProperty = PageIndexPropertyKey.DependencyProperty;
        public static readonly DependencyProperty QuerySnapshotProperty = QuerySnapshotPropertyKey.DependencyProperty;
        public static readonly DependencyProperty BusyProperty = BusyPropertyKey.DependencyProperty;
        public IEnumerable ItemsSource { get => (IEnumerable)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
        /// <summary>Optional explicit server-backed adapter. Takes precedence over ItemsSource.</summary>
        public IWpfGridSource RemoteSource { get => (IWpfGridSource)GetValue(RemoteSourceProperty); set => SetValue(RemoteSourceProperty, value); }
        /// <summary>Local displayed string property names or remote allowlisted field keys. Remote defaults require explicit metadata.</summary>
        public IEnumerable<string> SearchFields { get => (IEnumerable<string>)GetValue(SearchFieldsProperty); set => SetValue(SearchFieldsProperty, value); }
        public IEnumerable<string> HiddenColumns { get => (IEnumerable<string>)GetValue(HiddenColumnsProperty); set => SetValue(HiddenColumnsProperty, value); }
        public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
        public IReadOnlyList<GridFilter> Filters { get => (IReadOnlyList<GridFilter>)GetValue(FiltersProperty); set => SetValue(FiltersProperty, value); }
        public int PageSize { get => (int)GetValue(PageSizeProperty); set => SetValue(PageSizeProperty, value); }
        public object SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
        public bool HumanizeHeaders { get => (bool)GetValue(HumanizeHeadersProperty); set => SetValue(HumanizeHeadersProperty, value); }
        public IWpfExportClient ExportClient { get => (IWpfExportClient)GetValue(ExportClientProperty); set => SetValue(ExportClientProperty, value); }
        public int TotalCount => (int)GetValue(TotalCountProperty);
        public int PageIndex => (int)GetValue(PageIndexProperty);
        /// <summary>Exact immutable query that produced the displayed page, null while loading or after an error.</summary>
        public GridQuery QuerySnapshot => (GridQuery)GetValue(QuerySnapshotProperty);
        public bool Busy => (bool)GetValue(BusyProperty);
        public Task PendingQuery => _pending;
        public IReadOnlyList<WpfGridField> Fields => _fields;
        public IEnumerable VisibleItems => _grid.ItemsSource;
        public EzeeDataGrid NativeGrid => _grid;

        static void SourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (EzeePagedDataGrid)d;
            if (!control._ready) return;
            if (control.IsLoaded) control.AttachSource();
            control._page = 0;
            control.Rebuild();
        }
        static void QueryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (EzeePagedDataGrid)d;
            if (!control._ready) return;
            control._page = 0;
            control.SyncSize(); control.ApplyQuery();
        }
        static void ExportChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (EzeePagedDataGrid)d;
            if (control._ready) control.UpdateActions();
        }

        void AttachSource()
        {
            var source = RemoteSource == null ? ItemsSource as INotifyCollectionChanged : null;
            if (ReferenceEquals(source, _observable)) return;
            DetachSource();
            _observable = source;
            if (_observable != null) CollectionChangedEventManager.AddHandler(_observable, OnCollectionChanged);
        }
        void DetachSource()
        {
            if (_observable != null) CollectionChangedEventManager.RemoveHandler(_observable, OnCollectionChanged);
            _observable = null;
        }
        void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (Dispatcher.CheckAccess()) Rebuild();
            else Dispatcher.BeginInvoke(new Action(Rebuild));
        }
        public void Refresh() => Rebuild();

        void SyncSize()
        {
            _syncing = true;
            try
            {
                _size.ItemsSource = new[] { 5, 10, 25, 50, 100, 250 }.Concat(new[] { PageSize }).Distinct().OrderBy(x => x).ToArray();
                _size.SelectedItem = PageSize;
            }
            finally { _syncing = false; }
        }

        void Rebuild()
        {
            if (!_ready) return;
            CancelQuery();
            try
            {
                _grid.HumanizeHeaders = HumanizeHeaders;
                if (RemoteSource == null)
                {
                    _grid.HiddenColumns = HiddenColumns;
                    _local = new LocalGridView(ItemsSource, HiddenColumns, SearchFields);
                    _fields = _local.Fields;
                }
                else
                {
                    _local = null;
                    var hidden = new HashSet<string>(HiddenColumns ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
                    var properties = TypeDescriptor.GetProperties(RemoteSource.RowType);
                    _fields = Array.AsReadOnly(RemoteSource.Fields.Where(f => !hidden.Contains(f.PropertyName) && !hidden.Contains(f.Key) &&
                        properties.Find(f.PropertyName, false) is PropertyDescriptor property && property.IsBrowsable &&
                        GridColumnDefaults.ShouldInfer(property.Name, property.PropertyType) &&
                        (!f.Kind.HasValue || WpfFieldKinds.KindOf(property.PropertyType) == f.Kind)).ToArray());
                    var names = new HashSet<string>(_fields.Select(x => x.PropertyName), StringComparer.Ordinal);
                    _grid.HiddenColumns = TypeDescriptor.GetProperties(RemoteSource.RowType).Cast<PropertyDescriptor>().Where(p => !names.Contains(p.Name)).Select(p => p.Name).ToArray();
                }
                if (!CanSort(_sortKey)) _sortKey = null;
                ApplyQuery();
            }
            catch (LocalGridException ex) { _local = null; _fields = new WpfGridField[0]; ShowError(ex.Message); }
            catch (Exception) { _local = null; _fields = new WpfGridField[0]; ShowError("Unable to read grid fields. Check the source and allowed DTO properties."); }
        }

        IReadOnlyList<string> ActualSearchKeys()
        {
            if (RemoteSource == null) return _local?.SearchKeys ?? new string[0];
            // A remote field must be explicitly marked globally searchable. Never infer server indexes.
            var allow = SearchFields == null ? null : new HashSet<string>(SearchFields.Take(17), StringComparer.Ordinal);
            if (allow?.Count > 16) throw new ArgumentException("At most 16 global search fields may be configured.");
            return _fields.Where(f => f.GlobalSearchable && f.Kind == GridValueKind.Text && (allow == null || allow.Contains(f.Key))).Select(f => f.Key).Take(16).ToArray();
        }
        bool CanSort(string key) => key != null && _fields.Any(x => x.Key == key && x.Sortable);
        bool FiltersAllowed(IEnumerable<GridFilter> filters) => (filters ?? Enumerable.Empty<GridFilter>()).All(f => _fields.Any(column => column.Allows(f)));
        GridQuery BuildQuery()
        {
            var filters = (Filters ?? new GridFilter[0]).Take(33).ToArray();
            if (!FiltersAllowed(filters)) throw new ArgumentException("One or more column filters are not authorized by the displayed field policy.");
            var fields = ActualSearchKeys();
            if (RemoteSource != null && !string.IsNullOrWhiteSpace(SearchText) && fields.Count == 0) throw new ArgumentException("Global search is unavailable without authorized text search fields.");
            var offsetBound = int.MaxValue / PageSize;
            var queryPage = Math.Min(Math.Max(0, _page), offsetBound);
            if (RemoteSource == null) queryPage = Math.Min(queryPage, LocalGridView.MaximumRows / PageSize);
            return new GridQuery(queryPage, PageSize, _sortKey, _sortDirection, SearchText, fields, filters);
        }

        public void GoToPage(int pageIndex)
        {
            if (pageIndex < 0) throw new ArgumentOutOfRangeException(nameof(pageIndex));
            _page = Math.Min(pageIndex, TotalCount == 0 ? 0 : (TotalCount - 1) / PageSize); ApplyQuery();
        }
        public void SortBy(string propertyName, SortDirection direction)
        {
            if (!CanSort(propertyName)) throw new ArgumentException("Sort key must be an authorized displayed property or remote field key.", nameof(propertyName));
            if (!Enum.IsDefined(typeof(SortDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            _sortKey = propertyName; _sortDirection = direction; _page = 0; ApplyQuery();
        }
        public void ApplyFilters(IEnumerable<GridFilter> filters)
        {
            var list = (filters ?? Enumerable.Empty<GridFilter>()).Take(33).ToArray();
            if (!FiltersAllowed(list)) throw new ArgumentException("Filter field or operator is not authorized.", nameof(filters));
            // Shared contract rejects duplicates/invalid values and defensively copies the array.
            var query = new GridQuery(filters: list);
            SetCurrentValue(FiltersProperty, query.Filters);
        }
        void SortColumn(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;
            var field = _fields.FirstOrDefault(f => f.PropertyName == e.Column.SortMemberPath && f.Sortable);
            if (field == null) return;
            var key = field.Key;
            SortBy(key, key == _sortKey && _sortDirection == SortDirection.Ascending ? SortDirection.Descending : SortDirection.Ascending);
        }
        void MapRemoteColumn(object sender, DataGridAutoGeneratingColumnEventArgs args)
        {
            if (RemoteSource == null) return;
            var field = _fields.FirstOrDefault(f => f.PropertyName == args.PropertyName);
            if (field == null) { args.Cancel = true; return; }
            args.Column.Header = field.Label;
            args.Column.CanUserSort = field.Sortable;
        }

        void CancelQuery()
        {
            if (_request != null) { _request.Cancel(); _request = null; }
            SetBusy(false);
        }
        void SetBusy(bool busy)
        {
            SetValue(BusyPropertyKey, busy); _pager.Busy = busy;
            if (busy) { SetValue(QuerySnapshotPropertyKey, null); _notice.Text = "Loading…"; _notice.Visibility = Visibility.Visible; }
            UpdateActions();
        }
        void ApplyQuery()
        {
            if (!_ready || (RemoteSource == null && _local == null) || (RemoteSource != null && !IsLoaded)) { UpdateActions(); return; }
            CancelQuery();
            SetValue(QuerySnapshotPropertyKey, null);
            try
            {
                var query = BuildQuery();
                if (RemoteSource == null)
                {
                    var result = _local.Query(query);
                    Display(result.Rows, result.Count, query.WithPage(result.Page));
                    _pending = Task.CompletedTask;
                    return;
                }
                var source = RemoteSource;
                var request = new CancellationTokenSource();
                _request = request;
                SetBusy(true);
                _grid.ItemsSource = null; // Never display rows from an older query as the new result.
                _pending = ApplyRemoteAsync(source, request, query);
            }
            catch (ArgumentException ex) { ShowError(ex.Message); _pending = Task.CompletedTask; }
            catch (LocalGridException ex) { ShowError(ex.Message); _pending = Task.CompletedTask; }
            catch (Exception) { ShowError("Grid query failed. Check the allowed field values."); _pending = Task.CompletedTask; }
        }

        async Task ApplyRemoteAsync(IWpfGridSource source, CancellationTokenSource request, GridQuery query)
        {
            try
            {
                var result = await source.QueryAsync(query, request.Token);
                if (!ReferenceEquals(_request, request) || request.IsCancellationRequested) return;
                CheckResult(source, result, query);
                var last = result.TotalCount == 0 ? 0 : (result.TotalCount - 1) / query.PageSize;
                if (query.PageIndex > last)
                {
                    query = query.WithPage(last);
                    result = await source.QueryAsync(query, request.Token);
                    if (!ReferenceEquals(_request, request) || request.IsCancellationRequested) return;
                    CheckResult(source, result, query);
                    if (query.PageIndex > (result.TotalCount == 0 ? 0 : (result.TotalCount - 1) / query.PageSize))
                        throw new InvalidOperationException("Dataset changed again during page reconciliation.");
                }
                Display(result.Items, result.TotalCount, query);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception) { if (ReferenceEquals(_request, request)) ShowError("Remote grid request failed. Check access or connectivity and refresh."); }
            finally
            {
                if (ReferenceEquals(_request, request)) { _request = null; SetBusy(false); }
                request.Dispose();
            }
        }
        static void CheckResult(IWpfGridSource source, WpfRemotePage result, GridQuery query)
        {
            if (result == null || !WpfGridQuery.Equals(result.Query, query) || result.Items.GetType().GetElementType() != source.RowType ||
                result.Items.Cast<object>().Any(x => x == null)) throw new InvalidOperationException("Provider returned an invalid or mismatched page.");
        }
        void Display(Array rows, int count, GridQuery query)
        {
            _page = query.PageIndex;
            _grid.ItemsSource = rows;
            SetValue(TotalCountPropertyKey, count); SetValue(PageIndexPropertyKey, _page); SetValue(QuerySnapshotPropertyKey, query);
            _pager.PageSize = query.PageSize; _pager.TotalCount = count; _pager.PageIndex = _page;
            foreach (var column in _grid.Columns)
            {
                var field = _fields.FirstOrDefault(f => f.PropertyName == column.SortMemberPath);
                column.SortDirection = field != null && field.Key == _sortKey
                    ? (ListSortDirection?)(_sortDirection == SortDirection.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending) : null;
            }
            _notice.Text = count == 0 ? "No matching rows." : "";
            _notice.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateActions();
        }
        void ShowError(string message)
        {
            _grid.ItemsSource = null; _page = 0; SetValue(TotalCountPropertyKey, 0); SetValue(PageIndexPropertyKey, 0); SetValue(QuerySnapshotPropertyKey, null);
            _pager.PageIndex = 0; _pager.TotalCount = 0;
            _notice.Text = message; _notice.Visibility = Visibility.Visible;
            UpdateActions();
        }
        void UpdateActions()
        {
            _filterButton.IsEnabled = _fields.Any(x => x.Operators.Count > 0);
            _filterButton.Content = Filters == null || Filters.Count == 0 ? "Filters" : "Filters (" + Filters.Count + ")";
            _exportButton.Visibility = RemoteSource != null && ExportClient != null ? Visibility.Visible : Visibility.Collapsed;
            _exportButton.IsEnabled = !Busy && QuerySnapshot != null && string.Equals(_search.Text, SearchText, StringComparison.Ordinal);
            try { _search.IsEnabled = RemoteSource == null || ActualSearchKeys().Count > 0; }
            catch (ArgumentException) { _search.IsEnabled = false; }
        }
        void OpenFilters()
        {
            var dialog = new GridFilterDialog(_fields, Filters ?? new GridFilter[0], Window.GetWindow(this));
            if (dialog.ShowDialog() == true)
            {
                try { ApplyFilters(dialog.Result); }
                catch (ArgumentException) { ShowError("The displayed field policy changed while the filter dialog was open. Refresh and choose allowed fields."); }
            }
        }
        void OpenExport()
        {
            _search.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            if (RemoteSource == null || ExportClient == null || QuerySnapshot == null || Busy) return;
            var dialog = new GridExportDialog(ExportClient, QuerySnapshot, TotalCount, Window.GetWindow(this));
            dialog.ShowDialog();
        }
    }
}
