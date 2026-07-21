using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EyemekpazariCore.Migrations
{
    /// <inheritdoc />
    public partial class AddLikesAndRating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Deleted",
                table: "paymentMethods");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "OrderItems");

            migrationBuilder.AddColumn<decimal>(
                name: "Latitude",
                table: "Restaurants2",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LikesCount",
                table: "Restaurants2",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "Longitude",
                table: "Restaurants2",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Rating",
                table: "Restaurants2",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Restaurants2");

            migrationBuilder.DropColumn(
                name: "LikesCount",
                table: "Restaurants2");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Restaurants2");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "Restaurants2");

            migrationBuilder.AddColumn<bool>(
                name: "Deleted",
                table: "paymentMethods",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "OrderItems",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
