using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace qatu_Backend.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddRatingsConstraintsAndSellerReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ProductRatings_User_Product",
                table: "ProductRatings");

            migrationBuilder.AddColumn<int>(
                name: "OrderItemId",
                table: "ProductRatings",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SellerReviews",
                columns: table => new
                {
                    SellerReviewId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerReviews", x => x.SellerReviewId);
                    table.CheckConstraint("CK_SellerReviews_Rating", "\"Rating\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_SellerReviews_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "OrderId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SellerReviews_SellerProfiles_SellerId",
                        column: x => x.SellerId,
                        principalTable: "SellerProfiles",
                        principalColumn: "SellerId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SellerReviews_Users_BuyerId",
                        column: x => x.BuyerId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductRatings_User_Product",
                table: "ProductRatings",
                columns: new[] { "UserId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "UX_ProductRatings_OrderItem",
                table: "ProductRatings",
                column: "OrderItemId",
                unique: true,
                filter: "\"OrderItemId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SellerReviews_BuyerId",
                table: "SellerReviews",
                column: "BuyerId");

            migrationBuilder.CreateIndex(
                name: "IX_SellerReviews_SellerId",
                table: "SellerReviews",
                column: "SellerId");

            migrationBuilder.CreateIndex(
                name: "UX_SellerReviews_Order_Seller",
                table: "SellerReviews",
                columns: new[] { "OrderId", "SellerId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductRatings_OrderItems_OrderItemId",
                table: "ProductRatings",
                column: "OrderItemId",
                principalTable: "OrderItems",
                principalColumn: "OrderItemId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductRatings_OrderItems_OrderItemId",
                table: "ProductRatings");

            migrationBuilder.DropTable(
                name: "SellerReviews");

            migrationBuilder.DropIndex(
                name: "IX_ProductRatings_User_Product",
                table: "ProductRatings");

            migrationBuilder.DropIndex(
                name: "UX_ProductRatings_OrderItem",
                table: "ProductRatings");

            migrationBuilder.DropColumn(
                name: "OrderItemId",
                table: "ProductRatings");

            migrationBuilder.CreateIndex(
                name: "UX_ProductRatings_User_Product",
                table: "ProductRatings",
                columns: new[] { "UserId", "ProductId" },
                unique: true);
        }
    }
}
