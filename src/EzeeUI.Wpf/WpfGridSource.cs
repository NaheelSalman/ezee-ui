using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    /// <summary>Host-owned mapping from a displayed DTO property to a query field key. This is not server authorization.</summary>
    public sealed class WpfGridField
    {
        readonly GridFilterOperator[] _operators;
        public WpfGridField(string propertyName, string key, string label, GridValueKind? kind,
            bool sortable = true, bool globalSearchable = false, IEnumerable<GridFilterOperator> permittedOperators = null)
        {
            if (string.IsNullOrWhiteSpace(propertyName) || propertyName.Length > 128 || string.IsNullOrWhiteSpace(key) || key.Length > 128 || key == "__proto__" || key == "constructor" || key == "prototype")
                throw new ArgumentException("A valid displayed property and query field key are required.");
            if (globalSearchable && kind != GridValueKind.Text) throw new ArgumentException("Only displayed text fields may be globally searched.");
            if (kind.HasValue && !Enum.IsDefined(typeof(GridValueKind), kind.Value)) throw new ArgumentException("Invalid field kind.");
            _operators = (permittedOperators ?? Enumerable.Empty<GridFilterOperator>()).Distinct().ToArray();
            if (_operators.Any(op => !kind.HasValue || !Enum.IsDefined(typeof(GridFilterOperator), op) || !GridFilter.Supports(kind.Value, op)))
                throw new ArgumentException("Invalid filter operator for this field.");
            PropertyName = propertyName; Key = key; Label = string.IsNullOrWhiteSpace(label) ? GridColumnDefaults.Humanize(propertyName) : label;
            Kind = kind; Sortable = sortable; GlobalSearchable = globalSearchable; Operators = Array.AsReadOnly(_operators);
        }
        public string PropertyName { get; }
        public string Key { get; }
        public string Label { get; }
        public GridValueKind? Kind { get; }
        public bool Sortable { get; }
        public bool GlobalSearchable { get; }
        public IReadOnlyList<GridFilterOperator> Operators { get; }
        public bool Allows(GridFilter filter) => filter != null && filter.ColumnKey == Key && Kind == filter.Kind && _operators.Contains(filter.Operation);
        public override string ToString() => Label;
    }

    /// <summary>Typed remote result materialized to one page only, preserving the CLR item type for native columns.</summary>
    public sealed class WpfRemotePage
    {
        public WpfRemotePage(Array items, int totalCount, GridQuery query)
        {
            if (items == null || query == null || totalCount < 0 || items.Rank != 1 || items.Length > query.PageSize || items.Length != Math.Min(query.PageSize, Math.Max(0, totalCount - query.Offset)))
                throw new ArgumentException("Invalid remote page.");
            Items = items; TotalCount = totalCount; Query = query;
        }
        public Array Items { get; }
        public int TotalCount { get; }
        public GridQuery Query { get; }
    }

    public interface IWpfGridSource
    {
        Type RowType { get; }
        IReadOnlyList<WpfGridField> Fields { get; }
        Task<WpfRemotePage> QueryAsync(GridQuery query, CancellationToken cancellationToken);
    }

    /// <summary>Adapts the shared Core data source without fetching or filtering unbounded server rows on the desktop.</summary>
    public sealed class WpfGridSource<T> : IWpfGridSource
    {
        readonly IGridDataSource<T> _source;
        public WpfGridSource(IGridDataSource<T> source, IEnumerable<WpfGridField> fields)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            var list = (fields ?? throw new ArgumentNullException(nameof(fields))).Take(129).ToArray();
            if (list.Length == 0 || list.Length > 128 || list.Any(f => f == null) || list.Select(f => f.Key).Distinct(StringComparer.Ordinal).Count() != list.Length ||
                list.Select(f => f.PropertyName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != list.Length)
                throw new ArgumentException("Unique, bounded displayed fields are required.", nameof(fields));
            var properties = TypeDescriptor.GetProperties(typeof(T));
            foreach (var field in list)
            {
                var property = properties.Find(field.PropertyName, false);
                if (property == null || !property.IsBrowsable || !GridColumnDefaults.ShouldInfer(property.Name, property.PropertyType) ||
                    (field.Kind.HasValue && WpfFieldKinds.KindOf(property.PropertyType) != field.Kind))
                    throw new ArgumentException("A field is not a supported displayed DTO property.", nameof(fields));
            }
            Fields = Array.AsReadOnly(list);
        }
        public Type RowType => typeof(T);
        public IReadOnlyList<WpfGridField> Fields { get; }
        public async Task<WpfRemotePage> QueryAsync(GridQuery query, CancellationToken cancellationToken)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            var page = await _source.QueryAsync(query, cancellationToken).ConfigureAwait(false);
            if (page == null || !WpfGridQuery.Equals(page.Query, query)) throw new InvalidOperationException("Provider returned a mismatched query.");
            var rows = page.Items.ToArray();
            if (rows.Any(x => ReferenceEquals(x, null))) throw new InvalidOperationException("Provider returned a null DTO.");
            return new WpfRemotePage(rows, page.TotalCount, query);
        }
    }

    internal static class WpfFieldKinds
    {
        internal static GridValueKind? KindOf(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type == typeof(string)) return GridValueKind.Text;
            if (type == typeof(bool)) return GridValueKind.Boolean;
            if (type == typeof(DateTime) || type == typeof(DateTimeOffset)) return GridValueKind.Date;
            if (type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort) ||
                type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong) ||
                type == typeof(float) || type == typeof(double) || type == typeof(decimal)) return GridValueKind.Number;
            return null;
        }
        internal static GridFilterOperator[] Operators(Type type)
        {
            var kind = KindOf(type);
            if (!kind.HasValue) return new GridFilterOperator[0];
            var nullable = !type.IsValueType || Nullable.GetUnderlyingType(type) != null;
            return Enum.GetValues(typeof(GridFilterOperator)).Cast<GridFilterOperator>()
                .Where(x => GridFilter.Supports(kind.Value, x) && (nullable || x != GridFilterOperator.IsNull && x != GridFilterOperator.IsNotNull)).ToArray();
        }
    }

    internal static class WpfGridQuery
    {
        public static bool Equals(GridQuery a, GridQuery b)
        {
            return a != null && b != null && a.PageIndex == b.PageIndex && a.PageSize == b.PageSize &&
                a.SortKey == b.SortKey && a.Direction == b.Direction && a.Search == b.Search &&
                a.SearchFields.SequenceEqual(b.SearchFields) && a.Filters.Count == b.Filters.Count &&
                a.Filters.Zip(b.Filters, (x, y) => x.ColumnKey == y.ColumnKey && x.Kind == y.Kind && x.Operation == y.Operation &&
                    x.Value == y.Value && x.SecondValue == y.SecondValue).All(x => x);
        }
    }
}
