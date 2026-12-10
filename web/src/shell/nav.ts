import { FlaskConical, LayoutDashboard, ShieldAlert, Table2, type LucideIcon } from 'lucide-react'

export interface NavItem {
  to: string
  label: string
  icon: LucideIcon
  /** Extra words the command palette matches on. */
  keywords: string[]
}

export const navItems: NavItem[] = [
  { to: '/', label: 'Dashboard', icon: LayoutDashboard, keywords: ['home', 'kpi', 'cash', 'forecast', 'exposure'] },
  { to: '/invoices', label: 'Receivables & payables', icon: Table2, keywords: ['invoices', 'grid', 'ar', 'ap', 'overdue'] },
  { to: '/limits', label: 'Limits & alerts', icon: ShieldAlert, keywords: ['alerts', 'breach', 'warning', 'acknowledge'] },
  { to: '/scenarios', label: 'Scenarios', icon: FlaskConical, keywords: ['fx', 'shock', 'what-if', 'eur', 'usd'] },
]
