import type { MonthlyCost } from '~/types/dashboard'

/** A missing amount is "—", never zero: Azure not reporting is not the same as costing nothing. */
export function formatCost(amount: number | null | undefined, currency?: string | null): string {
  if (amount == null) return '—'
  if (!currency) return amount.toLocaleString('en-US', { maximumFractionDigits: 2 })
  return new Intl.NumberFormat('en-US', { style: 'currency', currency }).format(amount)
}

export interface CostBar {
  month: string
  label: string
  value: string
  heightPercent: number
  current: boolean
}

/** Bars for the monthly chart, oldest first. The last month is the one still running. */
export function costBars(months: MonthlyCost[]): CostBar[] {
  const max = Math.max(...months.map(m => m.amount ?? 0), 0)
  return months.map((m, i) => ({
    month: m.month,
    label: new Intl.DateTimeFormat('en-US', { month: 'short', timeZone: 'UTC' }).format(new Date(`${m.month}-01T00:00:00Z`)),
    // The chart heading carries the currency, and cents only matter on small bills:
    // six full amounts do not fit side by side on a phone.
    value: m.amount == null
      ? '—'
      : m.amount.toLocaleString('en-US', { maximumFractionDigits: Math.abs(m.amount) >= 100 ? 0 : 2 }),
    // Credits can make a month negative; there is no bar to draw for that, only the number.
    heightPercent: max > 0 ? Math.max((m.amount ?? 0) / max, 0) * 100 : 0,
    current: i === months.length - 1
  }))
}
