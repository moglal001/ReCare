using Microsoft.EntityFrameworkCore;
using UsedMedicalDevicesMarketplace.Models;

namespace UsedMedicalDevicesMarketplace.Data;

/// <summary>
/// EF Core DbContext for the Used Medical Devices Marketplace.
/// Tables/columns match the dbdiagram.io ERD (SQL Server types).
/// Data-consistency rules enforced here (BRD §55):
///  - a device cannot be Sold and Available at the same time (status is a single field,
///    transitions are guarded in the controllers/services);
///  - a device cannot be reserved by multiple buyers (only one open Order per device,
///    guarded by a filtered unique index + service checks);
///  - payment and order states stay in sync (MockPaymentService updates both in one SaveChanges).
/// Delete behavior is Restrict everywhere except owned child rows (media, notes,
/// evidence, messages), to avoid SQL Server multiple-cascade-path errors.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Governorate> Governorates => Set<Governorate>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<ShippingFee> ShippingFees => Set<ShippingFee>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DeviceMedia> DeviceMedia => Set<DeviceMedia>();
    public DbSet<IdentityVerification> IdentityVerifications => Set<IdentityVerification>();
    public DbSet<DonationRequest> DonationRequests => Set<DonationRequest>();
    public DbSet<DonationDocument> DonationDocuments => Set<DonationDocument>();
    public DbSet<Case> Cases => Set<Case>();
    public DbSet<CaseNote> CaseNotes => Set<CaseNote>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<DeliveryEvidence> DeliveryEvidence => Set<DeliveryEvidence>();
    public DbSet<Dispute> Disputes => Set<Dispute>();
    public DbSet<DisputeEvidence> DisputeEvidence => Set<DisputeEvidence>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Composite key for the user<->role join table.
        modelBuilder.Entity<UserRole>()
            .HasKey(ur => new { ur.UserId, ur.RoleId });

        // Unique constraints.
        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<Role>().HasIndex(r => r.Name).IsUnique();
        modelBuilder.Entity<ShippingFee>()
            .HasIndex(s => new { s.FromGovernorateId, s.ToGovernorateId }).IsUnique();

        // One open (non-terminal) order per device at most: a device cannot be
        // reserved by multiple buyers (BRD §55). Terminal statuses are
        // Cancelled / Completed / Settled / Refunded / Rejected.
        // NOTE: SQL Server filtered-index predicates do NOT allow NOT IN, so the
        // filter is written as AND-ed <> comparisons (same meaning, valid T-SQL).
        modelBuilder.Entity<Order>()
            .HasIndex(o => o.DeviceId)
            .HasFilter("[order_status] <> 'Cancelled' AND [order_status] <> 'Completed' AND [order_status] <> 'Settled' AND [order_status] <> 'Refunded' AND [order_status] <> 'Rejected'")
            .IsUnique();

        // Reviews: 1..5 stars.
        modelBuilder.Entity<Review>()
            .ToTable(t => t.HasCheckConstraint("CK_reviews_rating", "[rating] BETWEEN 1 AND 5"));

        // Commission must be non-negative.
        modelBuilder.Entity<Order>()
            .ToTable(t => t.HasCheckConstraint("CK_orders_commission", "[commission_percent] >= 0 AND [commission_amount] >= 0"));

        // Default Restrict on every FK (prevents multiple cascade paths to users).
        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        // Owned child rows may cascade with their parent.
        modelBuilder.Entity<DeviceMedia>().HasOne(m => m.Device).WithMany(d => d.Media)
            .HasForeignKey(m => m.DeviceId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CaseNote>().HasOne(n => n.Case).WithMany(c => c.Notes)
            .HasForeignKey(n => n.CaseId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DonationDocument>().HasOne(d => d.DonationRequest).WithMany(r => r.Documents)
            .HasForeignKey(d => d.DonationRequestId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DeliveryEvidence>().HasOne(e => e.Delivery).WithMany(d => d.Evidence)
            .HasForeignKey(e => e.DeliveryId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DisputeEvidence>().HasOne(e => e.Dispute).WithMany(d => d.Evidence)
            .HasForeignKey(e => e.DisputeId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Message>().HasOne(m => m.Conversation).WithMany(c => c.Messages)
            .HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}
