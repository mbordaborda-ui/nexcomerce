using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexComerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BranchScoping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "Receivables",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Receivables_TenantId_BranchId",
                table: "Receivables",
                columns: new[] { "TenantId", "BranchId" });

            // Existing receivables predate branch scoping: attach them to the tenant's
            // main branch (or the oldest one) so branch users keep seeing their history.
            migrationBuilder.Sql("""
                UPDATE "Receivables" r
                SET "BranchId" = b."Id"
                FROM (
                    SELECT DISTINCT ON ("TenantId") "TenantId", "Id"
                    FROM "Branches"
                    ORDER BY "TenantId", "IsMain" DESC, "CreatedAt"
                ) b
                WHERE r."TenantId" = b."TenantId" AND r."BranchId" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Receivables_TenantId_BranchId",
                table: "Receivables");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "Receivables");
        }
    }
}
