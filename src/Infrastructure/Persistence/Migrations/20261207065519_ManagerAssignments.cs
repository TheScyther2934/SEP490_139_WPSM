using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManagerAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AwaitingManagerSince",
                table: "WeddingProjects",
                type: "timestamp(0) without time zone",
                precision: 0,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ManagerAssignments",
                columns: table => new
                {
                    ManagerAssignmentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    ManagerId = table.Column<int>(type: "integer", nullable: false),
                    FromManagerId = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    RequestedBy = table.Column<int>(type: "integer", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    DueAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RespondedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ResponseNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagerAssignments", x => x.ManagerAssignmentId);
                    table.CheckConstraint("CK_ManagerAssignments_Handover", "\"Kind\" <> 'Handover' OR \"FromManagerId\" IS NOT NULL");
                    table.CheckConstraint("CK_ManagerAssignments_Kind", "\"Kind\" IN ('Assignment', 'Handover')");
                    table.CheckConstraint("CK_ManagerAssignments_Responded", "\"Status\" = 'Pending' OR \"RespondedAt\" IS NOT NULL");
                    table.CheckConstraint("CK_ManagerAssignments_Status", "\"Status\" IN ('Pending', 'Accepted', 'Refused', 'Expired', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_ManagerAssignments_Users_FromManagerId",
                        column: x => x.FromManagerId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ManagerAssignments_Users_ManagerId",
                        column: x => x.ManagerId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ManagerAssignments_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ManagerAssignments_WeddingProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "WeddingProjects",
                        principalColumn: "ProjectId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ManagerAssignments_Due",
                table: "ManagerAssignments",
                columns: new[] { "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ManagerAssignments_FromManagerId",
                table: "ManagerAssignments",
                column: "FromManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagerAssignments_ManagerId",
                table: "ManagerAssignments",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagerAssignments_Project",
                table: "ManagerAssignments",
                columns: new[] { "ProjectId", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ManagerAssignments_RequestedBy",
                table: "ManagerAssignments",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "UX_ManagerAssignments_Pending",
                table: "ManagerAssignments",
                column: "ProjectId",
                unique: true,
                filter: "\"Status\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ManagerAssignments");

            migrationBuilder.DropColumn(
                name: "AwaitingManagerSince",
                table: "WeddingProjects");
        }
    }
}
