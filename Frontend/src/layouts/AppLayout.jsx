import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { Activity, Bell, Boxes, Building2, ChevronLeft, ClipboardList, FileText, LayoutDashboard, LogOut, Menu, Package, ShoppingCart, Tags, Truck, Users, Warehouse } from 'lucide-react'
import { useState } from 'react'
import { useApp } from '../context/AppContext'
import { roleLabel } from '../lib/utils'
import { LanguageToggle, locale, useT } from '../i18n'

const nav = [
  { to: '/', label: 'لوحة التحكم', icon: LayoutDashboard },
  { to: '/products', label: 'المنتجات', icon: Package },
  { to: '/categories', label: 'التصنيفات', icon: Tags },
  { to: '/warehouses', label: 'المخازن', icon: Warehouse },
  { to: '/stock', label: 'أرصدة المخزون', icon: Boxes },
  { to: '/suppliers', label: 'الموردون', icon: Truck },
  { to: '/purchase-requests', label: 'طلبات الشراء', icon: ClipboardList, roles: ['Manager', 'PurchasingOfficer'] },
  { to: '/purchase-orders', label: 'أوامر الشراء والاستلام', icon: ShoppingCart },
  { to: '/recommendations', label: 'التوصيات', icon: Activity },
  { to: '/reports', label: 'التقارير', icon: FileText },
  { to: '/users', label: 'المستخدمون', icon: Users, manager: true },
]

export default function AppLayout() {
  const t = useT()
  const { user, logout } = useApp()
  const [mobileOpen, setMobileOpen] = useState(false)
  const navigate = useNavigate()
  const location = useLocation()
  const current = nav.find(x => x.to === location.pathname)
<<<<<<< HEAD
  const items = nav.filter(x => (!x.manager || user?.role === 'Manager') && (!x.roles || x.roles.includes(user?.role)))
=======
  const items = nav.filter(x => {
    if (x.manager && user?.role !== 'Manager') return false
    if (x.roles && !x.roles.includes(user?.role)) return false
    return true
  })
>>>>>>> origin/main

  const side = (
    <>
      <div className="flex h-[76px] items-center gap-3 border-b border-white/10 px-6">
        <div className="flex h-11 w-11 items-center justify-center rounded-2xl bg-teal-400 text-slate-950"><Boxes size={24} /></div>
        <div>
          <div className="text-xl font-extrabold tracking-tight text-white">Supply<span className="text-teal-300">IQ</span></div>
          <div className="text-[10px] text-slate-400">INVENTORY INTELLIGENCE</div>
        </div>
      </div>
      <div className="px-4 py-5">
        <div className="rounded-2xl border border-white/10 bg-white/5 p-3">
          <div className="flex items-center gap-2">
            <Building2 size={16} className="text-teal-300" />
            <span className="text-xs font-bold text-slate-200">{t('الشركة الحالية')}</span>
          </div>
          <p className="mt-2 truncate text-sm font-bold text-white">{user?.companyName || t('شركتي')}</p>
          <p className="mt-1 text-[10px] text-slate-400">{t('رقم الشركة: {{p1}}', { p1: user?.companyId ?? '—' })}</p>
        </div>
      </div>
      <nav className="flex-1 space-y-1 overflow-y-auto px-3 pb-5 scrollbar-thin">
        {items.map(item => (
          <NavLink
            key={item.to}
            to={item.to}
            end={item.to === '/'}
            onClick={() => setMobileOpen(false)}
            className={({ isActive }) => `group flex items-center gap-3 rounded-xl px-3 py-3 text-sm font-semibold transition ${isActive ? 'bg-teal-500 text-white shadow-lg shadow-teal-950/20' : 'text-slate-400 hover:bg-white/5 hover:text-white'}`}
          >
            <item.icon size={18} />
            <span className="flex-1">{t(item.label)}</span>
            {location.pathname === item.to && <ChevronLeft size={15} />}
          </NavLink>
        ))}
      </nav>
      <div className="border-t border-white/10 p-4">
        <div className="mb-3 flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-full bg-gradient-to-br from-teal-300 to-cyan-500 font-extrabold text-slate-900">{user?.fullName?.slice(0, 1) || t('م')}</div>
          <div className="min-w-0 flex-1">
            <p className="truncate text-sm font-bold text-white">{user?.fullName}</p>
            <p className="text-[11px] text-slate-400">{roleLabel(user?.role)}</p>
          </div>
        </div>
        <button onClick={() => { logout(); navigate('/login') }} className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-sm font-semibold text-slate-400 hover:bg-rose-500/10 hover:text-rose-300">
          <LogOut size={17} /> {t('تسجيل الخروج')}
        </button>
      </div>
    </>
  )

  return (
    <div className="min-h-screen bg-[#f5f8fa] md:flex">
      <aside className="app-sidebar fixed inset-y-0 right-0 z-40 hidden w-[270px] flex-col bg-[#122b3a] md:flex">{side}</aside>
      {mobileOpen && (
        <div className="fixed inset-0 z-50 md:hidden">
          <div className="absolute inset-0 bg-black/40" onClick={() => setMobileOpen(false)} />
          <aside className="app-drawer absolute inset-y-0 right-0 flex w-[285px] flex-col bg-[#122b3a]">{side}</aside>
        </div>
      )}
      <main className="app-main min-w-0 flex-1 md:mr-[270px]">
        <header className="sticky top-0 z-30 flex h-[76px] items-center justify-between border-b border-slate-100 bg-white/90 px-4 backdrop-blur md:px-8">
          <div className="flex items-center gap-3">
            <button className="btn-ghost md:hidden" onClick={() => setMobileOpen(true)}><Menu size={22} /></button>
            <div>
              <p className="text-xs text-slate-400">SupplyIQ / {t(current?.label || 'الرئيسية')}</p>
              <p className="font-bold text-slate-700">{t(current?.label || 'لوحة التحكم')}</p>
            </div>
          </div>
          <div className="flex items-center gap-2">
            <LanguageToggle />
            <div className="hidden rounded-xl bg-slate-50 px-3 py-2 text-xs text-slate-500 sm:block">
              {new Date().toLocaleDateString(locale(), { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })}
            </div>
            <button className="relative rounded-xl bg-slate-50 p-2.5 text-slate-500 hover:bg-teal-50 hover:text-teal-700" onClick={() => navigate('/recommendations')}>
              <Bell size={19} />
              <span className="absolute right-2 top-2 h-2 w-2 rounded-full bg-rose-500 ring-2 ring-white" />
            </button>
            <div className="hidden h-9 w-9 items-center justify-center rounded-full bg-teal-100 font-bold text-teal-800 sm:flex">{user?.fullName?.slice(0, 1)}</div>
          </div>
        </header>
        <div className="mx-auto max-w-[1600px] p-4 md:p-8"><Outlet /></div>
        <footer className="px-8 pb-6 text-center text-[11px] text-slate-400">{t('SupplyIQ · نظام إدارة المخزون والمشتريات · DEPI Full Stack .NET')}</footer>
      </main>
    </div>
  )
}
