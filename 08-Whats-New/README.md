# Module 08 — What's New

> A curated reference of the meaningful changes in **EF Core 8, 9, 10 and 11**.

The rest of the course teaches *concepts* with modern code. This module is the **release-notes
companion**: a focused tour of what each version added, in plain English, with the SQL it emits
and the gotchas it brings.

## Contents

| # | Topic | One-liner |
|---|-------|-----------|
| 01 | [EF Core 10](01.EF-Core-10.md) | **Vector data**, **SQL Server 2025 JSON type**, **LeftJoin/RightJoin**, **named filters**, ExecuteUpdate with normal lambdas + JSON, parameterized-collection padding, Cosmos full-text |
| 02 | [EF Core 9](02.EF-Core-9.md) | Read-only primitive collections, `EF.Constant`, inlined subqueries, migration lock, `UseAzureSql`, Cosmos rewrite, `$type` discriminator, `ToPageAsync` |
| 03 | [EF Core 8](03.EF-Core-8.md) | Complex types, primitive collections, **HierarchyId**, `DateOnly`/`TimeOnly`, `SqlQuery<T>`, sentinel values |
| 04 | [Version Compatibility Cheatsheet](04.Version-Compatibility-Cheatsheet.md) | LTS/STS lifecycle, .NET target matrix, upgrade tips |
| 05 | [EF Core 11](05.EF-Core-11.md) | JSON, vector and full-text **indexes**, `FullJoin`, `MaxByAsync`, complex types everywhere, breaking changes |

Upgrading? Start with the cheatsheet (04), then read the page of the version you go to.

## After this module you can

- Recognize and use every headline feature from EF 8 → EF 11.
- Match a feature to the version it requires.
- Plan an upgrade path that respects LTS support windows.

---
◀ Prev: [07 — Testing](../07-Testing/README.md) · ▲ [Course home](../README.md) · ▶ Next: [09 — Beyond](../09-Beyond/README.md)
