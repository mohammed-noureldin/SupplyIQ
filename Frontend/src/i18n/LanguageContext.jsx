import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import { applyDocumentLanguage, dirOf, getLang, setLang as persistLang, translate } from './language'

const LanguageContext = createContext(null)

const TITLES = {
  ar: 'SupplyIQ | إدارة المخزون والمشتريات',
  en: 'SupplyIQ | Inventory and Procurement',
}

export function LanguageProvider({ children }) {
  const [lang, setLangState] = useState(() => getLang())

  useEffect(() => {
    applyDocumentLanguage(lang)
    if (typeof document !== 'undefined') document.title = TITLES[lang] || TITLES.ar
  }, [lang])

  const setLang = useCallback((next) => {
    const previous = getLang()
    const applied = persistLang(next)
    setLangState(applied)
    // الصفحات بتجيب الداتا من الـAPI مرة واحدة وقت الفتح، والأسماء بقت بتيجي من
    // الباك إند حسب اللغة، فبعد التبديل بنعيد تحميل الصفحة عشان الداتا ترجع
    // باللغة الجديدة بدل ما تفضل بلغة قديمة لحد ما تفتح الصفحة تاني.
    if (applied !== previous && typeof window !== 'undefined') {
      window.location.reload()
    }
  }, [])

  const toggle = useCallback(() => {
    setLang(getLang() === 'ar' ? 'en' : 'ar')
  }, [setLang])

  const value = useMemo(() => {
    const t = (text, vars) => translate(text, vars)
    return { lang, dir: dirOf(lang), isRtl: lang !== 'en', setLang, toggle, t }
  }, [lang, setLang, toggle])

  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>
}

export function useLanguage() {
  const ctx = useContext(LanguageContext)
  if (!ctx) throw new Error('useLanguage must be used inside LanguageProvider')
  return ctx
}

export function useT() {
  return useLanguage().t
}
