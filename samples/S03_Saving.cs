using Microsoft.Data.SqlClient;

namespace EFCoreBook.Samples;

public class ChangeTracking : SqliteTest {
    [Fact]
    public async Task An_old_entry_does_not_see_a_change_until_EF_looks_for_it() {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = NewContext();
        var blog = new Blog { Title = "A" };
        ctx.Add(blog);
        await ctx.SaveChangesAsync(ct);

        var entry = ctx.Entry(blog);
        blog.Views++;
        Assert.Equal(EntityState.Unchanged, entry.State);
        Assert.Equal(EntityState.Modified, ctx.Entry(blog).State);
    }

    [Fact]
    public void Update_treats_an_entity_without_a_key_as_new() {
        using var ctx = NewContext();
        Assert.Equal(EntityState.Added, ctx.Update(new Blog { Title = "new" }).State);
        Assert.Equal(EntityState.Modified, ctx.Update(new Blog { Id = 5, Title = "existing" }).State);
    }
}

public class Transactions(SqlServerDatabase db) : SqlServerTest(db) {
    [Fact]
    public async Task With_retries_an_own_transaction_needs_the_execution_strategy() {
        await using var ctx = Db.NewContext(retry: true);
        await using (await ctx.Database.BeginTransactionAsync(Ct)) {
            ctx.Orders.Add(new Order { Sku = "A" });
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.SaveChangesAsync(Ct));
            Assert.Contains("does not support user-initiated transactions", error.Message);
        }

        var orderId = Guid.CreateVersion7();
        await ctx.Database.CreateExecutionStrategy().ExecuteAsync(async () => {
            ctx.ChangeTracker.Clear();
            await using var tx = await ctx.Database.BeginTransactionAsync(Ct);
            ctx.Orders.Add(new Order { Id = orderId, Sku = "A" });
            await ctx.SaveChangesAsync(Ct);
            await tx.CommitAsync(Ct);
        });
        Assert.True(await ctx.Orders.AnyAsync(o => o.Id == orderId, Ct));
    }

    [Fact]
    public async Task A_savepoint_undoes_the_discount_and_keeps_the_order() {
        const int customer = 4711;
        await using var ctx = Db.NewContext();
        ctx.CouponUses.Add(new CouponUse { CustomerId = customer, Code = "WELCOME" });
        await ctx.SaveChangesAsync(Ct);

        var order = new Order { Sku = "A", CustomerId = customer, Total = 100 };
        await using (var tx = await ctx.Database.BeginTransactionAsync(Ct)) {
            ctx.Orders.Add(order);
            await ctx.SaveChangesAsync(Ct);
            await tx.CreateSavepointAsync("AfterOrder", Ct);
            try {
                await ctx.Orders.Where(o => o.Id == order.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Total, o => o.Total - 10), Ct);
                ctx.CouponUses.Add(new CouponUse { CustomerId = customer, Code = "WELCOME" });
                await ctx.SaveChangesAsync(Ct);
                Assert.Fail("The unique index should reject the second use.");
            } catch (DbUpdateException) {
                await tx.RollbackToSavepointAsync("AfterOrder", Ct);
                ctx.ChangeTracker.Clear();
            }
            await tx.CommitAsync(Ct);
        }
        Assert.Equal(100, (await ctx.Orders.SingleAsync(o => o.Id == order.Id, Ct)).Total);
    }

    [Fact]
    public async Task A_command_timeout_is_not_retried() {
        await using var ctx = Db.NewContext(retry: true);
        ctx.Database.SetCommandTimeout(1);
        var error = await Assert.ThrowsAsync<SqlException>(
            () => ctx.Database.ExecuteSqlAsync($"WAITFOR DELAY '00:00:03'", Ct));
        Assert.Equal(-2, error.Number);     // a retried error would arrive as RetryLimitExceededException
    }
}

public class Concurrency(SqlServerDatabase db) : SqlServerTest(db) {
    private async Task<(int Id, byte[] Seen)> PageChangedBySomeoneElseAsync() {
        await using var ctx = Db.NewContext();
        var page = new Page { Title = "Start", Body = "Start" };
        ctx.Add(page);
        await ctx.SaveChangesAsync(Ct);
        var seen = page.RowVersion;
        page.Body = "Alice was here";
        await ctx.SaveChangesAsync(Ct);
        return (page.Id, seen);
    }

    [Fact]
    public async Task The_clients_version_must_be_set_as_the_original_value() {
        var (id, seen) = await PageChangedBySomeoneElseAsync();
        await using var ctx = Db.NewContext();
        var page = await ctx.Pages.SingleAsync(p => p.Id == id, Ct);

        ctx.Entry(page).Property(p => p.RowVersion).OriginalValue = seen;
        page.Title = "Bob";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctx.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Setting_the_property_itself_detects_nothing() {
        var (id, seen) = await PageChangedBySomeoneElseAsync();
        await using var ctx = Db.NewContext();
        var page = await ctx.Pages.SingleAsync(p => p.Id == id, Ct);

        page.RowVersion = seen;
        page.Title = "Bob";
        Assert.Equal(1, await ctx.SaveChangesAsync(Ct));     // saved: the conflict went unnoticed
    }

    [Fact]
    public async Task Client_wins_also_restores_old_values_the_user_never_touched() {
        await using var bob = Db.NewContext();
        var page = new Page { Title = "Start", Body = "Start" };
        bob.Add(page);
        await bob.SaveChangesAsync(Ct);

        await using (var alice = Db.NewContext()) {
            (await alice.Pages.SingleAsync(p => p.Id == page.Id, Ct)).Body = "Alice was here";
            await alice.SaveChangesAsync(Ct);
        }

        page.Title = "Bob";
        var error = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => bob.SaveChangesAsync(Ct));
        var entry = Assert.Single(error.Entries);
        entry.OriginalValues.SetValues((await entry.GetDatabaseValuesAsync(Ct))!);
        await bob.SaveChangesAsync(Ct);

        await using var fresh = Db.NewContext();
        Assert.Equal("Start", (await fresh.Pages.SingleAsync(p => p.Id == page.Id, Ct)).Body);   // Alice's text is gone
    }
}

public class Deleting(SqlServerDatabase db) : SqlServerTest(db) {
    private async Task<int> UserWithPostAsync(int tenantId = 1) {
        await using var ctx = Db.NewContext();
        var blog = new Blog { Title = "Blog", TenantId = tenantId };
        var user = new User { Name = "Author", Email = new("a@example.com"), Posts = [new() { Heading = "P", Blog = blog }] };
        ctx.Add(user);
        await ctx.SaveChangesAsync(Ct);
        return user.Id;
    }

    [Fact]
    public async Task Restrict_on_an_optional_relationship_depends_on_what_is_loaded() {
        await using var ctx = Db.NewContext();

        var notLoaded = await UserWithPostAsync();
        ctx.Remove(await ctx.Users.SingleAsync(u => u.Id == notLoaded, Ct));
        await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync(Ct));
        ctx.ChangeTracker.Clear();

        var loaded = await UserWithPostAsync();
        ctx.Remove(await ctx.Users.Include(u => u.Posts).SingleAsync(u => u.Id == loaded, Ct));
        await ctx.SaveChangesAsync(Ct);          // EF set AuthorId to null first
    }

    [Fact]
    public async Task Include_does_not_help_when_a_query_filter_hides_the_dependents() {
        await using var ctx = Db.NewContext();
        var id = await UserWithPostAsync(tenantId: 2);          // the context sees tenant 1 only

        var user = await ctx.Users.Include(u => u.Posts).SingleAsync(u => u.Id == id, Ct);
        Assert.Empty(user.Posts);
        ctx.Remove(user);
        await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Soft_delete_interceptor_really_deletes_loaded_children_that_are_not_soft_deletable() {
        await using var ctx = Db.NewContext(interceptors: new SoftDeleteInterceptor());
        var blog = new Blog { Title = "Soft", Posts = [new() { Heading = "Child" }] };
        ctx.Add(blog);
        await ctx.SaveChangesAsync(Ct);

        ctx.Remove(blog);                        // marks the loaded post as Deleted too
        await ctx.SaveChangesAsync(Ct);

        Assert.True(await ctx.Blogs.IgnoreQueryFilters().AnyAsync(b => b.Id == blog.Id && b.IsDeleted, Ct));
        Assert.False(await ctx.Posts.IgnoreQueryFilters().AnyAsync(p => p.BlogId == blog.Id, Ct));
    }
}

public class BulkStatements(SqlServerDatabase db) : SqlServerTest(db) {
    [Fact]
    public async Task UtcNow_is_a_parameter_as_a_value_and_GETUTCDATE_in_a_lambda() {
        var log = new SqlLog();
        await using var ctx = Db.NewContext(log);
        var none = ctx.Blogs.Where(b => b.Id == -1);

        await none.ExecuteUpdateAsync(s => s.SetProperty(b => b.UpdatedUtc, DateTime.UtcNow), Ct);
        Assert.DoesNotContain("GETUTCDATE", log.Last);
        await none.ExecuteUpdateAsync(s => s.SetProperty(b => b.UpdatedUtc, b => DateTime.UtcNow), Ct);
        Assert.Contains("GETUTCDATE()", log.Last);
    }

    [Fact]
    public async Task One_value_inside_a_json_column_can_be_changed_in_place() {
        var log = new SqlLog();
        await using var ctx = Db.NewContext(log);
        var blog = new Blog { Title = "Json", Details = new() { Theme = "dark", Views = 4 } };
        ctx.Add(blog);
        await ctx.SaveChangesAsync(Ct);

        await ctx.Blogs.Where(b => b.Id == blog.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Details.Views, b => b.Details.Views + 1), Ct);
        Assert.Contains(".modify('$.Views'", log.Last);

        Assert.Equal(4, blog.Details.Views);     // the tracked entity is stale
        ctx.ChangeTracker.Clear();
        var fresh = await ctx.Blogs.SingleAsync(b => b.Id == blog.Id, Ct);
        Assert.Equal(("dark", 5), (fresh.Details.Theme, fresh.Details.Views));
    }

    [Fact]
    public async Task A_big_delete_can_run_in_chunks() {
        var log = new SqlLog();
        await using var ctx = Db.NewContext(log);
        ctx.Orders.AddRange(Enumerable.Range(0, 25).Select(_ => new Order { Sku = "chunk" }));
        await ctx.SaveChangesAsync(Ct);

        int deleted, rounds = 0;
        do {
            deleted = await ctx.Orders.Where(o => o.Sku == "chunk").Take(10).ExecuteDeleteAsync(Ct);
            rounds++;
        } while (deleted > 0);

        Assert.Equal(4, rounds);                 // 10, 10, 5, 0
        Assert.Contains("DELETE TOP(@p)", log.Last);
    }

    [Fact]
    public async Task Stock_never_goes_below_zero_without_a_concurrency_token() {
        await using (var ctx = Db.NewContext()) {
            ctx.Stock.Add(new StockItem { Sku = "rare", Stock = 3 });
            await ctx.SaveChangesAsync(Ct);
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ => {
            await using var ctx = Db.NewContext();      // one context per parallel task
            return await ctx.Stock.Where(i => i.Sku == "rare" && i.Stock > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Stock, i => i.Stock - 1), Ct);
        }));
        Assert.Equal(3, results.Sum());
    }
}
