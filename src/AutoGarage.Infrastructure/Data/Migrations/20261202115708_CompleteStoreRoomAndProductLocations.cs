using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class CompleteStoreRoomAndProductLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "LocationNotes",
                table: "StoreRoomLocations",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "StoreRoomLocations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "StoreRoomLocations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "UQ_StoreRooms_RoomName",
                table: "StoreRooms",
                column: "RoomName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ProductLocations_Primary",
                table: "ProductLocations",
                column: "ProductId",
                unique: true,
                filter: "[IsPrimary] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_StoreRooms_RoomName",
                table: "StoreRooms");

            migrationBuilder.DropIndex(
                name: "UQ_ProductLocations_Primary",
                table: "ProductLocations");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "StoreRoomLocations");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "StoreRoomLocations");

            migrationBuilder.AlterColumn<string>(
                name: "LocationNotes",
                table: "StoreRoomLocations",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);
        }
    }
}
