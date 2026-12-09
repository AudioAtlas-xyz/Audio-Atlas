import { buildGenreSlugIndex } from './app/utils/genreSlug'
import { NUXT_UI_ICONS } from './app/utils/nuxtUiIcons'
import { SOCIAL_IMAGE } from './app/utils/socialImage'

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
 * Every genre and every country gets a prerendered page (/genre/<slug>,
 * /country/<slug>). The lists come from the live API when the site is built,
 * so a genre or country added later gets its static page (and its sitemap
 * entry) at the next frontend deploy, which runs nightly; until then its page
 * is still served, rendered in the browser.
 *
 * If a list cannot be fetched the build fails rather than shipping a sitemap
 * with those pages missing from it.
 */
async function slugPageRoutes(listPath: string, prefix: string): Promise<string[]> {
  const url = `${backendBaseUrl}/api${listPath}`
  let lastError: unknown
  // Up to ~3.5 minutes in all: long enough to outlast an API restart.
  for (let attempt = 1; attempt <= 6; attempt++) {
    try {
      const res = await fetch(url)
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      const items = await res.json() as Array<{ id: string, name: string }>
      if (!Array.isArray(items) || items.length === 0) throw new Error('the API returned an empty list')
      const { entries, collisions } = buildGenreSlugIndex(items)
      for (const c of collisions) {
        console.warn(`[slug-pages] DataQuality: ${c.names.map(n => `"${n}"`).join(', ')} share the slug "${c.slug}"; only the first gets ${prefix}/${c.slug}`)
      }
      console.info(`[slug-pages] prerendering ${entries.length} ${prefix}/ pages from ${url}`)
      return entries.map(e => `${prefix}/${e.slug}`)
    } catch (err) {
      lastError = err
      await new Promise(r => setTimeout(r, attempt * 10000))
    }
  }
  throw new Error(`[slug-pages] could not load ${url}: ${lastError instanceof Error ? lastError.message : String(lastError)}`)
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
      // Every page's link preview uses the same picture unless a page sets
      // its own. Genre and country pages used to have none at all.
      meta: [
        { property: 'og:image', content: SOCIAL_IMAGE.url },
        { property: 'og:image:width', content: String(SOCIAL_IMAGE.width) },
        { property: 'og:image:height', content: String(SOCIAL_IMAGE.height) },
        { property: 'og:image:type', content: SOCIAL_IMAGE.type },
        { property: 'og:image:alt', content: SOCIAL_IMAGE.alt },
        { name: 'twitter:card', content: 'summary_large_image' },
        { name: 'twitter:image', content: SOCIAL_IMAGE.url },
        { name: 'twitter:image:alt', content: SOCIAL_IMAGE.alt }
      ],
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

  // Nuxt UI otherwise generates the styles of every one of its components
  // (about 200 KB of CSS before compression). With detection on, only the
  // components the app actually uses are included.
  ui: {
    experimental: {
      componentDetection: true
    }
  },

  // Icons. The site is a static build with no server, so the icon module's
  // default (fetch an icon from /api/_nuxt_icon the first time it is shown)
  // got a 404 and drew nothing: every icon that appears only after a click
  // (the menu's close button, the country panel, the player bar, the admin
  // tools) was an empty square. Every icon the app names is bundled into the
  // client instead, and nothing is fetched at run time. tests/icons.spec.ts
  // fails if the app names an icon that no installed icon set has.
  icon: {
    provider: 'none',
    fallbackToApi: false,
    clientBundle: {
      scan: true,
      icons: NUXT_UI_ICONS,
      sizeLimitKb: 128
    }
  },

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
    '/submission-suggest': { robots: false },
    // Personal and private: a static shell filled in the browser, never indexed.
    '/saved': { prerender: true, robots: false },
    '/contributions': { prerender: true, robots: false }
  },

  compatibilityDate: '2025-01-15',

  hooks: {
    async 'prerender:routes'({ routes }) {
      routes.add('/genre-slugs.json')
      routes.add('/country-slugs.json')
      for (const route of await slugPageRoutes('/genres', '/genre')) routes.add(route)
      for (const route of await slugPageRoutes('/countries/all', '/country')) routes.add(route)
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
      // ~750 genre and ~220 country pages, each one API request.
      concurrency: 6,
      // A page whose API request fails is retried. The API returns 500s for
      // a minute or two while App Service restarts after a backend deploy,
      // and a frontend build running at the same time used to fail on it.
      retry: 6,
      retryDelay: 20000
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
      'Geist': [400, 500, 600],
      'Newsreader': [400, 500]
    }
  },

  // Runtime OG image generation is disabled — we serve a static /og-image.png instead.
  ogImage: {
    enabled: false
  },

  // Genre and country pages refresh their data in the browser after load (and
  // the old query-string addresses only ever get it there), so JSON-LD must
  // update on the client. In production the module freezes JSON-LD at render
  // time unless `reactive` is on.
  schemaOrg: {
    reactive: true
  },

  // Canonical URLs. genreId and countryId are kept for the old query-string
  // addresses (/genres?genreId=…, /CountryPage?countryId=…), which now forward
  // to /genre/<slug> and /country/<slug>. Paths are also kept in their real
  // case: /browse/North%20America is the URL the site links to, and a
  // lowercased canonical pointed at a different URL.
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
  // /browse/<continent|region> page, and every /genre/<slug> and
  // /country/<slug> page (see slugPageRoutes above). A genre page whose
  // description is under MIN_INDEXABLE_DESCRIPTION_LENGTH, and a country page
  // with no documented genres, is prerendered with `noindex`, and the sitemap
  // module leaves any prerendered page marked noindex out, so those stay out
  // of the sitemap until they gain content and the site is rebuilt.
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
