using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CondoPaymentManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialDataLayer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "suppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ExternalCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_suppliers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "condos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_condos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_condos_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "invoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CondoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invoices", x => x.Id);
                    table.CheckConstraint("CK_invoices_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_invoices_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_invoices_condos_CondoId",
                        column: x => x.CondoId,
                        principalTable: "condos",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_invoices_suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "suppliers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payments", x => x.Id);
                    table.CheckConstraint("CK_payments_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_payments_Currency", "[Currency] COLLATE Latin1_General_100_BIN2 = 'EUR'");
                    table.CheckConstraint("CK_payments_ScheduledAt", "DATEPART(TZOFFSET, [ScheduledAt]) = 0");
                    table.CheckConstraint("CK_payments_Status", "[Status] IN (1, 2, 3, 4, 5)");
                    table.CheckConstraint("CK_payments_UpdatedAt", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_payments_invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "invoices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "jobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AvailableAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClaimToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_jobs", x => x.Id);
                    table.CheckConstraint("CK_jobs_Attempts", "[Attempts] >= 0");
                    table.CheckConstraint("CK_jobs_AvailableAt", "DATEPART(TZOFFSET, [AvailableAt]) = 0");
                    table.CheckConstraint("CK_jobs_Kind", "[Kind] IN (1, 2)");
                    table.CheckConstraint("CK_jobs_LeaseUntil", "DATEPART(TZOFFSET, [LeaseUntil]) = 0");
                    table.CheckConstraint("CK_jobs_Status", "[Status] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_jobs_payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "payments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "mock_transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Outcome = table.Column<int>(type: "int", nullable: false),
                    ProviderReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mock_transactions", x => x.Id);
                    table.CheckConstraint("CK_mock_transactions_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_mock_transactions_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_mock_transactions_Outcome", "[Outcome] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_mock_transactions_payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "payments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "payment_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousStatus = table.Column<int>(type: "int", nullable: true),
                    NewStatus = table.Column<int>(type: "int", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_events", x => x.Id);
                    table.CheckConstraint("CK_payment_events_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_payment_events_NewStatus", "[NewStatus] IN (1, 2, 3, 4, 5)");
                    table.CheckConstraint("CK_payment_events_PreviousStatus", "[PreviousStatus] IN (1, 2, 3, 4, 5)");
                    table.ForeignKey(
                        name: "FK_payment_events_payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "payments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.Id);
                    table.CheckConstraint("CK_notifications_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_notifications_payment_events_PaymentEventId",
                        column: x => x.PaymentEventId,
                        principalTable: "payment_events",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_notifications_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.InsertData(
                table: "suppliers",
                columns: new[] { "Id", "ExternalCode", "Name" },
                values: new object[,]
                {
                    { new Guid("30000000-0000-0000-0000-000000000001"), "DEMO-PUL", "Servizi di pulizia demo" },
                    { new Guid("30000000-0000-0000-0000-000000000002"), "DEMO-MAN", "Manutenzione impianti demo" }
                });

            migrationBuilder.InsertData(
                table: "users",
                columns: new[] { "Id", "DisplayName" },
                values: new object[] { new Guid("10000000-0000-0000-0000-000000000001"), "Amministratore demo" });

            migrationBuilder.InsertData(
                table: "condos",
                columns: new[] { "Id", "Name", "UserId" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-0000-0000-000000000001"), "Condominio Verdi", new Guid("10000000-0000-0000-0000-000000000001") },
                    { new Guid("20000000-0000-0000-0000-000000000002"), "Condominio Manzoni", new Guid("10000000-0000-0000-0000-000000000001") }
                });

            migrationBuilder.InsertData(
                table: "invoices",
                columns: new[] { "Id", "Amount", "CondoId", "CreatedAt", "DueDate", "InvoiceNumber", "SupplierId" },
                values: new object[,]
                {
                    { new Guid("40000000-0000-0000-0000-000000000001"), 450.00m, new Guid("20000000-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 12, 1, 8, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 1), "DEMO-001", new Guid("30000000-0000-0000-0000-000000000001") },
                    { new Guid("40000000-0000-0000-0000-000000000002"), 725.50m, new Guid("20000000-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 12, 1, 8, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2030, 1, 15), "DEMO-002", new Guid("30000000-0000-0000-0000-000000000002") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_condos_UserId",
                table: "condos",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_CondoId_SupplierId_InvoiceNumber",
                table: "invoices",
                columns: new[] { "CondoId", "SupplierId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invoices_DueDate",
                table: "invoices",
                column: "DueDate");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_SupplierId",
                table: "invoices",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_jobs_PaymentId_Kind",
                table: "jobs",
                columns: new[] { "PaymentId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_jobs_Status_AvailableAt",
                table: "jobs",
                columns: new[] { "Status", "AvailableAt" });

            migrationBuilder.CreateIndex(
                name: "IX_jobs_Status_LeaseUntil",
                table: "jobs",
                columns: new[] { "Status", "LeaseUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_mock_transactions_IdempotencyKey",
                table: "mock_transactions",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_mock_transactions_PaymentId",
                table: "mock_transactions",
                column: "PaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_mock_transactions_ProviderReference",
                table: "mock_transactions",
                column: "ProviderReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_PaymentEventId",
                table: "notifications",
                column: "PaymentEventId");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_UserId_PaymentEventId",
                table: "notifications",
                columns: new[] { "UserId", "PaymentEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_events_PaymentId_CreatedAt",
                table: "payment_events",
                columns: new[] { "PaymentId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_payments_IdempotencyKey",
                table: "payments",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payments_InvoiceId",
                table: "payments",
                column: "InvoiceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_suppliers_ExternalCode",
                table: "suppliers",
                column: "ExternalCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "jobs");

            migrationBuilder.DropTable(
                name: "mock_transactions");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "payment_events");

            migrationBuilder.DropTable(
                name: "payments");

            migrationBuilder.DropTable(
                name: "invoices");

            migrationBuilder.DropTable(
                name: "condos");

            migrationBuilder.DropTable(
                name: "suppliers");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
