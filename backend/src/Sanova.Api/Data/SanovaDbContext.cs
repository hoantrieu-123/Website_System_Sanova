using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Sanova.Api.Data;

public sealed class SanovaDbContext(DbContextOptions<SanovaDbContext> options) : DbContext(options)
{
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserWarehouseRole> UserWarehouseRoles => Set<UserWarehouseRole>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductAlias> ProductAliases => Set<ProductAlias>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Shelf> Shelves => Set<Shelf>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<LocationProductRule> LocationProductRules => Set<LocationProductRule>();
    public DbSet<LocationOccupancy> LocationOccupancies => Set<LocationOccupancy>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<Box> Boxes => Set<Box>();
    public DbSet<BoxState> BoxStates => Set<BoxState>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ReceiptLine> ReceiptLines => Set<ReceiptLine>();
    public DbSet<IssueLineBalance> IssueLineBalances => Set<IssueLineBalance>();
    public DbSet<ReturnAllocation> ReturnAllocations => Set<ReturnAllocation>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<SyncOperation> SyncOperations => Set<SyncOperation>();
    public DbSet<ReceiptEvent> ReceiptEvents => Set<ReceiptEvent>();
    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();
    public DbSet<WarehouseChangeCounter> WarehouseChangeCounters => Set<WarehouseChangeCounter>();
    public DbSet<ReceiptNumberCounter> ReceiptNumberCounters => Set<ReceiptNumberCounter>();
    public DbSet<CatalogAuditLog> CatalogAuditLogs => Set<CatalogAuditLog>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<CatalogTombstone> CatalogTombstones => Set<CatalogTombstone>();
    public DbSet<StepUpChallenge> StepUpChallenges => Set<StepUpChallenge>();
    public DbSet<ReconciliationRun> ReconciliationRuns => Set<ReconciliationRun>();
    public DbSet<ReconciliationItem> ReconciliationItems => Set<ReconciliationItem>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<ImportRow> ImportRows => Set<ImportRow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Warehouse>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(128);
            e.Property(x => x.BusinessTimeZone).HasMaxLength(64);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<AppUser>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Username).HasMaxLength(64);
            e.Property(x => x.EmployeeCode).HasMaxLength(32);
            e.Property(x => x.DisplayName).HasMaxLength(128);
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.EmployeeCode).IsUnique();
            e.Property(x => x.Version).HasDefaultValue(1).IsConcurrencyToken();
        });

        b.Entity<UserWarehouseRole>(e =>
        {
            e.HasKey(x => new { x.UserId, x.WarehouseId });
            e.Property(x => x.Role).HasMaxLength(32);
            e.ToTable(t => t.HasCheckConstraint("ck_user_warehouse_roles_role", "role IN ('EMPLOYEE','TEAM_LEADER')"));
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<UserSession>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.DeviceId).HasMaxLength(128);
            e.Property(x => x.DeviceName).HasMaxLength(128);
            e.HasIndex(x => x.UserId);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
        });

        b.Entity<Product>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CanonicalCode).HasMaxLength(32);
            e.Property(x => x.BoxPrefix).HasMaxLength(4);
            e.Property(x => x.ShortCode).HasMaxLength(4);
            e.HasIndex(x => x.CanonicalCode).IsUnique();
            e.HasIndex(x => x.BoxPrefix).IsUnique();
            e.HasIndex(x => x.ShortCode).IsUnique();
            e.Property(x => x.Version).HasDefaultValue(1).IsConcurrencyToken();
            e.ToTable(t => t.HasCheckConstraint("ck_products_default_pack_size", "default_pack_size > 0"));
        });

        b.Entity<AdminAuditLog>(e =>
        {
            e.ToTable("admin_audit_log");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.Property(x => x.ActorName).HasMaxLength(128);
            e.Property(x => x.Action).HasMaxLength(48);
            e.Property(x => x.EntityType).HasMaxLength(32);
            e.Property(x => x.EntityId).HasMaxLength(64);
            e.Property(x => x.EntityLabel).HasMaxLength(128);
            e.Property(x => x.Result).HasMaxLength(16);
            e.Property(x => x.DetailJson).HasColumnType("jsonb");
            e.HasIndex(x => x.At);
            e.HasIndex(x => new { x.EntityType, x.At });
        });

        b.Entity<ProductAlias>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Alias).HasMaxLength(64);
            e.Property(x => x.Context).HasMaxLength(16);
            // Chống mapping mơ hồ: một alias trong một ngữ cảnh chỉ trỏ một sản phẩm.
            e.HasIndex(x => new { x.Context, x.Alias }).IsUnique();
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId);
        });

        b.Entity<Department>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32);
            e.HasIndex(x => new { x.WarehouseId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<Shelf>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(128);
            e.HasIndex(x => new { x.WarehouseId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<Location>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TierCode).HasMaxLength(16);
            e.Property(x => x.TierName).HasMaxLength(64);
            e.Property(x => x.Code).HasMaxLength(48);
            e.HasIndex(x => new { x.ShelfId, x.TierCode }).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.ToTable(t => t.HasCheckConstraint("ck_locations_capacity", "capacity_slots >= 0"));
            e.HasOne<Shelf>().WithMany().HasForeignKey(x => x.ShelfId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<LocationProductRule>(e =>
        {
            e.HasKey(x => new { x.LocationId, x.ProductId });
            e.HasOne<Location>().WithMany().HasForeignKey(x => x.LocationId);
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId);
        });

        b.Entity<LocationOccupancy>(e =>
        {
            e.ToTable("location_occupancy", t => t.HasCheckConstraint("ck_location_occupancy_slots", "occupied_slots >= 0"));
            e.HasKey(x => x.LocationId);
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasOne<Location>().WithOne().HasForeignKey<LocationOccupancy>(x => x.LocationId);
        });

        b.Entity<Batch>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ExternalBatchCode).HasMaxLength(64);
            e.Property(x => x.Source).HasMaxLength(32);
            e.HasIndex(x => new { x.WarehouseId, x.ProductId, x.ReceivedDate });
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<Box>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.BoxCode).HasMaxLength(16);
            e.Property(x => x.Origin).HasMaxLength(32);
            // Mã box unique theo kho logic và không tái sử dụng trong vòng đời.
            e.HasIndex(x => new { x.WarehouseId, x.BoxCode }).IsUnique();
            e.HasIndex(x => x.SourceBoxId);
            e.ToTable(t => t.HasCheckConstraint("ck_boxes_pack_size", "pack_size_snapshot > 0"));
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId);
            e.HasOne<Batch>().WithMany().HasForeignKey(x => x.BatchId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<BoxState>(e =>
        {
            e.HasKey(x => x.BoxId);
            e.Property(x => x.PhysicalState).HasMaxLength(16);
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasIndex(x => x.CurrentLocationId);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_box_states_pcs", "on_shelf_pcs >= 0");
                t.HasCheckConstraint("ck_box_states_location", "(physical_state = 'ON_SHELF' AND current_location_id IS NOT NULL AND on_shelf_pcs > 0) OR (physical_state <> 'ON_SHELF' AND current_location_id IS NULL AND on_shelf_pcs = 0)");
            });
            e.HasOne<Box>().WithOne().HasForeignKey<BoxState>(x => x.BoxId);
            e.HasOne<Location>().WithMany().HasForeignKey(x => x.CurrentLocationId);
        });

        b.Entity<Receipt>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(16);
            e.Property(x => x.Status).HasMaxLength(16);
            e.Property(x => x.LocalDisplayNumber).HasMaxLength(48);
            e.Property(x => x.ServerDisplayNumber).HasMaxLength(48);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.Origin).HasMaxLength(16);
            e.Property(x => x.ErrorJson).HasColumnType("jsonb");
            e.Property(x => x.RejectedLinesJson).HasColumnType("jsonb");
            e.HasIndex(x => x.OperationId).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.ServerDisplayNumber }).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.CreatorId, x.BusinessDate });
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasIndex(x => x.ClientReceiptId);
            e.HasIndex(x => new { x.WarehouseId, x.SessionId });
            // Một bản gốc bị từ chối chỉ có tối đa một bản thay thế được áp dụng.
            e.HasIndex(x => x.ReplacesOperationId).IsUnique()
                .HasFilter("replaces_operation_id IS NOT NULL AND status = 'SYNCED'")
                .HasDatabaseName("ux_receipts_one_committed_replacement");
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatorId);
        });

        b.Entity<ReceiptLine>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.BoxCode).HasMaxLength(16);
            e.Property(x => x.ProductCode).HasMaxLength(32);
            e.Property(x => x.SourceLocationCode).HasMaxLength(48);
            e.Property(x => x.DestinationLocationCode).HasMaxLength(48);
            e.Property(x => x.ReturnMode).HasMaxLength(16);
            e.Property(x => x.ContainerKind).HasMaxLength(16);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => x.ReceiptId);
            e.HasIndex(x => x.BoxId);
            e.HasIndex(x => x.OriginalIssueLineId);
            e.ToTable(t => t.HasCheckConstraint("ck_receipt_lines_pcs", "actual_pcs > 0 AND pack_size_snapshot > 0"));
            e.HasOne<Receipt>().WithMany().HasForeignKey(x => x.ReceiptId);
        });

        b.Entity<IssueLineBalance>(e =>
        {
            e.HasKey(x => x.IssueLineId);
            e.HasIndex(x => x.BoxId);
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.ToTable(t => t.HasCheckConstraint("ck_issue_line_balances_returned", "returned_pcs >= 0 AND returned_pcs <= issued_pcs"));
            e.HasOne<ReceiptLine>().WithOne().HasForeignKey<IssueLineBalance>(x => x.IssueLineId);
        });

        b.Entity<ReturnAllocation>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.IssueLineId);
            e.HasIndex(x => x.ReturnLineId);
            e.ToTable(t => t.HasCheckConstraint("ck_return_allocations_pcs", "returned_pcs > 0"));
            e.HasOne<ReceiptLine>().WithMany().HasForeignKey(x => x.ReturnLineId);
            e.HasOne<IssueLineBalance>().WithMany().HasForeignKey(x => x.IssueLineId);
        });

        b.Entity<StockMovement>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.Property(x => x.Kind).HasMaxLength(16);
            e.HasIndex(x => x.BoxId);
            e.HasIndex(x => x.ReceiptId);
            e.HasIndex(x => new { x.WarehouseId, x.BusinessDate });
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasOne<Receipt>().WithMany().HasForeignKey(x => x.ReceiptId);
            e.HasOne<Box>().WithMany().HasForeignKey(x => x.BoxId);
        });

        b.Entity<SyncOperation>(e =>
        {
            e.HasKey(x => x.OperationId);
            e.Property(x => x.PayloadHash).HasMaxLength(64);
            e.Property(x => x.ReceiptType).HasMaxLength(16);
            e.Property(x => x.Result).HasMaxLength(16);
            e.Property(x => x.ResponseJson).HasColumnType("jsonb");
            e.Property(x => x.PayloadJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.OwnerId, x.ReceivedAt });
        });

        b.Entity<ReceiptEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.EventType).HasMaxLength(24);
            e.Property(x => x.ReceiptType).HasMaxLength(16);
            e.Property(x => x.ReceiptNumber).HasMaxLength(48);
            e.Property(x => x.SummaryCode).HasMaxLength(48);
            e.Property(x => x.Summary).HasMaxLength(500);
            // Retry không sinh thông báo trùng.
            e.HasIndex(x => new { x.OperationId, x.EventType, x.StatusVersion }).IsUnique();
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasIndex(x => new { x.WarehouseId, x.CreatorId, x.ServerAt });
        });

        b.Entity<NotificationRead>(e =>
        {
            e.HasKey(x => new { x.EventId, x.ViewerId });
            e.HasOne<ReceiptEvent>().WithMany().HasForeignKey(x => x.EventId);
        });

        b.Entity<WarehouseChangeCounter>(e => e.HasKey(x => x.WarehouseId));

        b.Entity<ReceiptNumberCounter>(e =>
        {
            e.HasKey(x => new { x.WarehouseId, x.Type, x.Year });
            e.Property(x => x.Type).HasMaxLength(16);
        });

        b.Entity<StepUpChallenge>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(32);
            e.Property(x => x.TargetId).HasMaxLength(64);
            e.Property(x => x.CodeHash).HasMaxLength(128);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
        });

        b.Entity<CatalogTombstone>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.Property(x => x.EntityType).HasMaxLength(16);
            e.HasIndex(x => new { x.WarehouseId, x.ChangeSeq });
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId);
        });

        b.Entity<CatalogAuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.Property(x => x.DetailJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.WarehouseId, x.At });
        });

        b.Entity<ReconciliationRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasMaxLength(16);
            e.HasIndex(x => new { x.WarehouseId, x.CreatedAt });
        });

        b.Entity<ReconciliationItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Kind).HasMaxLength(24);
            e.Property(x => x.Result).HasMaxLength(24);
            e.Property(x => x.Cause).HasMaxLength(64);
            e.Property(x => x.Resolution).HasMaxLength(24);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.HasIndex(x => x.RunId);
            e.HasOne<ReconciliationRun>().WithMany().HasForeignKey(x => x.RunId);
        });

        b.Entity<ImportBatch>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.SourceChecksum).HasMaxLength(64);
            e.Property(x => x.Kind).HasMaxLength(32);
            e.Property(x => x.Mode).HasMaxLength(16);
            e.Property(x => x.Status).HasMaxLength(16);
            e.Property(x => x.SummaryJson).HasColumnType("jsonb");
            // Chạy lại cùng file không nạp hai lần.
            e.HasIndex(x => new { x.SourceChecksum, x.Kind, x.WarehouseId }).IsUnique()
                .HasFilter("mode = 'COMMIT'")
                .HasDatabaseName("ux_import_batches_committed_once");
        });

        b.Entity<ImportRow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.Property(x => x.RawJson).HasColumnType("jsonb");
            e.Property(x => x.MappedJson).HasColumnType("jsonb");
            e.Property(x => x.ErrorsJson).HasColumnType("jsonb");
            e.HasIndex(x => x.BatchId);
            e.HasOne<ImportBatch>().WithMany().HasForeignKey(x => x.BatchId);
        });
    }
}

public static class DbErrors
{
    public static bool IsUniqueViolation(Exception ex) => Find(ex)?.SqlState == PostgresErrorCodes.UniqueViolation;

    public static string? ConstraintName(Exception ex) => Find(ex)?.ConstraintName;

    private static PostgresException? Find(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is PostgresException pg) return pg;
            ex = ex.InnerException;
        }
        return null;
    }
}
