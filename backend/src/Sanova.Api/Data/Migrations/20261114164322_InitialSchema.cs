using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sanova.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "catalog_audit_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type = table.Column<string>(type: "text", nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detail_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_catalog_audit_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "import_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_file_name = table.Column<string>(type: "text", nullable: false),
                    source_checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    summary_json = table.Column<string>(type: "jsonb", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_batches", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "products",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    canonical_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    box_prefix = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    short_code = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    default_pack_size = table.Column<int>(type: "integer", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_products", x => x.id);
                    table.CheckConstraint("ck_products_default_pack_size", "default_pack_size > 0");
                });

            migrationBuilder.CreateTable(
                name: "receipt_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    status_version = table.Column<int>(type: "integer", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    creator_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    receipt_number = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    summary_code = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    total_pcs = table.Column<int>(type: "integer", nullable: false),
                    server_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    client_reported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_receipt_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "receipt_number_counters",
                columns: table => new
                {
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    last_value = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_receipt_number_counters", x => new { x.warehouse_id, x.type, x.year });
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    watermark = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    saved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    matched_count = table.Column<int>(type: "integer", nullable: false),
                    mismatch_count = table.Column<int>(type: "integer", nullable: false),
                    insufficient_count = table.Column<int>(type: "integer", nullable: false),
                    scope_complete = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconciliation_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sync_operations",
                columns: table => new
                {
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payload_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    receipt_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    result = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    response_json = table.Column<string>(type: "jsonb", nullable: true),
                    payload_json = table.Column<string>(type: "jsonb", nullable: true),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_operations", x => x.operation_id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    username = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    employee_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    display_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    locked = table.Column<bool>(type: "boolean", nullable: false),
                    failed_login_count = table.Column<int>(type: "integer", nullable: false),
                    lockout_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "warehouse_change_counters",
                columns: table => new
                {
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_warehouse_change_counters", x => x.warehouse_id);
                });

            migrationBuilder.CreateTable(
                name: "warehouses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    business_time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ledger_start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_warehouses", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "import_rows",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sheet = table.Column<string>(type: "text", nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    classification = table.Column<string>(type: "text", nullable: false),
                    raw_json = table.Column<string>(type: "jsonb", nullable: false),
                    mapped_json = table.Column<string>(type: "jsonb", nullable: true),
                    errors_json = table.Column<string>(type: "jsonb", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_rows", x => x.id);
                    table.ForeignKey(
                        name: "fk_import_rows_import_batches_batch_id",
                        column: x => x.batch_id,
                        principalTable: "import_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "product_aliases",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    alias = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    context = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_aliases", x => x.id);
                    table.ForeignKey(
                        name: "fk_product_aliases_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notification_reads",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    viewer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_reads", x => new { x.event_id, x.viewer_id });
                    table.ForeignKey(
                        name: "fk_notification_reads_receipt_events_event_id",
                        column: x => x.event_id,
                        principalTable: "receipt_events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    box_id = table.Column<Guid>(type: "uuid", nullable: true),
                    box_code = table.Column<string>(type: "text", nullable: true),
                    location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    location_code = table.Column<string>(type: "text", nullable: true),
                    product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    receipt_number = table.Column<string>(type: "text", nullable: true),
                    reference_pcs = table.Column<int>(type: "integer", nullable: true),
                    computed_pcs = table.Column<int>(type: "integer", nullable: true),
                    delta_pcs = table.Column<int>(type: "integer", nullable: true),
                    result = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    detail = table.Column<string>(type: "text", nullable: false),
                    cause = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    resolution = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconciliation_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_reconciliation_items_reconciliation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "reconciliation_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    device_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    refresh_token_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    refresh_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_sessions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    received_date = table.Column<DateOnly>(type: "date", nullable: false),
                    external_batch_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_batches", x => x.id);
                    table.ForeignKey(
                        name: "fk_batches_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_batches_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "departments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_departments", x => x.id);
                    table.ForeignKey(
                        name: "fk_departments_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_display_number = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    server_display_number = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    creator_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    client_created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    server_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    committed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    replaces_operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    total_pcs = table.Column<int>(type: "integer", nullable: false),
                    line_count = table.Column<int>(type: "integer", nullable: false),
                    error_json = table.Column<string>(type: "jsonb", nullable: true),
                    rejected_lines_json = table.Column<string>(type: "jsonb", nullable: true),
                    origin = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_receipts", x => x.id);
                    table.ForeignKey(
                        name: "fk_receipts_users_creator_id",
                        column: x => x.creator_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_receipts_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shelves",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shelves", x => x.id);
                    table.ForeignKey(
                        name: "fk_shelves_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_warehouse_roles",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_warehouse_roles", x => new { x.user_id, x.warehouse_id });
                    table.CheckConstraint("ck_user_warehouse_roles_role", "role IN ('EMPLOYEE','TEAM_LEADER')");
                    table.ForeignKey(
                        name: "fk_user_warehouse_roles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_warehouse_roles_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "boxes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    box_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pack_size_snapshot = table.Column<int>(type: "integer", nullable: false),
                    shelved_date = table.Column<DateOnly>(type: "date", nullable: true),
                    origin = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    origin_receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_box_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_boxes", x => x.id);
                    table.CheckConstraint("ck_boxes_pack_size", "pack_size_snapshot > 0");
                    table.ForeignKey(
                        name: "fk_boxes_batches_batch_id",
                        column: x => x.batch_id,
                        principalTable: "batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_boxes_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_boxes_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipt_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    line_no = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    box_id = table.Column<Guid>(type: "uuid", nullable: true),
                    box_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    received_date = table.Column<DateOnly>(type: "date", nullable: true),
                    shelved_date = table.Column<DateOnly>(type: "date", nullable: true),
                    source_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_location_code = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    destination_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    destination_location_code = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    pack_size_snapshot = table.Column<int>(type: "integer", nullable: false),
                    actual_pcs = table.Column<int>(type: "integer", nullable: false),
                    return_mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    original_issue_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_box_id = table.Column<Guid>(type: "uuid", nullable: true),
                    container_kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_receipt_lines", x => x.id);
                    table.CheckConstraint("ck_receipt_lines_pcs", "actual_pcs > 0 AND pack_size_snapshot > 0");
                    table.ForeignKey(
                        name: "fk_receipt_lines_receipts_receipt_id",
                        column: x => x.receipt_id,
                        principalTable: "receipts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shelf_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tier_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    tier_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    code = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    capacity_slots = table.Column<int>(type: "integer", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_locations", x => x.id);
                    table.CheckConstraint("ck_locations_capacity", "capacity_slots >= 0");
                    table.ForeignKey(
                        name: "fk_locations_shelves_shelf_id",
                        column: x => x.shelf_id,
                        principalTable: "shelves",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_locations_warehouses_warehouse_id",
                        column: x => x.warehouse_id,
                        principalTable: "warehouses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "stock_movements",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    box_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    delta_pcs = table.Column<int>(type: "integer", nullable: false),
                    delta_slots = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    committed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_movements", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_movements_boxes_box_id",
                        column: x => x.box_id,
                        principalTable: "boxes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_stock_movements_receipts_receipt_id",
                        column: x => x.receipt_id,
                        principalTable: "receipts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "issue_line_balances",
                columns: table => new
                {
                    issue_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_number = table.Column<string>(type: "text", nullable: false),
                    box_id = table.Column<Guid>(type: "uuid", nullable: false),
                    box_code = table.Column<string>(type: "text", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pack_size = table.Column<int>(type: "integer", nullable: false),
                    issued_pcs = table.Column<int>(type: "integer", nullable: false),
                    returned_pcs = table.Column<int>(type: "integer", nullable: false),
                    issue_date = table.Column<DateOnly>(type: "date", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_issue_line_balances", x => x.issue_line_id);
                    table.CheckConstraint("ck_issue_line_balances_returned", "returned_pcs >= 0 AND returned_pcs <= issued_pcs");
                    table.ForeignKey(
                        name: "fk_issue_line_balances_receipt_lines_issue_line_id",
                        column: x => x.issue_line_id,
                        principalTable: "receipt_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "box_states",
                columns: table => new
                {
                    box_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    current_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    on_shelf_pcs = table.Column<int>(type: "integer", nullable: false),
                    physical_state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    last_operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_box_states", x => x.box_id);
                    table.CheckConstraint("ck_box_states_location", "(physical_state = 'ON_SHELF' AND current_location_id IS NOT NULL AND on_shelf_pcs > 0) OR (physical_state <> 'ON_SHELF' AND current_location_id IS NULL AND on_shelf_pcs = 0)");
                    table.CheckConstraint("ck_box_states_pcs", "on_shelf_pcs >= 0");
                    table.ForeignKey(
                        name: "fk_box_states_boxes_box_id",
                        column: x => x.box_id,
                        principalTable: "boxes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_box_states_locations_current_location_id",
                        column: x => x.current_location_id,
                        principalTable: "locations",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "location_occupancy",
                columns: table => new
                {
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occupied_slots = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    change_seq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_location_occupancy", x => x.location_id);
                    table.CheckConstraint("ck_location_occupancy_slots", "occupied_slots >= 0");
                    table.ForeignKey(
                        name: "fk_location_occupancy_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "location_product_rules",
                columns: table => new
                {
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_location_product_rules", x => new { x.location_id, x.product_id });
                    table.ForeignKey(
                        name: "fk_location_product_rules_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_location_product_rules_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "return_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    return_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issue_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_box_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destination_container_id = table.Column<Guid>(type: "uuid", nullable: false),
                    returned_pcs = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_return_allocations", x => x.id);
                    table.CheckConstraint("ck_return_allocations_pcs", "returned_pcs > 0");
                    table.ForeignKey(
                        name: "fk_return_allocations_issue_line_balances_issue_line_id",
                        column: x => x.issue_line_id,
                        principalTable: "issue_line_balances",
                        principalColumn: "issue_line_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_return_allocations_receipt_lines_return_line_id",
                        column: x => x.return_line_id,
                        principalTable: "receipt_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_batches_product_id",
                table: "batches",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_batches_warehouse_id_product_id_received_date",
                table: "batches",
                columns: new[] { "warehouse_id", "product_id", "received_date" });

            migrationBuilder.CreateIndex(
                name: "ix_box_states_current_location_id",
                table: "box_states",
                column: "current_location_id");

            migrationBuilder.CreateIndex(
                name: "ix_box_states_warehouse_id_change_seq",
                table: "box_states",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_boxes_batch_id",
                table: "boxes",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "ix_boxes_product_id",
                table: "boxes",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_boxes_source_box_id",
                table: "boxes",
                column: "source_box_id");

            migrationBuilder.CreateIndex(
                name: "ix_boxes_warehouse_id_box_code",
                table: "boxes",
                columns: new[] { "warehouse_id", "box_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_catalog_audit_logs_warehouse_id_at",
                table: "catalog_audit_logs",
                columns: new[] { "warehouse_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_departments_warehouse_id_change_seq",
                table: "departments",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_departments_warehouse_id_code",
                table: "departments",
                columns: new[] { "warehouse_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_import_batches_committed_once",
                table: "import_batches",
                columns: new[] { "source_checksum", "kind", "warehouse_id" },
                unique: true,
                filter: "mode = 'COMMIT'");

            migrationBuilder.CreateIndex(
                name: "ix_import_rows_batch_id",
                table: "import_rows",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "ix_issue_line_balances_box_id",
                table: "issue_line_balances",
                column: "box_id");

            migrationBuilder.CreateIndex(
                name: "ix_issue_line_balances_warehouse_id_change_seq",
                table: "issue_line_balances",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_location_occupancy_warehouse_id_change_seq",
                table: "location_occupancy",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_location_product_rules_product_id",
                table: "location_product_rules",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_locations_shelf_id_tier_code",
                table: "locations",
                columns: new[] { "shelf_id", "tier_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_locations_warehouse_id_change_seq",
                table: "locations",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_locations_warehouse_id_code",
                table: "locations",
                columns: new[] { "warehouse_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_aliases_context_alias",
                table: "product_aliases",
                columns: new[] { "context", "alias" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_aliases_product_id",
                table: "product_aliases",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_products_box_prefix",
                table: "products",
                column: "box_prefix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_products_canonical_code",
                table: "products",
                column: "canonical_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_products_short_code",
                table: "products",
                column: "short_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_receipt_events_operation_id_event_type_status_version",
                table: "receipt_events",
                columns: new[] { "operation_id", "event_type", "status_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_receipt_events_warehouse_id_change_seq",
                table: "receipt_events",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_receipt_events_warehouse_id_creator_id_server_at",
                table: "receipt_events",
                columns: new[] { "warehouse_id", "creator_id", "server_at" });

            migrationBuilder.CreateIndex(
                name: "ix_receipt_lines_box_id",
                table: "receipt_lines",
                column: "box_id");

            migrationBuilder.CreateIndex(
                name: "ix_receipt_lines_original_issue_line_id",
                table: "receipt_lines",
                column: "original_issue_line_id");

            migrationBuilder.CreateIndex(
                name: "ix_receipt_lines_receipt_id",
                table: "receipt_lines",
                column: "receipt_id");

            migrationBuilder.CreateIndex(
                name: "ix_receipts_client_receipt_id",
                table: "receipts",
                column: "client_receipt_id");

            migrationBuilder.CreateIndex(
                name: "ix_receipts_creator_id",
                table: "receipts",
                column: "creator_id");

            migrationBuilder.CreateIndex(
                name: "ix_receipts_operation_id",
                table: "receipts",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_receipts_warehouse_id_change_seq",
                table: "receipts",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_receipts_warehouse_id_creator_id_business_date",
                table: "receipts",
                columns: new[] { "warehouse_id", "creator_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "ix_receipts_warehouse_id_server_display_number",
                table: "receipts",
                columns: new[] { "warehouse_id", "server_display_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_receipts_one_committed_replacement",
                table: "receipts",
                column: "replaces_operation_id",
                unique: true,
                filter: "replaces_operation_id IS NOT NULL AND status = 'SYNCED'");

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_items_run_id",
                table: "reconciliation_items",
                column: "run_id");

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_runs_warehouse_id_created_at",
                table: "reconciliation_runs",
                columns: new[] { "warehouse_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_return_allocations_issue_line_id",
                table: "return_allocations",
                column: "issue_line_id");

            migrationBuilder.CreateIndex(
                name: "ix_return_allocations_return_line_id",
                table: "return_allocations",
                column: "return_line_id");

            migrationBuilder.CreateIndex(
                name: "ix_shelves_warehouse_id_change_seq",
                table: "shelves",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_shelves_warehouse_id_code",
                table: "shelves",
                columns: new[] { "warehouse_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_box_id",
                table: "stock_movements",
                column: "box_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_receipt_id",
                table: "stock_movements",
                column: "receipt_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_warehouse_id_business_date",
                table: "stock_movements",
                columns: new[] { "warehouse_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_warehouse_id_change_seq",
                table: "stock_movements",
                columns: new[] { "warehouse_id", "change_seq" });

            migrationBuilder.CreateIndex(
                name: "ix_sync_operations_owner_id_received_at",
                table: "sync_operations",
                columns: new[] { "owner_id", "received_at" });

            migrationBuilder.CreateIndex(
                name: "ix_user_sessions_user_id",
                table: "user_sessions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_warehouse_roles_warehouse_id",
                table: "user_warehouse_roles",
                column: "warehouse_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_employee_code",
                table: "users",
                column: "employee_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_username",
                table: "users",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_warehouses_code",
                table: "warehouses",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "box_states");

            migrationBuilder.DropTable(
                name: "catalog_audit_logs");

            migrationBuilder.DropTable(
                name: "departments");

            migrationBuilder.DropTable(
                name: "import_rows");

            migrationBuilder.DropTable(
                name: "location_occupancy");

            migrationBuilder.DropTable(
                name: "location_product_rules");

            migrationBuilder.DropTable(
                name: "notification_reads");

            migrationBuilder.DropTable(
                name: "product_aliases");

            migrationBuilder.DropTable(
                name: "receipt_number_counters");

            migrationBuilder.DropTable(
                name: "reconciliation_items");

            migrationBuilder.DropTable(
                name: "return_allocations");

            migrationBuilder.DropTable(
                name: "stock_movements");

            migrationBuilder.DropTable(
                name: "sync_operations");

            migrationBuilder.DropTable(
                name: "user_sessions");

            migrationBuilder.DropTable(
                name: "user_warehouse_roles");

            migrationBuilder.DropTable(
                name: "warehouse_change_counters");

            migrationBuilder.DropTable(
                name: "import_batches");

            migrationBuilder.DropTable(
                name: "locations");

            migrationBuilder.DropTable(
                name: "receipt_events");

            migrationBuilder.DropTable(
                name: "reconciliation_runs");

            migrationBuilder.DropTable(
                name: "issue_line_balances");

            migrationBuilder.DropTable(
                name: "boxes");

            migrationBuilder.DropTable(
                name: "shelves");

            migrationBuilder.DropTable(
                name: "receipt_lines");

            migrationBuilder.DropTable(
                name: "batches");

            migrationBuilder.DropTable(
                name: "receipts");

            migrationBuilder.DropTable(
                name: "products");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "warehouses");
        }
    }
}
