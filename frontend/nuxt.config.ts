import { buildGenreSlugIndex } from './app/utils/genreSlug'

const productionBackendBaseUrl = 'https://api-audioatlas.azurewebsites.net'
const localBackendBaseUrl = 'http://localhost:5000'
const defaultBackendBaseUrl = process.env.NODE_ENV === 'production'
  ? productionBackendBaseUrl
  : localBackendBaseUrl
const backendBaseUrl = (process.env.NUXT_PUBLIC_BACKEND_BASE_URL || defaultBackendBaseUrl).replace(/\/+$/, '')
const apiBase = (process.env.NUXT_PUBLIC_API_BASE || (process.env.NODE_ENV === 'production'
  ? `${backendBaseUrl}/api`
  : '/api')).replace(/\/+$/, '')
const apiProxyTarget = (process.env.NUXT_API_PROXY_TARGET || defaultBackendBaseUrl).replace(/\/+$/, '')

/**
 * Every genre gets a prerendered page at /genre/<slug>. The list comes from
 * the live API when the site is built, so a genre added later gets its static
 * page (and its sitemap entry) at the next frontend deploy; until then its
 * page is still served, rendered in the browser.
 *
 * If the list cannot be fetched the build fails rather than shipping a sitemap
 * with every genre missing from it.
 */
async function genrePageRoutes(): Promise<string[]> {
  const url = `${backendBaseUrl}/api/genres`
  let lastError: unknown
  for (let attempt = 1; attempt <= 4; attempt++) {
    try {
      const res = await fetch(url)
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      const genres = await res.json() as Array<{ id: string, name: string }>
      if (!Array.isArray(genres) || genres.length === 0) throw new Error('the API returned no genres')
      const { entries, collisions } = buildGenreSlugIndex(genres)
      for (const c of collisions) {
        console.warn(`[genre-pages] DataQuality: genres ${c.names.map(n => `"${n}"`).join(', ')} share the slug "${c.slug}"; only the first gets /genre/${c.slug}`)
      }
      console.info(`[genre-pages] prerendering ${entries.length} genre pages from ${url}`)
      return entries.map(e => `/genre/${e.slug}`)
    } catch (err) {
      lastError = err
      await new Promise(r => setTimeout(r, attempt * 2000))
    }
  }
  throw new Error(`[genre-pages] could not load the genre list from ${url}: ${lastError instanceof Error ? lastError.message : String(lastError)}`)
}

export default defineNuxtConfig({
  modules: [
    '@nuxt/ui',
    '@nuxt/eslint',
    '@nuxtjs/google-fonts',
    '@nuxtjs/seo'
  ],

  app: {
    head: {
      link: [
        { rel: 'icon', type: 'image/x-icon', href: '/favicon.ico' },
        { rel: 'icon', type: 'image/svg+xml', href: '/favicon.svg' },
        { rel: 'icon', type: 'image/png', sizes: '96x96', href: '/favicon-96x96.png' },
        { rel: 'apple-touch-icon', sizes: '180x180', href: '/apple-touch-icon.png' },
        { rel: 'manifest', href: '/site.webmanifest' }
      ]
    }
  },

  devtools: {
    enabled: true
  },

  css: ['~/assets/css/main.css'],

  site: {
    url: 'https://audioatlas.xyz',
    name: 'Audio Atlas',
    description: 'Explore, discover and contribute to a living map of the world\'s music genres — from Afrobeats to Zydeco.',
    defaultLocale: 'en'
  },

  colorMode: {
    preference: 'dark',
    fallback: 'dark',
    storageKey: 'aa-color-mode'
  },

  runtimeConfig: {
    apiProxyTarget,

    public: {
      apiBase,
      backendBaseUrl
    }
  },

  routeRules: {
    '/': { prerender: true },
    '/privacy-policy': { prerender: true },
    '/about': { prerender: true },
    '/contribution-guidelines': { prerender: true },
    // '/explore' is now a redirect to '/', handled by a 301 in
    // staticwebapp.config.json before it ever reaches Nuxt. Prerendering it
    // would only emit a stub page for a route that should never render.
    '/explore': { redirect: '/' },
    '/genres': { ssr: true },
    '/auth/callback': { ssr: false },
    // Sign-in-gated forms: nothing for a search result to show.
    '/submission-form': { robots: false },
    '/submission-form3': { robots: false },
    '/submission-suggest': { robots: false }
  },

  compatibilityDate: '2025-01-15',

  hooks: {
    async 'prerender:routes'({ routes }) {
      routes.add('/genre-slugs.json')
      for (const route of await genrePageRoutes()) routes.add(route)
    }
  },

  // Deployed as a pure static site (Azure Static Web Apps receives only .output/public,
  // no Node runtime). The default node-server preset only prerenders routes listed in
  // routeRules above and never emits sitemap.xml/robots.txt as files, which is why
  // Google Search Console could never fetch them. The static preset crawls the whole
  // app and writes every discoverable route (incl. sitemap.xml/robots.txt) to disk.
  nitro: {
    preset: 'static',
    prerender: {
      // ~750 genre pages, each one API request. One at a time took minutes.
      concurrency: 6
    }
  },

  vite: {
    optimizeDeps: {
      include: [
        'globe.gl',
        '@vue/devtools-core',
        '@vue/devtools-kit',
        'three'
      ]
    }
  },

  eslint: {
    config: {
      stylistic: {
        commaDangle: 'never',
        braceStyle: '1tbs'
      }
    }
  },

  // @nuxt/fonts (pulled in by Nuxt UI) preloaded only the Vietnamese subset of
  // Space Grotesk 400, a file almost no page uses, ahead of everything else on
  // the critical path. The faces load on demand through unicode-range instead.
  fonts: {
    defaults: {
      preload: false
    }
  },

  googleFonts: {
    families: {
      'Space Grotesk': [300, 400, 500, 600],
      'Space Mono': [400, 700]
    }
  },

  // Runtime OG image generation is disabled — we serve a static /og-image.png instead.
  ogImage: {
    enabled: false
  },

  // Country pages (and the old /genres?genreId= address) only get their data
  // in the browser: they are query-string URLs on one prerendered shell, so
  // their JSON-LD must update on the client. In production the module freezes
  // JSON-LD at render time unless `reactive` is on, which left every such page
  // with the shell's generic WebPage node.
  schemaOrg: {
    reactive: true
  },

  // Canonical URLs. Country pages are addressed by query string
  // (/CountryPage?countryId=…), so that id must survive into the canonical; by
  // default the module strips it, which made every country page declare itself
  // a duplicate of the bare shell. genreId is kept for the old genre address,
  // which now forwards to /genre/<slug>. Paths are also kept in their real
  // case: /CountryPage and /browse/Africa are the URLs the site links to, and a
  // lowercased canonical pointed at different URLs.
  seo: {
    canonicalQueryWhitelist: ['genreId', 'countryId'],
    canonicalLowercase: false
  },

  // No static robots.txt exists. The robots module generates one and adds a Sitemap directive.
  // If AI content-signal directives are needed in future, configure them here via the `robots` key
  // rather than a static file so the Sitemap line is never lost.
  robots: {
    disallow: ['/admin', '/auth/callback'],
    sitemap: 'https://audioatlas.xyz/sitemap.xml'
  },

  // Real URLs here are mixed case (/CountryPage, /browse/North%20America) and
  // the canonical tags keep that case, so the lowercase-links advice does not apply.
  linkChecker: {
    skipInspections: ['no-uppercase-chars']
  },

  // The sitemap lists the prerendered pages: the static pages, every
  // /browse/<continent|region> page, and every /genre/<slug> page (see
  // genrePageRoutes above). A genre page whose description is under
  // MIN_INDEXABLE_DESCRIPTION_LENGTH is prerendered with `noindex`, and the
  // sitemap module leaves any prerendered page marked noindex out, so thin
  // genres stay out of the sitemap until they are enriched and the site is
  // rebuilt.
  //
  // Country pages are not listed yet. They still live at query-string URLs on
  // a single prerendered shell (/CountryPage?countryId=…).
  sitemap: {
    strictNuxtContentPaths: false,
    exclude: [
      '/admin/**',
      '/auth/callback',
      '/CountryPage',
      '/genres',
      '/explore',
      '/submission-form',
      '/submission-form3',
      '/submission-suggest'
    ]
  }
})
