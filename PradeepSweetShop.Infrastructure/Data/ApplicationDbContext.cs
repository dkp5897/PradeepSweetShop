using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerContact> CustomerContacts => Set<CustomerContact>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<CustomerSession> CustomerSessions => Set<CustomerSession>();
    public DbSet<VerificationChallenge> VerificationChallenges => Set<VerificationChallenge>();
    public DbSet<ShopStatus> ShopStatuses => Set<ShopStatus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        CustomerSchema.Configure(modelBuilder);
        var shopStatus = modelBuilder.Entity<ShopStatus>();
        shopStatus.ToTable("ShopStatus", t => t.HasCheckConstraint("CK_ShopStatus_Singleton", "[Id] = 1"));
        shopStatus.Property(s => s.Id).ValueGeneratedNever();
        shopStatus.Property(s => s.ClosedMessage).HasMaxLength(250);
        shopStatus.Property(s => s.RowVersion).IsRowVersion();
        modelBuilder.Entity<Order>().Property(o => o.RequestKey).HasMaxLength(64);
        modelBuilder.Entity<Order>().Property(o => o.RequestHash).HasMaxLength(64);
        modelBuilder.Entity<Order>().HasIndex(o => o.RequestKey).IsUnique()
            .HasFilter("[RequestKey] IS NOT NULL");
        modelBuilder.Entity<Order>().Property(o => o.OrderStatus).IsConcurrencyToken();
        modelBuilder.Entity<Order>().Property(o => o.DeliveryFee).HasColumnType("decimal(18,2)");
        modelBuilder.Entity<ProductPrice>().Property(p => p.StockQuantity).IsConcurrencyToken();

        // ProductReview relation config
        modelBuilder.Entity<ProductReview>()
            .HasOne(r => r.Product)
            .WithMany(p => p.Reviews)
            .HasForeignKey(r => r.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Product to Category relation
        modelBuilder.Entity<Product>()
            .HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // ProductPrice to Product relation
        modelBuilder.Entity<ProductPrice>()
            .HasOne(p => p.Product)
            .WithMany(p => p.Prices)
            .HasForeignKey(p => p.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // ProductImage to Product relation
        modelBuilder.Entity<ProductImage>()
            .Property(i => i.Url)
            .HasMaxLength(2000);
        modelBuilder.Entity<ProductImage>()
            .HasIndex(i => new { i.ProductId, i.SortOrder });
        modelBuilder.Entity<ProductImage>()
            .HasOne(i => i.Product)
            .WithMany(p => p.Images)
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // OrderItem relation config
        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Order)
            .WithMany(o => o.OrderItems)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Product)
            .WithMany()
            .HasForeignKey(oi => oi.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.ProductPrice)
            .WithMany()
            .HasForeignKey(oi => oi.ProductPriceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure decimals to avoid EF Core warning
        modelBuilder.Entity<ProductPrice>()
            .Property(p => p.Price)
            .HasColumnType("decimal(18,2)");

        modelBuilder.Entity<Order>()
            .Property(o => o.TotalAmount)
            .HasColumnType("decimal(18,2)");

        modelBuilder.Entity<OrderItem>()
            .Property(oi => oi.UnitPrice)
            .HasColumnType("decimal(18,2)");

        modelBuilder.Entity<OrderItem>()
            .Property(oi => oi.TotalPrice)
            .HasColumnType("decimal(18,2)");

        // OrderNumber unique index
        modelBuilder.Entity<Order>()
            .HasIndex(o => o.OrderNumber)
            .IsUnique();

        // AdminUser username unique index
        modelBuilder.Entity<AdminUser>()
            .HasIndex(u => u.Username)
            .IsUnique();
    }
}
