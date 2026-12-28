# Facts That Age

Versions, support dates and licences go out of date first, so they are listed here with their source and the
date of the next check. `python -I scripts/check_facts.py` lists what is overdue, and a monthly GitHub job
runs it. When you check a row: open the source, correct the chapters if needed, and set both dates.

The versions the code uses are pinned in
[`samples/EFCoreBook.Samples.csproj`](samples/EFCoreBook.Samples.csproj). Run the tests after each update.

## EF Core and .NET

| Fact | Source | Used in | Checked | Check again |
|---|---|---|---|---|
| EF Core 10 is the LTS version, supported until November 10, 2028 (10.0.16) | [Releases](https://learn.microsoft.com/ef/core/what-is-new/) | README, 08/04 | 2026-12-28 | 2027-11-15 |
| EF Core 11 is the newest version (11.0.1). It needs .NET 11 and is supported until November 2028 | [Releases](https://learn.microsoft.com/ef/core/what-is-new/) | 08/04, 08/05 | 2026-12-28 | 2027-11-15 |
| EF Core 8 and 9 are out of support since November 10, 2026 | [.NET policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) | 08/02, 08/03, 08/04 | 2026-12-28 | 2027-11-15 |
| EF Core 11 uses `Microsoft.Data.SqlClient` 7; sign-in with Entra ID needs the extra package `Microsoft.Data.SqlClient.Extensions.Azure` | [Breaking changes](https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/breaking-changes) | 08/05 | 2026-12-28 | 2027-11-15 |

## Providers and libraries

| Fact | Source | Used in | Checked | Check again |
|---|---|---|---|---|
| The last stable `Pomelo.EntityFrameworkCore.MySql` is for EF Core 9 | [NuGet](https://www.nuget.org/packages/Pomelo.EntityFrameworkCore.MySql) | 00/04, 08/04 | 2026-12-28 | 2027-03-31 |
| `MySql.EntityFrameworkCore` (Oracle) has a version for EF Core 10 | [NuGet](https://www.nuget.org/packages/MySql.EntityFrameworkCore) | 00/04 | 2026-12-28 | 2027-06-30 |
| `Npgsql.EntityFrameworkCore.PostgreSQL` has a version for EF Core 11 | [NuGet](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL) | 00/04 | 2026-12-28 | 2027-11-30 |
| `EFCore.BulkExtensions` has two licences and is free only under conditions; `linq2db.EntityFrameworkCore` is MIT | [NuGet](https://www.nuget.org/packages/EFCore.BulkExtensions) | 05/04 | 2026-12-28 | 2027-06-30 |
| `OpenTelemetry.Instrumentation.EntityFrameworkCore` is still a beta; the SqlClient one is stable | [NuGet](https://www.nuget.org/packages/OpenTelemetry.Instrumentation.EntityFrameworkCore) | 02/07, 05/05, 06/03 | 2026-12-28 | 2027-06-30 |
| Testcontainers 4: the builders without an image argument are obsolete | [NuGet](https://www.nuget.org/packages/Testcontainers.MsSql) | 07/03 | 2026-12-28 | 2027-12-31 |

## Databases and tools

| Fact | Source | Used in | Checked | Check again |
|---|---|---|---|---|
| The `json` and `vector` types need SQL Server 2025 (compatibility level 170) or Azure SQL | [Docs](https://learn.microsoft.com/ef/core/what-is-new/ef-core-10.0/whatsnew) | 01/10, 01/12 | 2026-12-28 | 2027-12-31 |
| Azure Data Studio was retired on February 28, 2026; use VS Code with the MSSQL extension | [Docs](https://learn.microsoft.com/azure-data-studio/whats-happening-azure-data-studio) | 05/05 | 2026-12-28 | 2028-12-31 |
