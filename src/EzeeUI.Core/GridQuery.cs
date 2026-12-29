using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EzeeUI.Core
{
    public enum SortDirection { Ascending, Descending }

    /// <summary>A bounded, zero-based page query. Treat SortKey and Search as untrusted input on the server.</summary>
    public sealed class GridQuery
    {
        public GridQuery(int pageIndex = 0, int pageSize = 25, string sortKey = null,
            SortDirection direction = SortDirection.Ascending, string search = "",
            IReadOnlyList<string> searchFields = null, IReadOnlyList<GridFilter> filters = null)
        {
            if (pageIndex < 0) throw new ArgumentOutOfRangeException(nameof(pageIndex));
            if (pageSize < 1 || pageSize > 250) throw new ArgumentOutOfRangeException(nameof(pageSize));
            if ((long)pageIndex * pageSize > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(pageIndex));
            if (!Enum.IsDefined(typeof(SortDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            if (sortKey != null) ValidateKey(sortKey,nameof(sortKey));
            if (search == null || search.Length > 512) throw new ArgumentException("Invalid search.", nameof(search));
            PageIndex = pageIndex; PageSize = pageSize; SortKey = sortKey; Direction = direction; Search = search;
            var fields=(searchFields??Enumerable.Empty<string>()).Take(17).ToArray();
            var requested=(filters??Enumerable.Empty<GridFilter>()).Take(33).ToArray();
            if(fields.Length>16 || requested.Length>32)throw new ArgumentException("Too many search fields or column filters.");
            foreach(var field in fields)ValidateKey(field,nameof(searchFields));
            if(fields.Distinct(StringComparer.Ordinal).Count()!=fields.Length)throw new ArgumentException("Duplicate search field.");
            if(requested.Any(x=>x==null)||requested.Select(x=>x.ColumnKey).Distinct(StringComparer.Ordinal).Count()!=requested.Length)throw new ArgumentException("One filter per column is supported.");
            SearchFields=Array.AsReadOnly(fields.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
            Filters=Array.AsReadOnly(requested.OrderBy(x=>x.ColumnKey,StringComparer.Ordinal).ToArray());
        }
        public int PageIndex { get; }
        public int PageSize { get; }
        public int Offset => PageIndex * PageSize;
        public string SortKey { get; }
        public SortDirection Direction { get; }
        public string Search { get; }
        public IReadOnlyList<string> SearchFields { get; }
        public IReadOnlyList<GridFilter> Filters { get; }
        internal static void ValidateKey(string key,string param)
        {
            if(string.IsNullOrWhiteSpace(key)||key.Length>128||key=="__proto__"||key=="constructor"||key=="prototype")throw new ArgumentException("Invalid field key.",param);
        }

        public GridQuery WithPage(int page) => new GridQuery(page, PageSize, SortKey, Direction, Search,SearchFields,Filters);
        public GridQuery WithPageSize(int pageSize) => new GridQuery(0, pageSize, SortKey, Direction, Search,SearchFields,Filters);
        public GridQuery WithSort(string key, SortDirection direction) => new GridQuery(0, PageSize, key, direction, Search,SearchFields,Filters);
        public GridQuery WithSearch(string value) => new GridQuery(0, PageSize, SortKey, Direction, value,SearchFields,Filters);
        public GridQuery WithSearch(string value,IEnumerable<string> searchFields) => new GridQuery(0,PageSize,SortKey,Direction,value,searchFields?.ToArray(),Filters);
        public GridQuery WithFilters(IEnumerable<GridFilter> filters) => new GridQuery(0,PageSize,SortKey,Direction,Search,SearchFields,filters?.ToArray());
    }

    public sealed class GridPage<T>
    {
        public GridPage(IEnumerable<T> items, int totalCount, GridQuery query)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (totalCount < 0) throw new ArgumentOutOfRangeException(nameof(totalCount));
            var rows = items.Take(query.PageSize + 1).ToArray();
            if (rows.Length > query.PageSize || rows.Length > Math.Max(0, totalCount - query.Offset))
                throw new ArgumentException("The result exceeds the requested page or total.", nameof(items));
            Items = Array.AsReadOnly(rows);
            TotalCount = totalCount;
            Query = query;
        }
        public IReadOnlyList<T> Items { get; }
        public int TotalCount { get; }
        public GridQuery Query { get; }
        public int PageCount => TotalCount == 0 ? 0 : (int)(((long)TotalCount + Query.PageSize - 1) / Query.PageSize);
        public bool CanNext => Query.PageIndex + 1 < PageCount;
        public bool CanPrevious => Query.PageIndex > 0;
    }

    /// <summary>Application adapter. Implement paging, sort allowlisting and tenant filters on the server.</summary>
    public interface IGridDataSource<T>
    {
        Task<GridPage<T>> QueryAsync(GridQuery query, CancellationToken cancellationToken);
    }
}
