import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { createRequire } from 'node:module'
import { describe, expect, it } from 'vitest'
import { NUXT_UI_ICONS } from '../app/utils/nuxtUiIcons'

// Every icon is bundled into the client at build time (see `icon` in
// nuxt.config.ts) and nothing is fetched when the page runs. A name that no
// installed icon set has would draw an empty square with no error anywhere,
// so this test is the only place a typo or a missing set shows up.

const require = createRequire(import.meta.url)
const sets = new Map<string, Set<string>>()
function iconSet(prefix: string): Set<string> | undefined {
  if (!sets.has(prefix)) {
    try {
      const json = require(`@iconify-json/${prefix}/icons.json`) as { icons: Record<string, unknown>, aliases?: Record<string, unknown> }
      sets.set(prefix, new Set([...Object.keys(json.icons), ...Object.keys(json.aliases ?? {})]))
    } catch {
      return undefined
    }
  }
  return sets.get(prefix)
}

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name)
    if (statSync(path).isDirectory()) return sourceFiles(path)
    return /\.(vue|ts)$/.test(name) ? [path] : []
  })
}

// i-lucide-x, i-heroicons-x-mark-20-solid, and the collection:name form.
const ICON = /['"`](i-(lucide|heroicons|simple-icons)-[a-z0-9-]+|(?:lucide|heroicons|simple-icons|ic|mdi):[a-z0-9-]+)['"`]/g
const KNOWN = ['lucide', 'heroicons', 'simple-icons']

function parse(name: string): { prefix: string, icon: string } {
  if (name.includes(':')) {
    const [prefix, icon] = name.split(':') as [string, string]
    return { prefix, icon }
  }
  const prefix = KNOWN.find(p => name.startsWith(`i-${p}-`))!
  return { prefix, icon: name.slice(prefix.length + 3) }
}

const used = sourceFiles(join(__dirname, '../app')).flatMap(file =>
  [...readFileSync(file, 'utf8').matchAll(ICON)].map(m => ({ file: file.split('/app/')[1], name: m[1]! }))
)

describe('icons', () => {
  it('finds the icons the app uses', () => {
    expect(used.length).toBeGreaterThan(20)
  })

  it.each([...used, ...NUXT_UI_ICONS.map(name => ({ file: 'utils/nuxtUiIcons.ts', name }))])(
    '$name in $file is in an installed icon set',
    ({ name }) => {
      const { prefix, icon } = parse(name)
      const set = iconSet(prefix)
      expect(set, `@iconify-json/${prefix} is not installed`).toBeDefined()
      expect(set!.has(icon), `${prefix} has no icon named ${icon}`).toBe(true)
    }
  )
})
