import { PackageOpen } from 'lucide-react'
import { useT } from '../i18n'
export default function EmptyState({title,description}){const t=useT();return <div className="flex flex-col items-center justify-center py-14 text-center"><div className="rounded-2xl bg-slate-100 p-4 text-slate-400"><PackageOpen size={28}/></div><h3 className="mt-3 font-bold text-slate-700">{t(title||'لا توجد بيانات')}</h3><p className="mt-1 text-sm text-slate-400">{t(description||'ابدأ بإضافة أول سجل ليظهر هنا')}</p></div>}
