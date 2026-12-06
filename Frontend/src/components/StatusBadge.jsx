import { statusClass,statusLabel } from '../lib/utils'
export default function StatusBadge({status}){return <span className={`badge ${statusClass(status)}`}>{statusLabel(status)}</span>}
