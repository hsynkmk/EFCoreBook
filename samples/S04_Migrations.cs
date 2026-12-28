namespace EFCoreBook.Samples;

public class ApplyingMigrations(SqlServerDatabase db) : SqlServerTest(db) {
    [Fact]
    public async Task All_migrations_are_applied_and_none_is_missing() {
        await using var ctx = Db.NewContext();
        Assert.Empty(await ctx.Database.GetPendingMigrationsAsync(Ct));
        Assert.False(ctx.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Several_instances_can_migrate_at_once_because_of_the_lock() {
        await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ => {
            await using var ctx = Db.NewContext();
            await ctx.Database.MigrateAsync(Ct);
        }));
    }
}
