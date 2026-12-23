import type { APIRoute } from 'astro';

export const prerender = false;

const STATIC_ROUTES = [
  { path: '/', priority: '1.0', changefreq: 'daily' },
  { path: '/leaderboard', priority: '0.9', changefreq: 'daily' },
  { path: '/tournaments', priority: '0.9', changefreq: 'daily' },
  { path: '/shop', priority: '0.9', changefreq: 'weekly' },
  { path: '/news', priority: '0.8', changefreq: 'daily' },
  { path: '/support', priority: '0.8', changefreq: 'weekly' },
  { path: '/sales-policy', priority: '0.4', changefreq: 'monthly' },
  { path: '/privacy', priority: '0.4', changefreq: 'monthly' }
];

const SITEMAP_NS = ['http:/', 'www.sitemaps.org', 'schemas', 'sitemap', '0.9'].join('/');

export const GET: APIRoute = ({ url }) => {
  const origin = url.origin;
  const lastmod = new Date().toISOString().split('T')[0];

  const urlsXml = STATIC_ROUTES.map(
    (r) => `  <url>
    <loc>${origin}${r.path}</loc>
    <lastmod>${lastmod}</lastmod>
    <changefreq>${r.changefreq}</changefreq>
    <priority>${r.priority}</priority>
  </url>`
  ).join('\n');

  const xml = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="${SITEMAP_NS}">
${urlsXml}
</urlset>`;

  return new Response(xml, {
    headers: {
      'Content-Type': 'application/xml; charset=utf-8',
      'Cache-Control': 'public, max-age=3600'
    }
  });
};
