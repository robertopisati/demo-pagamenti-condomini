using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CondoPaymentManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NotificationReadStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReadAt",
                table: "notifications",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_UserId_ReadAt",
                table: "notifications",
                columns: new[] { "UserId", "ReadAt" },
                filter: "[ReadAt] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_notifications_ReadAt",
                table: "notifications",
                sql: "DATEPART(TZOFFSET, [ReadAt]) = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notifications_UserId_ReadAt",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_notifications_ReadAt",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "ReadAt",
                table: "notifications");
        }
    }
}
