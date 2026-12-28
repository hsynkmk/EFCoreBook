# Module 07 — Testing

> Real EF coverage without flaky in-memory lies.

## Contents

| # | Topic | One-liner |
|---|-------|-----------|
| 01 | [Testing Strategy](01.Testing-Strategy.md) | Unit vs integration, what to mock, what *not* to mock |
| 02 | [Unit Testing DbContext](02.Unit-Testing-DbContext.md) | SQLite in-memory done right; the InMemory provider's lies |
| 03 | [Integration Testing with Testcontainers](03.Integration-Testing-with-Testcontainers.md) | Your real engine in a container, resets, API tests |

## After this module you can

- Pick the test approach that catches the bugs you actually have.
- Use SQLite in-memory without the InMemory-provider footguns.
- Spin up a real SQL Server per test class with Testcontainers.

The snippets of modules 03 to 07 also exist as running code in [`samples/`](../samples/README.md).

---
◀ Prev: [06 — Production](../06-Production/README.md) · ▲ [Course home](../README.md) · ▶ Next: [08 — What's New](../08-Whats-New/README.md)
