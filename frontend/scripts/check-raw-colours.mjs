#!/usr/bin/env node
/**
 * Fails the build if a component sets a colour without a token.
 *
 * Raw colours are how the design drifted: 59 different hex values had spread
 * across 36 files, and the contrast checker cannot see them, which is how a
 * 3.0:1 grey shipped as text in 11 places. Every colour now comes from
 * app/assets/css/main.css, so a theme change is a change of token values.
 *
 * - A hex colour (#abc, #aabbcc) in a .vue file fails, outside comments.
 * - rgb()/rgba()/hsl()/hsla() are counted against a ceiling that only goes
 *   down. They are mostly translucent glass and glow effects, which the
 *   redesign removes; lower RGBA_CEILING as they go.
 *
 * Globe.vue is exempt: three.js and globe.gl take literal colour strings, not
 * CSS variables.
 *
 * Run: npm run check:colours
 */
import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(fileURLToPath(new URL('.', import.meta.url)), '..')
const SCAN_DIR = join(root, 'app')
const EXEMPT = new Set(['app/components/Globe.vue'])
const RGBA_CEILING = 108

function walk(dir, out = []) {
  for (const entry of readdirSync(dir)) {
    const full = join(dir, entry)
    if (statSync(full).isDirectory()) walk(full, out)
    else if (full.endsWith('.vue')) out.push(full)
  }
  return out
}

/** Blank out comments but keep line numbers. */
function stripComments(src) {
  const blank = s => s.replace(/[^\n]/g, ' ')
  return src
    .replace(/<!--[\s\S]*?-->/g, blank)
    .replace(/\/\*[\s\S]*?\*\//g, blank)
    .replace(/(^|[^:'"])\/\/[^\n]*/g, (m, p) => p + blank(m.slice(p.length)))
}

const hexPattern = /(?<![\w&])#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b/g
const fnPattern = /\b(?:rgba?|hsla?)\(/g

const hexHits = []
let fnCount = 0

for (const file of walk(SCAN_DIR)) {
  const rel = relative(root, file)
  if (EXEMPT.has(rel)) continue
  const src = stripComments(readFileSync(file, 'utf8'))
  const lines = src.split('\n')
  lines.forEach((line, i) => {
    for (const m of line.matchAll(hexPattern)) hexHits.push(`${rel}:${i + 1}  ${m[0]}`)
  })
  fnCount += [...src.matchAll(fnPattern)].length
}

let failed = false
if (hexHits.length) {
  failed = true
  console.error(`${hexHits.length} raw hex colour(s) in components:\n`)
  for (const h of hexHits) console.error(`  ${h}`)
  console.error('\nUse a token from app/assets/css/main.css instead: var(--color-…) in CSS, or a utility such as text-meta.')
}
if (fnCount > RGBA_CEILING) {
  failed = true
  console.error(`\n${fnCount} rgb/rgba/hsl colours in components, above the ceiling of ${RGBA_CEILING}. Use a token, or a token with an opacity modifier (bg-aurora/10).`)
}
if (failed) process.exit(1)

console.log(`No raw hex colours in components. rgb/rgba/hsl: ${fnCount} (ceiling ${RGBA_CEILING}).`)
