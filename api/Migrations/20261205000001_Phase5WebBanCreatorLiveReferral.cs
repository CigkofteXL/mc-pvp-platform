using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevoltPvP.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase5WebBanCreatorLiveReferral : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsWebBanned",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "WebBanReason",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WebBannedAt",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WebBannedBy",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS ""CreatorCodes"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CreatorCodes"" PRIMARY KEY AUTOINCREMENT,
    ""Code"" TEXT NOT NULL COLLATE NOCASE,
    ""OwnerUsername"" TEXT NOT NULL COLLATE NOCASE,
    ""CommissionPercent"" INTEGER NOT NULL,
    ""TotalUses"" INTEGER NOT NULL,
    ""TotalEarnedRd"" INTEGER NOT NULL,
    ""IsActive"" INTEGER NOT NULL,
    ""CreatedBy"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""LiveStreams"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_LiveStreams"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Platform"" TEXT NOT NULL,
    ""StreamUrl"" TEXT NOT NULL,
    ""Title"" TEXT NOT NULL,
    ""IsActive"" INTEGER NOT NULL,
    ""ExpiresAt"" TEXT NOT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""ReferralRecords"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ReferralRecords"" PRIMARY KEY AUTOINCREMENT,
    ""InviterUsername"" TEXT NOT NULL COLLATE NOCASE,
    ""InvitedUsername"" TEXT NOT NULL COLLATE NOCASE,
    ""InviterRewardRd"" INTEGER NOT NULL,
    ""InvitedRewardRd"" INTEGER NOT NULL,
    ""Note"" TEXT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CreatorCodes_Code"" ON ""CreatorCodes"" (""Code"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_CreatorCodes_OwnerUsername"" ON ""CreatorCodes"" (""OwnerUsername"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_LiveStreams_Username"" ON ""LiveStreams"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_LiveStreams_IsActive_ExpiresAt"" ON ""LiveStreams"" (""IsActive"", ""ExpiresAt"");
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ReferralRecords_InvitedUsername"" ON ""ReferralRecords"" (""InvitedUsername"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_ReferralRecords_InviterUsername"" ON ""ReferralRecords"" (""InviterUsername"" COLLATE NOCASE);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP TABLE IF EXISTS ""ReferralRecords"";");
            migrationBuilder.Sql(@"DROP TABLE IF EXISTS ""LiveStreams"";");
            migrationBuilder.Sql(@"DROP TABLE IF EXISTS ""CreatorCodes"";");

            migrationBuilder.DropColumn(name: "IsWebBanned", table: "Users");
            migrationBuilder.DropColumn(name: "WebBanReason", table: "Users");
            migrationBuilder.DropColumn(name: "WebBannedAt", table: "Users");
            migrationBuilder.DropColumn(name: "WebBannedBy", table: "Users");
        }
    }
}
