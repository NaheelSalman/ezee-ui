using EzeeUI.Core;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace EzeeUI.Blazor;

/// <summary>Pure local data shaping. All rows are filtered and sorted before taking a page.</summary>
public static class GridModel<TItem>
{
    // Cache only the reflectable schema for the static DTO type, not rows or application data.
    private static readonly Lazy<IReadOnlyList<GridColumn<TItem>>> Inferred = new(CreateColumns);

    public static IReadOnlyList<GridColumn<TItem>> ResolveColumns(
        IReadOnlyList<GridColumn<TItem>>? columns = null,
        IEnumerable<string>? hiddenColumns = null)
    {
        var hidden = new HashSet<string>(hiddenColumns ?? [], StringComparer.OrdinalIgnoreCase);
        var visible = (columns ?? Inferred.Value).Where(c => !hidden.Contains(c.Key)).ToArray();
        if (visible.Any(c => string.IsNullOrWhiteSpace(c.Key) || c.Key.Length > 128 || c.Value is null)
            || visible.Select(c => c.Key).Distinct(StringComparer.Ordinal).Count() != visible.Length)
            throw new ArgumentException("Column keys must be nonempty, unique and at most 128 characters.");
        return visible;
    }

    private static IReadOnlyList<GridColumn<TItem>> CreateColumns() => typeof(TItem)
        .GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Where(p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0
            && p.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false
            && GridColumnDefaults.ShouldInfer(p.Name, p.PropertyType))
        .OrderBy(p => p.MetadataToken)
        .Take(64)
        .Select(p => new GridColumn<TItem>(p.Name,
            p.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? GridColumnDefaults.Humanize(p.Name),
            item => item is null ? null : p.GetValue(item)))
        .ToArray();

    public static GridPage<TItem> LocalPage(IEnumerable<TItem> items,
        IReadOnlyList<GridColumn<TItem>> columns, GridQuery query, IEnumerable<string>? globalSearchFields = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(query);
        var search = query.Search.Trim();
        IEnumerable<TItem> working = items;
        if (!string.IsNullOrEmpty(search))
        {
            // Local search only considers string values. Explicit fields further restrict the visible schema.
            var allowlist = globalSearchFields is null ? null : new HashSet<string>(globalSearchFields,StringComparer.Ordinal);
            var searchColumns = columns.Where(c => allowlist is null || allowlist.Contains(c.Key)).ToArray();
            working = working.Where(item => searchColumns.Any(c => c.Value(item) is string text &&
                text.Contains(search,StringComparison.CurrentCultureIgnoreCase)));
        }

        // Project a sort value once per row, use ordinal position as a stable tie-breaker.
        var sort = columns.FirstOrDefault(c => c.Sortable && c.Key == query.SortKey);
        if (sort is not null)
        {
            var comparer = Comparer<object?>.Create((left,right) => Compare(left,right,query.Direction));
            working = working.Select((item,index) => (Item:item, Index:index, Value:sort.Value(item)))
                .OrderBy(x => x.Value, comparer).ThenBy(x => x.Index).Select(x => x.Item);
        }
        var snapshot = working.ToArray();
        var lastPage = snapshot.Length == 0 ? 0 : (snapshot.Length - 1) / query.PageSize;
        var clamped = query.WithPage(Math.Min(query.PageIndex,lastPage));
        return new GridPage<TItem>(snapshot.Skip(clamped.Offset).Take(clamped.PageSize),snapshot.Length,clamped);
    }

    private static int Compare(object? left, object? right, SortDirection direction)
    {
        if (left is null) return right is null ? 0 : 1;
        if (right is null) return -1;
        var comparable = left.GetType() == right.GetType() && left is IComparable typed
            ? typed.CompareTo(right)
            : StringComparer.CurrentCultureIgnoreCase.Compare(
                Convert.ToString(left,CultureInfo.CurrentCulture),Convert.ToString(right,CultureInfo.CurrentCulture));
        return direction == SortDirection.Descending ? -Math.Sign(comparable) : Math.Sign(comparable);
    }

    public static bool SameQuery(GridQuery left, GridQuery right) =>
        left.PageIndex == right.PageIndex && left.PageSize == right.PageSize &&
        left.SortKey == right.SortKey && left.Direction == right.Direction && left.Search == right.Search;
}
