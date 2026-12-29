using EzeeUI.Core;

namespace EzeeUI.Blazor.Demo;
public record Customer(int CustomerId,string CustomerName,string City,decimal NetTotal,bool Active,DateTime Joined,string PasswordHash)
{
    public static Customer[] Create(int count = 100)
    {
        string[] names = ["Amelia", "Noah", "Olivia", "Liam", "Sophia", "Lucas", "Mia", "Ethan"];
        string[] cities = ["Austin", "Toronto", "Seattle", "Dublin", "Oslo", "Dubai"];
        return Enumerable.Range(1,count).Select(i => new Customer(i,
            $"Customer {i:000} · {names[(i-1)%names.Length]}",cities[(i-1)%cities.Length],
            25.0m+i*13.37m,i%4!=0,new DateTime(2026,1,1).AddDays(i-1),"synthetic-placeholder-not-displayed")).ToArray();
    }
}

public sealed class SampleRemoteSource : IGridDataSource<Customer>
{
    private readonly Customer[] _all = Customer.Create();
    public static IReadOnlyList<string> SearchFields { get; } = [nameof(Customer.CustomerName),nameof(Customer.City)];
    public int Calls { get; private set; }
    public async Task<GridPage<Customer>> QueryAsync(GridQuery query,CancellationToken cancellationToken)
    {
        Calls++;
        // Simulates asynchronous latency. The demo has no external endpoint or customer data.
        await Task.Delay(80,cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        // A real provider should enforce tenant/permission and sort-key allowlists on its server.
        var result = GridModel<Customer>.LocalPage(_all,GridModel<Customer>.ResolveColumns(),query,SearchFields);
        return new GridPage<Customer>(result.Query.PageIndex == query.PageIndex ? result.Items : [],result.TotalCount,query);
    }
}
