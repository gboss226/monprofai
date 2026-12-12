using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonProfAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLevelChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LevelChecks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubjectCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ChapterId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LevelChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LevelChecks_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LevelCheckQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LevelCheckId = table.Column<Guid>(type: "uuid", nullable: false),
                    NotionId = table.Column<Guid>(type: "uuid", nullable: false),
                    NotionOrder = table.Column<int>(type: "integer", nullable: false),
                    Difficulty = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Question = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ChoicesJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ChoiceErrorsJson = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CorrectIndex = table.Column<int>(type: "integer", nullable: true),
                    ExpectedAnswer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Explanation = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    AskedOrder = table.Column<int>(type: "integer", nullable: true),
                    Answer = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AnswerIndex = table.Column<int>(type: "integer", nullable: true),
                    Correct = table.Column<bool>(type: "boolean", nullable: true),
                    ErrorType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Feedback = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LevelCheckQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LevelCheckQuestions_LevelChecks_LevelCheckId",
                        column: x => x.LevelCheckId,
                        principalTable: "LevelChecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LevelCheckQuestions_Notions_NotionId",
                        column: x => x.NotionId,
                        principalTable: "Notions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LevelCheckQuestions_LevelCheckId",
                table: "LevelCheckQuestions",
                column: "LevelCheckId");

            migrationBuilder.CreateIndex(
                name: "IX_LevelCheckQuestions_NotionId",
                table: "LevelCheckQuestions",
                column: "NotionId");

            migrationBuilder.CreateIndex(
                name: "IX_LevelChecks_UserId_CreatedAt",
                table: "LevelChecks",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LevelCheckQuestions");

            migrationBuilder.DropTable(
                name: "LevelChecks");
        }
    }
}
