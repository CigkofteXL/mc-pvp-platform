# MC PvP Discord Bot (V2)

MC PvP Platform API (`../api`) ile entegre çalışan resmi Discord botu. `.NET 10` ve `Discord.Net` ile geliştirilmiştir.

## Özellikler

### V1 Çekirdek
1. **Canlı Sunucu Durumu (Presence):** `GET /api/server-status` ucunu 45 saniyede bir okur ve Duel + UHC toplam çevrimiçi oyuncu sayısını botun Discord durumuna yazar.
2. **`/profil <nick>`:** `GET /api/player/{username}` ve `GET /api/user/profile/{username}` verilerini birleştirip ELO, K/D, Winrate, TRTier dereceleri, favori kit ve Minecraft avatarı ile embed kartı basar. **VIP** ve **Medya+** kullanıcıları özel altın/mor çerçeve, rozet, biyografi ve sosyal medya vurgusuyla gösterilir.
3. **`/siralama [mod]`:** Sunucu sıralamasını (`overall`, `duel`, `uhc`) veya `trtier` genel sıralamasını ilk 10 liste olarak embed'de gösterir.
4. **`/sicil <nick>` (Yetkili / Ephemeral):** Yalnızca `Discord:StaffRoleIds` içinde tanımlı yetkili rollere (veya Sunucu Yöneticisine) açıktır. `GET /api/admin/players/{username}/record` ucunu `X-Bridge-Secret` ile çağırıp ceza ve mesaj özetini gizli embed olarak döner.
5. **Otomatik Rol Senkronizasyonu (`/senkronize` + Periyodik Kontrol):** Sitede Discord hesabını bağlamış kullanıcıların web rolünü Discord rolleriyle otomatik eşler.

### V2 Rekabet, Prestij & Gelir Paketi
6. **Kendini Güncelleyen Canlı Sunucu Panosu (`Channels:StatusBoardChannelId`):** Belirlenen kanala tek bir embed atar ve spam yapmadan her 60 saniyede bir o mesajı Duel/UHC oyuncu sayısı, TPS ve sürüm bilgisiyle günceller.
7. **Otomatik UHC Maç Sonucu Akışı (`Channels:UhcResultsChannelId`):** `GET /api/matches/logs` üzerinden yeni biten UHC maçlarını yakalayıp şampiyon, kill sayısı ve senaryolarla kanala basar.
8. **Canlı Mağaza & Hediye Akışı (`Channels:ShopFeedChannelId`):** `GET /api/internal/discord/recent-orders` üzerinden yeni mağaza satın alımlarını ve hediyeleri sosyal kanıt kartı olarak paylaşır.
9. **`/karsilastir <nick1> <nick2>`:** İki oyuncunun ELO, K/D, Winrate ve TRTier puanlarını kafa kafaya kıyaslar.
10. **`/magaza [kategori]`:** VIP paketleri, Stat Reset & Koruma, Kozmetikler ve Kredi fiyatlarını mağaza linkiyle listeler.
11. **`/turnuva`:** Aktif turnuvaları, ödül havuzunu, **Sponsor** bilgisini ve kalan kontenjanı gösterir.
12. **`/hesabim` (Ephemeral):** Bağlı hesabın kredi bakiyesini ve son 3 siparişinin teslimat durumunu sadece kullanıcıya gösterir.
13. **`/yayindayim <link> [baslik]`:** Medya / Medya+ rollerine özel, bekleme süreli (varsayılan 4 saat) canlı yayın duyurusu (`Channels:StreamsChannelId`).

## Discord Developer Portal Ayarları

1. **Bot -> Privileged Gateway Intents:** `SERVER MEMBERS INTENT` seçeneğini açın (otomatik rol senkronizasyonu için zorunludur).
2. **OAuth2 -> URL Generator:**
   - Scopes: `bot`, `applications.commands`
   - Bot Permissions: `Manage Roles`, `Send Messages`, `Embed Links`, `Read Message History`
3. **Rol Hiyerarşisi:** Botun Discord rolü, senkronize edeceği tüm rollerin **üstünde** olmalıdır.

## Çalıştırma

```bash
dotnet restore
dotnet run
```

> Not: `Channels` içindeki herhangi bir kanal ID'si `0` bırakılırsa o özellik sessizce devre dışı kalır; istediğiniz kanalları tek tek aktif edebilirsiniz.
