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
    setLangState(persistLang(next))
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
