import { statusClass, statusLabel } from '../lib/utils'
import { useT } from '../i18n'
export default function StatusBadge({status}){const t=useT();return <span className={`badge ${statusClass(status)}`}>{t(statusLabel(status))}</span>}
