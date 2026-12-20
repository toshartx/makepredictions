using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakePredictions.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPredictionsOpen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PredictionsOpen",
                table: "Tournaments",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PredictionsOpen",
                table: "Tournaments");
        }
    }
}
