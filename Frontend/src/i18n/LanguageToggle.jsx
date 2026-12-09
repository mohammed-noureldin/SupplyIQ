import { Languages } from 'lucide-react'
import { useLanguage } from './LanguageContext'

// زرار واحد بيقلب الموقع عربي/إنجليزي، وبيقلب الاتجاه معاه.
export default function LanguageToggle({ className = '' }) {
  const { lang, toggle, t } = useLanguage()
  const label = t('تغيير اللغة')

  return (
    <button
      type="button"
      onClick={toggle}
      title={label}
      aria-label={label}
      className={'flex items-center gap-1.5 rounded-xl bg-slate-50 px-3 py-2.5 text-xs font-bold text-slate-500 transition hover:bg-teal-50 hover:text-teal-700 ' + className}
    >
      <Languages size={17} />
      <span>{lang === 'ar' ? 'EN' : 'عربي'}</span>
    </button>
  )
}
