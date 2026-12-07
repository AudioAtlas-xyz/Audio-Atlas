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

  // Deployed as a pure static site (Azure Static Web Apps receives only .output/public,
  // no Node runtime). The default node-server preset only prerenders routes listed in
  // routeRules above and never emits sitemap.xml/robots.txt as files, which is why
  // Google Search Console could never fetch them. The static preset crawls the whole
  // app and writes every discoverable route (incl. sitemap.xml/robots.txt) to disk.
  nitro: {
    preset: 'static'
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

  // Genre and country pages only get their data in the browser (they are
  // query-string URLs on one prerendered shell), so their JSON-LD must update
  // on the client. In production the module freezes JSON-LD at render time
  // unless `reactive` is on, which left every genre page with the shell's
  // generic WebPage node and no DefinedTerm or breadcrumb.
  schemaOrg: {
    reactive: true
  },

  // Canonical URLs. Genre and country pages are addressed by query string
  // (/genres?genreId=…, /CountryPage?countryId=…), so those ids must survive
  // into the canonical; by default the module strips them, which made every
  // genre page declare itself a duplicate of the bare /genres shell. Paths are
  // also kept in their real case: /CountryPage and /browse/Africa are the URLs
  // the site links to, and a lowercased canonical pointed at different URLs.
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

  // The sitemap lists the prerendered pages: the static pages plus every
  // /browse/<continent|region> page, which the prerender crawler reaches from
  // the continent links on the home page.
  //
  // Genre and country pages are not listed. They live at query-string URLs on
  // a single prerendered shell, so their content only exists after JavaScript
  // runs. Listing them is part of the planned move to path-based pages
  // (/genre/<slug>, /country/<slug>), gated on curation coverage.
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
