import Modal from './Modal'
import { useT } from '../i18n'
export default function ConfirmDialog({open,onClose,onConfirm,title,message}){const t=useT();return <Modal open={open} onClose={onClose} title={t(title||'تأكيد العملية')}><p className="text-sm leading-7 text-slate-600">{t(message||'هل أنت متأكد من تنفيذ هذه العملية؟')}</p><div className="mt-6 flex gap-2"><button className="btn-danger" onClick={onConfirm}>{t('تأكيد')}</button><button className="btn-secondary" onClick={onClose}>{t('إلغاء')}</button></div></Modal>}
