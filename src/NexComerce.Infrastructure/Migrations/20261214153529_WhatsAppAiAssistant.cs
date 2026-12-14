using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexComerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppAiAssistant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastInboundAt",
                table: "WhatsAppContacts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OptOutReason",
                table: "WhatsAppContacts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OptedOutAt",
                table: "WhatsAppContacts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiApiKey",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiBaseUrl",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AiFallbackToHuman",
                table: "WhatsAppAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "AiLanguage",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true,
                defaultValue: "es");

            migrationBuilder.AddColumn<int>(
                name: "AiMaxTokens",
                table: "WhatsAppAccounts",
                type: "integer",
                nullable: false,
                defaultValue: 350);

            migrationBuilder.AddColumn<string>(
                name: "AiProvider",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true,
                defaultValue: "openai");

            migrationBuilder.AddColumn<decimal>(
                name: "AiTemperature",
                table: "WhatsAppAccounts",
                type: "numeric",
                nullable: false,
                defaultValue: 0.3m);

            migrationBuilder.AddColumn<string>(
                name: "AiTone",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AutomatedRepliesPerHour",
                table: "WhatsAppAccounts",
                type: "integer",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<string>(
                name: "HandoffKeywords",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: false,
                defaultValue: "asesor,humano,persona real,agente,vendedor,hablar con alguien,atencion al cliente");

            migrationBuilder.AddColumn<string>(
                name: "OptOutKeywords",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: false,
                defaultValue: "baja,stop,no molestar,cancelar,no escribir,no gracias");

            migrationBuilder.AddColumn<string>(
                name: "OptOutMessage",
                table: "WhatsAppAccounts",
                type: "text",
                nullable: false,
                defaultValue: "Listo, no enviaremos más mensajes automáticos. Si necesitas algo, escríbenos y con gusto te ayudamos. 💜");

            migrationBuilder.AddColumn<bool>(
                name: "Respect24HourWindow",
                table: "WhatsAppAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "Messages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StatusUpdatedAt",
                table: "Messages",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastInboundAt",
                table: "WhatsAppContacts");

            migrationBuilder.DropColumn(
                name: "OptOutReason",
                table: "WhatsAppContacts");

            migrationBuilder.DropColumn(
                name: "OptedOutAt",
                table: "WhatsAppContacts");

            migrationBuilder.DropColumn(
                name: "AiApiKey",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiBaseUrl",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiFallbackToHuman",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiLanguage",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiMaxTokens",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiProvider",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiTemperature",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AiTone",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "AutomatedRepliesPerHour",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "HandoffKeywords",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "OptOutKeywords",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "OptOutMessage",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "Respect24HourWindow",
                table: "WhatsAppAccounts");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "StatusUpdatedAt",
                table: "Messages");
        }
    }
}
