import { useAsyncData, useApi } from '#imports'
import type { Grouping } from '~/types/grouping'

/**
 * The continent and region taxonomy with genre counts (/countries/groupings).
 *
 * One shared key, so the header menu, the browse pages and the globe's
 * continent panel reuse a single request and a single copy in the page
 * payload. A failed request leaves an empty list: callers fall back to the
 * fixed continent list rather than show nothing.
 */
export function useGroupings() {
  const { api } = useApi()
  return useAsyncData<Grouping[]>(
    'country-groupings',
    () => api<Grouping[]>('/countries/groupings'),
    { default: () => [] }
  )
}
