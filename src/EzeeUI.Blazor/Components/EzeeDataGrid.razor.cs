using EzeeUI.Core;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace EzeeUI.Blazor;

public partial class EzeeDataGrid<TItem> : ComponentBase, IDisposable
{
    [Parameter] public IEnumerable<TItem>? Items { get; set; }
    [Parameter] public IGridDataSource<TItem>? DataSource { get; set; }
    [Parameter] public IReadOnlyList<GridColumn<TItem>>? Columns { get; set; }
    [Parameter] public IEnumerable<string>? HiddenColumns { get; set; }
    /// <summary>Local: optional text-field allowlist. Remote: explicit fields enable search; the provider must enforce its own matching, indexed allowlist.</summary>
    [Parameter] public IReadOnlyList<string>? GlobalSearchFields { get; set; }
    [Parameter] public IGridExportClient? ExportClient { get; set; }
    [Parameter] public int ExportPollIntervalMilliseconds { get; set; } = 350;
    [Parameter] public int PageSize { get; set; } = 25;
    [Parameter] public IReadOnlyList<int> PageSizeOptions { get; set; } = [10, 25, 50, 100, 250];
    [Parameter] public string Label { get; set; } = "Data grid";
    [Parameter] public bool Loading { get; set; }
    [Parameter] public bool Selectable { get; set; }
    [Parameter] public Func<TItem, string>? RowKey { get; set; }
    [Parameter] public EventCallback<IReadOnlyList<string>> SelectionChanged { get; set; }
    [Parameter] public EventCallback<GridQuery> QueryChanged { get; set; }
    /// <summary>Change this key to reload the same remote data source.</summary>
    [Parameter] public object? RefreshKey { get; set; }

    private readonly string _searchId = "ez-search-" + Guid.NewGuid().ToString("N");
    private readonly string _sizeId = "ez-size-" + Guid.NewGuid().ToString("N");
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private IReadOnlyList<GridColumn<TItem>> _columns = [];
    private GridQuery _query = new();
    private GridPage<TItem> _page = new([],0,new GridQuery());
    private IGridDataSource<TItem>? _previousSource;
    private object? _previousRefreshKey;
    private int _previousPageSize;
    private bool _initialized, _loading, _disposed;
    private string? _error;
    private CancellationTokenSource? _request;
    private long _requestId;

    protected override async Task OnParametersSetAsync()
    {
        if (Items is not null && DataSource is not null)
            throw new InvalidOperationException("Provide Items or DataSource, not both.");
        if (Selectable && RowKey is null)
            throw new InvalidOperationException("Selectable grids require a unique, stable RowKey.");
        _columns = GridModel<TItem>.ResolveColumns(Columns, HiddenColumns);
        var sizeChanged = !_initialized || PageSize != _previousPageSize;
        if (sizeChanged) _query = _query.WithPageSize(PageSize);
        var sourceChanged = !ReferenceEquals(DataSource,_previousSource);
        var refreshChanged = !Equals(RefreshKey,_previousRefreshKey);
        if (_query.SortKey is not null && !_columns.Any(c => c.Sortable && c.Key == _query.SortKey))
        {
            _query = _query.WithSort(null!,SortDirection.Ascending);
            refreshChanged = true;
        }
        var validFields = SearchFields;
        var validFilters = _query.Filters.Where(f => _columns.Any(c => c.Key == f.ColumnKey && c.FilterKind == f.Kind && c.AllowedOperators.Contains(f.Operation))).ToArray();
        if (!_query.SearchFields.SequenceEqual(validFields.Order(StringComparer.Ordinal),StringComparer.Ordinal) || (!CanSearch && _query.Search.Length > 0))
        {
            _query = _query.WithSearch(CanSearch ? _query.Search : "",validFields);
            refreshChanged = true;
        }
        if (validFilters.Length != _query.Filters.Count)
        {
            _query = _query.WithFilters(validFilters);
            refreshChanged = true;
        }
        if (!Selectable || sourceChanged) _selected.Clear();
        _previousSource = DataSource;
        _previousRefreshKey = RefreshKey;
        _previousPageSize = PageSize;
        var first = !_initialized;
        _initialized = true;
        if (DataSource is null)
        {
            CancelRequest();
            _loading = false;
            ApplyLocal();
        }
        else if (first || sourceChanged || refreshChanged || sizeChanged)
            await LoadRemoteAsync();
    }

    private IReadOnlyList<string> SearchFields => _columns
        .Where(c => c.FilterKind == GridValueKind.Text && (GlobalSearchFields?.Contains(c.Key,StringComparer.Ordinal) ?? DataSource is null))
        .Select(c => c.Key).Take(16).ToArray();
    private bool CanSearch => SearchFields.Count > 0;
    private bool _filterOpen;
    private bool _exportOpen;
    private bool CanExport => ExportClient is not null && DataSource is not null && !Loading && !_loading && _error is null;
    private GridQuery? _exportQuery;
    private int _exportPageCount;
    private void OpenExport()
    {
        if (!CanExport) return;
        // Freeze the exact successfully rendered page/query, not an in-flight request.
        _exportQuery = _page.Query;
        _exportPageCount = _page.PageCount;
        _exportOpen = true;
    }
    private Task ApplyFiltersAsync(IReadOnlyList<GridFilter> filters) => ChangeQueryAsync(_query.WithFilters(filters));
    private int ColumnSpan => Math.Max(1, _columns.Count + (Selectable ? 1 : 0));
    private IEnumerable<int> SizeOptions => PageSizeOptions.Where(s => s is >= 1 and <= 250)
        .Append(_query.PageSize).Distinct().Order();
    private bool CanNext => !Loading && !_loading && _error is null && _page.CanNext;
    private bool CanPrevious => !Loading && !_loading && _error is null && _page.CanPrevious;
    private string Summary => Loading || _loading ? "Loading…" : _error is not null ? "Unable to load records" :
        _page.TotalCount == 0 ? "0 records" :
        $"Showing {_page.Query.Offset + 1}–{_page.Query.Offset + _page.Items.Count} of {_page.TotalCount:N0} records";

    private string? AriaSort(GridColumn<TItem> col) => !col.Sortable ? null :
        _query.SortKey == col.Key ? (_query.Direction == SortDirection.Ascending ? "ascending" : "descending") : "none";
    private string SortMark(GridColumn<TItem> col) => _query.SortKey == col.Key
        ? (_query.Direction == SortDirection.Ascending ? "↑" : "↓") : "↕";

    private object RenderKey(TItem item,int index) => Selectable ? RowKey!(item) : index;
    private bool IsSelected(TItem item) => Selectable && _selected.Contains(RowKey!(item));
    private void ValidateKeys(GridPage<TItem> page)
    {
        if (!Selectable) return;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in page.Items)
        {
            var key = RowKey!(row);
            if (string.IsNullOrWhiteSpace(key) || !keys.Add(key))
                throw new InvalidOperationException("Selectable grids require nonempty, unique row keys.");
        }
    }

    private void ApplyLocal()
    {
        _error = null;
        var data = (Items ?? []).ToArray();
        if (Selectable)
        {
            // Local data is complete. Discard keys which no longer exist, not keys just filtered from the page.
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in data)
            {
                var key = RowKey!(row);
                if (string.IsNullOrWhiteSpace(key) || !keys.Add(key))
                    throw new InvalidOperationException("Selectable grids require nonempty, unique row keys.");
            }
            _selected.RemoveWhere(k => !keys.Contains(k));
        }
        _page = GridModel<TItem>.LocalPage(data,_columns,_query,SearchFields);
        _query = _page.Query;
    }

    private async Task ChangeQueryAsync(GridQuery query)
    {
        _query = query;
        if (DataSource is null) ApplyLocal();
        else await LoadRemoteAsync();
        await QueryChanged.InvokeAsync(_query);
    }

    private Task SearchChangedAsync(ChangeEventArgs args)
    {
        if (!CanSearch) return Task.CompletedTask;
        var search = args.Value?.ToString() ?? "";
        return ChangeQueryAsync(_query.WithSearch(search[..Math.Min(search.Length,512)],SearchFields));
    }
    private Task PageSizeChangedAsync(ChangeEventArgs args) =>
        int.TryParse(args.Value?.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out var size)
        && size is >= 1 and <= 250 ? ChangeQueryAsync(_query.WithPageSize(size)) : Task.CompletedTask;
    private Task SortAsync(GridColumn<TItem> col) => ChangeQueryAsync(_query.WithSort(col.Key,
        _query.SortKey == col.Key && _query.Direction == SortDirection.Ascending
        ? SortDirection.Descending : SortDirection.Ascending));
    private Task PreviousAsync() => CanPrevious ? ChangeQueryAsync(_query.WithPage(_query.PageIndex - 1)) : Task.CompletedTask;
    private Task NextAsync() => CanNext ? ChangeQueryAsync(_query.WithPage(_query.PageIndex + 1)) : Task.CompletedTask;
    public async Task RefreshAsync()
    {
        if (DataSource is not null)
        {
            var load = LoadRemoteAsync();
            StateHasChanged();
            await load;
        }
        else ApplyLocal();
        if (!_disposed) StateHasChanged();
    }

    private async Task SelectAsync(string key,bool selected)
    {
        if (selected) _selected.Add(key); else _selected.Remove(key);
        await SelectionChanged.InvokeAsync(SnapshotSelection());
    }
    private async Task ClearSelectionAsync()
    {
        _selected.Clear();
        await SelectionChanged.InvokeAsync(SnapshotSelection());
    }
    private IReadOnlyList<string> SnapshotSelection() => _selected.Order(StringComparer.Ordinal).ToArray();

    private void CancelRequest()
    {
        _requestId++;
        var previous = _request;
        _request = null;
        previous?.Cancel(); // The owning LoadRemoteAsync disposes its own CTS after the provider returns.
    }

    private async Task LoadRemoteAsync()
    {
        var source = DataSource!;
        CancelRequest();
        var id = _requestId;
        using var cancellation = new CancellationTokenSource();
        _request = cancellation;
        var token = cancellation.Token;
        _loading = true;
        _error = null;
        var requested = _query;
        try
        {
            var result = await source.QueryAsync(requested,token);
            if (id != _requestId || _disposed) return;
            if (!GridModel<TItem>.SameQuery(requested,result.Query))
                throw new InvalidOperationException("Remote result query did not match the request.");
            if (result.TotalCount > 0 && requested.PageIndex >= result.PageCount)
            {
                requested = requested.WithPage(result.PageCount - 1);
                result = await source.QueryAsync(requested,token);
                if (id != _requestId || _disposed) return;
                if (!GridModel<TItem>.SameQuery(requested,result.Query))
                    throw new InvalidOperationException("Remote result query did not match the request.");
                if (result.TotalCount > 0 && requested.PageIndex >= result.PageCount)
                    throw new InvalidOperationException("Remote page changed again; refresh the grid.");
            }
            ValidateKeys(result);
            _page = result;
            _query = requested;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            if (id != _requestId || _disposed) return;
            // Do not surface provider exception text, credentials, URLs, or stack traces in the UI.
            _error = "Couldn't load records. Refresh to try again.";
            _page = new GridPage<TItem>([],0,_query);
        }
        finally
        {
            if (id == _requestId && !_disposed)
            {
                _loading = false;
                _request = null;
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
        CancelRequest();
    }
}
