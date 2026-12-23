using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevoltPvP.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase4GameStatsAndServerStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS ""PlayerStats"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PlayerStats"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Elo"" INTEGER NOT NULL DEFAULT 1000,
    ""Kills"" INTEGER NOT NULL DEFAULT 0,
    ""Deaths"" INTEGER NOT NULL DEFAULT 0,
    ""Wins"" INTEGER NOT NULL DEFAULT 0,
    ""Losses"" INTEGER NOT NULL DEFAULT 0,
    ""BestKillstreak"" INTEGER NOT NULL DEFAULT 0,
    ""PlaytimeMinutes"" INTEGER NOT NULL DEFAULT 0,
    ""DuelElo"" INTEGER NOT NULL DEFAULT 1000,
    ""DuelKills"" INTEGER NOT NULL DEFAULT 0,
    ""DuelDeaths"" INTEGER NOT NULL DEFAULT 0,
    ""DuelWins"" INTEGER NOT NULL DEFAULT 0,
    ""DuelLosses"" INTEGER NOT NULL DEFAULT 0,
    ""UhcElo"" INTEGER NOT NULL DEFAULT 1000,
    ""UhcKills"" INTEGER NOT NULL DEFAULT 0,
    ""UhcDeaths"" INTEGER NOT NULL DEFAULT 0,
    ""UhcWins"" INTEGER NOT NULL DEFAULT 0,
    ""UhcLosses"" INTEGER NOT NULL DEFAULT 0,
    ""IsOnline"" INTEGER NOT NULL DEFAULT 0,
    ""CurrentServer"" TEXT NULL,
    ""LastSeenAt"" TEXT NOT NULL,
    ""UpdatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""PlayerMatches"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PlayerMatches"" PRIMARY KEY AUTOINCREMENT,
    ""MatchCode"" TEXT NULL,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Server"" TEXT NOT NULL,
    ""Mode"" TEXT NOT NULL,
    ""Opponent"" TEXT NOT NULL,
    ""Result"" TEXT NOT NULL,
    ""Score"" TEXT NOT NULL,
    ""EloChange"" TEXT NULL,
    ""PlayedAt"" TEXT NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PlayerStats_Username"" ON ""PlayerStats"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_PlayerStats_Elo"" ON ""PlayerStats"" (""Elo"");
CREATE INDEX IF NOT EXISTS ""IX_PlayerStats_DuelElo"" ON ""PlayerStats"" (""DuelElo"");
CREATE INDEX IF NOT EXISTS ""IX_PlayerStats_UhcElo"" ON ""PlayerStats"" (""UhcElo"");
CREATE INDEX IF NOT EXISTS ""IX_PlayerMatches_Username"" ON ""PlayerMatches"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_PlayerMatches_PlayedAt"" ON ""PlayerMatches"" (""PlayedAt"");
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerMatches_PlayedAt"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerMatches_Username"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerStats_UhcElo"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerStats_DuelElo"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerStats_Elo"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_PlayerStats_Username"";");

            migrationBuilder.DropTable(name: "PlayerMatches");
            migrationBuilder.DropTable(name: "PlayerStats");
        }
    }
}
