import type { APIRoute } from 'astro';

export const prerender = false;

export const GET: APIRoute = ({ url }) => {
  const origin = url.origin;
  const content = [
    'User-agent: *',
    'Allow: /',
    'Disallow: /panel/',
    'Disallow: /profile/me',
    'Disallow: /login',
    '',
    `Sitemap: ${origin}/sitemap.xml`
  ].join('\n');

  return new Response(content, {
    headers: {
      'Content-Type': 'text/plain; charset=utf-8',
      'Cache-Control': 'public, max-age=3600'
    }
  });
};
