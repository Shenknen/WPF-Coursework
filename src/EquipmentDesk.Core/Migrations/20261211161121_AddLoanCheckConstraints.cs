using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EquipmentDesk.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddLoanCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Loans_DueAfterIssued",
                table: "Loans",
                sql: "DueAtUtc > IssuedAtUtc");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Loans_ReturnedNotBeforeIssued",
                table: "Loans",
                sql: "ReturnedAtUtc IS NULL OR ReturnedAtUtc >= IssuedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Loans_DueAfterIssued",
                table: "Loans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Loans_ReturnedNotBeforeIssued",
                table: "Loans");
        }
    }
}
