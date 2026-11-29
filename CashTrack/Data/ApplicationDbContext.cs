using CashTrack.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Data;

/// <summary>
/// Entity Framework Core database context including ASP.NET Core Identity tables
/// and CashTrack domain entities.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FirstName)
                .IsRequired()
                .HasMaxLength(50)
                .HasDefaultValue(string.Empty);

            entity.Property(u => u.LastName)
                .IsRequired()
                .HasMaxLength(50)
                .HasDefaultValue(string.Empty);
        });

        builder.Entity<Category>(entity =>
        {
            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(c => c.Color)
                .IsRequired()
                .HasMaxLength(7);

            entity.Property(c => c.Icon)
                .HasMaxLength(50);

            entity.Property(c => c.MonthlyLimit)
                .HasColumnType("decimal(18,2)");

            entity.Property(c => c.IsActive)
                .HasDefaultValue(true);

            entity.Property(c => c.UserId)
                .IsRequired()
                .HasMaxLength(450);

            // Speeds up user-scoped queries filtering active categories
            entity.HasIndex(c => new { c.UserId, c.IsActive });

            // Restrict delete to avoid SQL Server multiple cascade paths
            entity.HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Expense>(entity =>
        {
            entity.Property(e => e.Amount)
                .HasColumnType("decimal(18,2)");

            entity.Property(e => e.Note)
                .HasMaxLength(200);

            entity.Property(e => e.UserId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("GETUTCDATE()");

            // Required composite indexes for fast user-scoped date & category queries
            entity.HasIndex(e => new { e.UserId, e.ExpenseDate });
            entity.HasIndex(e => new { e.UserId, e.CategoryId });

            // Prevent hard-deleting a category that has expenses
            entity.HasOne(e => e.Category)
                .WithMany(c => c.Expenses)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Restrict delete to avoid SQL Server multiple cascade paths
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceCategorySoftDelete();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnforceCategorySoftDelete();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Converts any attempted hard-delete of a Category into a soft-delete (IsActive = false).
    /// Inactive categories remain in the database so historical expenses retain their category metadata.
    /// </summary>
    private void EnforceCategorySoftDelete()
    {
        foreach (var entry in ChangeTracker.Entries<Category>())
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsActive = false;
            }
        }
    }
}

