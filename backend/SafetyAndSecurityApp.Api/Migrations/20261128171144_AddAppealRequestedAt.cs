using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SafetyAndSecurityApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAppealRequestedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AppealRequestedAt",
                table: "ParkingViolations",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AppealRequestedAt",
                table: "ParkingViolations");
        }
    }
}
