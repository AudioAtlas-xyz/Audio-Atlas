import { ref } from 'vue'

type AsyncDataResult<T> = {
  data: T
  pending: boolean
  error: Error | null
}

let routeState = {
  query: {} as Record<string, unknown>,
  params: {} as Record<string, unknown>,
  path: '/CountryPage',
  fullPath: '/CountryPage'
}
let navigations: string[] = []

let asyncDataOverride: AsyncDataResult<unknown> | null = null
let fetchCalls: string[] = []
let headEntries: Array<Record<string, unknown>> = []
let fetchImplementation = async <T>(_url: string): Promise<T> => null as T
let runtimeConfig = {
  public: {
    apiBase: '/api'
  }
}

// Create a mock API function that can be controlled in tests
let mockApiFunction = async <T>(_url: string): Promise<T> => null as T

export function __resetNuxtMocks() {
  routeState = {
    query: {},
    params: {},
    path: '/CountryPage',
    fullPath: '/CountryPage'
  }
  navigations = []
  asyncDataOverride = null
  fetchCalls = []
  headEntries = []
  fetchImplementation = async <T>(_url: string): Promise<T> => null as T
  runtimeConfig = {
    public: {
      apiBase: '/api'
    }
  }
  mockApiFunction = async <T>(_url: string): Promise<T> => null as T
}

export function __setRoute(query: Record<string, unknown>, fullPath = '/CountryPage', params: Record<string, unknown> = {}) {
  routeState = { query, params, path: fullPath.split('?')[0]!, fullPath }
}

export function __getNavigations() {
  return [...navigations]
}

export async function navigateTo(to: string) {
  navigations.push(to)
}

export function createError(input: { statusMessage?: string }) {
  return new Error(input.statusMessage)
}

export function __setAsyncDataResult(result: AsyncDataResult<unknown> | null) {
  asyncDataOverride = result
}

export function __setFetchImplementation(fn: typeof fetchImplementation) {
  fetchImplementation = fn
}

export function __getFetchCalls() {
  return [...fetchCalls]
}

export function __getHeadEntries() {
  return [...headEntries]
}

export function __setRuntimeConfig(config: typeof runtimeConfig) {
  runtimeConfig = config
}

export function __setMockApiFunction(fn: typeof mockApiFunction) {
  mockApiFunction = fn
}

export function useRoute() {
  return routeState
}

export function useRuntimeConfig() {
  return runtimeConfig
}

export function useApi() {
  return {
    api: mockApiFunction
  }
}

export async function useAsyncData<T>(
  _key: string,
  handler: () => Promise<T>,
  options?: { default?: () => T }
) {
  if (asyncDataOverride) {
    return {
      data: ref(asyncDataOverride.data as T),
      pending: ref(asyncDataOverride.pending),
      error: ref(asyncDataOverride.error),
      refresh: async () => {}
    }
  }

  const data = ref(options?.default?.() as T)
  const pending = ref(false)
  const error = ref<Error | null>(null)
  const refresh = async () => {
    try {
      const resolved = await handler()
      data.value = (resolved ?? options?.default?.()) as T
      error.value = null
    } catch (caught) {
      data.value = options?.default?.() as T
      error.value = caught as Error
    }
  }
  await refresh()
  return { data, pending, error, refresh }
}

export function useHead(input: Record<string, unknown> | (() => Record<string, unknown>)) {
  headEntries.push(typeof input === 'function' ? input() : input)
}

export async function $fetch<T>(url: string) {
  fetchCalls.push(url)
  return fetchImplementation<T>(url)
}
