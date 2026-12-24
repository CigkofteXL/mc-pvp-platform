# ⚔️ MC PvP Platform

**Minecraft PvP, 1v1 Duel ve Hardcore UHC** sunucuları için geliştirilmiş; **ASP.NET Core (.NET 10) Web API**, **Discord.NET Bot** ve **Astro + Tailwind CSS v4 Web Arayüzü** bileşenlerini tek çatıda birleştiren açık kaynaklı, uçtan uca (full-stack) topluluk ve yönetim platformu.

---

## 🎯 Bu Proje Kimlere Hitap Ediyor?

* **Minecraft PvP / UHC / Duel Sunucu Sahipleri:** Hazır mağaza, kredi/E-Pin ekonomisi, otomatik oyun içi teslimat kuyruğu, turnuva braket sistemi, canlı destek biletleri ve yetkili panelleri arayan sunucu yöneticileri.
* **C# (.NET) & Modern Web Geliştiricileri:** Minimal API, Entity Framework Core (SQLite), JWT + TokenVersion oturum yönetimi, `Discord.Net` arka plan servisleri ve Astro SSR entegrasyonunu gerçek bir üretim mimarisi üzerinde incelemek veya kendi projesine uyarlamak isteyen geliştiriciler.
* **Topluluk ve Turnuva Organizatörleri:** 1v1 / 2v2 / 3v3 / 4v4 formatlarında, otomatik **Bay (BYE)** destekli 4–32 slotluk canlı turnuva ağacı, oyuncu profilleri (3D skin + TRTier entegrasyonu) ve yayıncı ortaklık (Creator Code) altyapısına ihtiyaç duyan ekipler.

---

## 🏗️ Mimari ve Monorepo Yapısı

Platform, birbirleriyle HTTP REST API ve paylaşımlı gizli anahtar (`X-Bridge-Secret`) üzerinden haberleşen 3 bağımsız servisten oluşur:

```text
mc-pvp-platform/
├── api/                  # .NET 10 ASP.NET Core Minimal API + EF Core (SQLite)
│   ├── Data/             # AppDbContext ve indeks yapılandırmaları
│   ├── DTOs/             # İstek/yanıt veri modelleri
│   ├── Endpoints/        # Modüler API uçları (Admin, Content, GameBridge, Phase5, SupportAuth, UserSocial)
│   ├── Migrations/       # EF Core veritabanı göç (migration) geçmişi
│   ├── Models/           # 20+ veritabanı varlığı (User, OrderRecord, Ticket, Tournament, PlayerStats...)
│   └── Services/         # Auth, SecurityHelper, ServerStatus, ShopCatalog, TRTier, DiscordWebhook
├── bot/                  # .NET 10 Discord.Net Botu
│   ├── Models/           # API yanıt modelleri
│   ├── Modules/          # PublicModule (oyuncu komutları) ve StaffModule (yetkili komutları)
│   ├── Options/          # Yapılandırma sınıfları
│   └── Services/         # Presence, RoleSync, LiveFeed, ApiClient, HostedService
└── web/                  # Astro SSR + Tailwind CSS v4 Web Arayüzü
    └── src/
        ├── components/   # Navbar, Footer, KitBadge, LiveStreamTicker
        ├── layouts/      # BaseLayout (SEO, OpenGraph, dinamik tema)
        ├── lib/          # api.ts (JWT/401 yönetimi, oturum senkronu, kit rozetleri)
        └── pages/        # Genel sayfalar, oyuncu profilleri ve rol bazlı yetkili panelleri
```

---

## ✨ Öne Çıkan Özellikler

### 1. Backend API (`api/`)
* **Güvenli Kimlik Doğrulama:** JWT + `TokenVersion` kontrolü (şifre değişikliği, rol güncellemesi veya Web Ban anında eski oturumlar anında düşer), BCrypt şifreleme, sabit zamanlı (fixed-time) secret karşılaştırması ve IP bazlı Rate Limiting (`auth` ve `write` politikaları).
* **Çoklu Giriş Yöntemi:** Cracked hesaplar için oyun içi şifre senkronu, Premium hesaplar için oyun içi tek kullanımlık `/webcode` doğrulaması ve CSRF korumalı Discord OAuth2 bağlantısı.
* **Oyun Sunucusu Köprüsü (Game Bridge):**
  * Duel & UHC sunucuları için canlı heartbeat (`/api/internal/server-status/heartbeat`) ve istatistik/maç senkronu (`/api/internal/stats/sync`).
  * Bekleyen sunucu komutları kuyruğu (`PendingCommands`) ile mağaza teslimatı, LuckPerms rol atama, ban/mute/kick/warn ve UHC host komutlarının sunucuya aktarımı.
* **Ekonomi & Mağaza:** Sunucu tarafında doğrulanan katalog (`ShopCatalogService`), atomik SQLite transaction ile kredi transferi, hediye gönderimi, tekli/toplu E-Pin üretimi, Creator Code otomatik komisyon aktarımı, `/davet` (referral) ödül köprüsü ve HMAC imzalı Shopier webhook desteği.
* **Operasyon & Güvenlik:** Rol hiyerarşisine bağlı komut izin listesi (`SecurityHelper`), merkezi veritabanı denetim kaydı (`AuditLogs`), Web Ban sistemi ve Kurucu'ya özel canlı SQLite yedekleme (`VACUUM INTO`).

### 2. Discord Botu (`bot/`)
* **Canlı Presence:** Sunucu durumunu periyodik okuyarak Duel + UHC toplam çevrimiçi oyuncu sayısını botun durumuna yazar.
* **Otomatik Rol Senkronizasyonu:** Web hesabını Discord'a bağlayan üyelerin rollerini belirlenen aralıklarla (veya `/senkronize` komutuyla anında) Discord sunucusuyla eşler.
* **Canlı Kanal Akışları (`LiveFeedService`):**
  * Spam yapmadan tek bir mesajı güncelleyen canlı sunucu durum panosu.
  * Biten UHC maçları için otomatik şampiyon ve kill özet kartları.
  * Yeni mağaza satın alımları ve hediyeler için canlı bildirim akışı.
* **Slash Komutları:**
  * Oyuncular: `/profil`, `/karsilastir`, `/siralama`, `/magaza`, `/turnuva`, `/hesabim`, `/senkronize`, `/yayindayim`
  * Yetkililer: `/sicil` (sadece yetkiliye görünen gizli ceza ve mesaj özeti)

### 3. Web Arayüzü (`web/`)
* **Oyuncu Deneyimi:** Canlı sunucu durumu ve yayın akış çubuğu (Live Streamer Ticker), Duel/UHC/TRTier liderlik tablosu, 4–32 slotluk dinamik turnuva braketleri, haberler & UHC ölüm logları, 3D etkileşimli skin görüntüleyici (`skinview3d`), arkadaşlık sistemi, GG oylaması, ziyaretçi duvarı ve canlı destek bilet sohbeti.
* **Rol Bazlı Yönetim Panelleri (`/panel/*`):**
  * `/panel/admin` — Merkezi denetim kayıtları, LuckPerms kadro yönetimi, oyuncu sicil/CRM, turnuva & haber yönetimi, toplu E-Pin üretici (`.txt` indirme), kasa ve canlı `.db` yedekleme.
  * `/panel/growth` — Web Ban yönetimi, ana sayfa canlı yayın çubuğu ve Creator Code ortaklık yönetimi.
  * `/panel/staff` — Moderasyon (ban/mute/unban), sohbet kontrolü, turnuva skor/DQ yönetimi, UHC host kontrolleri ve TRTier derece girişi.
  * `/panel/support` — Canlı bilet sohbeti, gizli yetkili notları, oyuncu sipariş kontrolü, hazır makrolar ve API sağlık testi.
  * `/panel/media` — Yayıncı çekiliş (raffle) aracı, izlenme/ödül hesaplayıcı ve marka kiti.

---

## 🛠️ Gereksinimler

* **.NET 10 SDK** (`api/` ve `bot/` için)
* **Node.js 22.23.4+** (`web/` için)
* **Discord Developer Portal** uygulaması *(OAuth2 giriş ve Discord botu için)*

---

## 🚀 Kurulum ve Çalıştırma Rehberi

### 1. Repoyu Klonlayın

```bash
git clone <repo-url>
cd mc-pvp-platform
```

### 2. Backend API'yi Yapılandırın ve Başlatın (`api/`)

`api/appsettings.json` dosyasını açın (veya `api/appsettings.Development.json` / ortam değişkenleri kullanın) ve kendi gizli anahtarlarınızı girin:

```json
{
  "Jwt": {
    "Key": "EN_AZ_32_KARAKTERLIK_GUCLU_RASTGELE_BIR_ANAHTAR_YAZIN",
    "Issuer": "McPvpPlatform.Api",
    "Audience": "McPvpPlatform.Web"
  },
  "Frontend": {
    "Url": "http://localhost:4321"
  },
  "Discord": {
    "ClientId": "DISCORD_CLIENT_ID",
    "ClientSecret": "DISCORD_CLIENT_SECRET",
    "RedirectUri": "http://localhost:5000/api/auth/discord/callback",
    "SupportWebhookUrl": ""
  },
  "Bridge": {
    "Secret": "MINECRAFT_VE_BOT_ILE_ORTAK_GIZLI_ANAHTAR"
  },
  "ServerStatus": {
    "Address": "play.example.com"
  }
}
```

> **Not:** `Jwt:Key` değeri en az 32 bayt uzunluğunda olmalıdır; aksi halde API güvenlik gereği başlamayı reddeder. Veritabanı (`mcpvp.db`) ilk çalıştırmada EF Core migration'ları ile otomatik oluşturulur.

Ardından API'yi başlatın:

```bash
cd api
dotnet restore
dotnet run
```

API varsayılan olarak `http://localhost:5000` adresinde ayağa kalkar. `GET /api/health` adresinden çalıştığını doğrulayabilirsiniz.

### 3. Web Arayüzünü Başlatın (`web/`)

Yeni bir terminal açın:

```bash
cd web
npm install
npm run dev
```

Web arayüzü varsayılan olarak `http://localhost:4321` adresinde açılır.

* Farklı bir API adresi kullanacaksanız `.env` dosyanıza `PUBLIC_API_URL` değişkenini ekleyebilirsiniz.
* Canlı (production) derleme için `npm run build` ve ardından `node ./dist/server/entry.mjs` komutunu kullanabilirsiniz.
* Kendi logonuzu ve kapak görsellerinizi `web/public/assets/images/` klasörüne `logo.png`, `banner-new.png` ve `og-banner.png` adlarıyla yerleştirmeniz yeterlidir.

### 4. Discord Botunu Yapılandırın ve Başlatın (`bot/`)

1. **Discord Developer Portal** üzerinden uygulamanızın **Bot** sekmesinde **Server Members Intent** seçeneğini aktif edin.
2. Botu sunucunuza `bot` ve `applications.commands` kapsamları ile (`Manage Roles`, `Send Messages`, `Embed Links`, `Read Message History` izinleriyle) ekleyin.
3. Botun Discord rolünü, senkronize edeceği tüm rollerin **üstüne** taşıyın.
4. `bot/appsettings.json` (veya ortam değişkenleri) içine `Discord:BotToken`, `Discord:GuildId`, `Api:BaseUrl` ve API'dekiyle aynı `Bridge:Secret` değerini girin. Kullanmak istemediğiniz kanalların ID'sini `0` bırakabilirsiniz.

Ardından botu başlatın:

```bash
cd bot
dotnet restore
dotnet run
```

---

## 🔌 Minecraft Sunucu Köprüsü (Plugin Entegrasyonu)

Minecraft (Spigot/Paper/Purpur) eklentiniz, `X-Bridge-Secret` başlığıyla aşağıdaki dahili uçlara bağlanarak web ve Discord ile tam senkron çalışabilir:

| Yöntem | Uç Nokta | Amaç |
| :--- | :--- | :--- |
| `POST` | `/api/auth/mc-code` | Oyun içi `/webcode` tek kullanımlık giriş kodu kaydetme |
| `POST` | `/api/auth/mc-sync-password` | Cracked şifre senkronizasyonu |
| `POST` | `/api/internal/server-status/heartbeat` | Anlık oyuncu sayısı, TPS ve çevrimiçi oyuncu listesi |
| `POST` | `/api/internal/stats/sync` | Duel/UHC oyuncu istatistikleri ve son maç kayıtları |
| `GET` | `/api/internal/commands?onlyPending=true&server=duel` | Bekleyen mağaza/yetki/moderasyon komutlarını çekme |
| `POST` | `/api/internal/commands/{id}/complete` | Çalıştırılan komutu tamamlandı olarak işaretleme (sipariş teslimini günceller) |
| `POST` | `/api/internal/player-records/punishment` | Oyun içi ban/mute/warn kayıtlarını sicile işleme |
| `POST` | `/api/internal/player-records/message` | Oyun içi sohbet loglarını sicile işleme |
| `POST` | `/api/internal/streams/live` | Oyun içi `/yayindayim` ile canlı yayın çubuğuna ekleme |
| `POST` | `/api/internal/referral/reward` | Oyun içi `/davet` ödül dağıtımı |

---

## 🔐 Güvenlik ve Canlıya Alma Notları

* Gerçek `Jwt:Key`, `Discord:ClientSecret`, `Discord:BotToken`, `Bridge:Secret` ve `Shopier` anahtarlarını asla Git deposuna commit etmeyin; üretim ortamında **Environment Variables** veya `dotnet user-secrets` kullanın.
* İlk **Kurucu** hesabınızı oluşturmak için oyundan veya `/api/auth/mc-sync-password` ile bir kullanıcı açtıktan sonra SQLite `Users` tablosunda ilgili kullanıcının `Role` sütununu `Kurucu` olarak güncelleyebilirsiniz.
* `api/Services/ShopCatalogService.cs` ve `web/src/pages/shop.astro` içindeki mağaza ürünleri ve ödeme bağlantıları örnek şablon olarak bırakılmıştır; kendi sunucu ekonominize göre özelleştirebilirsiniz.

---

## 📄 Lisans

Bu proje eğitim, portföy ve Minecraft PvP topluluk projeleri için açık kaynaklı olarak paylaşılmıştır. Kendi sunucunuz veya projeniz için özgürce uyarlayabilirsiniz.
