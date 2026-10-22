using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReconciliationTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_document_vendor_id",
                table: "document");

            migrationBuilder.CreateTable(
                name: "link_decision",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    upstream_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    downstream_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    decided_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_link_decision", x => x.id);
                    table.ForeignKey(
                        name: "fk_link_decision_app_user_decided_by_user_id",
                        column: x => x.decided_by_user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_link_decision_document_downstream_document_id",
                        column: x => x.downstream_document_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_link_decision_document_upstream_document_id",
                        column: x => x.upstream_document_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_case",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_voucher_id = table.Column<Guid>(type: "uuid", nullable: true),
                    bank_statement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconciliation_case", x => x.id);
                    table.ForeignKey(
                        name: "fk_reconciliation_case_document_bank_statement_id",
                        column: x => x.bank_statement_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reconciliation_case_document_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reconciliation_case_document_payment_voucher_id",
                        column: x => x.payment_voucher_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reconciliation_case_document_purchase_order_id",
                        column: x => x.purchase_order_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "discrepancy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    link = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    related_document_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    resolution_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    resolved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_discrepancy", x => x.id);
                    table.ForeignKey(
                        name: "fk_discrepancy_app_user_resolved_by_user_id",
                        column: x => x.resolved_by_user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_discrepancy_documents_document_id",
                        column: x => x.document_id,
                        principalTable: "document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_discrepancy_reconciliation_case_case_id",
                        column: x => x.case_id,
                        principalTable: "reconciliation_case",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_document_status",
                table: "document",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_document_vendor_id_type",
                table: "document",
                columns: new[] { "vendor_id", "type" });

            migrationBuilder.CreateIndex(
                name: "ix_discrepancy_case_id",
                table: "discrepancy",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_discrepancy_document_id",
                table: "discrepancy",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ix_discrepancy_fingerprint",
                table: "discrepancy",
                column: "fingerprint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_discrepancy_resolved_by_user_id",
                table: "discrepancy",
                column: "resolved_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_link_decision_decided_by_user_id",
                table: "link_decision",
                column: "decided_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_link_decision_downstream_document_id",
                table: "link_decision",
                column: "downstream_document_id");

            migrationBuilder.CreateIndex(
                name: "ix_link_decision_upstream_document_id_downstream_document_id",
                table: "link_decision",
                columns: new[] { "upstream_document_id", "downstream_document_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_case_bank_statement_id",
                table: "reconciliation_case",
                column: "bank_statement_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_case_invoice_id",
                table: "reconciliation_case",
                column: "invoice_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_case_payment_voucher_id",
                table: "reconciliation_case",
                column: "payment_voucher_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_case_purchase_order_id",
                table: "reconciliation_case",
                column: "purchase_order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_case_status",
                table: "reconciliation_case",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "discrepancy");

            migrationBuilder.DropTable(
                name: "link_decision");

            migrationBuilder.DropTable(
                name: "reconciliation_case");

            migrationBuilder.DropIndex(
                name: "ix_document_status",
                table: "document");

            migrationBuilder.DropIndex(
                name: "ix_document_vendor_id_type",
                table: "document");

            migrationBuilder.CreateIndex(
                name: "ix_document_vendor_id",
                table: "document",
                column: "vendor_id");
        }
    }
}
