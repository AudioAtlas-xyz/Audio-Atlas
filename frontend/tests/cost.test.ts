import { describe, expect, it } from 'vitest'
import { costBars, formatCost } from '~/utils/cost'

describe('Azure cost figures', () => {
  it('formats in the currency Azure bills in', () => {
    expect(formatCost(1234.5, 'USD')).toBe('$1,234.50')
    expect(formatCost(41.5, 'DKK')).toContain('DKK')
    expect(formatCost(41.5, null)).toBe('41.5')
  })

  it('keeps unknown apart from zero', () => {
    expect(formatCost(null, 'USD')).toBe('—')
    expect(formatCost(0, 'USD')).toBe('$0.00')
  })

  it('scales bars to the dearest month and marks the running one', () => {
    const bars = costBars([
      { month: '2026-10', amount: null },
      { month: '2026-11', amount: 251.77 },
      { month: '2026-12', amount: 62.9425 }
    ])
    expect(bars.map(b => b.label)).toEqual(['Oct', 'Nov', 'Dec'])
    expect(bars.map(b => b.value)).toEqual(['—', '252', '62.94'])
    expect(bars.map(b => b.heightPercent)).toEqual([0, 100, 25])
    expect(bars.map(b => b.current)).toEqual([false, false, true])
  })

  it('survives months with nothing or only credits', () => {
    expect(costBars([{ month: '2026-12', amount: 0 }])[0]!.heightPercent).toBe(0)
    expect(costBars([{ month: '2026-12', amount: -5 }])[0]!.heightPercent).toBe(0)
  })
})
