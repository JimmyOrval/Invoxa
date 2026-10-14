using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFieldCorrectionAndAuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "corrected_at",
                table: "extracted_field_review",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "corrected_by_user_id",
                table: "extracted_field_review",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "corrected_value",
                table: "extracted_field_review",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_extracted_field_review_corrected_by_user_id",
                table: "extracted_field_review",
                column: "corrected_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_extracted_field_review_app_user_corrected_by_user_id",
                table: "extracted_field_review",
                column: "corrected_by_user_id",
                principalTable: "app_user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_extracted_field_review_app_user_corrected_by_user_id",
                table: "extracted_field_review");

            migrationBuilder.DropIndex(
                name: "ix_extracted_field_review_corrected_by_user_id",
                table: "extracted_field_review");

            migrationBuilder.DropColumn(
                name: "corrected_at",
                table: "extracted_field_review");

            migrationBuilder.DropColumn(
                name: "corrected_by_user_id",
                table: "extracted_field_review");

            migrationBuilder.DropColumn(
                name: "corrected_value",
                table: "extracted_field_review");
        }
    }
}
