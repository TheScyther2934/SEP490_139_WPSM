using Microsoft.EntityFrameworkCore;
using Domain.Entities;

namespace Infrastructure.Persistence;

// Kept apart from the scaffolded context so re-scaffolding does not drop the integration tables.
public partial class WpsmDbContext
{
    public virtual DbSet<StoredFile> StoredFiles { get; set; }

    public virtual DbSet<EmailOutboxMessage> EmailOutbox { get; set; }

    public virtual DbSet<ExceptionRequest> ExceptionRequests { get; set; }

    public virtual DbSet<RefreshToken> RefreshTokens { get; set; }

    public virtual DbSet<UserSession> UserSessions { get; set; }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<ProjectManager> ProjectManagers { get; set; }

    public virtual DbSet<StageNote> StageNotes { get; set; }
    public virtual DbSet<ServiceAdjustment> ServiceAdjustments { get; set; }
    public virtual DbSet<ManagerAssignment> ManagerAssignments { get; set; }

    public virtual DbSet<AddonContract> AddonContracts { get; set; }

    public virtual DbSet<AddonContractItem> AddonContractItems { get; set; }

    public virtual DbSet<SupplierEvidence> SupplierEvidences { get; set; }

    public virtual DbSet<SettlementInvoice> SettlementInvoices { get; set; }

    public virtual DbSet<SettlementInvoiceLine> SettlementInvoiceLines { get; set; }

    public virtual DbSet<SystemSetting> SystemSettings { get; set; }

    public virtual DbSet<EventTerms> EventTerms { get; set; }

    public virtual DbSet<ServicePackage> ServicePackages { get; set; }

    public virtual DbSet<ServicePackageItem> ServicePackageItems { get; set; }

    public virtual DbSet<ServiceCategory> ServiceCategories { get; set; }

    public virtual DbSet<PaymentAccount> PaymentAccounts { get; set; }

    public virtual DbSet<PaymentRequest> PaymentRequests { get; set; }

    public virtual DbSet<BankTransaction> BankTransactions { get; set; }

    public virtual DbSet<PaymentLog> PaymentLogs { get; set; }

    public virtual DbSet<PaymentIssue> PaymentIssues { get; set; }

    public virtual DbSet<PaymentEvidence> PaymentEvidences { get; set; }

    public virtual DbSet<ContractDraft> ContractDrafts { get; set; }

    public virtual DbSet<CoordinationTaskRule> CoordinationTaskRules { get; set; }

    public virtual DbSet<Supplier> Suppliers { get; set; }

    public virtual DbSet<SupplierPayment> SupplierPayments { get; set; }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        MapPayments(modelBuilder);
        MapSuppliers(modelBuilder);

        modelBuilder.Entity<ProjectManager>(entity =>
        {
            entity.ToTable("ProjectManagers");
            entity.HasKey(e => e.ProjectManagerId);
            entity.Property(e => e.Role).HasMaxLength(20);
            entity.Property(e => e.AssignedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.RemovedAt).HasPrecision(0);
            entity.Property(e => e.Reason).HasMaxLength(500);
            entity.Property(e => e.RemovalReason).HasMaxLength(500);
            entity.HasOne(d => d.Project).WithMany(p => p.ProjectManagers).HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.Manager).WithMany().HasForeignKey(d => d.ManagerId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.AssignedByNavigation).WithMany().HasForeignKey(d => d.AssignedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.RemovedByNavigation).WithMany().HasForeignKey(d => d.RemovedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs", table => table.HasTrigger("TR_AuditLogs_AppendOnly"));
            entity.HasKey(e => e.AuditId);
            entity.Property(e => e.OccurredAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.AccountName).HasMaxLength(150);
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.Role).HasMaxLength(20);
            entity.Property(e => e.Action).HasMaxLength(20);
            entity.Property(e => e.Impact).HasMaxLength(30);
            entity.Property(e => e.EntityType).HasMaxLength(60);
            entity.Property(e => e.EntityId).HasMaxLength(60);
            entity.Property(e => e.ProjectCode).HasMaxLength(30);
            entity.Property(e => e.Summary).HasMaxLength(500);
            entity.Property(e => e.IpAddress).HasMaxLength(45);
        });

        modelBuilder.Entity<Complaint>(entity =>
        {
            entity.Property(e => e.EscalatedAt).HasPrecision(0);
            entity.Property(e => e.ResolvedAt).HasPrecision(0);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.RefreshTokenId);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.Property(e => e.TokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.ExpiresAt).HasPrecision(0);
            entity.Property(e => e.AbsoluteExpiresAt).HasPrecision(0);
            entity.Property(e => e.RevokedAt).HasPrecision(0);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.CreatedByIp).HasMaxLength(45);
            entity.HasOne(d => d.User).WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.ReplacedByToken).WithMany().HasForeignKey(d => d.ReplacedByTokenId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.Session).WithMany(p => p.RefreshTokens).HasForeignKey(d => d.SessionId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasIndex(e => e.SessionId);
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.ToTable("UserSessions");
            entity.HasKey(e => e.SessionId);
            entity.HasIndex(e => new { e.UserId, e.RevokedAt });
            entity.Property(e => e.DeviceName).HasMaxLength(100);
            entity.Property(e => e.UserAgent).HasMaxLength(300);
            entity.Property(e => e.IpAddress).HasMaxLength(45);
            entity.Property(e => e.RevokedReason).HasMaxLength(30);
            entity.Property(e => e.CreatedAt).HasPrecision(0);
            entity.Property(e => e.LastSeenAt).HasPrecision(0);
            entity.Property(e => e.AbsoluteExpiresAt).HasPrecision(0);
            entity.Property(e => e.RevokedAt).HasPrecision(0);
            entity.HasOne(d => d.User).WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<ExceptionRequest>(entity =>
        {
            entity.HasKey(e => e.ExceptionRequestId);
            entity.Property(e => e.RequestCode).HasMaxLength(30);
            entity.Property(e => e.SourceType).HasMaxLength(20);
            entity.Property(e => e.RequestNote).HasMaxLength(300);
            entity.Property(e => e.Status).HasMaxLength(10);
            entity.Property(e => e.DecisionNote).HasMaxLength(300);
            entity.Property(e => e.DecidedAt).HasPrecision(0);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne(d => d.Project).WithMany().HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.Allocation).WithMany().HasForeignKey(d => d.AllocationId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.RequestedByNavigation).WithMany().HasForeignKey(d => d.RequestedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.DecisionByNavigation).WithMany().HasForeignKey(d => d.DecisionBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<StoredFile>(entity =>
        {
            entity.HasKey(e => e.FileId);
            entity.Property(e => e.Purpose).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.StorageKey).HasMaxLength(300);
            entity.Property(e => e.OriginalName).HasMaxLength(200);
            entity.Property(e => e.ContentType).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.UploadedAt).HasPrecision(0);
            entity.HasOne(d => d.Project).WithMany().HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<EmailOutboxMessage>(entity =>
        {
            entity.ToTable("EmailOutbox");
            entity.HasKey(e => e.EmailId);
            entity.Property(e => e.ToEmail).HasMaxLength(100);
            entity.Property(e => e.Subject).HasMaxLength(200);
            entity.Property(e => e.Kind).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Status).HasMaxLength(10).IsUnicode(false);
            entity.Property(e => e.ProviderMessageId).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.LastError).HasMaxLength(300);
            entity.Property(e => e.NextAttemptAt).HasPrecision(0);
            entity.Property(e => e.CreatedAt).HasPrecision(0);
            entity.Property(e => e.SentAt).HasPrecision(0);
            entity.Property(e => e.DeliveredAt).HasPrecision(0);
        });

        ConfigureEventFlow(modelBuilder);
    }

    private static void ConfigureEventFlow(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ServiceCatalogItem>(entity => entity.Property(e => e.RequiresSupplier).HasDefaultValue(false));
        modelBuilder.Entity<ServiceCatalogItem>()
            .HasOne(e => e.Supplier).WithMany(s => s.CatalogItems).HasForeignKey(e => e.SupplierId).OnDelete(DeleteBehavior.ClientSetNull);

        modelBuilder.Entity<WeddingProject>(entity =>
            entity.HasOne<User>().WithMany().HasForeignKey(d => d.CancelledBy).OnDelete(DeleteBehavior.ClientSetNull).HasConstraintName("FK_Projects_CancelledBy"));

        modelBuilder.Entity<StageNote>(entity =>
        {
            entity.ToTable("StageNotes");
            entity.HasKey(e => e.StageNoteId);
            entity.Property(e => e.NoteType).HasMaxLength(20);
            entity.Property(e => e.Content).HasMaxLength(1000);
            entity.Property(e => e.ValueBefore).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ValueAfter).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne(d => d.Project).WithMany(p => p.StageNotes).HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.CreatedByNavigation).WithMany().HasForeignKey(d => d.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // Stage-2 adjustment proposals: applied only when the customer confirms; one pending per event (partial unique index).
        modelBuilder.Entity<ServiceAdjustment>(entity =>
        {
            entity.ToTable("ServiceAdjustments", t =>
            {
                t.HasCheckConstraint("CK_ServiceAdjustments_Status", In("Status", Domain.Rules.ServiceAdjustmentStatus.All));
                t.HasCheckConstraint("CK_ServiceAdjustments_Responded", "\"Status\" = 'Pending' OR \"RespondedAt\" IS NOT NULL");
            });
            entity.HasKey(e => e.ServiceAdjustmentId);
            entity.HasIndex(e => new { e.ProjectId, e.ProposedAt }, "IX_ServiceAdjustments_Project");
            entity.HasIndex(e => e.ProjectId, "UX_ServiceAdjustments_Pending").IsUnique().HasFilter("\"Status\" = 'Pending'");
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Lines).HasColumnType("jsonb");
            entity.Property(e => e.NoteType).HasMaxLength(20);
            entity.Property(e => e.Note).HasMaxLength(1000);
            entity.Property(e => e.TotalBefore).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalAfter).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ProposedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.RespondedAt).HasPrecision(0);
            entity.Property(e => e.ResponseNote).HasMaxLength(500);
            entity.Property(e => e.RowVersion).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(e => e.Project).WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ProposedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.RespondedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // Who must take an event (Accountant's assignment, or a handover), answered within 24 hours; one pending per event.
        modelBuilder.Entity<ManagerAssignment>(entity =>
        {
            entity.ToTable("ManagerAssignments", t =>
            {
                t.HasCheckConstraint("CK_ManagerAssignments_Kind", In("Kind", Domain.Rules.ManagerAssignmentKinds.All));
                t.HasCheckConstraint("CK_ManagerAssignments_Status", In("Status", Domain.Rules.ManagerAssignmentStatus.All));
                t.HasCheckConstraint("CK_ManagerAssignments_Handover", "\"Kind\" <> 'Handover' OR \"FromManagerId\" IS NOT NULL");
                t.HasCheckConstraint("CK_ManagerAssignments_Responded", "\"Status\" = 'Pending' OR \"RespondedAt\" IS NOT NULL");
            });
            entity.HasKey(e => e.ManagerAssignmentId);
            entity.HasIndex(e => new { e.ProjectId, e.RequestedAt }, "IX_ManagerAssignments_Project");
            entity.HasIndex(e => new { e.Status, e.DueAt }, "IX_ManagerAssignments_Due");
            entity.HasIndex(e => e.ProjectId, "UX_ManagerAssignments_Pending").IsUnique().HasFilter("\"Status\" = 'Pending'");
            entity.Property(e => e.Kind).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.RequestedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.DueAt).HasPrecision(0);
            entity.Property(e => e.RespondedAt).HasPrecision(0);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.ResponseNote).HasMaxLength(500);
            entity.Property(e => e.RowVersion).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(e => e.Project).WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ManagerId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.FromManagerId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.RequestedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<AddonContract>(entity =>
        {
            entity.ToTable("AddonContracts");
            entity.HasKey(e => e.AddonId);
            entity.HasIndex(e => e.AddonCode).IsUnique();
            entity.Property(e => e.AddonCode).HasMaxLength(30);
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.Note).HasMaxLength(1000);
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("PendingCustomer");
            entity.Property(e => e.CancelReason).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.ConfirmedAt).HasPrecision(0);
            entity.Property(e => e.CancelledAt).HasPrecision(0);
            entity.Property(e => e.RemindedAt).HasPrecision(0);
            entity.HasOne(d => d.Project).WithMany(p => p.AddonContracts).HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.CreatedByNavigation).WithMany().HasForeignKey(d => d.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<AddonContractItem>(entity =>
        {
            entity.ToTable("AddonContractItems");
            entity.HasKey(e => e.AddonItemId);
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.LineTotal).HasComputedColumnSql("\"Quantity\" * \"UnitPrice\"", true).HasColumnType("decimal(29, 2)");
            entity.HasOne(d => d.Addon).WithMany(p => p.Items).HasForeignKey(d => d.AddonId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(d => d.CatalogItem).WithMany().HasForeignKey(d => d.CatalogItemId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<SupplierEvidence>(entity =>
        {
            entity.ToTable("SupplierEvidences");
            entity.HasKey(e => e.EvidenceId);
            entity.Property(e => e.SupplierName).HasMaxLength(150);
            entity.Property(e => e.EvidenceType).HasMaxLength(20);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.UploadedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne(d => d.Project).WithMany(p => p.SupplierEvidences).HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.SpecItem).WithMany().HasForeignKey(d => d.SpecItemId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.AddonItem).WithMany().HasForeignKey(d => d.AddonItemId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.File).WithMany().HasForeignKey(d => d.FileId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(d => d.UploadedByNavigation).WithMany().HasForeignKey(d => d.UploadedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // Combos shared by every hall; lines priced at the current default price of their service.
        modelBuilder.Entity<ServicePackage>(entity =>
        {
            entity.ToTable("ServicePackages", t => t.HasCheckConstraint("CK_ServicePackages_Suggested", "\"SuggestedFromGuests\" BETWEEN 0 AND 5000"));
            entity.HasKey(e => e.PackageId);
            entity.HasIndex(e => e.Name, "UQ_ServicePackages_Name").IsUnique();
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.UpdatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne<User>().WithMany().HasForeignKey(d => d.UpdatedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        // Categories of the service catalog (A-22): services store the code.
        modelBuilder.Entity<ServiceCategory>(entity =>
        {
            entity.ToTable("ServiceCategories");
            entity.HasKey(e => e.Code);
            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.DisplayName).HasMaxLength(50);
            entity.HasIndex(e => e.DisplayName, "UQ_ServiceCategories_DisplayName").IsUnique();
        });
        modelBuilder.Entity<ServiceCatalogItem>()
            .HasOne<ServiceCategory>().WithMany().HasForeignKey(e => e.Category).HasPrincipalKey(c => c.Code).OnDelete(DeleteBehavior.ClientSetNull);

        // Admin-configured task-generation rules (replaces the hard-coded CoordinationPlan.Rules dictionary).
        modelBuilder.Entity<CoordinationTaskRule>(entity =>
        {
            entity.ToTable("CoordinationTaskRules", t =>
            {
                t.HasCheckConstraint("CK_CoordinationTaskRules_Department", "\"Department\" IN ('Kitchen','Service','Decor','Tech-MC')");
                t.HasCheckConstraint("CK_CoordinationTaskRules_SortOrder", "\"SortOrder\" BETWEEN 0 AND 99");
                t.HasCheckConstraint("CK_CoordinationTaskRules_Timing",
                    "(\"DayOffset\" IS NOT NULL AND \"AtTime\" IS NOT NULL AND \"MinutesBeforeSlot\" IS NULL) OR (\"DayOffset\" IS NULL AND \"AtTime\" IS NULL AND \"MinutesBeforeSlot\" IS NOT NULL)");
            });
            entity.HasKey(e => e.RuleId);
            entity.Property(e => e.Category).HasMaxLength(30);
            entity.Property(e => e.TaskName).HasMaxLength(200);
            entity.Property(e => e.Department).HasMaxLength(20);
            entity.HasOne<ServiceCategory>().WithMany().HasForeignKey(e => e.Category).HasPrincipalKey(c => c.Code).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ServicePackageItem>(entity =>
        {
            entity.ToTable("ServicePackageItems", t => t.HasCheckConstraint("CK_ServicePackageItems_Quantity", "\"Quantity\" BETWEEN 1 AND 1000"));
            entity.HasKey(e => e.PackageItemId);
            entity.HasIndex(e => new { e.PackageId, e.CatalogItemId }, "UQ_ServicePackageItems_Package_Item").IsUnique();
            entity.HasOne(d => d.Package).WithMany(p => p.Items).HasForeignKey(d => d.PackageId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(d => d.CatalogItem).WithMany().HasForeignKey(d => d.CatalogItemId).OnDelete(DeleteBehavior.ClientSetNull);
        });


        modelBuilder.Entity<WeddingProject>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint("CK_WeddingProjects_TableCount", "\"TableCount\" IS NULL OR \"TableCount\" > 0"));
            entity.HasOne(d => d.Package).WithMany().HasForeignKey(d => d.PackageId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<EventTerms>(entity =>
        {
            // One row per event, written at signing and never updated: the policy the event was signed with.
            entity.ToTable("EventTerms", t =>
            {
                t.HasCheckConstraint("CK_EventTerms_Ratios", "\"DepositRatio\" > 0 AND \"DepositRatio\" <= 100 AND \"MaxDecreaseRatio\" >= 0 AND \"MaxDecreaseRatio\" < 100");
                t.HasCheckConstraint("CK_EventTerms_Days", "\"SupplierDeadlineDays\" >= 1 AND \"LockDays\" >= \"SupplierDeadlineDays\" AND \"SettlementDueDays\" >= 0");
            });
            entity.HasKey(e => e.ProjectId);
            entity.Property(e => e.ProjectId).ValueGeneratedNever();
            entity.Property(e => e.DepositRatio).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.MaxDecreaseRatio).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne(d => d.Project).WithOne(p => p.Terms).HasForeignKey<EventTerms>(d => d.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SettlementInvoice>(entity =>
        {
            entity.ToTable("SettlementInvoices");
            entity.HasKey(e => e.InvoiceId);
            entity.HasIndex(e => e.InvoiceCode).IsUnique();
            entity.HasIndex(e => e.ProjectId).IsUnique();
            entity.Property(e => e.InvoiceCode).HasMaxLength(30);
            entity.Property(e => e.ContractTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.AddonTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.DepositPaid).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.AmountDue).HasComputedColumnSql("\"ContractTotal\" + \"AddonTotal\" - \"DepositPaid\"", true).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Status).HasMaxLength(10).HasDefaultValue("Issued");
            entity.Property(e => e.IssuedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.PaidAt).HasPrecision(0);
            entity.HasOne(d => d.Project).WithOne(p => p.SettlementInvoice).HasForeignKey<SettlementInvoice>(d => d.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<SettlementInvoiceLine>(entity =>
        {
            entity.ToTable("SettlementInvoiceLines");
            entity.HasKey(e => e.LineId);
            entity.Property(e => e.LineType).HasMaxLength(10);
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.HasOne(d => d.Invoice).WithMany(p => p.Lines).HasForeignKey(d => d.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("SystemSettings");
            entity.HasKey(e => e.SettingKey);
            entity.Property(e => e.SettingKey).HasMaxLength(50);
            entity.Property(e => e.SettingValue).HasMaxLength(500);
            entity.Property(e => e.UpdatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
        });
    }
}
