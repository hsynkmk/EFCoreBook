# Samples

The important claims of the chapters, as tests. If you don't believe a sentence, change the test and see.

```bash
cd samples
dotnet test
```

You need the .NET 10 SDK or newer.

| File | Chapters | Shows |
|---|---|---|
| `Model.cs` | 01 | JSON columns, value conversions, named query filters, row version |
| `Databases.cs` | 07, 04/04 | SQLite in memory, one real database per test run, reading the SQL that EF sends |
| `Interceptors.cs` | 03/06 | Soft delete, counting commands |
| `S02_Querying.cs` | 01/05, 01/08, 02 | Query filters, `LeftJoin`, projections, raw SQL, padded `IN` lists |
| `S03_Saving.cs` | 03 | Tracking, transactions, savepoints, conflicts, deletes, `ExecuteUpdate` |
| `S04_Migrations.cs` | 04 | No missing migration, several instances migrating at once |
| `S05_Performance.cs` | 05 | Pooling with a tenant, batching, `SqlBulkCopy` |

## Which database?

- **SQLite in memory:** needs nothing.
- **SQL Server 2025:** the tests use LocalDB on Windows. Set `EFBOOK_SQLSERVER` to a connection string to
  use another server. If LocalDB is missing or too old, these tests are **skipped**, not failed. If your own
  server can't be reached, they fail.

The run creates a database called `EFCoreBook_<random>` and deletes it at the end. The login must be allowed
to do that, so don't point it at a server that matters.

## See the SQL

Give the context a `SqlLog` and look at `log.Last`:

```csharp
var log = new SqlLog();
await using var ctx = Db.NewContext(log);
await ctx.Blogs.Where(b => b.Views > 10).ToListAsync(Ct);
TestContext.Current.SendDiagnosticMessage(log.Last);   // or set a breakpoint here
```

## Change the model

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add MyChange --context ShopContext
```

There are two contexts, so `--context` is required. The test in `S04_Migrations.cs` fails when you change
the model and forget the migration.

---
▲ [Course home](../README.md)
