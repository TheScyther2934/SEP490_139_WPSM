using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Combos shared by every hall (no HallId/Tier; Name, SuggestedFromGuests, SortOrder) and the ServiceCategories table (A-22).
    /// Written by hand: existing per-hall packages are kept as combos named "tier - hall"; every category code used by the catalog gets a row
    /// before the foreign key; the sample services, their price frames and the three combos are added where an Admin account exists
    /// (decided with the team on 2026-12-02), each only when missing. A fresh database gets them from the development seed instead.
    /// </summary>
    public partial class SharedCombosAndCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Combos: keep what exists, then drop the hall and tier.
            migrationBuilder.AddColumn<string>(name: "Name", table: "ServicePackages", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<int>(name: "SuggestedFromGuests", table: "ServicePackages", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "SortOrder", table: "ServicePackages", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.Sql("""
                UPDATE "ServicePackages" p
                SET "Name" = LEFT((CASE p."Tier" WHEN 'Standard' THEN 'Tiêu chuẩn' WHEN 'Premium' THEN 'Cao cấp' WHEN 'Luxury' THEN 'Thượng hạng' ELSE p."Tier" END)
                        || ' - ' || h."Name", 100),
                    "SortOrder" = CASE p."Tier" WHEN 'Standard' THEN 1 WHEN 'Premium' THEN 2 WHEN 'Luxury' THEN 3 ELSE 9 END
                FROM "Halls" h
                WHERE h."HallId" = p."HallId";
                """);
            migrationBuilder.AlterColumn<string>(name: "Name", table: "ServicePackages", type: "character varying(100)", maxLength: 100, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(100)", oldMaxLength: 100, oldNullable: true);
            migrationBuilder.DropForeignKey(name: "FK_ServicePackages_Halls_HallId", table: "ServicePackages");
            migrationBuilder.DropIndex(name: "UQ_ServicePackages_Hall_Tier", table: "ServicePackages");
            migrationBuilder.DropCheckConstraint(name: "CK_ServicePackages_Tier", table: "ServicePackages");
            migrationBuilder.DropColumn(name: "Tier", table: "ServicePackages");
            migrationBuilder.DropColumn(name: "HallId", table: "ServicePackages");
            migrationBuilder.CreateIndex(name: "UQ_ServicePackages_Name", table: "ServicePackages", column: "Name", unique: true);
            migrationBuilder.AddCheckConstraint(name: "CK_ServicePackages_Suggested", table: "ServicePackages", sql: "\"SuggestedFromGuests\" BETWEEN 0 AND 5000");

            // 2. Service categories: the twelve built-in ones, then any other code the catalog already uses, then the foreign key.
            migrationBuilder.CreateTable(
                name: "ServiceCategories",
                columns: table => new
                {
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_ServiceCategories", x => x.Code));
            migrationBuilder.CreateIndex(name: "UQ_ServiceCategories_DisplayName", table: "ServiceCategories", column: "DisplayName", unique: true);
            migrationBuilder.Sql("""
                INSERT INTO "ServiceCategories" ("Code", "DisplayName", "SortOrder", "IsActive", "IsSystem") VALUES
                    ('Hall', 'Sảnh', 1, TRUE, TRUE), ('Catering', 'Ẩm thực', 2, TRUE, FALSE), ('Decor', 'Trang trí', 3, TRUE, FALSE),
                    ('MC', 'MC', 4, TRUE, FALSE), ('AV', 'Âm thanh & ánh sáng', 5, TRUE, FALSE), ('Photo/Video', 'Quay chụp', 6, TRUE, FALSE),
                    ('Attire', 'Trang phục', 7, TRUE, FALSE), ('Makeup', 'Trang điểm', 8, TRUE, FALSE), ('Transport', 'Vận chuyển', 9, TRUE, FALSE),
                    ('Ceremony', 'Bê lễ', 10, TRUE, FALSE), ('Performance', 'Văn nghệ', 11, TRUE, FALSE), ('Furniture', 'Nội thất', 12, TRUE, FALSE)
                ON CONFLICT DO NOTHING;
                INSERT INTO "ServiceCategories" ("Code", "DisplayName", "SortOrder", "IsActive", "IsSystem")
                SELECT DISTINCT c."Category", c."Category", 100, TRUE, FALSE FROM "ServiceCatalogItems" c
                WHERE NOT EXISTS (SELECT 1 FROM "ServiceCategories" k WHERE k."Code" = c."Category")
                ON CONFLICT DO NOTHING;
                """);
            // The old CHECK listed the twelve codes (InitialPostgresExtras); the foreign key to the table replaces it, so new categories can be used.
            migrationBuilder.Sql("""ALTER TABLE "ServiceCatalogItems" DROP CONSTRAINT IF EXISTS "CK_Catalog_Category";""");
            migrationBuilder.AddForeignKey(name: "FK_ServiceCatalogItems_ServiceCategories_Category", table: "ServiceCatalogItems", column: "Category",
                principalTable: "ServiceCategories", principalColumn: "Code");
            migrationBuilder.Sql("""ALTER TABLE "ServiceCategories" ENABLE ROW LEVEL SECURITY;""");

            // 3. Sample services, price frames (±20%) and the three combos, where an Admin exists. Nothing that exists is changed.
            migrationBuilder.Sql("""
                DO $$
                DECLARE admin_id integer;
                BEGIN
                    SELECT "UserId" INTO admin_id FROM "Users" WHERE "Role" = 'Admin' AND "Status" = 'Active' ORDER BY "UserId" LIMIT 1;
                    IF admin_id IS NULL THEN RETURN; END IF;

                    CREATE TEMP TABLE sample_services (name text, cat text, unit text, price numeric, supplier boolean) ON COMMIT DROP;
                    INSERT INTO sample_services VALUES
                        ('Thực đơn tiệc cưới', 'Catering', 'Bàn', 3500000, TRUE), ('Trang trí sân khấu', 'Decor', 'Gói', 12000000, TRUE),
                        ('MC chương trình', 'MC', 'Người', 4000000, FALSE), ('Âm thanh và ánh sáng', 'AV', 'Gói', 8000000, FALSE),
                        ('Mâm quả bê lễ 7 tráp', 'Ceremony', 'Bộ', 3500000, TRUE), ('Tiết mục văn nghệ', 'Performance', 'Tiết mục', 1500000, TRUE),
                        ('Bàn ghế Chiavari', 'Furniture', 'Bộ', 150000, TRUE),
                        ('Thực đơn cao cấp 10 món', 'Catering', 'Bàn', 4500000, TRUE), ('Thực đơn thượng hạng 12 món hải sản', 'Catering', 'Bàn', 6000000, TRUE),
                        ('Đồ uống bia và nước ngọt', 'Catering', 'Bàn', 800000, TRUE), ('Đồ uống bia, nước ngọt và rượu vang', 'Catering', 'Bàn', 1500000, TRUE),
                        ('Trang trí hoa lụa sân khấu và lối đi', 'Decor', 'Gói', 25000000, TRUE), ('Trang trí hoa tươi toàn sảnh và cổng hoa', 'Decor', 'Gói', 45000000, TRUE),
                        ('MC chuyên nghiệp', 'MC', 'Người', 6000000, FALSE), ('MC song ngữ', 'MC', 'Người', 8000000, FALSE),
                        ('Âm thanh ánh sáng nâng cao', 'AV', 'Gói', 15000000, FALSE), ('Màn LED, khói lạnh và pháo lạnh', 'AV', 'Gói', 30000000, TRUE),
                        ('Chụp ảnh phóng sự cưới', 'Photo/Video', 'Gói', 10000000, TRUE), ('Quay phim, chụp ảnh và flycam', 'Photo/Video', 'Gói', 25000000, TRUE),
                        ('Mâm quả bê lễ 9 tráp', 'Ceremony', 'Bộ', 5000000, TRUE), ('Trang điểm cô dâu', 'Makeup', 'Người', 5000000, TRUE),
                        ('Xe hoa cưới', 'Transport', 'Chiếc', 4000000, TRUE);

                    INSERT INTO "ServiceCatalogItems" ("Name", "Category", "Unit", "DefaultPrice", "Status", "RequiresSupplier")
                    SELECT v.name, v.cat, v.unit, v.price, 'Active', v.supplier FROM sample_services v
                    WHERE NOT EXISTS (SELECT 1 FROM "ServiceCatalogItems" s WHERE s."Category" = v.cat AND s."Name" = v.name);

                    INSERT INTO "PriceFrames" ("ItemId", "MinPrice", "MaxPrice", "EffectiveFrom", "UpdatedBy", "UpdatedAt")
                    SELECT s."ItemId", ROUND(s."DefaultPrice" * 0.8, 2), ROUND(s."DefaultPrice" * 1.2, 2), DATE '2026-01-01', admin_id, date_trunc('second', now() AT TIME ZONE 'UTC')
                    FROM "ServiceCatalogItems" s JOIN sample_services v ON v.cat = s."Category" AND v.name = s."Name"
                    WHERE NOT EXISTS (SELECT 1 FROM "PriceFrames" f WHERE f."ItemId" = s."ItemId");

                    INSERT INTO "ServicePackages" ("Name", "Description", "SuggestedFromGuests", "SortOrder", "IsActive", "UpdatedBy", "UpdatedAt") VALUES
                        ('Combo Tiêu chuẩn', 'Thực đơn 8 món, trang trí sân khấu, MC, âm thanh ánh sáng cơ bản.', 0, 1, TRUE, admin_id, date_trunc('second', now() AT TIME ZONE 'UTC')),
                        ('Combo Cao cấp', 'Thực đơn 10 món kèm đồ uống, hoa lụa, ghế Chiavari, chụp ảnh phóng sự, bê lễ 7 tráp.', 400, 2, TRUE, admin_id, date_trunc('second', now() AT TIME ZONE 'UTC')),
                        ('Combo Thượng hạng', 'Thực đơn 12 món hải sản, rượu vang, hoa tươi toàn sảnh, màn LED, quay phim flycam, trang điểm, xe hoa.', 800, 3, TRUE, admin_id, date_trunc('second', now() AT TIME ZONE 'UTC'))
                    ON CONFLICT DO NOTHING;

                    -- Lines only for combos that have none (a combo the Admin already filled is left alone), in the order given.
                    INSERT INTO "ServicePackageItems" ("PackageId", "CatalogItemId", "Quantity", "PerTable")
                    SELECT p."PackageId", s."ItemId", v.qty, v.per_table
                    FROM (VALUES
                        ('Combo Tiêu chuẩn', 1, 'Catering', 'Thực đơn tiệc cưới', 1, TRUE), ('Combo Tiêu chuẩn', 2, 'Decor', 'Trang trí sân khấu', 1, FALSE),
                        ('Combo Tiêu chuẩn', 3, 'MC', 'MC chương trình', 1, FALSE), ('Combo Tiêu chuẩn', 4, 'AV', 'Âm thanh và ánh sáng', 1, FALSE),
                        ('Combo Cao cấp', 1, 'Catering', 'Thực đơn cao cấp 10 món', 1, TRUE), ('Combo Cao cấp', 2, 'Catering', 'Đồ uống bia và nước ngọt', 1, TRUE),
                        ('Combo Cao cấp', 3, 'Furniture', 'Bàn ghế Chiavari', 10, TRUE), ('Combo Cao cấp', 4, 'Decor', 'Trang trí hoa lụa sân khấu và lối đi', 1, FALSE),
                        ('Combo Cao cấp', 5, 'MC', 'MC chuyên nghiệp', 1, FALSE), ('Combo Cao cấp', 6, 'AV', 'Âm thanh ánh sáng nâng cao', 1, FALSE),
                        ('Combo Cao cấp', 7, 'Photo/Video', 'Chụp ảnh phóng sự cưới', 1, FALSE), ('Combo Cao cấp', 8, 'Ceremony', 'Mâm quả bê lễ 7 tráp', 1, FALSE),
                        ('Combo Cao cấp', 9, 'Performance', 'Tiết mục văn nghệ', 1, FALSE),
                        ('Combo Thượng hạng', 1, 'Catering', 'Thực đơn thượng hạng 12 món hải sản', 1, TRUE), ('Combo Thượng hạng', 2, 'Catering', 'Đồ uống bia, nước ngọt và rượu vang', 1, TRUE),
                        ('Combo Thượng hạng', 3, 'Furniture', 'Bàn ghế Chiavari', 10, TRUE), ('Combo Thượng hạng', 4, 'Decor', 'Trang trí hoa tươi toàn sảnh và cổng hoa', 1, FALSE),
                        ('Combo Thượng hạng', 5, 'MC', 'MC song ngữ', 1, FALSE), ('Combo Thượng hạng', 6, 'AV', 'Màn LED, khói lạnh và pháo lạnh', 1, FALSE),
                        ('Combo Thượng hạng', 7, 'Photo/Video', 'Quay phim, chụp ảnh và flycam', 1, FALSE), ('Combo Thượng hạng', 8, 'Ceremony', 'Mâm quả bê lễ 9 tráp', 1, FALSE),
                        ('Combo Thượng hạng', 9, 'Performance', 'Tiết mục văn nghệ', 3, FALSE), ('Combo Thượng hạng', 10, 'Makeup', 'Trang điểm cô dâu', 1, FALSE),
                        ('Combo Thượng hạng', 11, 'Transport', 'Xe hoa cưới', 1, FALSE)
                    ) AS v(combo, ord, cat, name, qty, per_table)
                    JOIN "ServicePackages" p ON p."Name" = v.combo
                    JOIN "ServiceCatalogItems" s ON s."Category" = v.cat AND s."Name" = v.name AND s."Status" = 'Active'
                    WHERE NOT EXISTS (SELECT 1 FROM "ServicePackageItems" i WHERE i."PackageId" = p."PackageId")
                    ORDER BY v.combo, v.ord;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Back to per-hall packages: combos cannot be given a hall, so they are removed (development only).
            migrationBuilder.DropForeignKey(name: "FK_ServiceCatalogItems_ServiceCategories_Category", table: "ServiceCatalogItems");
            migrationBuilder.DropTable(name: "ServiceCategories");
            // NOT VALID: services may already use categories added later.
            migrationBuilder.Sql("""
                ALTER TABLE "ServiceCatalogItems" ADD CONSTRAINT "CK_Catalog_Category" CHECK ("Category" IN ('Furniture', 'Performance', 'Ceremony', 'Transport', 'Makeup',
                    'Attire', 'Photo/Video', 'AV', 'MC', 'Decor', 'Catering', 'Hall')) NOT VALID;
                """);
            migrationBuilder.Sql("""
                UPDATE "WeddingProjects" SET "PackageId" = NULL WHERE "PackageId" IS NOT NULL;
                DELETE FROM "ServicePackageItems";
                DELETE FROM "ServicePackages";
                """);
            migrationBuilder.DropIndex(name: "UQ_ServicePackages_Name", table: "ServicePackages");
            migrationBuilder.DropCheckConstraint(name: "CK_ServicePackages_Suggested", table: "ServicePackages");
            migrationBuilder.DropColumn(name: "Name", table: "ServicePackages");
            migrationBuilder.DropColumn(name: "SortOrder", table: "ServicePackages");
            migrationBuilder.DropColumn(name: "SuggestedFromGuests", table: "ServicePackages");
            migrationBuilder.AddColumn<int>(name: "HallId", table: "ServicePackages", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<string>(name: "Tier", table: "ServicePackages", type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "");
            migrationBuilder.CreateIndex(name: "UQ_ServicePackages_Hall_Tier", table: "ServicePackages", columns: new[] { "HallId", "Tier" }, unique: true);
            migrationBuilder.AddCheckConstraint(name: "CK_ServicePackages_Tier", table: "ServicePackages", sql: "\"Tier\" IN ('Standard', 'Premium', 'Luxury')");
            migrationBuilder.AddForeignKey(name: "FK_ServicePackages_Halls_HallId", table: "ServicePackages", column: "HallId", principalTable: "Halls", principalColumn: "HallId");
        }
    }
}
