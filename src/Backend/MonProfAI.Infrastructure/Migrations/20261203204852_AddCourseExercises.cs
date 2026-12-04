using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonProfAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseExercises : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ConversationId",
                table: "Exercises",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Exercises_ConversationId",
                table: "Exercises",
                column: "ConversationId");

            migrationBuilder.AddForeignKey(
                name: "FK_Exercises_Conversations_ConversationId",
                table: "Exercises",
                column: "ConversationId",
                principalTable: "Conversations",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Exercises_Conversations_ConversationId",
                table: "Exercises");

            migrationBuilder.DropIndex(
                name: "IX_Exercises_ConversationId",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "ConversationId",
                table: "Exercises");
        }
    }
}
