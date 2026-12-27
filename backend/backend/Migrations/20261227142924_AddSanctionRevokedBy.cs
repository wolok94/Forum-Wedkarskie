using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AddSanctionRevokedBy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RevokedById",
                table: "UserSanctions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSanctions_RevokedById",
                table: "UserSanctions",
                column: "RevokedById");

            migrationBuilder.AddForeignKey(
                name: "FK_UserSanctions_Users_RevokedById",
                table: "UserSanctions",
                column: "RevokedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UserSanctions_Users_RevokedById",
                table: "UserSanctions");

            migrationBuilder.DropIndex(
                name: "IX_UserSanctions_RevokedById",
                table: "UserSanctions");

            migrationBuilder.DropColumn(
                name: "RevokedById",
                table: "UserSanctions");
        }
    }
}
