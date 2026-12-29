# Ezee query policy: performance and safety

The grid does not know your database indexes or access rights. **Never run an OR-based contains search across every database column** and never concatenate field names into SQL. Configure searchable text columns backed by suitable indexes, database full-text search or an indexed search representation. For SQL Server, a left-anchored prefix may be index-friendly in a suitable collation/query plan; leading wildcard contains, functions applied to indexed columns, and broad OR conditions may cause scans. Check real execution plans on realistic data and keep a stable secondary sort key. The component cannot guarantee a database query plan.

## Angular

Local data renders automatically; inferred global search searches text columns only. For managed remote mode:

```html
<ezee-data-grid [source]="loadCustomers"
  [globalSearchFields]="['customerName','city']" [columns]="customerColumns">
</ezee-data-grid>
```

Remote global search is disabled by default unless approved text field keys are supplied (or the controlled query explicitly contains them). Optional column definitions specify `filterKind` and `filterOperators`; remote column filters require explicit schema, while local mode infers simple kinds. Changing search/filters resets the page. Global fields are OR'ed by the provider; filters combine with AND. Number intervals, date intervals, bool, text and null operators use explicit values rather than untyped SQL.

The remote provider receives an immutable query:

```json
{
  "pageIndex": 0, "pageSize": 25, "sortKey": "customerName", "direction": "ascending",
  "search": "Ali", "searchFields": ["customerName"],
  "filters": [
    {"columnKey":"balance","kind":"number","operation":"between","value":"50","secondValue":"90"},
    {"columnKey":"active","kind":"boolean","operation":"equals","value":"true"}
  ]
}
```

Values are invariant strings; date uses `yyyy-MM-dd`, numbers use decimal syntax, boolean uses `true`/`false`. The UI page count uses the filtered result's exact total, not the visible page. A separate controlled remote mode accepts an application-provided page.

## ASP.NET/.NET

Define server field policy from known application metadata, not a client schema. Example:

```csharp
var policy = new GridQueryPolicy(new Dictionary<string,GridFieldPolicy>
{
    ["customerName"] = new(GridValueKind.Text, sortable:true,
        globalSearchable:true, new[] { GridFilterOperator.StartsWith, GridFilterOperator.Equals }),
    ["balance"] = new(GridValueKind.Number, sortable:true,
        globalSearchable:false, new[] { GridFilterOperator.Between, GridFilterOperator.GreaterOrEqual }),
    ["active"] = new(GridValueKind.Boolean, sortable:false,
        globalSearchable:false, new[] { GridFilterOperator.Equals })
});
var authorizedQuery = policy.Validate(query);
```

Map the authorized keys to static parameterized LINQ/SQL expressions and enforce authorization/tenant scope before filtering. Do not grant database access to every reflected display property. A request with global search text and no allowlisted fields is rejected. Filtering an unauthorized field or operator is rejected. The immutable query maintains filters/sort/search fields through paging and can be captured for exports.

This build has real Angular HTTP smoke tests with a synthetic finite dataset and .NET core compatibility/validation checks. It does not claim actual database indexing performance until application-specific query plans/benchmarks are verified.
