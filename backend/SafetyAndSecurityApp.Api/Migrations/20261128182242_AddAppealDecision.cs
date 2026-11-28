using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SafetyAndSecurityApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAppealDecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AppealDecidedAt",
                table: "ParkingViolations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AppealDecision",
                table: "ParkingViolations",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AppealDecidedAt",
                table: "ParkingViolations");

            migrationBuilder.DropColumn(
                name: "AppealDecision",
                table: "ParkingViolations");
        }
    }
}
