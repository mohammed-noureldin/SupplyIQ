import { Search } from 'lucide-react'
import { useT } from '../i18n'
export default function SearchBar({value,onChange,placeholder}){const t=useT();return <div className="relative min-w-[210px] flex-1"><Search size={17} className="search-bar-icon absolute right-3 top-1/2 -translate-y-1/2 text-slate-400"/><input className="search-bar-input field pr-10" value={value} onChange={e=>onChange(e.target.value)} placeholder={t(placeholder||'ابحث...')}/></div>}
