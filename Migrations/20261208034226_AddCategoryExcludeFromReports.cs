using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dompet.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoryExcludeFromReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ExcludeFromReports",
                table: "Categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExcludeFromReports",
                table: "Categories");
        }
    }
}
