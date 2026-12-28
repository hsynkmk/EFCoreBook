namespace EFCoreBook.Samples;

/// <summary>Module 01 and 02 on SQLite: filters, joins, projections.</summary>
public class QueryingOnSqlite : SqliteTest {
    private async Task SeedAsync() {
        await using var ctx = NewContext();
        ctx.Blogs.AddRange(
            new Blog { Title = "Live", Views = 10, Tags = ["ef", "sql"], Posts = [new() { Heading = "A", Score = 1 }, new() { Heading = "B", Score = 9 }] },
            new Blog { Title = "Gone", IsDeleted = true },
            new Blog { Title = "Other tenant", TenantId = 2 });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Named_filters_can_be_switched_off_one_by_one() {
        await SeedAsync();
        await using var ctx = NewContext();
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(["Live"], await ctx.Blogs.Select(b => b.Title).ToListAsync(ct));
        Assert.Equal(["Gone", "Live"],
            await ctx.Blogs.IgnoreQueryFilters(["SoftDelete"]).OrderBy(b => b.Title).Select(b => b.Title).ToListAsync(ct));
        Assert.Equal(3, await ctx.Blogs.IgnoreQueryFilters().CountAsync(ct));
    }

    [Fact]
    public async Task LeftJoin_keeps_posts_without_an_author() {
        await SeedAsync();
        await using var ctx = NewContext();
        var rows = await ctx.Posts
            .LeftJoin(ctx.Users, p => p.AuthorId, u => u.Id,
                (p, u) => new { p.Heading, Author = u != null ? u.Name : "(unknown)" })
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal("(unknown)", r.Author));
        Assert.Contains("LEFT JOIN", Sql.Last);
    }

    [Fact]
    public async Task A_projection_is_never_tracked() {
        await SeedAsync();
        await using var ctx = NewContext();
        await ctx.Blogs.Select(b => new { b.Id, Posts = b.Posts.Count() }).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Unique_index_is_enforced() {
        await using var ctx = NewContext();
        ctx.Blogs.AddRange(new Blog { Title = "A", Url = "same" }, new Blog { Title = "B", Url = "same" });
        await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_change_inside_a_converted_list_is_saved_thanks_to_the_comparer() {
        var ct = TestContext.Current.CancellationToken;
        await using (var ctx = NewContext()) {
            ctx.Users.Add(new User { Name = "Ann", Email = new("ann@example.com"), Skills = ["C#"] });
            await ctx.SaveChangesAsync(ct);
            (await ctx.Users.SingleAsync(ct)).Skills.Add("SQL");
            await ctx.SaveChangesAsync(ct);
        }
        await using var fresh = NewContext();
        var user = await fresh.Users.SingleAsync(u => u.Email == new Email("ann@example.com"), ct);
        Assert.Equal(["C#", "SQL"], user.Skills);
    }
}

/// <summary>Module 02 on SQL Server: the SQL that the chapters show.</summary>
public class QueryingOnSqlServer(SqlServerDatabase db) : SqlServerTest(db) {
    [Fact]
    public async Task Contains_on_a_list_sends_one_padded_parameter_per_value() {
        var log = new SqlLog();
        await using var ctx = Db.NewContext(log);
        int[] ids = [1, 2, 3, 4, 5, 6, 7, 8];
        await ctx.Blogs.Where(b => ids.Contains(b.Id)).ToListAsync(Ct);
        Assert.Contains("@ids10", log.Last);        // 8 values, padded to 10
        Assert.DoesNotContain("@ids11", log.Last);
    }

    [Fact]
    public async Task SqlQuery_maps_to_an_unmapped_record_and_sends_parameters() {
        await using var ctx = Db.NewContext(log: null);
        ctx.Blogs.Add(new Blog { Title = "O'Reilly; DROP TABLE Blogs", Views = 77 });
        await ctx.SaveChangesAsync(Ct);

        var title = "O'Reilly; DROP TABLE Blogs";
        var row = await ctx.Database
            .SqlQuery<BlogViews>($"SELECT TOP 1 Title, Views FROM Blogs WHERE Title = {title}")
            .SingleAsync(Ct);
        Assert.Equal(77, row.Views);
    }

    [Fact]
    public async Task A_mapped_database_function_runs_in_the_database() {
        await using var ctx = Db.NewContext();
        ctx.Users.Add(new User { Name = "Smith", Email = new("smith@example.com") });
        await ctx.SaveChangesAsync(Ct);
        Assert.True(await ctx.Users.AnyAsync(u => ShopContext.Soundex(u.Name) == ShopContext.Soundex("Smyth"), Ct));
    }

    public record BlogViews(string Title, int Views);
}
