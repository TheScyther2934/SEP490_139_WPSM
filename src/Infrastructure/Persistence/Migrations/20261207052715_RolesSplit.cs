using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Four stored roles: Admin, Accountant, Manager, Customer. An Admin account without the Super Admin flag was the accountant, so it becomes
    /// Accountant; a Super Admin becomes Admin; the flag goes. CK_Users_Role is a raw CHECK from InitialPostgresExtras (L-30), replaced here.
    /// </summary>
    public partial class RolesSplit : Migration
    {
        private const string RoleCheck = "ALTER TABLE \"Users\" DROP CONSTRAINT IF EXISTS \"CK_Users_Role\"; ALTER TABLE \"Users\" ADD CONSTRAINT \"CK_Users_Role\" CHECK ";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_SuperAdmin",
                table: "Users");

            migrationBuilder.Sql(RoleCheck + "(\"Role\" IN ('Admin', 'Accountant', 'Manager', 'Customer'));");
            migrationBuilder.Sql("UPDATE \"Users\" SET \"Role\" = 'Accountant' WHERE \"Role\" = 'Admin' AND NOT \"IsSuperAdmin\";");

            migrationBuilder.DropColumn(
                name: "IsSuperAdmin",
                table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSuperAdmin",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("UPDATE \"Users\" SET \"IsSuperAdmin\" = TRUE WHERE \"Role\" = 'Admin';");
            migrationBuilder.Sql("UPDATE \"Users\" SET \"Role\" = 'Admin' WHERE \"Role\" = 'Accountant';");
            migrationBuilder.Sql(RoleCheck + "(\"Role\"='Admin' OR \"Role\"='Manager' OR \"Role\"='Customer');");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_SuperAdmin",
                table: "Users",
                sql: "NOT \"IsSuperAdmin\" OR \"Role\" = 'Admin'");
        }
    }
}
