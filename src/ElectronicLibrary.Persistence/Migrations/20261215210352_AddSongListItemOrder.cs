using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicLibrary.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSongListItemOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_SongListItems",
                table: "SongListItems");

            migrationBuilder.AddColumn<Guid>(
                name: "Id",
                table: "SongListItems",
                type: "uniqueidentifier",
                nullable: false,
                // A different id for every existing row, since the column becomes the primary key.
                defaultValueSql: "NEWID()");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreateDate",
                table: "SongListItems",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "CreateEmail",
                table: "SongListItems",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "SongListItems",
                type: "bit",
                nullable: false,
                // Existing rows are songs that are on their lists now.
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LMDate",
                table: "SongListItems",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "LMEmail",
                table: "SongListItems",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Order",
                table: "SongListItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Lists were shown in the order the songs were added; keep that order as the starting point.
            migrationBuilder.Sql("""
                UPDATE item
                SET [Order] = item.Position, CreateDate = item.AddedAt, LMDate = item.AddedAt
                FROM (
                    SELECT [Order], CreateDate, LMDate, AddedAt,
                        ROW_NUMBER() OVER (PARTITION BY SongListId ORDER BY AddedAt, AssetId) - 1 AS Position
                    FROM SongListItems
                ) AS item;
                """);

            migrationBuilder.AddPrimaryKey(
                name: "PK_SongListItems",
                table: "SongListItems",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_SongListItems_SongListId_AssetId",
                table: "SongListItems",
                columns: new[] { "SongListId", "AssetId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_SongListItems",
                table: "SongListItems");

            migrationBuilder.DropIndex(
                name: "IX_SongListItems_SongListId_AssetId",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "Id",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "CreateDate",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "CreateEmail",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "LMDate",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "LMEmail",
                table: "SongListItems");

            migrationBuilder.DropColumn(
                name: "Order",
                table: "SongListItems");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SongListItems",
                table: "SongListItems",
                columns: new[] { "SongListId", "AssetId" });
        }
    }
}
