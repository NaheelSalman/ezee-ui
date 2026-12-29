using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    /// <summary>One-line local DTO grid. Native DataGrid handles rendering; search/sort precede bounded paging.</summary>
    public sealed class EzeePagedDataGrid : UserControl
    {
        readonly EzeeDataGrid _grid;
        readonly PageBar _pager;
        readonly ComboBox _size;
        readonly TextBox _search;
        readonly TextBlock _notice;
        LocalGridView _local;
        INotifyCollectionChanged _observable;
        string _sortKey;
        SortDirection _sortDirection = SortDirection.Ascending;
        bool _ready, _syncing;
        int _page;

        public EzeePagedDataGrid()
        {
            _grid = new EzeeDataGrid { HeadersVisibility = DataGridHeadersVisibility.Column, SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow };
            AutomationProperties.SetName(_grid, "Data results");
            _grid.Sorting += SortColumn;
            _grid.SetBinding(DataGrid.SelectedItemProperty, new Binding(nameof(SelectedItem)) { Source = this, Mode = BindingMode.TwoWay });
            _pager = new PageBar { Margin = new Thickness(0, 12, 0, 0) };
            _pager.PageRequested += (_, args) => GoToPage(args.PageIndex);
            _size = new EzeeComboBox { MinWidth = 76, Margin = new Thickness(8, 0, 0, 0) };
            AutomationProperties.SetName(_size, "Rows per page");
            _size.SelectionChanged += (_, __) =>
            {
                if (_ready && !_syncing && _size.SelectedItem is int n) SetCurrentValue(PageSizeProperty, n);
            };
            _search = new EzeeTextBox { MinWidth = 200, MaxLength = 512, Margin = new Thickness(8, 0, 8, 0) };
            AutomationProperties.SetName(_search, "Search displayed text columns");
            _search.SetBinding(TextBox.TextProperty, new Binding(nameof(SearchText)) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, Delay = 220 });
            var clear = new EzeeButton { Content = "Clear", Margin = new Thickness(0, 0, 0, 0) };
            clear.Click += (_, __) => { SetCurrentValue(SearchTextProperty, ""); _search.Focus(); };
            var search = new StackPanel { Orientation = Orientation.Horizontal };
            search.Children.Add(new TextBlock { Text = "Search", VerticalAlignment = VerticalAlignment.Center });
            search.Children.Add(_search); search.Children.Add(clear);
            var sizeGroup = new StackPanel { Orientation = Orientation.Horizontal };
            sizeGroup.Children.Add(new TextBlock { Text = "Rows", VerticalAlignment = VerticalAlignment.Center }); sizeGroup.Children.Add(_size);
            var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(sizeGroup, Dock.Right); toolbar.Children.Add(sizeGroup); toolbar.Children.Add(search);
            _notice = new TextBlock { Margin = new Thickness(0, 6, 0, 6), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            AutomationProperties.SetLiveSetting(_notice, AutomationLiveSetting.Polite);
            var panel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(toolbar, Dock.Top); panel.Children.Add(toolbar);
            DockPanel.SetDock(_notice, Dock.Top); panel.Children.Add(_notice);
            DockPanel.SetDock(_pager, Dock.Bottom); panel.Children.Add(_pager);
            panel.Children.Add(_grid);
            Content = panel;
            Loaded += (_, __) => { AttachSource(); Rebuild(); };
            Unloaded += (_, __) => DetachSource();
            _ready = true;
            SyncSize(); Rebuild();
        }

        public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty SearchFieldsProperty = DependencyProperty.Register(nameof(SearchFields), typeof(IEnumerable<string>), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty HiddenColumnsProperty = DependencyProperty.Register(nameof(HiddenColumns), typeof(IEnumerable<string>), typeof(EzeePagedDataGrid), new PropertyMetadata(null, SourceChanged));
        public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(nameof(SearchText), typeof(string), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, QueryChanged), v => v is string s && s.Length <= 512);
        public static readonly DependencyProperty PageSizeProperty = DependencyProperty.Register(nameof(PageSize), typeof(int), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata(25, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, QueryChanged), v => (int)v >= 1 && (int)v <= 250);
        public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(EzeePagedDataGrid), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
        public static readonly DependencyProperty HumanizeHeadersProperty = DependencyProperty.Register(nameof(HumanizeHeaders), typeof(bool), typeof(EzeePagedDataGrid), new PropertyMetadata(true, SourceChanged));
        static readonly DependencyPropertyKey TotalCountPropertyKey = DependencyProperty.RegisterReadOnly(nameof(TotalCount), typeof(int), typeof(EzeePagedDataGrid), new PropertyMetadata(0));
        static readonly DependencyPropertyKey PageIndexPropertyKey = DependencyProperty.RegisterReadOnly(nameof(PageIndex), typeof(int), typeof(EzeePagedDataGrid), new PropertyMetadata(0));
        public static readonly DependencyProperty TotalCountProperty = TotalCountPropertyKey.DependencyProperty;
        public static readonly DependencyProperty PageIndexProperty = PageIndexPropertyKey.DependencyProperty;
        public IEnumerable ItemsSource { get => (IEnumerable)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
        /// <summary>Optional explicit allowlist of displayed string properties for local global search. Null uses all displayed strings.</summary>
        public IEnumerable<string> SearchFields { get => (IEnumerable<string>)GetValue(SearchFieldsProperty); set => SetValue(SearchFieldsProperty, value); }
        public IEnumerable<string> HiddenColumns { get => (IEnumerable<string>)GetValue(HiddenColumnsProperty); set => SetValue(HiddenColumnsProperty, value); }
        public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
        public int PageSize { get => (int)GetValue(PageSizeProperty); set => SetValue(PageSizeProperty, value); }
        public object SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
        public bool HumanizeHeaders { get => (bool)GetValue(HumanizeHeadersProperty); set => SetValue(HumanizeHeadersProperty, value); }
        public int TotalCount => (int)GetValue(TotalCountProperty);
        public int PageIndex => (int)GetValue(PageIndexProperty);
        /// <summary>Read-only view of visible native rows, useful for local inspection or testing.</summary>
        public IEnumerable VisibleItems => _grid.ItemsSource;
        /// <summary>Native grid; customize presentation only. Use this control's ItemsSource/SearchText/SortBy for query operations.</summary>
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

        void AttachSource()
        {
            var source = ItemsSource as INotifyCollectionChanged;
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
        /// <summary>Re-snapshot after property edits; collection change notifications are observed automatically.</summary>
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
            try
            {
                _grid.HiddenColumns = HiddenColumns;
                _grid.HumanizeHeaders = HumanizeHeaders;
                _local = new LocalGridView(ItemsSource, HiddenColumns, SearchFields);
                if (!_local.CanSort(_sortKey)) _sortKey = null;
                ApplyQuery();
            }
            catch (LocalGridException ex)
            { _local = null; ShowError(ex.Message); }
            catch (Exception) { _local = null; ShowError("Unable to read local rows. Check the source and displayed DTO properties."); }
        }

        /// <summary>Go to a zero-based page. Out-of-range requests clamp to the last page.</summary>
        public void GoToPage(int pageIndex)
        {
            if (pageIndex < 0) throw new ArgumentOutOfRangeException(nameof(pageIndex));
            _page = Math.Min(pageIndex, TotalCount == 0 ? 0 : (TotalCount - 1) / PageSize); ApplyQuery();
        }
        /// <summary>Sort by a displayed scalar property; a hidden or unknown sort key is rejected.</summary>
        public void SortBy(string propertyName, SortDirection direction)
        {
            if (_local == null || !_local.CanSort(propertyName)) throw new ArgumentException("Sort key must be a displayed property.", nameof(propertyName));
            if (!Enum.IsDefined(typeof(SortDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            _sortKey = propertyName; _sortDirection = direction; _page = 0; ApplyQuery();
        }
        void SortColumn(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;
            var key = e.Column.SortMemberPath;
            if (_local == null || !_local.CanSort(key)) return;
            SortBy(key, key == _sortKey && _sortDirection == SortDirection.Ascending ? SortDirection.Descending : SortDirection.Ascending);
        }

        void ApplyQuery()
        {
            if (_local == null) return;
            try
            {
                // Clamp before constructing a bounded query if source size shrank.
                _page = Math.Min(_page, LocalGridView.MaximumRows / PageSize);
                var result = _local.Query(new GridQuery(_page, PageSize, _sortKey, _sortDirection, SearchText));
                _page = result.Page;
                _grid.ItemsSource = result.Rows;
                SetValue(TotalCountPropertyKey, result.Count); SetValue(PageIndexPropertyKey, _page);
                _pager.PageSize = PageSize; _pager.TotalCount = result.Count; _pager.PageIndex = _page;
                foreach (var column in _grid.Columns)
                    column.SortDirection = column.SortMemberPath == _sortKey
                        ? (ListSortDirection?)(_sortDirection == SortDirection.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending) : null;
                _notice.Text = result.Count == 0 ? "No matching rows." : "";
                _notice.Visibility = result.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception) { ShowError("Local search or sort failed. Check the displayed DTO property values."); }
        }
        void ShowError(string message)
        {
            _grid.ItemsSource = null; _page = 0; SetValue(TotalCountPropertyKey, 0); SetValue(PageIndexPropertyKey, 0);
            _pager.PageIndex = 0; _pager.TotalCount = 0;
            _notice.Text = message; _notice.Visibility = Visibility.Visible;
        }
    }
}
