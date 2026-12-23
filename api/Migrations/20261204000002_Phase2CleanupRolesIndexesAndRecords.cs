using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevoltPvP.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase2CleanupRolesIndexesAndRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Kaldırılan kullanılmayan tabloları temizle
            migrationBuilder.Sql(@"DROP TABLE IF EXISTS ""MediaSubmissions"";");
            migrationBuilder.Sql(@"DROP TABLE IF EXISTS ""Leaderboard"";");

            // 2. Yeni Sicil Tabloları: Ceza Geçmişi ve Mesaj Kayıtları
            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS ""PlayerPunishments"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PlayerPunishments"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Type"" TEXT NOT NULL,
    ""Reason"" TEXT NOT NULL,
    ""Duration"" TEXT NOT NULL,
    ""IssuedBy"" TEXT NOT NULL,
    ""Server"" TEXT NOT NULL,
    ""IsActive"" INTEGER NOT NULL,
    ""CreatedAt"" TEXT NOT NULL,
    ""ExpiresAt"" TEXT NULL,
    ""RevokedAt"" TEXT NULL,
    ""RevokedBy"" TEXT NULL
);

CREATE TABLE IF NOT EXISTS ""PlayerMessageLogs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PlayerMessageLogs"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Source"" TEXT NOT NULL,
    ""Channel"" TEXT NOT NULL,
    ""Content"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);
");

            // 3. Rol Değişiklikleri Veri Göçü:
            //    - Teknik Ekip / Player -> Oyuncu
            //    - Düzenleyici -> Gardiyan
            migrationBuilder.Sql(@"
UPDATE ""Users""
SET ""Role"" = 'Oyuncu'
WHERE LOWER(TRIM(""Role"")) IN ('teknik ekip', 'teknikekip', 'player');

UPDATE ""Users""
SET ""Role"" = 'Gardiyan'
WHERE LOWER(TRIM(""Role"")) IN ('düzenleyici', 'duzenleyici');
");

            // 4. SQLite Sorgu Performans İndeksleri
            migrationBuilder.Sql(@"
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Users_Username"" ON ""Users"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_Users_DiscordId"" ON ""Users"" (""DiscordId"");
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PromoCodes_Code"" ON ""PromoCodes"" (""Code"");
CREATE INDEX IF NOT EXISTS ""IX_PendingCommands_Server_Status"" ON ""PendingCommands"" (""Server"", ""Status"");
CREATE INDEX IF NOT EXISTS ""IX_PlayerPunishments_Username"" ON ""PlayerPunishments"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_PlayerPunishments_CreatedAt"" ON ""PlayerPunishments"" (""CreatedAt"");
CREATE INDEX IF NOT EXISTS ""IX_PlayerMessageLogs_Username"" ON ""PlayerMessageLogs"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_PlayerMessageLogs_CreatedAt"" ON ""PlayerMessageLogs"" (""CreatedAt"");
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerMessageLogs_CreatedAt"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerMessageLogs_Username"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerPunishments_CreatedAt"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerPunishments_Username"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PendingCommands_Server_Status"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PromoCodes_Code"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_Users_DiscordId"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_Users_Username"";");

            migrationBuilder.DropTable(name: "PlayerMessageLogs");
            migrationBuilder.DropTable(name: "PlayerPunishments");
        }
    }
}
