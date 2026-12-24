# ⚔️ MC PvP Platform

🇹🇷 [Türkçe](README.md) | 🇬🇧 **English**

An open-source, full-stack community and management platform built for **Minecraft PvP, 1v1 Duel, and Hardcore UHC** servers. It brings together an **ASP.NET Core (.NET 10) Web API**, a **Discord.NET Bot**, and an **Astro + Tailwind CSS v4 Web Frontend** inside a single monorepo.

---

## 🎯 Who Is This For?

* **Minecraft PvP / UHC / Duel Server Owners:** Teams looking for a ready-to-use store, credit/E-Pin economy, automated in-game delivery queue, dynamic tournament brackets, live support tickets, and role-based staff panels.
* **C# (.NET) & Modern Web Developers:** Developers who want to study or adapt a real-world architecture combining Minimal APIs, Entity Framework Core (SQLite), JWT + `TokenVersion` session invalidation, `Discord.Net` background services, and Astro SSR.
* **Community & Tournament Organizers:** Organizers needing 1v1 / 2v2 / 3v3 / 4v4 live tournament brackets (4–32 slots with automatic **BYE** handling), player profiles (3D skin viewer + TRTier integration), and Creator Code affiliate commissions.

---

## 🏗️ Architecture & Monorepo Layout

The platform consists of 3 independent services communicating over HTTP REST APIs and a shared bridge secret (`X-Bridge-Secret`):

```text
mc-pvp-platform/
├── api/                  # .NET 10 ASP.NET Core Minimal API + EF Core (SQLite)
│   ├── Data/             # AppDbContext & index configurations
│   ├── DTOs/             # Request/response data transfer objects
│   ├── Endpoints/        # Modular route groups (Admin, Content, GameBridge, Phase5, SupportAuth, UserSocial)
│   ├── Migrations/       # EF Core database migration history
│   ├── Models/           # 20+ entities (User, OrderRecord, Ticket, Tournament, PlayerStats...)
│   └── Services/         # Auth, SecurityHelper, ServerStatus, ShopCatalog, TRTier, DiscordWebhook
├── bot/                  # .NET 10 Discord.Net Bot
│   ├── Models/           # API response models
│   ├── Modules/          # PublicModule (player commands) & StaffModule (staff commands)
│   ├── Options/          # Configuration option classes
│   └── Services/         # Presence, RoleSync, LiveFeed, ApiClient, HostedService
└── web/                  # Astro SSR + Tailwind CSS v4 Web Frontend
    └── src/
        ├── components/   # Navbar, Footer, KitBadge, LiveStreamTicker
        ├── layouts/      # BaseLayout (SEO, OpenGraph, dynamic ambient themes)
        ├── lib/          # api.ts (JWT/401 handling, session sync, kit badges)
        └── pages/        # Public pages, player profiles, and role-based staff panels
```

---

## ✨ Key Features

### 1. Backend API (`api/`)
* **Secure Authentication:** JWT + `TokenVersion` verification (password changes, role updates, or Web Bans immediately revoke older sessions), BCrypt hashing, fixed-time secret comparison, and IP-based Rate Limiting (`auth` & `write` policies).
* **Multiple Login Methods:** In-game password sync for cracked accounts, one-time in-game `/webcode` verification for premium accounts, and CSRF-protected Discord OAuth2 linking/login.
* **Game Server Bridge:**
  * Live heartbeats (`/api/internal/server-status/heartbeat`) and player stats/match sync (`/api/internal/stats/sync`) for Duel & UHC nodes.
  * `PendingCommands` queue for store deliveries, LuckPerms rank assignments, moderation punishments, and UHC host actions.
* **Economy & Store:** Server-validated catalog (`ShopCatalogService`), atomic SQLite transactions for credit transfers, gifting, single & bulk E-Pin generation, automatic Creator Code commissions, `/davet` referral rewards, and HMAC-signed Shopier webhook support.
* **Operations & Security:** Role-hierarchy command allowlists (`SecurityHelper`), centralized database audit logs (`AuditLogs`), Web Ban system, and Founder-only live SQLite backup download (`VACUUM INTO`).

### 2. Discord Bot (`bot/`)
* **Live Presence:** Periodically polls server status and displays combined Duel + UHC online player counts.
* **Automatic Role Sync:** Keeps Discord guild roles synced with web-linked accounts periodically or on demand via `/senkronize`.
* **Live Channel Feeds (`LiveFeedService`):**
  * Single self-updating live server status board (no channel spam).
  * Automated UHC match winner & kill summary cards.
  * Real-time store purchase & gift feed notifications.
* **Slash Commands:**
  * Public: `/profil`, `/karsilastir`, `/siralama`, `/magaza`, `/turnuva`, `/hesabim`, `/senkronize`, `/yayindayim`
  * Staff: `/sicil` (ephemeral punishment & chat record lookup)

### 3. Web Frontend (`web/`)
* **Player Experience:** Live server status & streamer ticker, Duel/UHC/TRTier leaderboards, dynamic 4–32 slot tournament brackets, news & UHC death logs, interactive 3D skin viewer (`skinview3d`), friends system, GG votes, profile wall, and live support ticket chat.
* **Role-Based Staff Panels (`/panel/*`):**
  * `/panel/admin` — Centralized audit logs, LuckPerms staff management, player CRM & punishment records, tournament & news management, bulk E-Pin generator (`.txt` export), treasury, and live `.db` backup.
  * `/panel/growth` — Web Ban management, homepage live stream ticker, and Creator Code management.
  * `/panel/staff` — Moderation (ban/mute/unban), chat controls, tournament scoring & DQ, UHC host controls, and TRTier grading.
  * `/panel/support` — Live ticket chat, internal staff notes, player order inspector, quick macros, and API health ping.
  * `/panel/media` — Stream raffle picker, view/reward calculator, and brand kit.

---

## 🛠️ Requirements

* **.NET 10 SDK** (for `api/` and `bot/`)
* **Node.js 22.23.4+** (for `web/`)
* A **Discord Developer Portal** application *(for OAuth2 login and the Discord bot)*

---

## 🚀 Getting Started

### 1. Clone the Repository

```bash
git clone <repo-url>
cd mc-pvp-platform
```

### 2. Configure & Run the Backend API (`api/`)

Copy `api/appsettings.example.json` to `api/appsettings.Development.json` (or update `api/appsettings.json` / set environment variables) and fill in your secrets:

* `Jwt:Key` must be at least 32 bytes long.
* The SQLite database (`mcpvp.db`) is automatically created and migrated on first startup.

```bash
cd api
dotnet restore
dotnet run
```

The API starts on `http://localhost:5000` by default (`GET /api/health` to verify).

### 3. Configure & Run the Web Frontend (`web/`)

```bash
cd web
cp .env.example .env
npm install
npm run dev
```

The web app starts on `http://localhost:4321`. Place your custom logo and banners in `web/public/assets/images/` (`logo.png`, `banner-new.png`, `og-banner.png`).

For production builds:

```bash
npm run build
node ./dist/server/entry.mjs
```

### 4. Configure & Run the Discord Bot (`bot/`)

1. Enable **Server Members Intent** in the Discord Developer Portal (**Bot** tab).
2. Invite the bot with `bot` and `applications.commands` scopes (`Manage Roles`, `Send Messages`, `Embed Links`, `Read Message History`).
3. Move the bot's role **above** any roles it will synchronize.
4. Copy `bot/appsettings.example.json` to `bot/appsettings.Development.json` (or edit `bot/appsettings.json`) and set your `Discord:BotToken`, `Discord:GuildId`, `Api:BaseUrl`, and matching `Bridge:Secret`.

```bash
cd bot
dotnet restore
dotnet run
```

---

## 🔌 Minecraft Plugin Bridge Endpoints

Your Spigot/Paper/Purpur plugin can integrate using the `X-Bridge-Secret` HTTP header:

| Method | Endpoint | Purpose |
| :--- | :--- | :--- |
| `POST` | `/api/auth/mc-code` | Store one-time in-game `/webcode` login token |
| `POST` | `/api/auth/mc-sync-password` | Sync cracked account passwords |
| `POST` | `/api/internal/server-status/heartbeat` | Report player count, TPS, and online usernames |
| `POST` | `/api/internal/stats/sync` | Sync Duel/UHC player stats and recent matches |
| `GET` | `/api/internal/commands?onlyPending=true&server=duel` | Poll pending store/rank/moderation commands |
| `POST` | `/api/internal/commands/{id}/complete` | Mark command completed & update order delivery |
| `POST` | `/api/internal/player-records/punishment` | Log in-game ban/mute/warn records |
| `POST` | `/api/internal/player-records/message` | Log in-game chat messages for moderation CRM |
| `POST` | `/api/internal/streams/live` | Register live streamer from `/yayindayim` |
| `POST` | `/api/internal/referral/reward` | Grant `/davet` referral rewards |

---

## 🔐 Security Notes

* Never commit real `Jwt:Key`, `Discord:ClientSecret`, `Discord:BotToken`, `Bridge:Secret`, or payment secrets to version control; use environment variables or `dotnet user-secrets` in production.
* To promote your first **Founder** account, create a user via the game/bridge and set their `Role` column to `Kurucu` in the SQLite `Users` table.

---

## 📄 License

Licensed under the [MIT License](LICENSE).
