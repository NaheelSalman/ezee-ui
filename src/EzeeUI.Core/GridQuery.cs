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
            SortDirection direction = SortDirection.Ascending, string search = "")
        {
            if (pageIndex < 0) throw new ArgumentOutOfRangeException(nameof(pageIndex));
            if (pageSize < 1 || pageSize > 250) throw new ArgumentOutOfRangeException(nameof(pageSize));
            if ((long)pageIndex * pageSize > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(pageIndex));
            if (!Enum.IsDefined(typeof(SortDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            if (sortKey != null && (string.IsNullOrWhiteSpace(sortKey) || sortKey.Length > 128)) throw new ArgumentException("Invalid sort key.", nameof(sortKey));
            if (search == null || search.Length > 512) throw new ArgumentException("Invalid search.", nameof(search));
            PageIndex = pageIndex; PageSize = pageSize; SortKey = sortKey; Direction = direction; Search = search;
        }
        public int PageIndex { get; }
        public int PageSize { get; }
        public int Offset => PageIndex * PageSize;
        public string SortKey { get; }
        public SortDirection Direction { get; }
        public string Search { get; }

        public GridQuery WithPage(int page) => new GridQuery(page, PageSize, SortKey, Direction, Search);
        public GridQuery WithPageSize(int pageSize) => new GridQuery(0, pageSize, SortKey, Direction, Search);
        public GridQuery WithSort(string key, SortDirection direction) => new GridQuery(0, PageSize, key, direction, Search);
        public GridQuery WithSearch(string value) => new GridQuery(0, PageSize, SortKey, Direction, value);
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
