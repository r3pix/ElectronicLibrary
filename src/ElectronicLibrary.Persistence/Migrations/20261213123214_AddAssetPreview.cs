using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicLibrary.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetPreview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PreviewBlobName",
                table: "Assets",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RenderVersion",
                table: "Assets",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PreviewBlobName",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "RenderVersion",
                table: "Assets");
        }
    }
}
