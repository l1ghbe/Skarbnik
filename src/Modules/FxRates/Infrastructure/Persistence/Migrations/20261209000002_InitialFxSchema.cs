using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skarbnik.FxRates.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialFxSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "fx");

            migrationBuilder.CreateTable(
                name: "fx_rates",
                schema: "fx",
                columns: table => new
                {
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    effective_date = table.Column<DateOnly>(type: "date", nullable: false),
                    mid_rate = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    table_no = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ingested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fx_rates", x => new { x.currency, x.effective_date });
                    table.CheckConstraint("ck_fx_rates_currency", "currency IN ('EUR', 'USD')");
                    table.CheckConstraint("ck_fx_rates_mid_rate_positive", "mid_rate > 0");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fx_rates",
                schema: "fx");
        }
    }
}
