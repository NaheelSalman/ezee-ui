using EzeeUI.Core;
using EzeeUI.Export;
using System.Globalization;

namespace EzeeUI.Export.Demo;

public sealed class DemoProvider : IExportProvider
{
    private sealed record Item(int Id, string Customer, string Note, int Amount);
    private static readonly GridQueryPolicy Policy = new(new()
    {
        ["id"] = new(GridValueKind.Number, true, false, []),
        ["customer"] = new(GridValueKind.Text, true, true, [GridFilterOperator.Equals, GridFilterOperator.StartsWith, GridFilterOperator.Contains]),
        ["amount"] = new(GridValueKind.Number, true, false, [GridFilterOperator.Equals, GridFilterOperator.GreaterOrEqual, GridFilterOperator.LessOrEqual, GridFilterOperator.Between])
    });
    public Task<IExportReader> OpenAsync(string owner, GridQuery query, CancellationToken token)
    {
        // In production use the authenticated tenant and DB row authorization in every read.
        if (owner is not ("demo-alice" or "demo-bob")) throw new ExportRejectedException("Dataset not authorized.");
        try { Policy.Validate(query); } catch (ArgumentException) { throw new ExportRejectedException("Query field or operator not authorized."); }
        int offset = owner == "demo-alice" ? 0 : 100;
        IEnumerable<Item> data = Enumerable.Range(1 + offset, 9).Select(i =>
            new Item(i, "Customer " + i, i == 1 ? "=SUM(1,2)\nLong PDF note: " + new string('x', 1500) + " END-OF-NOTE" : "Order " + i, i * 10));
        if (!string.IsNullOrWhiteSpace(query.Search))
            data = data.Where(x => x.Customer.Contains(query.Search, StringComparison.OrdinalIgnoreCase));
        foreach (var filter in query.Filters)
        {
            if (filter.ColumnKey == "customer") data = data.Where(x => filter.Operation switch
            {
                GridFilterOperator.Equals => x.Customer.Equals(filter.Value, StringComparison.OrdinalIgnoreCase),
                GridFilterOperator.StartsWith => x.Customer.StartsWith(filter.Value, StringComparison.OrdinalIgnoreCase),
                _ => x.Customer.Contains(filter.Value, StringComparison.OrdinalIgnoreCase)
            });
            if (filter.ColumnKey == "amount")
            {
                decimal value = decimal.Parse(filter.Value, CultureInfo.InvariantCulture);
                data = data.Where(x => filter.Operation switch
                {
                    GridFilterOperator.Equals => x.Amount == value,
                    GridFilterOperator.GreaterOrEqual => x.Amount >= value,
                    GridFilterOperator.LessOrEqual => x.Amount <= value,
                    GridFilterOperator.Between => x.Amount >= value && x.Amount <= decimal.Parse(filter.SecondValue, CultureInfo.InvariantCulture),
                    _ => false
                });
            }
        }
        Func<Item, IComparable> sort = query.SortKey switch { "customer" => x => x.Customer, "amount" => x => x.Amount, _ => x => x.Id };
        var sorted = query.Direction == SortDirection.Descending ? data.OrderByDescending(sort).ThenBy(x => x.Id) : data.OrderBy(sort).ThenBy(x => x.Id);
        return Task.FromResult<IExportReader>(new Reader(sorted.ToArray()));
    }
    private sealed class Reader(Item[] items) : IExportReader
    {
        public IReadOnlyList<string> Columns { get; } = ["Id", "Customer", "Note", "Amount"];
        public async Task<GridPage<ExportRow>> QueryAsync(GridQuery query, CancellationToken token)
        {
            // Deliberate simulated latency only in this sample data provider, not the export service.
            await Task.Delay(60, token);
            return new GridPage<ExportRow>(items.Skip(query.Offset).Take(query.PageSize).Select(x =>
                new ExportRow([x.Id.ToString(CultureInfo.InvariantCulture), x.Customer, x.Note, x.Amount.ToString(CultureInfo.InvariantCulture)])), items.Length, query);
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
