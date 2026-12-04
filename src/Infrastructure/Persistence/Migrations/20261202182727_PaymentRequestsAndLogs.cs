using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaymentRequestsAndLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "PaymentCodeSerial",
                maxValue: 99999999L);

            migrationBuilder.CreateTable(
                name: "PaymentAccounts",
                columns: table => new
                {
                    PaymentAccountId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BankBin = table.Column<string>(type: "character varying(6)", unicode: false, maxLength: 6, nullable: false),
                    BankName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AccountNumber = table.Column<string>(type: "character varying(30)", unicode: false, maxLength: 30, nullable: false),
                    AccountHolder = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    UpdatedBy = table.Column<int>(type: "integer", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentAccounts", x => x.PaymentAccountId);
                    table.CheckConstraint("CK_PaymentAccounts_Bin", "\"BankBin\" ~ '^[0-9]{6}$'");
                    table.CheckConstraint("CK_PaymentAccounts_Number", "\"AccountNumber\" ~ '^[0-9A-Za-z]{4,30}$'");
                    table.ForeignKey(
                        name: "FK_PaymentAccounts_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentAccounts_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "PaymentLogs",
                columns: table => new
                {
                    PaymentLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OccurredAt = table.Column<DateTime>(type: "timestamp(3) without time zone", precision: 3, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    Action = table.Column<string>(type: "character varying(40)", unicode: false, maxLength: 40, nullable: false),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Detail = table.Column<string>(type: "text", nullable: true),
                    PaymentRequestId = table.Column<int>(type: "integer", nullable: true),
                    PaymentCode = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: true),
                    BankTransactionId = table.Column<int>(type: "integer", nullable: true),
                    PaymentIssueId = table.Column<int>(type: "integer", nullable: true),
                    ProjectId = table.Column<int>(type: "integer", nullable: true),
                    ActorUserId = table.Column<int>(type: "integer", nullable: true),
                    ActorName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ActorRole = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    IpAddress = table.Column<string>(type: "character varying(45)", unicode: false, maxLength: 45, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentLogs", x => x.PaymentLogId);
                });

            migrationBuilder.CreateTable(
                name: "PaymentRequests",
                columns: table => new
                {
                    PaymentRequestId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PaymentAccountId = table.Column<int>(type: "integer", nullable: true),
                    BankBin = table.Column<string>(type: "character varying(6)", unicode: false, maxLength: 6, nullable: true),
                    BankName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AccountNumber = table.Column<string>(type: "character varying(30)", unicode: false, maxLength: 30, nullable: true),
                    AccountHolder = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    HoldUntil = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PublicTokenHash = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: true),
                    LinkExpiresAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CustomerReportedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    IssuedBy = table.Column<int>(type: "integer", nullable: true),
                    IssuedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    PaidMethod = table.Column<string>(type: "character varying(10)", unicode: false, maxLength: 10, nullable: true),
                    ReceivedAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CollectedBy = table.Column<int>(type: "integer", nullable: true),
                    BankVerification = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "NotRequired"),
                    ApprovedBy = table.Column<int>(type: "integer", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    OverpaidAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: false, defaultValue: 0m),
                    RefundStatus = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "None"),
                    RefundedBy = table.Column<int>(type: "integer", nullable: true),
                    RefundedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CancelKind = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CancelledBy = table.Column<int>(type: "integer", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentRequests", x => x.PaymentRequestId);
                    table.CheckConstraint("CK_PaymentRequests_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_PaymentRequests_CancelKind", "\"CancelKind\" IS NULL OR \"CancelKind\" IN ('Manual', 'Expired')");
                    table.CheckConstraint("CK_PaymentRequests_Cancelled", "\"Status\" <> 'Cancelled' OR (\"CancelledAt\" IS NOT NULL AND \"CancelKind\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
                    table.CheckConstraint("CK_PaymentRequests_Code", "\"Code\" ~ '^[A-Z]{2,5}(DC|TT)[0-9]{8}[A-Z0-9]{4}$'");
                    table.CheckConstraint("CK_PaymentRequests_CodeKind", "(\"Kind\" = 'Deposit' AND \"Code\" ~ '^[A-Z]{2,5}DC') OR (\"Kind\" = 'Settlement' AND \"Code\" ~ '^[A-Z]{2,5}TT')");
                    table.CheckConstraint("CK_PaymentRequests_IssuedAccount", "\"Status\" = 'Draft' OR (\"AccountNumber\" IS NOT NULL AND \"BankBin\" IS NOT NULL AND \"IssuedAt\" IS NOT NULL) OR \"Status\" = 'Cancelled'");
                    table.CheckConstraint("CK_PaymentRequests_Kind", "\"Kind\" IN ('Deposit', 'Settlement')");
                    table.CheckConstraint("CK_PaymentRequests_Method", "\"PaidMethod\" IS NULL OR \"PaidMethod\" IN ('Bank', 'Cash')");
                    table.CheckConstraint("CK_PaymentRequests_Overpaid", "(\"OverpaidAmount\" = 0) = (\"RefundStatus\" = 'None')");
                    table.CheckConstraint("CK_PaymentRequests_Paid", "\"Status\" <> 'Paid' OR (\"PaidMethod\" IS NOT NULL AND \"PaidAt\" IS NOT NULL AND \"ReceivedAmount\" >= \"Amount\")");
                    table.CheckConstraint("CK_PaymentRequests_Refund", "\"RefundStatus\" IN ('None', 'Pending', 'Refunded') AND \"OverpaidAmount\" >= 0");
                    table.CheckConstraint("CK_PaymentRequests_Status", "\"Status\" IN ('Draft', 'Issued', 'AwaitingApproval', 'Paid', 'Cancelled')");
                    table.CheckConstraint("CK_PaymentRequests_Verification", "\"BankVerification\" IN ('NotRequired', 'AwaitingBank', 'Verified')");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_PaymentAccounts_PaymentAccountId",
                        column: x => x.PaymentAccountId,
                        principalTable: "PaymentAccounts",
                        principalColumn: "PaymentAccountId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Users_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Users_CancelledBy",
                        column: x => x.CancelledBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Users_CollectedBy",
                        column: x => x.CollectedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Users_IssuedBy",
                        column: x => x.IssuedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Users_RefundedBy",
                        column: x => x.RefundedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentRequests_WeddingProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "WeddingProjects",
                        principalColumn: "ProjectId");
                });

            migrationBuilder.CreateTable(
                name: "BankTransactions",
                columns: table => new
                {
                    BankTransactionId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Provider = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    ProviderTransactionId = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    ProviderAlternateId = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: true),
                    Source = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    Gateway = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    TransactionDate = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    AccountNumber = table.Column<string>(type: "character varying(30)", unicode: false, maxLength: 30, nullable: false),
                    SubAccount = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Content = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TransferType = table.Column<string>(type: "character varying(3)", unicode: false, maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    Accumulated = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RawPayload = table.Column<string>(type: "text", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    MatchStatus = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Pending"),
                    PaymentRequestId = table.Column<int>(type: "integer", nullable: true),
                    MatchedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    MatchedBy = table.Column<int>(type: "integer", nullable: true),
                    MatchNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankTransactions", x => x.BankTransactionId);
                    table.CheckConstraint("CK_BankTransactions_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_BankTransactions_Match", "\"MatchStatus\" IN ('Pending', 'Matched', 'Unmatched', 'Ignored')");
                    table.CheckConstraint("CK_BankTransactions_Matched", "\"MatchStatus\" <> 'Matched' OR (\"PaymentRequestId\" IS NOT NULL AND \"MatchedAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_BankTransactions_Source", "\"Source\" IN ('Webhook', 'Reconcile', 'Simulator')");
                    table.CheckConstraint("CK_BankTransactions_Type", "\"TransferType\" IN ('in', 'out')");
                    table.ForeignKey(
                        name: "FK_BankTransactions_PaymentRequests_PaymentRequestId",
                        column: x => x.PaymentRequestId,
                        principalTable: "PaymentRequests",
                        principalColumn: "PaymentRequestId");
                    table.ForeignKey(
                        name: "FK_BankTransactions_Users_MatchedBy",
                        column: x => x.MatchedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "PaymentIssues",
                columns: table => new
                {
                    PaymentIssueId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<string>(type: "character varying(30)", unicode: false, maxLength: 30, nullable: false),
                    Severity = table.Column<string>(type: "character varying(10)", unicode: false, maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    PaymentRequestId = table.Column<int>(type: "integer", nullable: true),
                    BankTransactionId = table.Column<int>(type: "integer", nullable: true),
                    ProjectId = table.Column<int>(type: "integer", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    OpenedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    OpenedBy = table.Column<int>(type: "integer", nullable: true),
                    AssignedTo = table.Column<int>(type: "integer", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ResolvedBy = table.Column<int>(type: "integer", nullable: true),
                    Resolution = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RelatedIssueId = table.Column<int>(type: "integer", nullable: true),
                    LastRemindedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentIssues", x => x.PaymentIssueId);
                    table.CheckConstraint("CK_PaymentIssues_Kind", "\"Kind\" IN ('UnmatchedTransfer', 'Overpaid', 'Underpaid', 'DoublePayment', 'PaidAfterCancel', 'PaidAfterHold', 'ManualWithoutBank', 'AmountMismatch', 'WebhookRejected', 'MissedWebhook', 'Reversal')");
                    table.CheckConstraint("CK_PaymentIssues_Resolved", "\"Status\" <> 'Resolved' OR (\"ResolvedAt\" IS NOT NULL AND \"ResolvedBy\" IS NOT NULL AND length(trim(\"Resolution\")) >= 10)");
                    table.CheckConstraint("CK_PaymentIssues_Severity", "\"Severity\" IN ('Normal', 'Critical')");
                    table.CheckConstraint("CK_PaymentIssues_Status", "\"Status\" IN ('Open', 'InProgress', 'Resolved')");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_BankTransactions_BankTransactionId",
                        column: x => x.BankTransactionId,
                        principalTable: "BankTransactions",
                        principalColumn: "BankTransactionId");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_PaymentIssues_RelatedIssueId",
                        column: x => x.RelatedIssueId,
                        principalTable: "PaymentIssues",
                        principalColumn: "PaymentIssueId");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_PaymentRequests_PaymentRequestId",
                        column: x => x.PaymentRequestId,
                        principalTable: "PaymentRequests",
                        principalColumn: "PaymentRequestId");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_Users_AssignedTo",
                        column: x => x.AssignedTo,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_Users_OpenedBy",
                        column: x => x.OpenedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_Users_ResolvedBy",
                        column: x => x.ResolvedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_PaymentIssues_WeddingProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "WeddingProjects",
                        principalColumn: "ProjectId");
                });

            migrationBuilder.CreateTable(
                name: "PaymentEvidences",
                columns: table => new
                {
                    PaymentEvidenceId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    PaymentRequestId = table.Column<int>(type: "integer", nullable: true),
                    PaymentIssueId = table.Column<int>(type: "integer", nullable: true),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedBy = table.Column<int>(type: "integer", nullable: true),
                    UploaderName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentEvidences", x => x.PaymentEvidenceId);
                    table.CheckConstraint("CK_PaymentEvidences_Kind", "\"Kind\" IN ('TransferProof', 'CashReceipt', 'SignedContract', 'RefundProof', 'IssueEvidence')");
                    table.CheckConstraint("CK_PaymentEvidences_Owner", "\"PaymentRequestId\" IS NOT NULL OR \"PaymentIssueId\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_PaymentEvidences_PaymentIssues_PaymentIssueId",
                        column: x => x.PaymentIssueId,
                        principalTable: "PaymentIssues",
                        principalColumn: "PaymentIssueId");
                    table.ForeignKey(
                        name: "FK_PaymentEvidences_PaymentRequests_PaymentRequestId",
                        column: x => x.PaymentRequestId,
                        principalTable: "PaymentRequests",
                        principalColumn: "PaymentRequestId");
                    table.ForeignKey(
                        name: "FK_PaymentEvidences_StoredFiles_FileId",
                        column: x => x.FileId,
                        principalTable: "StoredFiles",
                        principalColumn: "FileId");
                    table.ForeignKey(
                        name: "FK_PaymentEvidences_Users_UploadedBy",
                        column: x => x.UploadedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_Match_Date",
                table: "BankTransactions",
                columns: new[] { "MatchStatus", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_MatchedBy",
                table: "BankTransactions",
                column: "MatchedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_Request",
                table: "BankTransactions",
                column: "PaymentRequestId");

            migrationBuilder.CreateIndex(
                name: "UQ_BankTransactions_Provider_AltId",
                table: "BankTransactions",
                columns: new[] { "Provider", "ProviderAlternateId" },
                unique: true,
                filter: "\"ProviderAlternateId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_BankTransactions_Provider_Id",
                table: "BankTransactions",
                columns: new[] { "Provider", "ProviderTransactionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAccounts_CreatedBy",
                table: "PaymentAccounts",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAccounts_UpdatedBy",
                table: "PaymentAccounts",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "UQ_PaymentAccounts_Active",
                table: "PaymentAccounts",
                column: "IsActive",
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEvidences_FileId",
                table: "PaymentEvidences",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEvidences_Issue",
                table: "PaymentEvidences",
                column: "PaymentIssueId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEvidences_Request",
                table: "PaymentEvidences",
                column: "PaymentRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEvidences_UploadedBy",
                table: "PaymentEvidences",
                column: "UploadedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_AssignedTo",
                table: "PaymentIssues",
                column: "AssignedTo");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_BankTransactionId",
                table: "PaymentIssues",
                column: "BankTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_OpenedBy",
                table: "PaymentIssues",
                column: "OpenedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_PaymentRequestId",
                table: "PaymentIssues",
                column: "PaymentRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_ProjectId",
                table: "PaymentIssues",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_RelatedIssueId",
                table: "PaymentIssues",
                column: "RelatedIssueId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_ResolvedBy",
                table: "PaymentIssues",
                column: "ResolvedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIssues_Status",
                table: "PaymentIssues",
                columns: new[] { "Status", "Severity", "OpenedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_Correlation",
                table: "PaymentLogs",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_OccurredAt",
                table: "PaymentLogs",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_Project",
                table: "PaymentLogs",
                columns: new[] { "ProjectId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_Request",
                table: "PaymentLogs",
                columns: new[] { "PaymentRequestId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_ApprovedBy",
                table: "PaymentRequests",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_CancelledBy",
                table: "PaymentRequests",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_CollectedBy",
                table: "PaymentRequests",
                column: "CollectedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_CreatedBy",
                table: "PaymentRequests",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_IssuedBy",
                table: "PaymentRequests",
                column: "IssuedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_PaymentAccountId",
                table: "PaymentRequests",
                column: "PaymentAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_RefundedBy",
                table: "PaymentRequests",
                column: "RefundedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_Status_Hold",
                table: "PaymentRequests",
                columns: new[] { "Status", "HoldUntil" });

            migrationBuilder.CreateIndex(
                name: "UQ_PaymentRequests_Code",
                table: "PaymentRequests",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_PaymentRequests_OpenPerKind",
                table: "PaymentRequests",
                columns: new[] { "ProjectId", "Kind" },
                unique: true,
                filter: "\"Status\" IN ('Draft', 'Issued', 'AwaitingApproval')");

            migrationBuilder.CreateIndex(
                name: "UQ_PaymentRequests_Token",
                table: "PaymentRequests",
                column: "PublicTokenHash",
                unique: true,
                filter: "\"PublicTokenHash\" IS NOT NULL");

            // The payment log is append-only, like the audit log.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION payment_logs_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Payment log is append-only.';
                END $$;
                CREATE TRIGGER "TR_PaymentLogs_AppendOnly" BEFORE UPDATE OR DELETE ON "PaymentLogs" FOR EACH ROW EXECUTE FUNCTION payment_logs_append_only();
                """);

            // A bank transaction is kept exactly as the provider sent it: only the match columns may change, and it is never deleted.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION bank_transactions_keep_original() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'Bank transactions are never deleted.';
                    END IF;
                    IF (NEW."Provider", NEW."ProviderTransactionId", NEW."Source", NEW."Gateway", NEW."TransactionDate", NEW."AccountNumber",
                        NEW."SubAccount", NEW."Code", NEW."Content", NEW."Description", NEW."TransferType", NEW."Amount", NEW."Accumulated",
                        NEW."ReferenceCode", NEW."RawPayload", NEW."ReceivedAt")
                       IS DISTINCT FROM
                       (OLD."Provider", OLD."ProviderTransactionId", OLD."Source", OLD."Gateway", OLD."TransactionDate", OLD."AccountNumber",
                        OLD."SubAccount", OLD."Code", OLD."Content", OLD."Description", OLD."TransferType", OLD."Amount", OLD."Accumulated",
                        OLD."ReferenceCode", OLD."RawPayload", OLD."ReceivedAt") THEN
                        RAISE EXCEPTION 'Only the match of a bank transaction can change.';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_BankTransactions_KeepOriginal" BEFORE UPDATE OR DELETE ON "BankTransactions" FOR EACH ROW EXECUTE FUNCTION bank_transactions_keep_original();
                """);

            // Payment requests and issues are cancelled or resolved, never deleted.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION payment_rows_no_delete() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION '% rows are never deleted.', TG_TABLE_NAME;
                END $$;
                CREATE TRIGGER "TR_PaymentRequests_NoDelete" BEFORE DELETE ON "PaymentRequests" FOR EACH ROW EXECUTE FUNCTION payment_rows_no_delete();
                CREATE TRIGGER "TR_PaymentIssues_NoDelete" BEFORE DELETE ON "PaymentIssues" FOR EACH ROW EXECUTE FUNCTION payment_rows_no_delete();
                CREATE TRIGGER "TR_PaymentEvidences_NoDelete" BEFORE DELETE ON "PaymentEvidences" FOR EACH ROW EXECUTE FUNCTION payment_rows_no_delete();
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "PaymentAccounts" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "PaymentRequests" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "BankTransactions" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "PaymentLogs" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "PaymentIssues" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "PaymentEvidences" ENABLE ROW LEVEL SECURITY;
                """);

            // Prefix of the transfer content, as configured in SePay (Company > General settings > Payment code structure).
            migrationBuilder.Sql("""
                INSERT INTO "SystemSettings" ("SettingKey", "SettingValue", "UpdatedAt")
                SELECT 'PaymentCodePrefix', 'MSK', (now() at time zone 'utc')
                WHERE NOT EXISTS (SELECT 1 FROM "SystemSettings" WHERE "SettingKey" = 'PaymentCodePrefix');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "SystemSettings" WHERE "SettingKey" = 'PaymentCodePrefix';""");
            // Dropping the tables drops their triggers; the functions go separately.
            migrationBuilder.DropTable(
                name: "PaymentEvidences");

            migrationBuilder.DropTable(
                name: "PaymentLogs");

            migrationBuilder.DropTable(
                name: "PaymentIssues");

            migrationBuilder.DropTable(
                name: "BankTransactions");

            migrationBuilder.DropTable(
                name: "PaymentRequests");

            migrationBuilder.DropTable(
                name: "PaymentAccounts");

            migrationBuilder.DropSequence(
                name: "PaymentCodeSerial");

            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS payment_logs_append_only();
                DROP FUNCTION IF EXISTS bank_transactions_keep_original();
                DROP FUNCTION IF EXISTS payment_rows_no_delete();
                """);
        }
    }
}
