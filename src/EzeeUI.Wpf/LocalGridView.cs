using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    /// <summary>Finite, homogeneous DTO rows only. Snapshot local inputs; do not use for database/remote paging.</summary>
    internal sealed class LocalGridView
    {
        internal const int MaximumRows = 50000;
        readonly object[] _rows;
        readonly Type _itemType;
        readonly PropertyDescriptor[] _properties;
        readonly PropertyDescriptor[] _searchFields;
        

        public LocalGridView(IEnumerable source, IEnumerable<string> hiddenColumns, IEnumerable<string> searchFields)
        {
            var hidden = new HashSet<string>(hiddenColumns ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (source == null) { _rows = new object[0]; _itemType = typeof(object); _properties = new PropertyDescriptor[0]; _searchFields = new PropertyDescriptor[0]; return; }
            _rows = source.Cast<object>().Take(MaximumRows + 1).ToArray();
            if (_rows.Length > MaximumRows) throw new LocalGridException("Local mode supports at most 50,000 rows. Use the remote paging adapter for larger sources.");
            _itemType = FindItemType(source.GetType()) ?? (_rows.Length > 0 ? _rows[0]?.GetType() : null) ?? typeof(object);
            if (_itemType == typeof(object) && _rows.Length > 0) _itemType = _rows[0]?.GetType() ?? typeof(object);
            if (_rows.Any(row => row == null || !_itemType.IsInstanceOfType(row))) throw new LocalGridException("Local grid requires non-null rows of one compatible DTO type.");
            _properties = TypeDescriptor.GetProperties(_itemType).Cast<PropertyDescriptor>()
                .Where(p => p.IsBrowsable && GridColumnDefaults.ShouldInfer(p.Name, p.PropertyType) && !hidden.Contains(p.Name)).ToArray();
            var allowed = searchFields == null ? null : new HashSet<string>(searchFields, StringComparer.OrdinalIgnoreCase);
            _searchFields = _properties.Where(p => p.PropertyType == typeof(string) && (allowed == null || allowed.Contains(p.Name))).ToArray();
        }

        static Type FindItemType(Type sourceType)
        {
            if (sourceType.IsArray) return sourceType.GetElementType();
            if (sourceType.IsGenericType && sourceType.GetGenericTypeDefinition() == typeof(IEnumerable<>)) return sourceType.GetGenericArguments()[0];
            var sequence = sourceType.GetInterfaces().FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            return sequence?.GetGenericArguments()[0];
        }

        public bool CanSort(string key) => !string.IsNullOrEmpty(key) && _properties.Any(p => p.Name == key);

        public GridSnapshot Query(GridQuery query)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            var needle = query.Search.Trim();
            IEnumerable<object> filtered = _rows;
            if (needle.Length > 0)
                filtered = filtered.Where(row => _searchFields.Any(p => Match(p.GetValue(row), needle)));
            var all = filtered.ToArray();
            var sort = _properties.FirstOrDefault(p => p.Name == query.SortKey);
            IEnumerable<object> ordered = all;
            if (sort != null)
            {
                var comparer = new ValueComparer();
                ordered = query.Direction == SortDirection.Ascending
                    ? all.OrderBy(row => sort.GetValue(row), comparer)
                    : all.OrderByDescending(row => sort.GetValue(row), comparer);
            }
            var last = all.Length == 0 ? 0 : (all.Length - 1) / query.PageSize;
            var page = Math.Min(query.PageIndex, last);
            var visible = ordered.Skip(page * query.PageSize).Take(query.PageSize).ToArray();
            var typed = Array.CreateInstance(_itemType, visible.Length);
            for (var i = 0; i < visible.Length; i++) typed.SetValue(visible[i], i);
            return new GridSnapshot(typed, all.Length, page);
        }

        static bool Match(object value, string needle) => value is string text && text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        sealed class ValueComparer : IComparer<object>
        {
            public int Compare(object x, object y)
            {
                if (ReferenceEquals(x, y)) return 0;
                if (x == null) return -1;
                if (y == null) return 1;
                if (x is string a && y is string b) return StringComparer.OrdinalIgnoreCase.Compare(a, b);
                if (x is IComparable comparable && x.GetType() == y.GetType()) return comparable.CompareTo(y);
                return StringComparer.OrdinalIgnoreCase.Compare(Convert.ToString(x, CultureInfo.InvariantCulture), Convert.ToString(y, CultureInfo.InvariantCulture));
            }
        }
    }
    internal sealed class LocalGridException : Exception { internal LocalGridException(string message) : base(message) { } }
    internal sealed class GridSnapshot
    {
        internal GridSnapshot(Array rows, int count, int page) { Rows = rows; Count = count; Page = page; }
        internal Array Rows { get; }
        internal int Count { get; }
        internal int Page { get; }
    }
}
