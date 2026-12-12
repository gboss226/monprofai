using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonProfAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCoursePlanDueDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DueDate",
                table: "CoursePlans",
                type: "date",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CoursePlans_UserId_DueDate",
                table: "CoursePlans",
                columns: new[] { "UserId", "DueDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CoursePlans_UserId_DueDate",
                table: "CoursePlans");

            migrationBuilder.DropColumn(
                name: "DueDate",
                table: "CoursePlans");
        }
    }
}
