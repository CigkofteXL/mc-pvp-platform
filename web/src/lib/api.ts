const ENV_API_URL = (import.meta.env.PUBLIC_API_URL || '').trim().replace(/\/$/, '');

// SSR (Node) ortamında backend'e yerel olarak localhost:5000'den,
// Tarayıcıda canlı domain üzerinden açıldığında aynı domain'den (same-origin) istek atar.
export function getApiBase(): string {
  if (ENV_API_URL) return ENV_API_URL;
  if (typeof window !== 'undefined') {
    const host = window.location.hostname;
    if (host !== 'localhost' && host !== '127.0.0.1') {
      return window.location.origin;
    }
  }
  return 'http://localhost:5000';
}

export const API_BASE = ENV_API_URL || 'http://localhost:5000';

export interface StoredUser {
  username: string;
  role: string;
  balance?: number;
  isMediaPlus?: boolean;
  favoriteKit?: string | null;
  discordTag?: string | null;
}

export interface KitBadgeMeta {
  key: string;
  label: string;
  shortLabel: string;
  icon: string;
  badgeClass: string;
  dotClass: string;
  description: string;
}

export const KIT_BADGES: Record<string, KitBadgeMeta> = {
  pot: {
    key: 'pot',
    label: 'PotPvP (Nodebuff)',
    shortLabel: 'PotPvP',
    icon: 'science',
    badgeClass: 'text-rose-300 border-rose-500/40 bg-rose-500/15',
    dotClass: 'bg-rose-400',
    description: 'Hızlı iksir & kesintisiz combo ustası'
  },
  uhc: {
    key: 'uhc',
    label: 'Build UHC',
    shortLabel: 'UHC',
    icon: 'local_fire_department',
    badgeClass: 'text-amber-300 border-amber-500/40 bg-amber-500/15',
    dotClass: 'bg-amber-400',
    description: 'Hardcore hayatta kalma & altın elma stratejisti'
  },
  nethpot: {
    key: 'nethpot',
    label: 'NethPot',
    shortLabel: 'NethPot',
    icon: 'whatshot',
    badgeClass: 'text-fuchsia-300 border-fuchsia-500/40 bg-fuchsia-500/15',
    dotClass: 'bg-fuchsia-400',
    description: 'Netherite dayanıklılığı ve uzun soluklu düello'
  },
  sword: {
    key: 'sword',
    label: 'Sword',
    shortLabel: 'Sword',
    icon: 'swords',
    badgeClass: 'text-sky-300 border-sky-500/40 bg-sky-500/15',
    dotClass: 'bg-sky-400',
    description: 'Saf kılıç mekaniği ve kritik zamanlama'
  },
  axe: {
    key: 'axe',
    label: 'Axe & Shield',
    shortLabel: 'Axe',
    icon: 'hardware',
    badgeClass: 'text-orange-300 border-orange-500/40 bg-orange-500/15',
    dotClass: 'bg-orange-400',
    description: 'Kalkan kıran ağır balta taktikleri'
  },
  crystal: {
    key: 'crystal',
    label: 'Crystal PvP',
    shortLabel: 'Crystal',
    icon: 'diamond',
    badgeClass: 'text-purple-300 border-purple-500/40 bg-purple-500/15',
    dotClass: 'bg-purple-400',
    description: 'End Crystal & patlayıcı arena uzmanı'
  },
  smp: {
    key: 'smp',
    label: 'SMP',
    shortLabel: 'SMP',
    icon: 'shield',
    badgeClass: 'text-emerald-300 border-emerald-500/40 bg-emerald-500/15',
    dotClass: 'bg-emerald-400',
    description: 'Zırh, totem ve hayatta kalma savaşı'
  },
  mace: {
    key: 'mace',
    label: 'Mace',
    shortLabel: 'Mace',
    icon: 'bolt',
    badgeClass: 'text-cyan-300 border-cyan-500/40 bg-cyan-500/15',
    dotClass: 'bg-cyan-400',
    description: 'Yüksekten darbe & rüzgar yükü uzmanı'
  },
  spear: {
    key: 'spear',
    label: 'Spear',
    shortLabel: 'Spear',
    icon: 'north_east',
    badgeClass: 'text-teal-300 border-teal-500/40 bg-teal-500/15',
    dotClass: 'bg-teal-400',
    description: 'Menzil ve hassas dürtme kontrolü'
  },
  speed: {
    key: 'speed',
    label: 'Speed',
    shortLabel: 'Speed',
    icon: 'speed',
    badgeClass: 'text-lime-300 border-lime-500/40 bg-lime-500/15',
    dotClass: 'bg-lime-400',
    description: 'Yüksek tempo & strafe refleksi'
  }
};

export function getKitBadge(kit?: string | null): KitBadgeMeta {
  const normalized = (kit || '').trim().toLowerCase();
  if (normalized && KIT_BADGES[normalized]) {
    return KIT_BADGES[normalized];
  }
  return {
    key: normalized || 'unknown',
    label: normalized ? normalized.toUpperCase() : 'Belirtilmedi',
    shortLabel: normalized ? normalized.toUpperCase() : 'Seçilmedi',
    icon: 'swords',
    badgeClass: 'text-gray-300 border-white/15 bg-white/5',
    dotClass: 'bg-gray-400',
    description: 'Profil ayarlarından favori kit seçilebilir'
  };
}

export function renderKitBadgeHtml(kit?: string | null, compact = false): string {
  const meta = getKitBadge(kit);
  const pad = compact ? 'px-2 py-0.5 text-[10px]' : 'px-3 py-1 text-[11px]';
  const iconSize = compact ? 'text-[12px]' : 'text-[14px]';
  return `<span class="inline-flex items-center gap-1.5 font-mono font-bold uppercase rounded-lg border ${pad} ${meta.badgeClass}" title="${escapeHtml(meta.description)}"><span class="material-symbols-outlined ${iconSize}">${escapeHtml(meta.icon)}</span><span>${escapeHtml(compact ? meta.shortLabel : meta.label)}</span></span>`;
}

export function escapeHtml(str: unknown): string {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

export function getToken(): string | null {
  if (typeof window === 'undefined') return null;
  return localStorage.getItem('revolt_token');
}

export function getStoredUser(): StoredUser | null {
  if (typeof window === 'undefined') return null;
  const raw = localStorage.getItem('revolt_user');
  if (!raw) return null;
  try {
    return JSON.parse(raw) as StoredUser;
  } catch {
    return null;
  }
}

export function setSession(token: string, user: StoredUser): void {
  if (typeof window === 'undefined') return;
  localStorage.setItem('revolt_token', token);
  localStorage.setItem('revolt_user', JSON.stringify(user));
}

export function clearSession(): void {
  if (typeof window === 'undefined') return;
  localStorage.removeItem('revolt_token');
  localStorage.removeItem('revolt_user');
}

export function authHeaders(json = false): Record<string, string> {
  const token = getToken();
  return {
    ...(json ? { 'Content-Type': 'application/json' } : {}),
    ...(token ? { Authorization: `Bearer ${token}` } : {})
  };
}

let isRedirecting401 = false;

export interface ApiFetchOptions {
  json?: boolean;
  redirectOn401?: boolean;
}

export async function apiFetch(
  path: string,
  init: RequestInit = {},
  options: ApiFetchOptions = {}
): Promise<Response> {
  const { json = false, redirectOn401 = true } = options;
  const base = getApiBase();
  const url = path.startsWith('http://') || path.startsWith('https://')
    ? path
    : `${base}${path.startsWith('/') ? path : `/${path}`}`;

  const mergedHeaders: Record<string, string> = {
    ...authHeaders(json),
    ...(init.headers as Record<string, string> | undefined)
  };

  const response = await fetch(url, {
    ...init,
    headers: mergedHeaders
  });

  if (response.status === 401 && typeof window !== 'undefined' && getToken()) {
    clearSession();
    window.dispatchEvent(new CustomEvent('revolt:unauthorized'));
    if (redirectOn401 && !isRedirecting401 && !window.location.pathname.startsWith('/login')) {
      isRedirecting401 = true;
      window.location.href = '/login?expired=1';
    }
  }

  return response;
}

/**
 * Canlı API (/api/auth/me) ile oturumu, rolü ve bakiyeyi teyit eder.
 * TokenVersion iptal edildiyse veya 401 dönerse oturumu temizler ve null döner.
 */
export async function syncSession(redirectOn401 = false): Promise<StoredUser | null> {
  const token = getToken();
  if (!token) return null;

  try {
    const res = await apiFetch('/api/auth/me', {}, { redirectOn401 });
    if (res.status === 401) {
      clearSession();
      return null;
    }
    if (!res.ok) return getStoredUser();

    const data = await res.json();
    if (!data?.username) return getStoredUser();

    const freshUser: StoredUser = {
      username: data.username,
      role: data.role || 'Oyuncu',
      balance: data.balance ?? 0,
      isMediaPlus: Boolean(data.isMediaPlus),
      favoriteKit: data.favoriteKit ?? null,
      discordTag: data.discordTag ?? null
    };
    localStorage.setItem('revolt_user', JSON.stringify(freshUser));
    return freshUser;
  } catch {
    return getStoredUser();
  }
}
