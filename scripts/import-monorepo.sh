#!/usr/bin/env bash
set -euo pipefail

# Bu script, 3 eski private repoyu (API, Bot, Frontend) bu monorepoya
# eksiksiz sekilde api/, bot/ ve web/ klasorleri altina kopyalar,
# gizli anahtarlari (secrets) otomatik temizler ve eski logo gorsellerini cikarir.
#
# Kullanim (PC veya GitHub Codespaces terminalinde):
#   bash scripts/import-monorepo.sh

OWNER="CigkofteXL"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

clone_repo() {
  local repo="$1"
  local dest="$2"
  echo "==> Klonlaniyor: ${OWNER}/${repo} -> ${dest}"
  if command -v gh >/dev/null 2>&1; then
    gh repo clone "${OWNER}/${repo}" "$dest" -- --depth 1
  else
    git clone --depth 1 "git@github.com:${OWNER}/${repo}.git" "$dest"
  fi
}

clone_repo "RevoltPvP.Api"      "${TMP_DIR}/api"
clone_repo "revolt-discord-bot" "${TMP_DIR}/bot"
clone_repo "revolt-frontend"    "${TMP_DIR}/web"

rm -rf api bot web
mv "${TMP_DIR}/api" ./api
mv "${TMP_DIR}/bot" ./bot
mv "${TMP_DIR}/web" ./web

# Alt repolarin .git klasorlerini ve gereksiz/logo dosyalarini temizle
rm -rf api/.git bot/.git web/.git
rm -rf web/public/*.png web/public/*.jpg web/public/*.jpeg web/public/*.webp web/public/*.ico
rm -f web/package-lock.json

# KRITIK: api/appsettings.json icindeki gercek secretlari sifirla
cat << 'EOF' > api/appsettings.json
{
  "Jwt": {
    "Key": "CHANGE_ME_USE_A_LONG_RANDOM_SECRET_KEY_32_CHARS_MIN",
    "Issuer": "McPvpPlatform.Api",
    "Audience": "McPvpPlatform.Web"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Frontend": {
    "Url": "https://example.com"
  },
  "Discord": {
    "ClientId": "YOUR_DISCORD_CLIENT_ID",
    "ClientSecret": "YOUR_DISCORD_CLIENT_SECRET",
    "RedirectUri": "https://example.com/api/auth/discord/callback"
  },
  "Bridge": {
    "Secret": "YOUR_BRIDGE_SECRET"
  }
}
EOF

# bot/appsettings.json icindeki domain referanslarini genel hale getir
cat << 'EOF' > bot/appsettings.json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.Hosting.Lifetime": "Information",
      "System.Net.Http.HttpClient": "Warning"
    }
  },
  "Discord": {
    "BotToken": "",
    "GuildId": 0,
    "StaffRoleIds": [],
    "MediaRoleIds": []
  },
  "Api": {
    "BaseUrl": "https://example.com",
    "TimeoutSeconds": 10
  },
  "Bridge": {
    "Secret": ""
  },
  "Presence": {
    "RefreshIntervalSeconds": 45,
    "ServerIp": "play.example.com"
  },
  "Channels": {
    "StatusBoardChannelId": 0,
    "UhcResultsChannelId": 0,
    "ShopFeedChannelId": 0,
    "StreamsChannelId": 0,
    "FeedPollIntervalSeconds": 60,
    "StreamCooldownMinutes": 240
  },
  "RoleSync": {
    "Enabled": true,
    "IntervalMinutes": 5,
    "RoleMap": {
      "Owner": 0,
      "Admin": 0,
      "Moderator": 0,
      "Helper": 0,
      "Media": 0,
      "VIP": 0,
      "Player": 0
    }
  }
}
EOF

echo ""
echo "Tum dosyalar api/, bot/ ve web/ altina aktarildi ve secretlar temizlendi!"
echo "Simdi degisiklikleri kontrol edip pushlayabilirsin:"
echo "  git add ."
echo "  git commit -m \"feat: merge api, discord bot, and astro web into monorepo\""
echo "  git push origin main"
