using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;

[assembly: AssemblyFixture(typeof(EFCoreBook.Samples.SqlServerDatabase))]

namespace EFCoreBook.Samples;

/// <summary>Keeps the SQL that EF sends, so that tests can look at it.</summary>
public class SqlLog {
    public List<string> Commands { get; } = [];
    public string Last => Commands[^1];

    public void AddTo(DbContextOptionsBuilder options) =>
        options.LogTo(
            (id, _) => id == RelationalEventId.CommandExecuting,
            data => Commands.Add(((CommandEventData)data).Command.CommandText));
}

/// <summary>Module 07: a SQLite database in memory. It lives as long as the connection is open.</summary>
public abstract class SqliteTest : IDisposable {
    private readonly SqliteConnection _connection = new("Filename=:memory:");
    protected SqlLog Sql { get; } = new();

    protected SqliteTest() {
        _connection.Open();
        using var ctx = NewContext();
        ctx.Database.EnsureCreated();
    }

    protected BloggingContext NewContext(int tenantId = 1) {
        var options = new DbContextOptionsBuilder<BloggingContext>().UseSqlite(_connection);
        Sql.AddTo(options);
        return new BloggingContext(options.Options) { TenantId = tenantId };
    }

    public void Dispose() {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// One real SQL Server database for the whole test run, built by the migrations. Tests use their own rows.
/// Set EFBOOK_SQLSERVER to a connection string to use another server than LocalDB.
/// </summary>
public class SqlServerDatabase : IAsyncLifetime {
    private const string LocalDb = @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;Connect Timeout=15";
    private static readonly string? Configured = Environment.GetEnvironmentVariable("EFBOOK_SQLSERVER");

    public string ConnectionString { get; } = new SqlConnectionStringBuilder(Configured ?? LocalDb) {
        InitialCatalog = $"EFCoreBook_{Guid.NewGuid():N}",
        ApplicationName = "EFCoreBook.Samples",
    }.ConnectionString;

    public string? SkipReason { get; private set; }

    public async ValueTask InitializeAsync() {
        try {
            await using var ctx = NewContext();
            await ctx.Database.MigrateAsync();
        } catch (Exception e) when (Configured is null && e is SqlException or PlatformNotSupportedException) {
            SkipReason = $"No SQL Server 2025 on LocalDB; set EFBOOK_SQLSERVER. ({e.Message.Split('\n')[0].Trim()})";
        }
    }

    public ShopContext NewContext(
        SqlLog? log = null, bool retry = false, params IInterceptor[] interceptors) {
        var options = new DbContextOptionsBuilder<ShopContext>().UseSqlServer(ConnectionString, sql => Configure(sql, retry));
        log?.AddTo(options);
        return new ShopContext(options.AddInterceptors(interceptors).Options);
    }

    public static void Configure(SqlServerDbContextOptionsBuilder sql, bool retry = false) {
        sql.UseCompatibilityLevel(170);                       // json columns; needs SQL Server 2025
        if (retry) sql.EnableRetryOnFailure();
    }

    public async ValueTask DisposeAsync() {
        if (SkipReason is null) {
            await using var ctx = NewContext();
            await ctx.Database.EnsureDeletedAsync();
        }
        GC.SuppressFinalize(this);
    }
}

public abstract class SqlServerTest(SqlServerDatabase db) : IAsyncLifetime {
    protected SqlServerDatabase Db { get; } = db;
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() {
        if (Db.SkipReason is { } reason) Assert.Skip(reason);
        return default;
    }

    public virtual ValueTask DisposeAsync() {
        GC.SuppressFinalize(this);
        return default;
    }
}

/// <summary>Module 04: how "dotnet ef" creates the context.</summary>
public class ShopContextFactory : IDesignTimeDbContextFactory<ShopContext> {
    public ShopContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ShopContext>()
            .UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=EFCoreBook_Design;Trusted_Connection=True",
                sql => SqlServerDatabase.Configure(sql))
            .Options);
}
