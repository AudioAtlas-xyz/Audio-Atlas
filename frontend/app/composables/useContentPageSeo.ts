import { computed, onScopeDispose, toValue } from 'vue'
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

  // Built as one computed graph so the client can swap the whole thing when
  // the entity loads. The subject (genre or country) is its own node with an
  // explicit id, referenced from the page: passed inline as `about`, the
  // resolver would type it as an Organization and merge it into the site's
  // identity.
  useSchemaOrg(computed(() => {
    const s = seo()
    const self = s.breadcrumbs?.at(-1)
    const subjectId = s.about && self ? `${SITE_URL}${self.path}#subject` : undefined
    // Keyed on the entity's own URL: the module keys nodes on the path alone,
    // which is /genres for every genre, and merges same-id nodes, so the
    // shell's one-item trail and the loaded trail were concatenated.
    const breadcrumbId = self ? `${SITE_URL}${self.path}#breadcrumb` : undefined
    return [
      defineWebPage({
        '@type': s.pageType ?? 'WebPage',
        'name': s.title,
        'description': s.description,
        ...(subjectId ? { about: { '@id': subjectId } } : {}),
        ...(breadcrumbId ? { breadcrumb: { '@id': breadcrumbId } } : {})
      }),
      // No trail until the page knows what it is: a one-item placeholder
      // would be merged into the real trail once the entity loads.
      ...(breadcrumbId
        ? [defineBreadcrumb({
            '@id': breadcrumbId,
            'itemListElement': [
              { name: 'Home', item: `${SITE_URL}/` },
              ...(s.breadcrumbs ?? []).map(b => ({ name: b.name, item: `${SITE_URL}${b.path}` }))
            ]
          })]
        : []),
      ...(subjectId ? [{ ...s.about, '@id': subjectId }] : [])
    ]
  }))
}
