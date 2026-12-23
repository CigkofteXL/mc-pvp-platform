using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevoltPvP.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Mevcut EnsureCreated() veritabanlarıyla geriye dönük uyumlu tablo oluşturma
            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS ""AuditLogs"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_AuditLogs"" PRIMARY KEY AUTOINCREMENT,
    ""Actor"" TEXT NOT NULL,
    ""Role"" TEXT NOT NULL,
    ""Text"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""Friendships"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Friendships"" PRIMARY KEY AUTOINCREMENT,
    ""Requester"" TEXT NOT NULL,
    ""Addressee"" TEXT NOT NULL,
    ""Status"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""LocalTierOverrides"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_LocalTierOverrides"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL,
    ""Kit"" TEXT NOT NULL,
    ""Tier"" TEXT NOT NULL,
    ""BonusPoints"" INTEGER NOT NULL,
    ""UpdatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""MatchLogs"" (
    ""DbId"" INTEGER NOT NULL CONSTRAINT ""PK_MatchLogs"" PRIMARY KEY AUTOINCREMENT,
    ""MatchCode"" TEXT NOT NULL,
    ""Mode"" TEXT NOT NULL,
    ""ScenariosJson"" TEXT NOT NULL,
    ""Date"" TEXT NOT NULL,
    ""Duration"" TEXT NOT NULL,
    ""TotalPlayers"" INTEGER NOT NULL,
    ""Winner"" TEXT NOT NULL,
    ""WinnerAvatar"" TEXT NULL,
    ""WinnerKills"" INTEGER NOT NULL,
    ""TopKiller"" TEXT NOT NULL,
    ""LogsJson"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""News"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_News"" PRIMARY KEY AUTOINCREMENT,
    ""Title"" TEXT NOT NULL,
    ""Summary"" TEXT NOT NULL,
    ""Category"" TEXT NOT NULL,
    ""Author"" TEXT NOT NULL,
    ""AuthorRole"" TEXT NOT NULL,
    ""Source"" TEXT NOT NULL,
    ""Date"" TEXT NOT NULL,
    ""IsPinned"" INTEGER NOT NULL,
    ""PrizePool"" TEXT NULL,
    ""ActionUrl"" TEXT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""PendingCommands"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PendingCommands"" PRIMARY KEY AUTOINCREMENT,
    ""Command"" TEXT NOT NULL,
    ""Server"" TEXT NOT NULL DEFAULT 'duel',
    ""IssuedBy"" TEXT NOT NULL,
    ""Status"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL,
    ""ExecutedAt"" TEXT NULL
);

CREATE TABLE IF NOT EXISTS ""PromoCodes"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PromoCodes"" PRIMARY KEY AUTOINCREMENT,
    ""Code"" TEXT NOT NULL,
    ""RewardLabel"" TEXT NOT NULL,
    ""RdAmount"" INTEGER NOT NULL,
    ""MaxUses"" INTEGER NOT NULL,
    ""CurrentUses"" INTEGER NOT NULL,
    ""CreatedBy"" TEXT NOT NULL,
    ""UsedByUsersJson"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""Tickets"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Tickets"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL,
    ""Category"" TEXT NOT NULL,
    ""Title"" TEXT NOT NULL,
    ""Message"" TEXT NOT NULL,
    ""Status"" TEXT NOT NULL,
    ""ClaimedBy"" TEXT NULL,
    ""MessagesJson"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""Tournaments"" (
    ""DbId"" INTEGER NOT NULL CONSTRAINT ""PK_Tournaments"" PRIMARY KEY AUTOINCREMENT,
    ""SlugId"" TEXT NOT NULL,
    ""Title"" TEXT NOT NULL,
    ""Description"" TEXT NOT NULL,
    ""PrizePool"" TEXT NOT NULL,
    ""Sponsor"" TEXT NOT NULL,
    ""ModeLabel"" TEXT NOT NULL,
    ""TeamSize"" INTEGER NOT NULL,
    ""BracketSize"" INTEGER NOT NULL,
    ""Status"" TEXT NOT NULL,
    ""Date"" TEXT NOT NULL,
    ""ParticipantsJson"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""Users"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Users"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Email"" TEXT NOT NULL,
    ""PasswordHash"" TEXT NOT NULL,
    ""Role"" TEXT NOT NULL,
    ""Balance"" INTEGER NOT NULL,
    ""IsMediaPlus"" INTEGER NOT NULL,
    ""DiscordId"" TEXT NULL,
    ""DiscordTag"" TEXT NULL,
    ""Bio"" TEXT NULL,
    ""FavoriteKit"" TEXT NULL,
    ""CustomTitle"" TEXT NULL,
    ""Youtube"" TEXT NULL,
    ""Twitch"" TEXT NULL,
    ""Tiktok"" TEXT NULL,
    ""GgCount"" INTEGER NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""WallPosts"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WallPosts"" PRIMARY KEY AUTOINCREMENT,
    ""TargetUsername"" TEXT NOT NULL,
    ""AuthorUsername"" TEXT NOT NULL,
    ""Text"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AuditLogs");
            migrationBuilder.DropTable(name: "Friendships");
            migrationBuilder.DropTable(name: "LocalTierOverrides");
            migrationBuilder.DropTable(name: "MatchLogs");
            migrationBuilder.DropTable(name: "News");
            migrationBuilder.DropTable(name: "PendingCommands");
            migrationBuilder.DropTable(name: "PromoCodes");
            migrationBuilder.DropTable(name: "Tickets");
            migrationBuilder.DropTable(name: "Tournaments");
            migrationBuilder.DropTable(name: "Users");
            migrationBuilder.DropTable(name: "WallPosts");
        }
    }
}
