using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace EFCoreBook.Samples;

public interface ICurrentTenant { int Id { get; set; } }
public class CurrentTenant : ICurrentTenant { public int Id { get; set; } }

/// <summary>Sets the tenant each time a context leaves the pool.</summary>
public class TenantContextFactory(IDbContextFactory<ShopContext> pool, ICurrentTenant tenant)
    : IDbContextFactory<ShopContext> {
    public ShopContext CreateDbContext() {
        var context = pool.CreateDbContext();
        context.TenantId = tenant.Id;
        return context;
    }
}

public class Performance(SqlServerDatabase db) : SqlServerTest(db) {
    [Fact]
    public void A_pooled_context_keeps_your_own_state_so_the_factory_sets_the_tenant() {
        var services = new ServiceCollection();
        services.AddPooledDbContextFactory<ShopContext>(o =>
            o.UseSqlServer(Db.ConnectionString, sql => SqlServerDatabase.Configure(sql)));
        services.AddScoped<ICurrentTenant, CurrentTenant>();
        services.AddScoped<TenantContextFactory>();
        services.AddScoped(sp => sp.GetRequiredService<TenantContextFactory>().CreateDbContext());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        ShopContext first;
        using (var request = provider.CreateScope()) {
            request.ServiceProvider.GetRequiredService<ICurrentTenant>().Id = 3;
            first = request.ServiceProvider.GetRequiredService<ShopContext>();
            first.ChangeTracker.AutoDetectChangesEnabled = false;
        }

        // Straight from the pool: EF reset its own settings, not our property
        using (var raw = provider.GetRequiredService<IDbContextFactory<ShopContext>>().CreateDbContext()) {
            Assert.Same(first, raw);
            Assert.True(raw.ChangeTracker.AutoDetectChangesEnabled);
            Assert.Equal(3, raw.TenantId);
        }

        using (var request = provider.CreateScope()) {
            request.ServiceProvider.GetRequiredService<ICurrentTenant>().Id = 7;
            Assert.Equal(7, request.ServiceProvider.GetRequiredService<ShopContext>().TenantId);
        }
    }

    [Fact]
    public async Task A_thousand_inserts_are_24_commands() {
        var counter = new CommandCounter();
        await using var ctx = Db.NewContext(interceptors: counter);
        ctx.Stock.AddRange(Enumerable.Range(0, 1000).Select(i => new StockItem { Sku = $"batch-{i}" }));
        await ctx.SaveChangesAsync(Ct);
        Assert.Equal(24, counter.Count);         // at most 42 rows per command
    }

    [Fact]
    public async Task SqlBulkCopy_inserts_without_EF() {
        var rows = new DataTable();
        rows.Columns.Add("Sku", typeof(string));
        rows.Columns.Add("Stock", typeof(int));
        for (var i = 0; i < 5_000; i++) rows.Rows.Add("bulk", i);

        using var bulk = new SqlBulkCopy(Db.ConnectionString) { DestinationTableName = "Stock" };
        bulk.ColumnMappings.Add("Sku", "Sku");
        bulk.ColumnMappings.Add("Stock", "Stock");
        await bulk.WriteToServerAsync(rows, Ct);

        await using var ctx = Db.NewContext();
        Assert.Equal(5_000, await ctx.Stock.CountAsync(s => s.Sku == "bulk", Ct));
    }
}
