using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace qatu_Backend.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddSellerProfilesAndRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                table: "SellerRequests",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "SellerRequests",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                table: "SellerProfiles",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "SellerProfiles",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "SellerRequests" AS request
                SET "Title" = COALESCE("Users"."DisplayName", 'Seller'),
                    "PhoneNumber" = COALESCE("Users"."PhoneNumber", '')
                FROM "Users"
                WHERE request."UserId" = "Users"."UserId";

                UPDATE "SellerProfiles" AS seller
                SET "Title" = COALESCE("Users"."DisplayName", 'Seller'),
                    "PhoneNumber" = COALESCE("Users"."PhoneNumber", '')
                FROM "Users"
                WHERE seller."UserId" = "Users"."UserId";
                """);

            foreach (var (table, column, length) in new[]
            {
                ("SellerRequests", "PhoneNumber", 30),
                ("SellerRequests", "Title", 100),
                ("SellerProfiles", "PhoneNumber", 30),
                ("SellerProfiles", "Title", 100)
            })
            {
                migrationBuilder.AlterColumn<string>(
                    name: column,
                    table: table,
                    type: $"character varying({length})",
                    maxLength: length,
                    nullable: false,
                    oldClrType: typeof(string),
                    oldType: $"character varying({length})",
                    oldMaxLength: length,
                    oldNullable: true);
            }

            migrationBuilder.CreateTable(
                name: "SellerRequestSocialNetworks",
                columns: table => new
                {
                    SellerRequestSocialNetworkId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SellerRequestId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerRequestSocialNetworks", x => x.SellerRequestSocialNetworkId);
                    table.CheckConstraint("CK_SellerRequestSocialNetworks_Name", "\"Name\" IN ('Facebook','Instagram','TikTok','X')");
                    table.ForeignKey(
                        name: "FK_SellerRequestSocialNetworks_SellerRequests_SellerRequestId",
                        column: x => x.SellerRequestId,
                        principalTable: "SellerRequests",
                        principalColumn: "SellerRequestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SellerSocialNetworks",
                columns: table => new
                {
                    SellerSocialNetworkId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerSocialNetworks", x => x.SellerSocialNetworkId);
                    table.CheckConstraint("CK_SellerSocialNetworks_Name", "\"Name\" IN ('Facebook','Instagram','TikTok','X')");
                    table.ForeignKey(
                        name: "FK_SellerSocialNetworks_SellerProfiles_SellerId",
                        column: x => x.SellerId,
                        principalTable: "SellerProfiles",
                        principalColumn: "SellerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_SellerRequestSocialNetworks_Request_Name",
                table: "SellerRequestSocialNetworks",
                columns: new[] { "SellerRequestId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SellerSocialNetworks_Seller_Name",
                table: "SellerSocialNetworks",
                columns: new[] { "SellerId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SellerRequestSocialNetworks");

            migrationBuilder.DropTable(
                name: "SellerSocialNetworks");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                table: "SellerRequests");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "SellerRequests");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                table: "SellerProfiles");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "SellerProfiles");
        }
    }
}
