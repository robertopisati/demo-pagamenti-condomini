using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CondoPaymentManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NotificationDispatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DispatchedAt",
                table: "notifications",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_DispatchedAt_CreatedAt_Id",
                table: "notifications",
                columns: new[] { "DispatchedAt", "CreatedAt", "Id" },
                filter: "[DispatchedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notifications_DispatchedAt_CreatedAt_Id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "DispatchedAt",
                table: "notifications");
        }
    }
}
