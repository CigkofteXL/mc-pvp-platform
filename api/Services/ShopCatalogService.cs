namespace RevoltPvP.Api.Services;

public record CreditPackageItem(
    string Id,
    string Amount,
    string Price,
    string? Bonus,
    bool Popular,
    string ShopierUrl,
    string ItemsatisUrl
);

public record ShopCatalogItem(
    string Id,
    string Name,
    string Category,
    int CreditPrice,
    string BillingCycle,
    string? Tag,
    bool Popular,
    string? Color,
    string? Icon,
    string Desc,
    string[] Features,
    string? GrantRole,
    string ServerCommand,
    string TargetServer = "all"
);

public static class ShopCatalogService
{
    public static readonly IReadOnlyList<CreditPackageItem> CreditPackages = new List<CreditPackageItem>
    {
        new("rd-50", "50 Kredi", "50 ₺", null, false, "#shopier-50", "#itemsatis-50"),
        new("rd-100", "100 Kredi", "100 ₺", "+10 Bonus Kredi", false, "#shopier-100", "#itemsatis-100"),
        new("rd-250", "250 Kredi", "250 ₺", "+35 Bonus Kredi", true, "#shopier-250", "#itemsatis-250"),
        new("rd-500", "500 Kredi", "500 ₺", "+100 Bonus Kredi", false, "#shopier-500", "#itemsatis-500")
    };

    public static readonly IReadOnlyList<ShopCatalogItem> Items = new List<ShopCatalogItem>
    {
        // A) VIP ÜYELİKLER (30 GÜN)
        new(
            "vip-iron", "IRON VIP", "vip", 99, "Aylık (30 Gün)", null, false, "#94a3b8", null,
            "Bekleme sırasında öncelik ve temel lobi ayrıcalıkları.",
            new[]
            {
                "Bekleme Sırasında Öncelik (Seviye 1)",
                "Özel [IRON] Sohbet Tagı",
                "Lobi Uçuş Yetkisi (/fly)",
                "1x Sabit Özel Parçacık Efekti"
            },
            null, "lp user {player} parent addtemp ironvip 30d", "all"
        ),
        new(
            "vip-revolt", "PRO VIP", "vip", 249, "Aylık (30 Gün)", null, true, "#ff4e98", null,
            "Tam dolu odalara giriş önceliği ve gelişmiş kozmetik erişimi.",
            new[]
            {
                "Bekleme Sırasında Yüksek Öncelik (Dolu Odalara Giriş)",
                "Özel Renkli [PRO] Tagı",
                "Tüm Lobi Kozmetikleri Açık",
                "Özel Ölüm Efekti & Giriş Mesajı",
                "Özel İsim Rengi Değiştirme"
            },
            null, "lp user {player} parent addtemp provip 30d", "all"
        ),
        new(
            "vip-champion", "CHAMPION VIP", "vip", 399, "Aylık (30 Gün)", null, false, "#f59e0b", null,
            "En üst düzey giriş önceliği ve tüm sunucu içi efektler.",
            new[]
            {
                "En Yüksek Sıra Önceliği (Anında Giriş)",
                "Altın Renkli [CHAMPION] Tagı",
                "Tüm Parçacık, İz ve Ölüm Efektleri",
                "Özel Sohbet & İsim Rengi",
                "Lobi Uçuş & Tüm Ayrıcalıklar"
            },
            null, "lp user {player} parent addtemp championvip 30d", "all"
        ),

        // B) STAT RESET & İSTATİSTİK KORUMA
        new(
            "stat-reset-all", "Genel İstatistik Sıfırlama (Stat Reset)", "stat", 79, "Tek Kullanımlık",
            "TEMİZ BAŞLANGIÇ", true, "#38bdf8", "restart_alt",
            "Tüm oyun modlarındaki Kill, Death, Win ve Loss istatistiklerini sıfırlayarak K/D oranına tertemiz bir sayfa aç.",
            new[]
            {
                "UHC ve 1v1 Arena İstatistiklerini Sıfırlar",
                "K/D ve Winrate Oranını Yeniden Başlatır",
                "Mevcut VIP, Kozmetik ve Bakiyene Dokunmaz"
            },
            null, "pvpstats resetall {player}", "all"
        ),
        new(
            "stat-kd-shield", "İstatistik & K/D Koruma Bileti", "stat", 119, "Aylık (30 Gün)",
            "İSTATİSTİK KORUMA", false, "#10b981", "shield",
            "Isınma maçlarında veya şanssız oyunlarda K/D oranının düşmesini engellemek için oyun içi koruma modu açar.",
            new[]
            {
                "Oyun İçi /statkoruma Komutu Erişimi",
                "Koruma Aktifken Ölüm ve Mağlubiyet İşlenmez",
                "30 Gün Boyunca İstediğin Zaman Aç/Kapat"
            },
            null, "lp user {player} permission setTemp mcpvp.stat.protect true 30d", "all"
        ),

        // C) DOĞRUDAN KOZMETİKLER
        new(
            "cos-blood-kill", "Kan Sıçrama Kill Efekti", "cosmetic", 75, "Tek Seferlik (Kalıcı)",
            "Öldürme Efekti", false, null, "swords",
            "Bir rakibi alt ettiğinde alanda beliren kalıcı özel vuruş ve parçacık efekti.",
            new[] { "Kalıcı Hesap Kozmetiği" },
            null, "lp user {player} permission set mcpvp.cosmetic.bloodkill true", "all"
        ),
        new(
            "cos-glow-wings", "Özel Parlayan Kanatlar", "cosmetic", 120, "Tek Seferlik (Kalıcı)",
            "Pelerin & Kanat", false, null, "auto_awesome",
            "Sunucu lobisinde ve UHC maç başlangıçlarında sırtında parlayan özel kanat efekti.",
            new[] { "Kalıcı Hesap Kozmetiği" },
            null, "lp user {player} permission set mcpvp.cosmetic.wings true", "all"
        ),
        new(
            "cos-chat-color", "Özel Sohbet & İsim Rengi", "cosmetic", 45, "Tek Seferlik (Kalıcı)",
            "Görünüm", false, null, "palette",
            "Lobide ve genel sohbette nickini ve yazı rengini istediğin gibi özelleştirme hakkı.",
            new[] { "Kalıcı Hesap Kozmetiği" },
            null, "lp user {player} permission set mcpvp.cosmetic.chatcolor true", "all"
        )
    };

    public static ShopCatalogItem? FindItem(string? itemId, string? itemName = null)
    {
        if (!string.IsNullOrWhiteSpace(itemId))
        {
            var byId = Items.FirstOrDefault(i => i.Id.Equals(itemId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (byId != null) return byId;
        }

        if (!string.IsNullOrWhiteSpace(itemName))
        {
            return Items.FirstOrDefault(i => i.Name.Equals(itemName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }

    public static object GetPublicCatalog() => new
    {
        creditPackages = CreditPackages.Select(c => new
        {
            id = c.Id,
            amount = c.Amount,
            price = c.Price,
            bonus = c.Bonus,
            popular = c.Popular,
            shopierUrl = c.ShopierUrl,
            itemsatisUrl = c.ItemsatisUrl
        }),
        items = Items.Select(i => new
        {
            id = i.Id,
            name = i.Name,
            category = i.Category,
            creditPrice = i.CreditPrice,
            billingCycle = i.BillingCycle,
            tag = i.Tag,
            popular = i.Popular,
            color = i.Color,
            icon = i.Icon,
            desc = i.Desc,
            features = i.Features,
            grantRole = i.GrantRole
        })
    };
}
