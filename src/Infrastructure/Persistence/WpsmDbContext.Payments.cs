using Domain.Entities;
using Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

// Payment requests, bank transactions from SePay, the append-only payment log, payment issues and their evidence.
public partial class WpsmDbContext
{
    /// <summary>Serial of payment codes (8 digits of MSKDC00000123K7PQ); a sequence never hands out the same number twice.</summary>
    public const string PaymentCodeSerial = "PaymentCodeSerial";

    private static string In(string column, IEnumerable<string> values) =>
        $"\"{column}\" IN ({string.Join(", ", values.Select(v => $"'{v}'"))})";

    private static void MapPayments(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(PaymentCodeSerial).StartsAt(1).IncrementsBy(1).HasMax(PaymentCodePolicy.MaxSerial);

        modelBuilder.Entity<PaymentAccount>(entity =>
        {
            entity.ToTable("PaymentAccounts", t =>
            {
                t.HasCheckConstraint("CK_PaymentAccounts_Bin", "\"BankBin\" ~ '^[0-9]{6}$'");
                t.HasCheckConstraint("CK_PaymentAccounts_Number", "\"AccountNumber\" ~ '^[0-9A-Za-z]{4,30}$'");
            });
            entity.HasKey(e => e.PaymentAccountId);
            entity.Property(e => e.BankBin).HasMaxLength(6).IsUnicode(false);
            entity.Property(e => e.BankName).HasMaxLength(100);
            entity.Property(e => e.AccountNumber).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.AccountHolder).HasMaxLength(100);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.UpdatedAt).HasPrecision(0);
            entity.Property(e => e.ProviderVerifiedAt).HasPrecision(0);
            // At most one account receives money at a time.
            entity.HasIndex(e => e.IsActive, "UQ_PaymentAccounts_Active").IsUnique().HasFilter("\"IsActive\"");
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UpdatedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<PaymentRequest>(entity =>
        {
            entity.ToTable("PaymentRequests", t =>
            {
                t.HasCheckConstraint("CK_PaymentRequests_Kind", In("Kind", [Domain.Services.PaymentKinds.Deposit, Domain.Services.PaymentKinds.Settlement]));
                t.HasCheckConstraint("CK_PaymentRequests_Status", In("Status", PaymentRequestStatus.All));
                t.HasCheckConstraint("CK_PaymentRequests_Code", "\"Code\" ~ '^[A-Z]{2,5}(DC|TT)[0-9]{8}[A-Z0-9]{4}$'");
                t.HasCheckConstraint("CK_PaymentRequests_CodeKind",
                    "(\"Kind\" = 'Deposit' AND \"Code\" ~ '^[A-Z]{2,5}DC') OR (\"Kind\" = 'Settlement' AND \"Code\" ~ '^[A-Z]{2,5}TT')");
                t.HasCheckConstraint("CK_PaymentRequests_Amount", "\"Amount\" > 0");
                // A deposit belongs to a contract draft (the event exists only once paid); a settlement to an event.
                t.HasCheckConstraint("CK_PaymentRequests_Owner",
                    "(\"Kind\" = 'Deposit' AND \"ContractDraftId\" IS NOT NULL) OR (\"Kind\" = 'Settlement' AND \"ProjectId\" IS NOT NULL)");
                t.HasCheckConstraint("CK_PaymentRequests_Method", "\"PaidMethod\" IS NULL OR " + In("PaidMethod", PaymentMethods.All));
                t.HasCheckConstraint("CK_PaymentRequests_Verification", In("BankVerification", BankVerification.All));
                t.HasCheckConstraint("CK_PaymentRequests_Refund", In("RefundStatus", RefundStatus.All) + " AND \"OverpaidAmount\" >= 0");
                t.HasCheckConstraint("CK_PaymentRequests_Overpaid", "(\"OverpaidAmount\" = 0) = (\"RefundStatus\" = 'None')");
                t.HasCheckConstraint("CK_PaymentRequests_CancelKind", "\"CancelKind\" IS NULL OR " + In("CancelKind", CancelKinds.All));
                // Issued or later: the bank account copy is there. Paid: how and when.
                t.HasCheckConstraint("CK_PaymentRequests_IssuedAccount",
                    "\"Status\" = 'Draft' OR (\"AccountNumber\" IS NOT NULL AND \"BankBin\" IS NOT NULL AND \"IssuedAt\" IS NOT NULL) OR \"Status\" = 'Cancelled'");
                t.HasCheckConstraint("CK_PaymentRequests_Paid",
                    "\"Status\" <> 'Paid' OR (\"PaidMethod\" IS NOT NULL AND \"PaidAt\" IS NOT NULL AND \"ReceivedAmount\" >= \"Amount\")");
                t.HasCheckConstraint("CK_PaymentRequests_Cancelled",
                    "\"Status\" <> 'Cancelled' OR (\"CancelledAt\" IS NOT NULL AND \"CancelKind\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
            });
            entity.HasKey(e => e.PaymentRequestId);
            entity.HasIndex(e => e.Code, "UQ_PaymentRequests_Code").IsUnique();
            entity.HasIndex(e => e.PublicTokenHash, "UQ_PaymentRequests_Token").IsUnique().HasFilter("\"PublicTokenHash\" IS NOT NULL");
            // One open request per event and kind: a second deposit request needs the first one cancelled.
            entity.HasIndex(e => new { e.ProjectId, e.Kind }, "UQ_PaymentRequests_OpenPerKind").IsUnique()
                .HasFilter("\"Status\" IN ('Draft', 'Issued', 'AwaitingApproval')");
            entity.HasIndex(e => new { e.Status, e.HoldUntil }, "IX_PaymentRequests_Status_Hold");
            entity.HasIndex(e => e.ContractDraftId, "UQ_PaymentRequests_OpenPerDraft").IsUnique()
                .HasFilter("\"ContractDraftId\" IS NOT NULL AND \"Status\" IN ('Draft', 'Issued', 'AwaitingApproval')");
            entity.Property(e => e.Code).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Kind).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Note).HasMaxLength(1000);
            entity.Property(e => e.BankBin).HasMaxLength(6).IsUnicode(false);
            entity.Property(e => e.BankName).HasMaxLength(100);
            entity.Property(e => e.AccountNumber).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.AccountHolder).HasMaxLength(100);
            entity.Property(e => e.HoldUntil).HasPrecision(0);
            entity.Property(e => e.PublicTokenHash).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.LinkExpiresAt).HasPrecision(0);
            entity.Property(e => e.CustomerReportedAt).HasPrecision(0);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.IssuedAt).HasPrecision(0);
            entity.Property(e => e.PaidMethod).HasMaxLength(10).IsUnicode(false);
            entity.Property(e => e.ReceivedAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.PaidAt).HasPrecision(0);
            entity.Property(e => e.BankVerification).HasMaxLength(20).IsUnicode(false).HasDefaultValue(BankVerification.NotRequired);
            entity.Property(e => e.ApprovedAt).HasPrecision(0);
            entity.Property(e => e.OverpaidAmount).HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
            entity.Property(e => e.RefundStatus).HasMaxLength(20).IsUnicode(false).HasDefaultValue(RefundStatus.None);
            entity.Property(e => e.RefundedAt).HasPrecision(0);
            entity.Property(e => e.CancelKind).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CancelReason).HasMaxLength(500);
            entity.Property(e => e.CancelledAt).HasPrecision(0);
            entity.Property(e => e.RowVersion).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(e => e.Project).WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.ContractDraft).WithMany().HasForeignKey(e => e.ContractDraftId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.PaymentAccount).WithMany().HasForeignKey(e => e.PaymentAccountId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.IssuedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CollectedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ApprovedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.RefundedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CancelledBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<ContractDraft>(entity =>
        {
            entity.ToTable("ContractDrafts", t =>
            {
                t.HasCheckConstraint("CK_ContractDrafts_Status", In("Status", ContractDraftStatus.All));
                t.HasCheckConstraint("CK_ContractDrafts_Money", "\"ContractValue\" > 0 AND \"DepositAmount\" > 0 AND \"DepositAmount\" <= \"ContractValue\"");
                t.HasCheckConstraint("CK_ContractDrafts_Issued", "\"Status\" NOT IN ('Issued', 'Converted') OR (\"IssuedAt\" IS NOT NULL AND \"HoldUntil\" IS NOT NULL AND \"PriceDay\" IS NOT NULL)");
                t.HasCheckConstraint("CK_ContractDrafts_Converted", "\"Status\" <> 'Converted' OR \"ProjectId\" IS NOT NULL");
                t.HasCheckConstraint("CK_ContractDrafts_Cancelled", "\"Status\" <> 'Cancelled' OR (\"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
                // The way to pay is chosen at issue; transfer from home always has its customer account.
                t.HasCheckConstraint("CK_ContractDrafts_PaymentOption", $"\"PaymentOption\" IS NULL OR {In("PaymentOption", DepositOptions.All)}");
                t.HasCheckConstraint("CK_ContractDrafts_IssuedOption", "\"Status\" NOT IN ('Issued', 'Converted') OR \"PaymentOption\" IS NOT NULL");
                t.HasCheckConstraint("CK_ContractDrafts_LaterTransfer", "\"PaymentOption\" IS DISTINCT FROM 'LaterTransfer' OR (\"CustomerUserId\" IS NOT NULL AND \"TransferDays\" IS NOT NULL)");
            });
            entity.HasKey(e => e.ContractDraftId);
            // One issued request holds a hall slot at a time (two accountants issuing the same slot at once: the second fails).
            entity.HasIndex(e => new { e.HallId, e.SlotId, e.EventDate }, "UQ_ContractDrafts_HeldSlot").IsUnique().HasFilter("\"Status\" = 'Issued'");
            entity.HasIndex(e => new { e.Status, e.HoldUntil }, "IX_ContractDrafts_Status_Hold");
            entity.HasIndex(e => e.ProjectId, "UQ_ContractDrafts_Project").IsUnique().HasFilter("\"ProjectId\" IS NOT NULL");
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Payload).HasColumnType("text");
            entity.Property(e => e.CoupleName).HasMaxLength(100);
            entity.Property(e => e.CustomerEmail).HasMaxLength(100);
            entity.Property(e => e.CustomerPhone).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.ContractValue).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.DepositAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Note).HasMaxLength(1000);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.UpdatedAt).HasPrecision(0);
            entity.Property(e => e.IssuedAt).HasPrecision(0);
            entity.Property(e => e.HoldUntil).HasPrecision(0);
            entity.Property(e => e.ConvertedAt).HasPrecision(0);
            entity.Property(e => e.CancelledAt).HasPrecision(0);
            entity.Property(e => e.CancelReason).HasMaxLength(500);
            entity.Property(e => e.PaymentOption).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.TransferRemindedAt).HasPrecision(0);
            entity.HasIndex(e => e.CustomerUserId, "IX_ContractDrafts_Customer");
            entity.Property(e => e.RowVersion).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerUserId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.Hall).WithMany().HasForeignKey(e => e.HallId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.Slot).WithMany().HasForeignKey(e => e.SlotId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.Manager).WithMany().HasForeignKey(e => e.ManagerId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.Project).WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UpdatedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.IssuedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.CancelledBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<BankTransaction>(entity =>
        {
            entity.ToTable("BankTransactions", t =>
            {
                t.HasCheckConstraint("CK_BankTransactions_Type", "\"TransferType\" IN ('in', 'out')");
                t.HasCheckConstraint("CK_BankTransactions_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_BankTransactions_Source", In("Source", BankTransactionSource.All));
                t.HasCheckConstraint("CK_BankTransactions_Match", In("MatchStatus", BankMatchStatus.All));
                t.HasCheckConstraint("CK_BankTransactions_Matched", "\"MatchStatus\" <> 'Matched' OR (\"PaymentRequestId\" IS NOT NULL AND \"MatchedAt\" IS NOT NULL)");
            });
            entity.HasKey(e => e.BankTransactionId);
            // The duplicate guard: SePay retries a webhook up to 8 times with the same id.
            entity.HasIndex(e => new { e.Provider, e.ProviderTransactionId }, "UQ_BankTransactions_Provider_Id").IsUnique();
            entity.HasIndex(e => new { e.Provider, e.ProviderAlternateId }, "UQ_BankTransactions_Provider_AltId").IsUnique()
                .HasFilter("\"ProviderAlternateId\" IS NOT NULL");
            entity.HasIndex(e => new { e.MatchStatus, e.TransactionDate }, "IX_BankTransactions_Match_Date");
            entity.HasIndex(e => e.PaymentRequestId, "IX_BankTransactions_Request");
            entity.Property(e => e.Provider).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.ProviderTransactionId).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.ProviderAlternateId).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.Source).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Gateway).HasMaxLength(50);
            entity.Property(e => e.TransactionDate).HasPrecision(0);
            entity.Property(e => e.AccountNumber).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.SubAccount).HasMaxLength(50);
            entity.Property(e => e.Code).HasMaxLength(50);
            entity.Property(e => e.Content).HasMaxLength(500);
            entity.Property(e => e.Description).HasMaxLength(1000);
            entity.Property(e => e.TransferType).HasMaxLength(3).IsUnicode(false);
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Accumulated).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ReferenceCode).HasMaxLength(100);
            entity.Property(e => e.ReceivedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.MatchStatus).HasMaxLength(20).IsUnicode(false).HasDefaultValue(BankMatchStatus.Pending);
            entity.Property(e => e.MatchedAt).HasPrecision(0);
            entity.Property(e => e.MatchNote).HasMaxLength(500);
            entity.Property(e => e.RowVersion).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(e => e.PaymentRequest).WithMany(r => r.Transactions).HasForeignKey(e => e.PaymentRequestId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.MatchedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<PaymentLog>(entity =>
        {
            entity.ToTable("PaymentLogs");
            entity.HasKey(e => e.PaymentLogId);
            entity.HasIndex(e => new { e.PaymentRequestId, e.OccurredAt }, "IX_PaymentLogs_Request");
            entity.HasIndex(e => new { e.ProjectId, e.OccurredAt }, "IX_PaymentLogs_Project");
            entity.HasIndex(e => e.OccurredAt, "IX_PaymentLogs_OccurredAt");
            entity.HasIndex(e => e.CorrelationId, "IX_PaymentLogs_Correlation");
            entity.Property(e => e.OccurredAt).HasPrecision(3).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.Action).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.Message).HasMaxLength(500);
            entity.Property(e => e.PaymentCode).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.ActorName).HasMaxLength(100);
            entity.Property(e => e.ActorRole).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.IpAddress).HasMaxLength(45).IsUnicode(false);
            entity.Property(e => e.CorrelationId).HasMaxLength(64).IsUnicode(false);
            // No foreign keys: a log line must outlive anything it mentions and must never block a delete elsewhere.
        });

        modelBuilder.Entity<PaymentIssue>(entity =>
        {
            entity.ToTable("PaymentIssues", t =>
            {
                t.HasCheckConstraint("CK_PaymentIssues_Kind", In("Kind", PaymentIssueKinds.All));
                t.HasCheckConstraint("CK_PaymentIssues_Severity", In("Severity", PaymentIssueSeverity.All));
                t.HasCheckConstraint("CK_PaymentIssues_Status", In("Status", PaymentIssueStatus.All));
                t.HasCheckConstraint("CK_PaymentIssues_Resolved",
                    "\"Status\" <> 'Resolved' OR (\"ResolvedAt\" IS NOT NULL AND \"ResolvedBy\" IS NOT NULL AND length(trim(\"Resolution\")) >= 10)");
            });
            entity.HasKey(e => e.PaymentIssueId);
            entity.HasIndex(e => new { e.Status, e.Severity, e.OpenedAt }, "IX_PaymentIssues_Status");
            entity.Property(e => e.Kind).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Severity).HasMaxLength(10).IsUnicode(false);
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.Detail).HasMaxLength(2000);
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.OpenedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.ResolvedAt).HasPrecision(0);
            entity.Property(e => e.Resolution).HasMaxLength(2000);
            entity.Property(e => e.LastRemindedAt).HasPrecision(0);
            entity.Property(e => e.RowVersion).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            entity.HasOne(e => e.PaymentRequest).WithMany().HasForeignKey(e => e.PaymentRequestId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.BankTransaction).WithMany().HasForeignKey(e => e.BankTransactionId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<WeddingProject>().WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<PaymentIssue>().WithMany().HasForeignKey(e => e.RelatedIssueId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.OpenedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.AssignedTo).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ResolvedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<PaymentEvidence>(entity =>
        {
            entity.ToTable("PaymentEvidences", t =>
            {
                t.HasCheckConstraint("CK_PaymentEvidences_Kind", In("Kind", PaymentEvidenceKinds.All));
                t.HasCheckConstraint("CK_PaymentEvidences_Owner", "\"PaymentRequestId\" IS NOT NULL OR \"PaymentIssueId\" IS NOT NULL");
            });
            entity.HasKey(e => e.PaymentEvidenceId);
            entity.HasIndex(e => e.PaymentRequestId, "IX_PaymentEvidences_Request");
            entity.HasIndex(e => e.PaymentIssueId, "IX_PaymentEvidences_Issue");
            entity.Property(e => e.Kind).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.UploaderName).HasMaxLength(100);
            entity.Property(e => e.UploadedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.HasOne(e => e.File).WithMany().HasForeignKey(e => e.FileId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<PaymentRequest>().WithMany().HasForeignKey(e => e.PaymentRequestId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<PaymentIssue>().WithMany().HasForeignKey(e => e.PaymentIssueId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UploadedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });
    }
}
