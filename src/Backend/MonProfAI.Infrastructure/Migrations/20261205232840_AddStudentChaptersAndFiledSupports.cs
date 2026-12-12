using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonProfAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentChaptersAndFiledSupports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ChapterId",
                table: "CourseDocuments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StudentChapterId",
                table: "CourseDocuments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StudentChapterId",
                table: "Conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SupportAsked",
                table: "Conversations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SupportChapterId",
                table: "Conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StudentChapters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentChapters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentChapters_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CourseDocuments_ChapterId",
                table: "CourseDocuments",
                column: "ChapterId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseDocuments_StudentChapterId",
                table: "CourseDocuments",
                column: "StudentChapterId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseDocuments_UserId_ChapterId",
                table: "CourseDocuments",
                columns: new[] { "UserId", "ChapterId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentChapters_UserId",
                table: "StudentChapters",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CourseDocuments_Chapters_ChapterId",
                table: "CourseDocuments",
                column: "ChapterId",
                principalTable: "Chapters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CourseDocuments_StudentChapters_StudentChapterId",
                table: "CourseDocuments",
                column: "StudentChapterId",
                principalTable: "StudentChapters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourseDocuments_Chapters_ChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropForeignKey(
                name: "FK_CourseDocuments_StudentChapters_StudentChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropTable(
                name: "StudentChapters");

            migrationBuilder.DropIndex(
                name: "IX_CourseDocuments_ChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropIndex(
                name: "IX_CourseDocuments_StudentChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropIndex(
                name: "IX_CourseDocuments_UserId_ChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropColumn(
                name: "ChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropColumn(
                name: "StudentChapterId",
                table: "CourseDocuments");

            migrationBuilder.DropColumn(
                name: "StudentChapterId",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "SupportAsked",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "SupportChapterId",
                table: "Conversations");
        }
    }
}
