using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AddTwoFactorAuth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SecurityEvents_EventType",
                table: "SecurityEvents");

            migrationBuilder.AddColumn<bool>(
                name: "TwoFactorEnabled",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "TwoFactorCodes",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Login");

            migrationBuilder.AddColumn<string>(
                name: "Target",
                table: "TwoFactorCodes",
                type: "TEXT",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TwoFactorCodes_Purpose",
                table: "TwoFactorCodes",
                sql: "\"Purpose\" IN ('Login', 'EnableTwoFactor', 'DisableTwoFactor', 'ChangePassword', 'ChangeEmail', 'ConfirmNewEmail')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SecurityEvents_EventType",
                table: "SecurityEvents",
                sql: "\"EventType\" IN ('LOGIN_OK', 'LOGIN_FAILED', '2FA_OK', '2FA_FAILED', '2FA_CODE_SENT', '2FA_ENABLED', '2FA_DISABLED', 'LOGOUT', 'PASSWORD_CHANGED', 'EMAIL_CHANGED', 'TOKEN_REFRESHED', 'TOKEN_REUSE')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TwoFactorCodes_Purpose",
                table: "TwoFactorCodes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SecurityEvents_EventType",
                table: "SecurityEvents");

            migrationBuilder.DropColumn(
                name: "TwoFactorEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "TwoFactorCodes");

            migrationBuilder.DropColumn(
                name: "Target",
                table: "TwoFactorCodes");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SecurityEvents_EventType",
                table: "SecurityEvents",
                sql: "\"EventType\" IN ('LOGIN_OK', 'LOGIN_FAILED', '2FA_OK', '2FA_FAILED', '2FA_CODE_SENT', 'LOGOUT', 'PASSWORD_CHANGED', 'TOKEN_REFRESHED', 'TOKEN_REUSE')");
        }
    }
}
