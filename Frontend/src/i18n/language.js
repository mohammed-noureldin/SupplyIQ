// محرك الترجمة: اللغة الحالية، الحفظ في المتصفح، وتبديل اتجاه الصفحة.
// المفتاح في قاموس الترجمة هو النص العربي نفسه، فلو الترجمة ناقصة بيرجع العربي
// زي ما هو — يعني اللغة العربية مستحيل تتغير بسبب ترجمة ناقصة.

import { en } from './dictionary'

const STORAGE_KEY = 'supplyiq_lang'
const listeners = new Set()

function readStored() {
  try {
    if (typeof localStorage === 'undefined') return 'ar'
    return localStorage.getItem(STORAGE_KEY) === 'en' ? 'en' : 'ar'
  } catch {
    return 'ar'
  }
}

let current = readStored()

export function getLang() {
  return current
}

export function isEnglish() {
  return current === 'en'
}

// تنسيق الأرقام والتواريخ بيتبع اللغة كمان، عشان الإنجليزي ميعرضش أرقام عربية.
export function locale() {
  return current === 'en' ? 'en-GB' : 'ar-EG'
}

export function dirOf(lang = current) {
  return lang === 'en' ? 'ltr' : 'rtl'
}

export function applyDocumentLanguage(lang = current) {
  if (typeof document === 'undefined') return
  document.documentElement.lang = lang
  document.documentElement.dir = dirOf(lang)
}

// t('نص عربي') أو t('فيها {{count}} صنف', { count })
export function translate(text, vars) {
  if (text === null || text === undefined || text === '') return text
  const source = String(text)
  let out = current === 'en' ? en[source] ?? source : source
  if (vars) {
    for (const key of Object.keys(vars)) {
      const value = vars[key]
      out = out.split('{{' + key + '}}').join(value === null || value === undefined ? '' : String(value))
    }
  }
  return out
}

export function setLang(lang) {
  const next = lang === 'en' ? 'en' : 'ar'
  if (next === current) return next
  current = next
  try {
    localStorage.setItem(STORAGE_KEY, next)
  } catch {
    // التخزين مقفول في المتصفح؟ بنكمل باللغة الجديدة في الجلسة الحالية.
  }
  applyDocumentLanguage(next)
  for (const fn of listeners) fn(next)
  return next
}

export function subscribeLang(fn) {
  listeners.add(fn)
  return () => listeners.delete(fn)
}
