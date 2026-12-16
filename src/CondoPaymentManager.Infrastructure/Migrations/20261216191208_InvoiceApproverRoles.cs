using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CondoPaymentManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceApproverRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notifications_UserId_PaymentEventId",
                table: "notifications");

            migrationBuilder.AlterColumn<Guid>(
                name: "PaymentEventId",
                table: "notifications",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceId",
                table: "notifications",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "users",
                columns: new[] { "Id", "DisplayName" },
                values: new object[] { new Guid("10000000-0000-0000-0000-000000000002"), "Approvatore fatture" });

            migrationBuilder.CreateIndex(
                name: "IX_notifications_InvoiceId",
                table: "notifications",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_UserId_InvoiceId",
                table: "notifications",
                columns: new[] { "UserId", "InvoiceId" },
                unique: true,
                filter: "[InvoiceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_UserId_PaymentEventId",
                table: "notifications",
                columns: new[] { "UserId", "PaymentEventId" },
                unique: true,
                filter: "[PaymentEventId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_notifications_Source",
                table: "notifications",
                sql: "([InvoiceId] IS NULL AND [PaymentEventId] IS NOT NULL) OR ([InvoiceId] IS NOT NULL AND [PaymentEventId] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.AddForeignKey(
                name: "FK_notifications_invoices_InvoiceId",
                table: "notifications",
                column: "InvoiceId",
                principalTable: "invoices",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_notifications_invoices_InvoiceId",
                table: "notifications");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropIndex(
                name: "IX_notifications_InvoiceId",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "IX_notifications_UserId_InvoiceId",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "IX_notifications_UserId_PaymentEventId",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_notifications_Source",
                table: "notifications");

            migrationBuilder.DeleteData(
                table: "users",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000002"));

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "notifications");

            migrationBuilder.AlterColumn<Guid>(
                name: "PaymentEventId",
                table: "notifications",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_UserId_PaymentEventId",
                table: "notifications",
                columns: new[] { "UserId", "PaymentEventId" },
                unique: true);
        }
    }
}
