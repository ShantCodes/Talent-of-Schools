using Krtakan.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Krtakan.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261231120000_MoveGradeToEventParticipantAndAddMusicSheet")]
public partial class MoveGradeToEventParticipantAndAddMusicSheet : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Grade",
            table: "EventParticipants",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MusicSheetId",
            table: "EventParticipants",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventParticipants_MusicSheetId",
            table: "EventParticipants",
            column: "MusicSheetId");

        migrationBuilder.AddForeignKey(
            name: "FK_EventParticipants_Media_MusicSheetId",
            table: "EventParticipants",
            column: "MusicSheetId",
            principalTable: "Media",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.DropColumn(
            name: "Grade",
            table: "Users");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Grade",
            table: "Users",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.DropForeignKey(
            name: "FK_EventParticipants_Media_MusicSheetId",
            table: "EventParticipants");

        migrationBuilder.DropIndex(
            name: "IX_EventParticipants_MusicSheetId",
            table: "EventParticipants");

        migrationBuilder.DropColumn(
            name: "Grade",
            table: "EventParticipants");

        migrationBuilder.DropColumn(
            name: "MusicSheetId",
            table: "EventParticipants");
    }
}
