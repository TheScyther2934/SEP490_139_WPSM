using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CoordinationTaskRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CoordinationTaskRules",
                columns: table => new
                {
                    RuleId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    TaskName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PerItem = table.Column<bool>(type: "boolean", nullable: false),
                    Department = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DayOffset = table.Column<int>(type: "integer", nullable: true),
                    AtTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    MinutesBeforeSlot = table.Column<int>(type: "integer", nullable: true),
                    ProofRequired = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoordinationTaskRules", x => x.RuleId);
                    table.CheckConstraint("CK_CoordinationTaskRules_Department", "\"Department\" IN ('Kitchen','Service','Decor','Tech-MC')");
                    table.CheckConstraint("CK_CoordinationTaskRules_SortOrder", "\"SortOrder\" BETWEEN 0 AND 99");
                    table.CheckConstraint("CK_CoordinationTaskRules_Timing", "(\"DayOffset\" IS NOT NULL AND \"AtTime\" IS NOT NULL AND \"MinutesBeforeSlot\" IS NULL) OR (\"DayOffset\" IS NULL AND \"AtTime\" IS NULL AND \"MinutesBeforeSlot\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_CoordinationTaskRules_ServiceCategories_Category",
                        column: x => x.Category,
                        principalTable: "ServiceCategories",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CoordinationTaskRules_Category",
                table: "CoordinationTaskRules",
                column: "Category");

            // Seeds the rules that CoordinationPlan.Rules hard-coded before this migration, so already-running
            // events keep generating the exact same preparation tasks (same SourceKey: category order, then SortOrder).
            migrationBuilder.InsertData(
                table: "CoordinationTaskRules",
                columns: new[] { "Category", "SortOrder", "TaskName", "PerItem", "Department", "DayOffset", "AtTime", "MinutesBeforeSlot", "ProofRequired" },
                values: new object[,]
                {
                    { "Hall", 0, "Kiểm tra sảnh, điện nước và lối thoát hiểm", false, "Service", -1, new TimeOnly(16, 0), null, true },
                    { "Catering", 0, "Chốt số bàn và thực đơn với bếp", false, "Kitchen", -3, new TimeOnly(17, 0), null, true },
                    { "Catering", 1, "Nhận nguyên liệu, kiểm tra chất lượng", false, "Kitchen", null, null, 360, true },
                    { "Decor", 0, "Dựng và lắp đặt: {0}", true, "Decor", -1, new TimeOnly(18, 0), null, true },
                    { "Furniture", 0, "Nhận và kê: {0}", true, "Decor", -1, new TimeOnly(17, 0), null, true },
                    { "AV", 0, "Lắp đặt: {0}", true, "Tech-MC", -1, new TimeOnly(20, 0), null, true },
                    { "MC", 0, "Gửi kịch bản chương trình cho MC", false, "Tech-MC", -3, new TimeOnly(17, 0), null, true },
                    { "Photo/Video", 0, "Chốt kịch bản quay chụp với ê-kíp", false, "Tech-MC", -3, new TimeOnly(17, 0), null, false },
                    { "Performance", 0, "Tổng duyệt: {0}", true, "Tech-MC", -1, new TimeOnly(19, 0), null, true },
                    { "Attire", 0, "Nhận và thử: {0}", true, "Service", -2, new TimeOnly(17, 0), null, true },
                    { "Makeup", 0, "Xác nhận giờ trang điểm với chuyên viên", false, "Service", -1, new TimeOnly(12, 0), null, false },
                    { "Transport", 0, "Xác nhận lịch đón và lộ trình xe hoa", false, "Service", -1, new TimeOnly(12, 0), null, false },
                    { "Ceremony", 0, "Nhận và kiểm tra lễ vật: {0}", true, "Service", null, null, 240, true }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CoordinationTaskRules");
        }
    }
}
