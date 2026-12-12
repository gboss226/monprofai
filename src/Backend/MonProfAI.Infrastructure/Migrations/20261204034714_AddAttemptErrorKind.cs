using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonProfAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAttemptErrorKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DifficultyNotionId",
                table: "ExerciseAttempts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ErrorKind",
                table: "ExerciseAttempts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseAttempts_DifficultyNotionId",
                table: "ExerciseAttempts",
                column: "DifficultyNotionId");

            migrationBuilder.AddForeignKey(
                name: "FK_ExerciseAttempts_Notions_DifficultyNotionId",
                table: "ExerciseAttempts",
                column: "DifficultyNotionId",
                principalTable: "Notions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExerciseAttempts_Notions_DifficultyNotionId",
                table: "ExerciseAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExerciseAttempts_DifficultyNotionId",
                table: "ExerciseAttempts");

            migrationBuilder.DropColumn(
                name: "DifficultyNotionId",
                table: "ExerciseAttempts");

            migrationBuilder.DropColumn(
                name: "ErrorKind",
                table: "ExerciseAttempts");
        }
    }
}
