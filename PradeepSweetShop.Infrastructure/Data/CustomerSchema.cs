using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Data;

public static class CustomerSchema
{
    public static void Configure(ModelBuilder builder)
    {
        var customer = builder.Entity<Customer>();
        customer.Property(c => c.FullName).HasMaxLength(100);
        customer.Property(c => c.Role).HasMaxLength(20);
        customer.Property(c => c.Status).HasMaxLength(20);
        customer.Property(c => c.RowVersion).IsRowVersion();
        customer.ToTable(t => t.HasCheckConstraint("CK_Customers_Role", "[Role] = 'Customer'"));
        var contact = builder.Entity<CustomerContact>();
        contact.Property(c => c.ContactType).HasMaxLength(10);
        contact.Property(c => c.NormalizedValue).HasMaxLength(254);
        contact.HasIndex(c => new { c.ContactType, c.NormalizedValue }).IsUnique();
        contact.HasIndex(c => new { c.CustomerId, c.ContactType }).IsUnique().HasFilter("[IsPrimary] = 1");
        contact.HasOne<Customer>().WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Restrict);
        var address = builder.Entity<CustomerAddress>();
        address.Property(a => a.Label).HasMaxLength(30);
        address.Property(a => a.RecipientName).HasMaxLength(100);
        address.Property(a => a.RecipientPhone).HasMaxLength(20);
        address.Property(a => a.AddressLine1).HasMaxLength(200);
        address.Property(a => a.AddressLine2).HasMaxLength(200);
        address.Property(a => a.Landmark).HasMaxLength(150);
        address.Property(a => a.City).HasMaxLength(100);
        address.Property(a => a.District).HasMaxLength(100);
        address.Property(a => a.State).HasMaxLength(100);
        address.Property(a => a.Pincode).HasColumnType("char(6)");
        address.Property(a => a.RowVersion).IsRowVersion();
        address.HasIndex(a => a.CustomerId);
        address.HasIndex(a => new { a.CustomerId, a.IsDefault }).IsUnique().HasFilter("[IsDefault] = 1");
        address.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
        var session = builder.Entity<CustomerSession>();
        session.Property(s => s.TokenHash).HasColumnType("binary(32)");
        session.HasIndex(s => s.TokenHash).IsUnique();
        session.HasIndex(s => s.CustomerId);
        session.HasOne<Customer>().WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        var challenge = builder.Entity<VerificationChallenge>();
        challenge.Property(c => c.Purpose).HasMaxLength(30);
        challenge.Property(c => c.ContactType).HasMaxLength(10);
        challenge.Property(c => c.NormalizedDestination).HasMaxLength(254);
        challenge.Property(c => c.CodeVerifier).HasColumnType("binary(32)");
        challenge.Property(c => c.BrowserTokenHash).HasColumnType("binary(32)");
        challenge.HasIndex(c => new { c.ContactType, c.NormalizedDestination, c.CreatedAtUtc });
        challenge.HasIndex(c => c.ExpiresAtUtc);
        challenge.HasOne<Customer>().WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Order>().Property(o => o.DeliveryPincode).HasColumnType("char(6)");
        builder.Entity<Order>().HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Order>().HasOne<CustomerAddress>().WithMany().HasForeignKey(o => o.SourceAddressId).OnDelete(DeleteBehavior.SetNull);
    }
}
