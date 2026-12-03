using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sanova.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdminDeletionsStepUp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "reset_before_seq",
                table: "warehouse_change_counters",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<Guid>(
                name: "session_id",
                table: "receipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "step_up_challenges",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    target_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    code_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_step_up_challenges", x => x.id);
                    table.ForeignKey(
                        name: "fk_step_up_challenges_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_receipts_warehouse_id_session_id",
                table: "receipts",
                columns: new[] { "warehouse_id", "session_id" });

            migrationBuilder.CreateIndex(
                name: "ix_step_up_challenges_user_id_created_at",
                table: "step_up_challenges",
                columns: new[] { "user_id", "created_at" });

            // Phiếu cũ chưa ghi phiên gửi: gán theo phiên đăng nhập mở gần nhất của người lập trước lúc máy chủ nhận phiếu.
            // Đúng khi mỗi người dùng một máy; một người dùng nhiều máy cùng lúc thì chỉ là ước lượng.
            migrationBuilder.Sql("""
                UPDATE receipts r SET session_id = (
                    SELECT us.id FROM user_sessions us
                    WHERE us.user_id = r.creator_id AND us.created_at <= r.server_received_at
                    ORDER BY us.created_at DESC LIMIT 1)
                WHERE r.session_id IS NULL AND r.origin = 'APP';
                """);

            // Sổ chuyển động vẫn chỉ ghi nối tiếp. Ngoại lệ có kiểm soát: DELETE khi giao dịch đặt SET LOCAL sanova.ledger_purge = 'on'.
            // Chỉ hai đường dùng: dọn sạch dữ liệu kho và hoàn tác phiếu cuối. Cả hai cần mã xác nhận email và ghi nhật ký quản trị.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION sanova_forbid_movement_change() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'DELETE' AND current_setting('sanova.ledger_purge', true) = 'on' THEN
                        RETURN OLD;
                    END IF;
                    RAISE EXCEPTION 'stock_movements is append-only (operation %)', TG_OP;
                END;
                $$ LANGUAGE plpgsql;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION sanova_forbid_movement_change() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'stock_movements is append-only (operation %)', TG_OP;
                END;
                $$ LANGUAGE plpgsql;
                """);

            migrationBuilder.DropTable(
                name: "step_up_challenges");

            migrationBuilder.DropIndex(
                name: "ix_receipts_warehouse_id_session_id",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "reset_before_seq",
                table: "warehouse_change_counters");

            migrationBuilder.DropColumn(
                name: "session_id",
                table: "receipts");
        }
    }
}
