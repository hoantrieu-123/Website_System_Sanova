using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sanova.Api.Data.Migrations
{
    /// <summary>StockMovement chỉ ghi nối tiếp: chặn UPDATE/DELETE ở mức cơ sở dữ liệu.</summary>
    public partial class AppendOnlyMovements : Microsoft.EntityFrameworkCore.Migrations.Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION sanova_forbid_movement_change() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'stock_movements is append-only (operation %)', TG_OP;
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER stock_movements_append_only
                BEFORE UPDATE OR DELETE ON stock_movements
                FOR EACH ROW EXECUTE FUNCTION sanova_forbid_movement_change();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS stock_movements_append_only ON stock_movements;
                DROP FUNCTION IF EXISTS sanova_forbid_movement_change();
                """);
        }
    }
}
