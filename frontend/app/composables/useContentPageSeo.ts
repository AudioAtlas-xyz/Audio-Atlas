import { onScopeDispose, toValue } from 'vue'
import type { MaybeRefOrGetter } from 'vue'
import { injectHead, useHead, useSchemaOrg, useSeoMeta, defineBreadcrumb, defineWebPage } from '#imports'
import { SITE_URL } from '~/utils/seo'

export interface ContentPageSeo {
  /** Page title without the site name; the SEO module appends " | Audio Atlas". */
  title: string
  /** Meta description, already trimmed to length. */
  description: string
  /** False serves `noindex, follow` (thin content, failed fetch). */
  indexable: boolean
  /**
   * Whether the page has resolved to a real entity. While false (the
   * prerendered `/genres` and `/CountryPage` shells, which have no id because
   * static hosting ignores the query string) the canonical tag is left out.
   * A raw-HTML canonical of `/genres` would otherwise tell Google every genre
   * page is a duplicate of the bare shell.
   */
  entityLoaded: boolean
  /** Breadcrumb trail for structured data, excluding Home. Paths are site-relative. */
  breadcrumbs?: Array<{ name: string, path: string }>
  /** schema.org WebPage subtype. Read once at setup; must not change. */
  pageType?: 'WebPage' | 'CollectionPage' | 'ItemPage'
  /** schema.org node the page is about (DefinedTerm for a genre, Country for a country). */
  about?: Record<string, unknown>
}

/**
 * Title, description, robots, canonical and JSON-LD for the data-driven
 * content pages (genre, country, browse). Static pages use `useSeoMeta` directly.
 */
export function useContentPageSeo(input: MaybeRefOrGetter<ContentPageSeo>) {
  const seo = () => toValue(input)

  useSeoMeta({
    title: () => seo().title,
    description: () => seo().description,
    ogTitle: () => seo().title,
    ogDescription: () => seo().description,
    twitterTitle: () => seo().title,
    twitterDescription: () => seo().description
  })

  useHead({
    meta: [
      () => {
        const s = seo()
        if (s.entityLoaded) return s.indexable ? undefined : { name: 'robots', content: 'noindex, follow' }
        // An unresolved page is downgraded on the client only. A noindex in
        // the prerendered shell would stop Google rendering it at all, which
        // for the query-string routes would drop every genre and country page.
        return import.meta.client ? { name: 'robots', content: 'noindex, follow' } : undefined
      }
    ]
  })

  // Remove the module's automatic canonical/og:url until the entity is known.
  const head = injectHead()
  const unhook = head.hooks?.hook('tags:resolve', (ctx: { tags: Array<{ tag: string, props: Record<string, unknown> }> }) => {
    if (seo().entityLoaded) return
    ctx.tags = ctx.tags.filter(t =>
      !(t.tag === 'link' && t.props.rel === 'canonical')
      && !(t.tag === 'meta' && t.props.property === 'og:url')
    )
  })
  if (unhook) onScopeDispose(unhook)

  useSchemaOrg([
    defineWebPage({
      // Fixed per page, so read once rather than as a getter.
      '@type': seo().pageType ?? 'WebPage',
      'name': () => seo().title,
      'description': () => seo().description,
      'about': () => seo().about
    }),
    defineBreadcrumb({
      itemListElement: () => [
        { name: 'Home', item: `${SITE_URL}/` },
        ...(seo().breadcrumbs ?? []).map(b => ({ name: b.name, item: `${SITE_URL}${b.path}` }))
      ]
    })
  ])
}
