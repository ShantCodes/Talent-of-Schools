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
        // SQLite cannot add a foreign key to an existing table. Rebuild the
        // table while preserving every existing participant and relationship.
        migrationBuilder.Sql(
            """
            PRAGMA defer_foreign_keys = ON;

            CREATE TABLE "ef_temp_EventParticipants" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_EventParticipants" PRIMARY KEY AUTOINCREMENT,
                "UserId" INTEGER NOT NULL,
                "EventId" INTEGER NOT NULL,
                "DocumentId" INTEGER NULL,
                "Title" TEXT NULL,
                "Author" TEXT NULL,
                "Grade" INTEGER NULL,
                "MusicSheetId" INTEGER NULL,
                CONSTRAINT "FK_EventParticipants_Events_EventId"
                    FOREIGN KEY ("EventId") REFERENCES "Events" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_EventParticipants_Media_DocumentId"
                    FOREIGN KEY ("DocumentId") REFERENCES "Media" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_EventParticipants_Media_MusicSheetId"
                    FOREIGN KEY ("MusicSheetId") REFERENCES "Media" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_EventParticipants_Users_UserId"
                    FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
            );

            INSERT INTO "ef_temp_EventParticipants"
                ("Id", "UserId", "EventId", "DocumentId", "Title", "Author", "Grade", "MusicSheetId")
            SELECT
                "Id", "UserId", "EventId", "DocumentId", "Title", "Author", NULL, NULL
            FROM "EventParticipants";

            DROP TABLE "EventParticipants";
            ALTER TABLE "ef_temp_EventParticipants" RENAME TO "EventParticipants";

            CREATE INDEX "IX_EventParticipants_DocumentId" ON "EventParticipants" ("DocumentId");
            CREATE INDEX "IX_EventParticipants_EventId" ON "EventParticipants" ("EventId");
            CREATE INDEX "IX_EventParticipants_MusicSheetId" ON "EventParticipants" ("MusicSheetId");
            CREATE INDEX "IX_EventParticipants_UserId" ON "EventParticipants" ("UserId");
            """);

        // Existing user grades are intentionally not copied to registrations.
        migrationBuilder.DropColumn(
            name: "Grade",
            table: "Users");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            PRAGMA defer_foreign_keys = ON;

            CREATE TABLE "ef_temp_EventParticipants" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_EventParticipants" PRIMARY KEY AUTOINCREMENT,
                "UserId" INTEGER NOT NULL,
                "EventId" INTEGER NOT NULL,
                "DocumentId" INTEGER NULL,
                "Title" TEXT NULL,
                "Author" TEXT NULL,
                CONSTRAINT "FK_EventParticipants_Events_EventId"
                    FOREIGN KEY ("EventId") REFERENCES "Events" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_EventParticipants_Media_DocumentId"
                    FOREIGN KEY ("DocumentId") REFERENCES "Media" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_EventParticipants_Users_UserId"
                    FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
            );

            INSERT INTO "ef_temp_EventParticipants"
                ("Id", "UserId", "EventId", "DocumentId", "Title", "Author")
            SELECT
                "Id", "UserId", "EventId", "DocumentId", "Title", "Author"
            FROM "EventParticipants";

            DROP TABLE "EventParticipants";
            ALTER TABLE "ef_temp_EventParticipants" RENAME TO "EventParticipants";

            CREATE INDEX "IX_EventParticipants_DocumentId" ON "EventParticipants" ("DocumentId");
            CREATE INDEX "IX_EventParticipants_EventId" ON "EventParticipants" ("EventId");
            CREATE INDEX "IX_EventParticipants_UserId" ON "EventParticipants" ("UserId");
            """);

        migrationBuilder.AddColumn<int>(
            name: "Grade",
            table: "Users",
            type: "INTEGER",
            nullable: true);
    }
}
