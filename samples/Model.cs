using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EFCoreBook.Samples;

public interface ISoftDeletable { bool IsDeleted { get; set; } }

public class Blog : ISoftDeletable {
    public int Id { get; set; }
    public int TenantId { get; set; } = 1;
    public string Title { get; set; } = "";
    public string? Url { get; set; }
    public int Views { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public bool IsDeleted { get; set; }
    public List<string> Tags { get; set; } = [];              // primitive collection, stored as JSON
    public BlogDetails Details { get; set; } = new();         // complex type, stored as JSON
    public List<Post> Posts { get; set; } = [];
}

public class BlogDetails {
    public string? Theme { get; set; }
    public int Views { get; set; }
}

public class Post {
    public int Id { get; set; }
    public string Heading { get; set; } = "";
    public int Score { get; set; }
    public int BlogId { get; set; }
    public Blog Blog { get; set; } = null!;
    public int? AuthorId { get; set; }                        // optional: the author may be deleted
}

public record Email(string Value);

public class User {
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public Email Email { get; set; } = null!;
    public List<string> Skills { get; set; } = [];            // comma-separated text, with a converter
    public List<Post> Posts { get; set; } = [];
}

public class Order {
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Sku { get; set; } = "";
    public int CustomerId { get; set; }
    public decimal Total { get; set; }
}

public class StockItem {
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public int Stock { get; set; }
}

public class CouponUse {
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string Code { get; set; } = "";
}

/// <summary>Edited by several people at the same time, so it has a row version.</summary>
public class Page {
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    [Timestamp] public byte[] RowVersion { get; set; } = null!;
}

public class EmailConverter() : ValueConverter<Email, string>(v => v.Value, v => new Email(v));

/// <summary>The part of the model that works on every relational database.</summary>
public class BloggingContext(DbContextOptions options) : DbContext(options) {
    public int TenantId { get; set; } = 1;

    public DbSet<Blog> Blogs => Set<Blog>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<User> Users => Set<User>();

    protected override void ConfigureConventions(ModelConfigurationBuilder cfg) =>
        cfg.Properties<Email>().HaveConversion<EmailConverter>().HaveMaxLength(254);

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        modelBuilder.Entity<Blog>(b => {
            b.Property(x => x.Title).HasMaxLength(200);
            b.ComplexProperty(x => x.Details, d => d.ToJson());
            b.HasIndex(x => x.Url).IsUnique();
            b.HasQueryFilter("SoftDelete", x => !x.IsDeleted);
            b.HasQueryFilter("Tenant", x => x.TenantId == TenantId);
        });
        modelBuilder.Entity<Post>().HasQueryFilter(p => !p.Blog.IsDeleted && p.Blog.TenantId == TenantId);
        modelBuilder.Entity<User>(u => {
            u.HasMany(x => x.Posts).WithOne().HasForeignKey(p => p.AuthorId).OnDelete(DeleteBehavior.Restrict);
            u.Property(x => x.Skills).HasConversion(
                v => string.Join(',', v),
                v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                new ValueComparer<List<string>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, s) => HashCode.Combine(hash, s.GetHashCode())),
                    v => v.ToList()));
        });
    }
}

/// <summary>Adds what needs SQL Server: row versions, built-in functions, orders and stock.</summary>
public class ShopContext(DbContextOptions<ShopContext> options) : BloggingContext(options) {
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<StockItem> Stock => Set<StockItem>();
    public DbSet<CouponUse> CouponUses => Set<CouponUse>();
    public DbSet<Page> Pages => Set<Page>();

    [DbFunction("SOUNDEX", IsBuiltIn = true)]
    public static string Soundex(string value) => throw new NotSupportedException();

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Order>().Property(o => o.Total).HasPrecision(18, 2);
        modelBuilder.Entity<Order>().Property(o => o.Sku).HasMaxLength(50);
        modelBuilder.Entity<StockItem>().Property(s => s.Sku).HasMaxLength(50);
        modelBuilder.Entity<CouponUse>().Property(c => c.Code).HasMaxLength(50);
        modelBuilder.Entity<CouponUse>().HasIndex(c => new { c.CustomerId, c.Code }).IsUnique();
    }
}
