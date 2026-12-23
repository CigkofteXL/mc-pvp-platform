using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevoltPvP.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase3OperationalFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Anlık JWT iptali için User.TokenVersion sütunu
            migrationBuilder.AddColumn<int>(
                name: "TokenVersion",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            // 2. Cüzdan Hareketleri (WalletTransactions) ve Mağaza Siparişleri (Orders)
            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS ""WalletTransactions"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WalletTransactions"" PRIMARY KEY AUTOINCREMENT,
    ""Username"" TEXT NOT NULL COLLATE NOCASE,
    ""Type"" TEXT NOT NULL,
    ""Amount"" INTEGER NOT NULL,
    ""BalanceAfter"" INTEGER NOT NULL,
    ""Description"" TEXT NOT NULL,
    ""Counterparty"" TEXT NULL,
    ""ReferenceId"" TEXT NULL,
    ""CreatedAt"" TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ""Orders"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Orders"" PRIMARY KEY AUTOINCREMENT,
    ""BuyerUsername"" TEXT NOT NULL COLLATE NOCASE,
    ""TargetUsername"" TEXT NOT NULL COLLATE NOCASE,
    ""ItemId"" TEXT NOT NULL,
    ""ItemName"" TEXT NOT NULL,
    ""Price"" INTEGER NOT NULL,
    ""IsGift"" INTEGER NOT NULL,
    ""Status"" TEXT NOT NULL,
    ""PendingCommandIdsJson"" TEXT NULL,
    ""CreatedAt"" TEXT NOT NULL,
    ""DeliveredAt"" TEXT NULL
);

CREATE INDEX IF NOT EXISTS ""IX_WalletTransactions_Username"" ON ""WalletTransactions"" (""Username"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_WalletTransactions_CreatedAt"" ON ""WalletTransactions"" (""CreatedAt"");
CREATE INDEX IF NOT EXISTS ""IX_WalletTransactions_ReferenceId"" ON ""WalletTransactions"" (""ReferenceId"");
CREATE INDEX IF NOT EXISTS ""IX_Orders_BuyerUsername"" ON ""Orders"" (""BuyerUsername"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_Orders_TargetUsername"" ON ""Orders"" (""TargetUsername"" COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ""IX_Orders_CreatedAt"" ON ""Orders"" (""CreatedAt"");
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_Orders_CreatedAt"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_Orders_TargetUsername"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_Orders_BuyerUsername"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_WalletTransactions_ReferenceId"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_WalletTransactions_CreatedAt"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_WalletTransactions_Username"";");

            migrationBuilder.DropTable(name: "Orders");
            migrationBuilder.DropTable(name: "WalletTransactions");

            migrationBuilder.DropColumn(
                name: "TokenVersion",
                table: "Users");
        }
    }
}
