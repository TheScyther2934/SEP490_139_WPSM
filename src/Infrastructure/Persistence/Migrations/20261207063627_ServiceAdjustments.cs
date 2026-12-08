using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ServiceAdjustments",
                columns: table => new
                {
                    ServiceAdjustmentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    Lines = table.Column<string>(type: "jsonb", nullable: false),
                    NoteType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    TotalBefore = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalAfter = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ProposedBy = table.Column<int>(type: "integer", nullable: false),
                    ProposedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: false),
                    RespondedBy = table.Column<int>(type: "integer", nullable: true),
                    RespondedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ResponseNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAdjustments", x => x.ServiceAdjustmentId);
                    table.CheckConstraint("CK_ServiceAdjustments_Responded", "\"Status\" = 'Pending' OR \"RespondedAt\" IS NOT NULL");
                    table.CheckConstraint("CK_ServiceAdjustments_Status", "\"Status\" IN ('Pending', 'Confirmed', 'Rejected', 'Withdrawn', 'Expired')");
                    table.ForeignKey(
                        name: "FK_ServiceAdjustments_Users_ProposedBy",
                        column: x => x.ProposedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ServiceAdjustments_Users_RespondedBy",
                        column: x => x.RespondedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ServiceAdjustments_WeddingProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "WeddingProjects",
                        principalColumn: "ProjectId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAdjustments_Project",
                table: "ServiceAdjustments",
                columns: new[] { "ProjectId", "ProposedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAdjustments_ProposedBy",
                table: "ServiceAdjustments",
                column: "ProposedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAdjustments_RespondedBy",
                table: "ServiceAdjustments",
                column: "RespondedBy");

            migrationBuilder.CreateIndex(
                name: "UX_ServiceAdjustments_Pending",
                table: "ServiceAdjustments",
                column: "ProjectId",
                unique: true,
                filter: "\"Status\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceAdjustments");
        }
    }
}
