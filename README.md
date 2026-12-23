# ⚔️ MC PvP Platform (Full-Stack Monorepo)

A full-stack Minecraft PvP server community platform combining a **C# .NET Web API**, a **C# Discord Bot**, and an **Astro Web Frontend** in a single unified monorepo.

> **TR:** Minecraft PvP sunucuları için **C# .NET Web API**, **C# Discord Bot** ve **Astro Web Arayüzü** bileşenlerini tek çatıda birleştiren açık kaynaklı full-stack platform.

---

## 🏗️ Monorepo Structure

```text
mc-pvp-platform/
├── api/        # C# ASP.NET Core Web API (Auth, Shop, Stats, Bridge, Tournaments, Tickets, Admin)
├── bot/        # C# Discord.NET Bot (Live Status, Role Sync, Feeds, Slash Commands, Staff Tools)
├── web/        # Astro Frontend (Landing, Leaderboard, Shop, Tournaments, Profiles, Support, Panel)
└── scripts/    # Utility scripts
```

---

## ✨ Key Features

### `api/` — Backend API (.NET / C#)
* **Authentication & Roles:** JWT authentication + Discord OAuth2 integration + granular staff/player role management.
* **Game Bridge & Stats Sync:** Secure server-to-API bridge for syncing player stats, match logs, punishments, and pending commands.
* **Community & Economy:** Web shop catalog, wallet transactions, creator/promo codes, referral tracking, tournaments, support tickets, friendships, and profile walls.
* **Database:** Entity Framework Core with full migration history.

### `bot/` — Discord Bot (.NET / C#)
* **Real-Time Presence:** Automatic Minecraft server status and live player count updates.
* **Role Synchronization:** Syncs web/game ranks with Discord server roles on an interval.
* **Live Feeds:** Automated channel feeds for UHC/match results, shop activity, and live streams.
* **Slash Commands:** Public player lookup/profile modules and staff moderation modules.

### `web/` — Web Frontend (Astro)
* **Fast Static/Hybrid Pages:** Home, Leaderboard, Shop, Tournaments, News, Player Profiles, Support Center, and Staff Panel.
* **SEO Ready:** Dynamic `robots.txt`, `sitemap.xml`, and clean component layout.

---

## 🚀 Getting Started

### Prerequisites
* [.NET 8 SDK](https://dotnet.microsoft.com/) (for `api/` and `bot/`)
* [Node.js 20+](https://nodejs.org/) (for `web/`)

### 1. Configure Secrets (Never commit real keys!)
Before running `api/` or `bot/`, set your own values in `appsettings.json` (or via environment variables / `dotnet user-secrets`):
* `Jwt:Key` — A strong random signing key (32+ characters)
* `Discord:BotToken`, `Discord:ClientId`, `Discord:ClientSecret`
* `Bridge:Secret` — Shared secret between your Minecraft server bridge, API, and Discord bot

### 2. Run Each Service

```bash
# Backend API
cd api
dotnet restore
dotnet run

# Discord Bot
cd bot
dotnet restore
dotnet run

# Web Frontend
cd web
npm install
npm run dev
```

---

## 📄 License

Open-source for learning, portfolio, and Minecraft PvP community projects.
