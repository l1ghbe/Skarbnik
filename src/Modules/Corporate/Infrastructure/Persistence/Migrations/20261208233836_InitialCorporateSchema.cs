using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skarbnik.Corporate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCorporateSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "corporate");

            migrationBuilder.CreateTable(
                name: "bank_balances",
                schema: "corporate",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    balance_minor = table.Column<long>(type: "bigint", nullable: false),
                    as_of = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_balances", x => x.id);
                    table.CheckConstraint("ck_bank_balances_currency", "currency IN ('PLN', 'EUR', 'USD')");
                });

            migrationBuilder.CreateTable(
                name: "counterparties",
                schema: "corporate",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_counterparties", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "recurring_outflows",
                schema: "corporate",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    amount_minor = table.Column<long>(type: "bigint", nullable: false),
                    day_of_month = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recurring_outflows", x => x.id);
                    table.CheckConstraint("ck_recurring_outflows_amount_positive", "amount_minor > 0");
                    table.CheckConstraint("ck_recurring_outflows_currency", "currency IN ('PLN', 'EUR', 'USD')");
                    table.CheckConstraint("ck_recurring_outflows_day", "day_of_month BETWEEN 1 AND 28");
                });

            migrationBuilder.CreateTable(
                name: "invoices",
                schema: "corporate",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    counterparty_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    direction = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    amount_minor = table.Column<long>(type: "bigint", nullable: false),
                    issue_date = table.Column<DateOnly>(type: "date", nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    paid_date = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoices", x => x.id);
                    table.CheckConstraint("ck_invoices_amount_positive", "amount_minor > 0");
                    table.CheckConstraint("ck_invoices_currency", "currency IN ('PLN', 'EUR', 'USD')");
                    table.CheckConstraint("ck_invoices_due_after_issue", "due_date >= issue_date");
                    table.CheckConstraint("ck_invoices_paid_date_matches_status", "(status = 'Paid') = (paid_date IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_invoices_counterparties_counterparty_id",
                        column: x => x.counterparty_id,
                        principalSchema: "corporate",
                        principalTable: "counterparties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bank_balances_tenant_id_account_id_as_of",
                schema: "corporate",
                table: "bank_balances",
                columns: new[] { "tenant_id", "account_id", "as_of" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_counterparties_tenant_id_name",
                schema: "corporate",
                table: "counterparties",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoices_counterparty_id",
                schema: "corporate",
                table: "invoices",
                column: "counterparty_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_tenant_id_counterparty_id_number",
                schema: "corporate",
                table: "invoices",
                columns: new[] { "tenant_id", "counterparty_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoices_tenant_id_status_due_date",
                schema: "corporate",
                table: "invoices",
                columns: new[] { "tenant_id", "status", "due_date" });

            migrationBuilder.CreateIndex(
                name: "ix_recurring_outflows_tenant_id_name",
                schema: "corporate",
                table: "recurring_outflows",
                columns: new[] { "tenant_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bank_balances",
                schema: "corporate");

            migrationBuilder.DropTable(
                name: "invoices",
                schema: "corporate");

            migrationBuilder.DropTable(
                name: "recurring_outflows",
                schema: "corporate");

            migrationBuilder.DropTable(
                name: "counterparties",
                schema: "corporate");
        }
    }
}
