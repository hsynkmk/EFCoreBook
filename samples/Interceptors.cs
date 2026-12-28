using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EFCoreBook.Samples;

/// <summary>Module 03/06: turns a delete into an update of IsDeleted, for sync and async saves.</summary>
public class SoftDeleteInterceptor : SaveChangesInterceptor {
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result) {
        Apply(eventData.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) {
        Apply(eventData.Context!);
        return ValueTask.FromResult(result);
    }

    private static void Apply(DbContext ctx) {
        foreach (var entry in ctx.ChangeTracker.Entries<ISoftDeletable>()) {
            if (entry.State != EntityState.Deleted) continue;
            entry.State = EntityState.Unchanged;
            entry.Entity.IsDeleted = true;
        }
    }
}

/// <summary>Counts the commands of one context.</summary>
public class CommandCounter : DbCommandInterceptor {
    public int Count { get; private set; }

    public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
        System.Data.Common.DbCommand command, CommandEventData eventData,
        InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default) {
        Count++;
        return ValueTask.FromResult(result);
    }
}
