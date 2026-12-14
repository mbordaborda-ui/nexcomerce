using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexComerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppMenu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MenuEnabled",
                table: "WhatsAppAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "MenuPdfCaption",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true,
                defaultValue: "Este es nuestro menú 📋 ¿Qué te gustaría pedir?");

            migrationBuilder.AddColumn<byte[]>(
                name: "MenuPdfContent",
                table: "WhatsAppAccounts",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MenuPdfFileName",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MenuPdfToken",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MenuPdfUrl",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SendMenuPdf",
                table: "WhatsAppAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "MenuCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MenuCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MenuItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsAvailable = table.Column<bool>(type: "boolean", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Tags = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MenuItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MenuItems_MenuCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "MenuCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MenuCategories_TenantId_Position",
                table: "MenuCategories",
                columns: new[] { "TenantId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_CategoryId",
                table: "MenuItems",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_TenantId_CategoryId",
                table: "MenuItems",
                columns: new[] { "TenantId", "CategoryId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MenuItems");

            migrationBuilder.DropTable(
                name: "MenuCategories");

            migrationBuilder.DropColumn(
                name: "MenuEnabled",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "MenuPdfCaption",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "MenuPdfContent",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "MenuPdfFileName",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "MenuPdfToken",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "MenuPdfUrl",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "SendMenuPdf",
                table: "WhatsAppAccounts");
        }
    }
}
