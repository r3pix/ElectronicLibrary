using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicLibrary.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleDriveSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Assets_BlobName",
                table: "Assets");

            migrationBuilder.AlterColumn<string>(
                name: "BlobName",
                table: "Assets",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1024)",
                oldMaxLength: 1024);

            migrationBuilder.AddColumn<string>(
                name: "ExternalChecksum",
                table: "Assets",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                table: "Assets",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalUrl",
                table: "Assets",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Folder",
                table: "Assets",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "Assets",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Assets_BlobName",
                table: "Assets",
                column: "BlobName",
                unique: true,
                filter: "[BlobName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Assets_ExternalId",
                table: "Assets",
                column: "ExternalId",
                unique: true,
                filter: "[ExternalId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Assets_BlobName",
                table: "Assets");

            migrationBuilder.DropIndex(
                name: "IX_Assets_ExternalId",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "ExternalChecksum",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "ExternalUrl",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "Folder",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Assets");

            migrationBuilder.AlterColumn<string>(
                name: "BlobName",
                table: "Assets",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(1024)",
                oldMaxLength: 1024,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assets_BlobName",
                table: "Assets",
                column: "BlobName",
                unique: true);
        }
    }
}
