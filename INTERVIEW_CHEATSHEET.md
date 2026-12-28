# 🚀 EF Core Interview Cheat Sheet

**Read this the morning of the interview.** Every concept compressed. Targets **EF Core 10** (LTS) with
EF 11 notes. Drill into the [full course](README.md) if a row feels rusty.

> 💡 The #1 thing interviewers probe: **do you understand that EF emits SQL, and can you control
> it?** Always be ready to say what SQL a LINQ query generates and how you'd diagnose a slow one.

---

## 1. The mental model (say this out loud)
EF Core is an **ORM**: LINQ + entities + **change tracking** + **migrations**, translating to SQL
via a **provider**. It's a *leaky abstraction over SQL — on purpose*. You ignore SQL until you
can't; seniors always can read it.

---

## 2. DbContext & lifetimes
- `DbContext` = **unit of work** + change tracker + `DbSet<T>`. **Scoped, short-lived, NOT
  thread-safe.**
- `AddDbContext` (scoped, default) · `AddDbContextPool` (perf, stateless context) ·
  `AddDbContextFactory` (background/parallel/Blazor).
- **Captive dependency** = singleton holding a scoped context → the classic bug. Fix: inject
  `IDbContextFactory<T>`.

---

## 3. Querying — the perf fundamentals
| Habit | Why |
|-------|-----|
| Project to DTOs (`Select`) | fewer columns, nothing tracked |
| `AsNoTracking()` when you return entities | no snapshots |
| Filter/sort/paginate **before** `ToListAsync` | DB does the work |
| Keyset pagination (`Where(id > last)`) | beats `Skip` for deep pages |
| `Include` / projection / `AsSplitQuery` | kill **N+1** & cartesian explosion |

```csharp
var dtos = await ctx.Blogs
    .Where(b => b.Views > 1000)
    .OrderByDescending(b => b.Views).Take(50)
    .Select(b => new BlogDto(b.Id, b.Title))
    .ToListAsync();
```

---

## 4. Loading strategies
- **Eager** `Include`/`ThenInclude` — one query (LEFT JOIN). Two collections → **`AsSplitQuery`**.
- **Explicit** `ctx.Entry(x).Collection(...).LoadAsync()` — load on demand.
- **Lazy** (proxies) — easy, but the #1 source of **N+1**. Off by default; keep it off.
- **Projection** often beats `Include`.

---

## 5. Saving & change tracking
- States: **Added / Unchanged / Modified / Deleted / Detached.**
- EF emits **only changed columns**: `DetectChanges` compares each entity with its snapshot.
- `Update(entity)` writes **every** column — for partial, mutate-tracked or `ExecuteUpdate`.
- `AsNoTracking` + mutate + `SaveChanges` = **does nothing** (entity not tracked).

---

## 6. Bulk operations (EF 7+, big in EF 10)
```csharp
await ctx.Orders.Where(o => o.Old).ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, "Archived"));
await ctx.Sessions.Where(s => s.Expired).ExecuteDeleteAsync();
```
One SQL statement, runs immediately, no entities loaded, no tracker. **EF 10:** normal lambdas (conditional
sets) + JSON-property updates. ⚠️ bypasses SaveChanges interceptors and concurrency tokens; tracked entities
get stale. Huge jobs: `Take(n)` in a loop. Huge inserts: `SqlBulkCopy` / `COPY`.

---

## 7. Transactions & concurrency
- `SaveChanges` is **implicitly transactional**. Open explicit transactions for multi-step work;
  **savepoints** for partial rollback (`SaveChanges` makes one for itself).
- With `EnableRetryOnFailure` (on by default with `UseAzureSql`), wrap explicit transactions in
  `Database.CreateExecutionStrategy().ExecuteAsync(...)` and make them safe to repeat.
- **Optimistic concurrency:** `[Timestamp] byte[] RowVersion;` → `DbUpdateConcurrencyException` →
  resolve (client-wins / store-wins / merge). In a web app the version travels to the client and comes back as
  the **`OriginalValue`**. Counters → atomic `ExecuteUpdate`.

---

## 8. Migrations
- `migrations add` → **review** → `database update`. EF diffs the **model snapshot**, not the DB.
- **Prod:** don't migrate on startup: no review, schema rights for the app, slow and fragile starts. (The
  race is gone: EF 9 added a lock.) Use `migrations script --idempotent` or **bundles** as a gated step.
- **Zero downtime:** **expand-contract** (add nullable → write both → backfill → switch → drop later).
- Review renames (`DropColumn` + `AddColumn` loses data) and new required columns (EF fills in `0` or `''`).

---

## 9. Modeling (features interviewers love)
| Feature | Version | One-liner |
|---------|---------|-----------|
| Complex types | EF 8 | value objects, no key (Address) |
| Primitive collections | EF 8 | `List<string>` → JSON column, LINQ-queryable |
| JSON columns | EF 7 | `.ToJson()` |
| HierarchyId | EF 8 | SQL Server tree data |
| DateOnly/TimeOnly | EF 8 | native `date`/`time` mapping |
| `SqlQuery<T>` | EF 7/8 | raw SQL → primitives / DTOs |
| Migration lock | EF 9 | two instances no longer migrate at once |
| `UseAzureSql` | EF 9 | Azure defaults, retries on |
| **Vector data** | EF 10 | `vector(n)` + `VECTOR_DISTANCE` (AI/RAG) |
| **SQL 2025 `json` type** | EF 10 | native JSON column |
| **LeftJoin/RightJoin** | EF 10 | clean LINQ joins |
| **Named query filters** | EF 10 | multiple filters, selective bypass |
| **JSON, vector, full-text indexes** | EF 11 | configured in the model (SQL Server 2025) |
| **FullJoin, MaxByAsync** | EF 11 | clean LINQ |
| Complex types with TPT/TPC, in keys and indexes | EF 11 | value objects everywhere |

---

## 10. Production
- **Connection strings** = secrets → user secrets (dev), Key Vault / **Managed Identity** (prod).
  Never in source.
- **`EnableSensitiveDataLogging` = DEV ONLY** (logs PII).
- **`TagWith("...")`** every important query; OpenTelemetry for traces; database check for **readiness**, not
  liveness.
- **`EnableRetryOnFailure`** for cloud DBs. A command timeout isn't retried.
- **DTOs in both directions**; put the user's id into the `Where`.

---

## 11. Testing
- **Don't mock `DbSet`.** **Avoid the InMemory provider** (it doesn't enforce SQL semantics).
- **The real engine with Testcontainers** is the only test without false results.
- **SQLite in-memory** is the fast alternative for simple queries (keep the connection open!).

---

## 12. EF vs Dapper vs Raw
- **EF** — domain, writes, most queries, migrations.
- **`SqlQuery<T>`** — your own SQL inside EF; **Dapper** — when most of your access is hand-written SQL.
- **SqlBulkCopy / COPY** — very large inserts.
- **Dapper on EF's connection** works, but skips query filters, retries and interceptors.

---

## 13. Anti-patterns to name on sight
Captive DbContext · N+1 · materialize-then-filter · tracking read-only queries · `SaveChanges` in a
loop · generic Repository-over-EF · returning entities from APIs · `Update` with client data · lists without
`Take` · `EnableSensitiveDataLogging` in prod · string-concatenated `FromSqlRaw` · migrate-on-startup ·
sync-over-async (`.Result`).

---

## 14. Likely interview questions
1. **"What SQL does this LINQ generate?"** → describe the `SELECT`/`WHERE`/`JOIN`; mention
   `ToQueryString()`.
2. **"How do you fix N+1?"** → `Include` / projection / `AsSplitQuery`.
3. **"DbContext lifetime?"** → scoped, not thread-safe; captive-dependency trap; factory fix.
4. **"`IQueryable` vs `IEnumerable`?"** → `IQueryable` translates to SQL; `IEnumerable` runs in
   memory. Don't materialize early.
5. **"How do you do optimistic concurrency?"** → `RowVersion` + handle
   `DbUpdateConcurrencyException`.
6. **"Migrations in production?"** → idempotent scripts/bundles, gated step, expand-contract.
7. **"When NOT to use EF?"** → heavy reporting (own SQL), bulk movement (SqlBulkCopy).
8. **"What's new?"** → EF 10: vector data, SQL 2025 JSON type, LeftJoin/RightJoin, named filters,
   ExecuteUpdate improvements. EF 11: JSON/vector/full-text indexes, FullJoin, complex types everywhere.
9. **"Which version would you choose?"** → EF 10 is LTS, EF 11 is STS, both supported to November 2028; EF 8
   and 9 ended in November 2026.
10. **"Two users edit the same row. What happens?"** → last write wins, unless there is a row version; explain
    how it travels through the web form.

---

## 15. 30-second talking point (memorize)
> "EF Core is an ORM that turns LINQ into SQL, tracks changes, and manages schema with migrations —
> a leaky abstraction over SQL, by design. The skill isn't memorizing APIs; it's **knowing the SQL
> EF emits**, choosing tracking/loading/bulk strategies deliberately, diagnosing queries with tags
> and execution plans, and knowing when to write the SQL myself."

---
▲ [Course home](README.md) · 🧭 [Foundations](00-Foundations/README.md) · 🆕 [What's New](08-Whats-New/README.md)
