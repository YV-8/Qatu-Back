using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qatu_Backend.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOrderCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Orders"
                DROP COLUMN IF EXISTS "Currency";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Orders",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");
        }
    }
}
