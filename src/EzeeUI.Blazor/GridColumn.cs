using Microsoft.AspNetCore.Components;
using EzeeUI.Core;
using System.Globalization;

namespace EzeeUI.Blazor;

/// <summary>Explicit column details. The optional template is rendered as Razor, not an HTML string.</summary>
public sealed record GridColumn<TItem>(string Key, string Header, Func<TItem, object?> Value)
{
    public bool Sortable { get; init; } = true;
    public GridValueKind? FilterKind { get; init; }
    // Null means all operators for this kind, [] means filtering unavailable.
    public IReadOnlyList<GridFilterOperator>? FilterOperators { get; init; }
    public IReadOnlyList<GridFilterOperator> AllowedOperators => FilterKind is { } kind
        ? (FilterOperators ?? Enum.GetValues<GridFilterOperator>()).Where(o => GridFilter.Supports(kind,o)).Distinct().ToArray() : [];
    public Func<object?, string>? Formatter { get; init; }
    public RenderFragment<TItem>? Template { get; init; }

    public string Text(TItem item)
    {
        var value = Value(item);
        if (Formatter is not null) return Formatter(value);
        return value switch
        {
            null => "—",
            bool flag => flag ? "Yes" : "No",
            DateTime date => date.ToString("d", CultureInfo.CurrentCulture),
            DateTimeOffset date => date.ToString("d", CultureInfo.CurrentCulture),
            IFormattable formatted => formatted.ToString(null, CultureInfo.CurrentCulture) ?? "",
            _ => value.ToString() ?? ""
        };
    }
}
