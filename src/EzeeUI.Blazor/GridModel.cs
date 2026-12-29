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
            item => item is null ? null : p.GetValue(item)) { FilterKind = Kind(p.PropertyType) })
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
            var configured = globalSearchFields ?? (query.SearchFields.Count > 0 ? query.SearchFields : null);
            var allowlist = configured is null ? null : new HashSet<string>(configured,StringComparer.Ordinal);
            var searchColumns = columns.Where(c => allowlist is null || allowlist.Contains(c.Key)).ToArray();
            working = working.Where(item => searchColumns.Any(c => c.Value(item) is string text &&
                text.Contains(search,StringComparison.CurrentCultureIgnoreCase)));
        }

        foreach (var filter in query.Filters)
        {
            var column = columns.SingleOrDefault(c => c.Key == filter.ColumnKey && c.FilterKind == filter.Kind && c.AllowedOperators.Contains(filter.Operation))
                ?? throw new ArgumentException("Filter field or operator is not allowed.");
            working = working.Where(row => Matches(column.Value(row),filter));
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

    private static GridValueKind? Kind(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type == typeof(char)) return GridValueKind.Text;
        if (type == typeof(bool)) return GridValueKind.Boolean;
        if (type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly)) return GridValueKind.Date;
        if (type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort) ||
            type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong) ||
            type == typeof(decimal) || type == typeof(float) || type == typeof(double)) return GridValueKind.Number;
        return null;
    }

    private static bool Matches(object? raw, GridFilter filter)
    {
        if (filter.Operation == GridFilterOperator.IsNull) return raw is null;
        if (filter.Operation == GridFilterOperator.IsNotNull) return raw is not null;
        if (raw is null) return false;
        var a = filter.Value!;
        var b = filter.SecondValue;
        if (filter.Kind == GridValueKind.Text)
        {
            var text = Convert.ToString(raw,CultureInfo.InvariantCulture) ?? "";
            return filter.Operation switch
            {
                GridFilterOperator.Contains => text.Contains(a,StringComparison.CurrentCultureIgnoreCase),
                GridFilterOperator.StartsWith => text.StartsWith(a,StringComparison.CurrentCultureIgnoreCase),
                GridFilterOperator.Equals => text.Equals(a,StringComparison.CurrentCultureIgnoreCase),
                GridFilterOperator.NotEquals => !text.Equals(a,StringComparison.CurrentCultureIgnoreCase),
                _ => false
            };
        }
        if (filter.Kind == GridValueKind.Boolean) return raw is bool flag && flag == (a == "true");
        int cmp, end = 0;
        if (filter.Kind == GridValueKind.Number)
        {
            if (!decimal.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out var num)) return false;
            cmp = num.CompareTo(decimal.Parse(a,CultureInfo.InvariantCulture));
            if (b is not null) end = num.CompareTo(decimal.Parse(b,CultureInfo.InvariantCulture));
        }
        else
        {
            var date = raw switch { DateOnly d => d, DateTime d => DateOnly.FromDateTime(d), DateTimeOffset d => DateOnly.FromDateTime(d.DateTime), _ => (DateOnly?)null };
            if (date is null) return false;
            cmp = date.Value.CompareTo(DateOnly.ParseExact(a,"yyyy-MM-dd",CultureInfo.InvariantCulture));
            if (b is not null) end = date.Value.CompareTo(DateOnly.ParseExact(b,"yyyy-MM-dd",CultureInfo.InvariantCulture));
        }
        return filter.Operation switch { GridFilterOperator.Equals => cmp==0, GridFilterOperator.NotEquals => cmp!=0,
            GridFilterOperator.GreaterOrEqual => cmp>=0, GridFilterOperator.LessOrEqual => cmp<=0,
            GridFilterOperator.Between => cmp>=0 && end<=0, _ => false };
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
        left.SortKey == right.SortKey && left.Direction == right.Direction && left.Search == right.Search &&
        left.SearchFields.SequenceEqual(right.SearchFields,StringComparer.Ordinal) &&
        left.Filters.Select(f => (f.ColumnKey,f.Kind,f.Operation,f.Value,f.SecondValue))
            .SequenceEqual(right.Filters.Select(f => (f.ColumnKey,f.Kind,f.Operation,f.Value,f.SecondValue)));
}
