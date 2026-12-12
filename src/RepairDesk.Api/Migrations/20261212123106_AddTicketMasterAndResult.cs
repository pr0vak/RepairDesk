using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RepairDesk.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketMasterAndResult : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MasterId",
                table: "Tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Result",
                table: "Tickets",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_MasterId",
                table: "Tickets",
                column: "MasterId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Users_MasterId",
                table: "Tickets",
                column: "MasterId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Users_MasterId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_MasterId",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "MasterId",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "Result",
                table: "Tickets");
        }
    }
}
