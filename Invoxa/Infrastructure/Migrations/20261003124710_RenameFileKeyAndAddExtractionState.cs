using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameFileKeyAndAddExtractionState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_line_item_document_document_id",
                table: "line_item");

            migrationBuilder.RenameColumn(
                name: "file_url",
                table: "document",
                newName: "file_key");

            migrationBuilder.AddColumn<string>(
                name: "extraction_error",
                table: "document",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "extraction_status",
                table: "document",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "document",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_line_item_documents_document_id",
                table: "line_item",
                column: "document_id",
                principalTable: "document",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_line_item_documents_document_id",
                table: "line_item");

            migrationBuilder.DropColumn(
                name: "extraction_error",
                table: "document");

            migrationBuilder.DropColumn(
                name: "extraction_status",
                table: "document");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "document");

            migrationBuilder.RenameColumn(
                name: "file_key",
                table: "document",
                newName: "file_url");

            migrationBuilder.AddForeignKey(
                name: "fk_line_item_document_document_id",
                table: "line_item",
                column: "document_id",
                principalTable: "document",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
