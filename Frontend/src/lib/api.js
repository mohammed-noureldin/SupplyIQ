import { getLang, translate } from '../i18n/language'

// كل نداءات الـAPI بتعدي من هنا: عنوان السيرفر، التوكن، وتحويل الأخطاء لرسائل مفهومة.
// العنوان بييجي من ملف .env (VITE_API_BASE_URL)، ولو مش موجود بنستخدم عنوان التشغيل المحلي.

const BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'https://localhost:7123').replace(/\/+$/, '')

const TOKEN_KEY = 'supplyiq_token'
const USER_KEY = 'supplyiq_session'

export class ApiError extends Error {
  constructor(message, status, body) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.body = body
  }
}

export function getToken() {
  return localStorage.getItem(TOKEN_KEY)
}

export function setToken(token) {
  if (token) localStorage.setItem(TOKEN_KEY, token)
  else localStorage.removeItem(TOKEN_KEY)
}

export function getStoredUser() {
  try {
    return JSON.parse(localStorage.getItem(USER_KEY))
  } catch {
    return null
  }
}

export function setStoredUser(user) {
  if (user) localStorage.setItem(USER_KEY, JSON.stringify(user))
  else localStorage.removeItem(USER_KEY)
}

// AppContext بيسجل هنا دالة تسجيل الخروج، عشان أي 401 يقفل الجلسة تلقائياً.
let unauthorizedHandler = null
export function setUnauthorizedHandler(handler) {
  unauthorizedHandler = handler
}

const statusMessages = {
  400: 'البيانات المرسلة غير صحيحة',
  401: 'انتهت الجلسة أو بيانات الدخول غير صحيحة. سجل الدخول من جديد',
  403: 'ليس لديك صلاحية لتنفيذ هذه العملية',
  404: 'العنصر المطلوب غير موجود',
  409: 'العملية مرفوضة لأن البيانات متعارضة',
  423: 'الحساب مقفل مؤقتاً بعد محاولات دخول خاطئة. جرب بعد 5 دقائق',
  429: 'عدد المحاولات كبير. استنى دقيقة وحاول تاني',
  500: 'حصل خطأ في السيرفر',
}

// أخطاء التحقق من الـDTOs بترجع من ASP.NET في errors كـ { field: ["message"] }
function validationMessage(body) {
  if (!body || !body.errors) return null
  if (Array.isArray(body.errors)) return body.errors.join(' | ')
  const messages = Object.values(body.errors).flat().filter(Boolean)
  return messages.length ? messages.join(' | ') : null
}

function friendlyMessage(status, body) {
  const validation = validationMessage(body)

  if (body && typeof body.message === 'string' && body.message.trim()) {
    const message = body.message.trim()
    // السيرفر بيحط السبب الحقيقي في errors (زي قواعد الباسورد في Identity) والرسالة العامة في message،
    // فبنعرض الاتنين مع بعض عشان السبب ميتخفيش.
    if (validation && validation !== message) return `${message} (${validation})`
    return message
  }

  if (validation) return validation
  const known = statusMessages[status]
  return known ? translate(known) : translate('فشل الطلب (كود {{code}})', { code: status })
}

// الباك إند بيختار الاسم العربي أو الإنجليزي من الهيدر ده (اسم المنتج، المورد،
// التصنيف، المخزن، والوحدة)، فكل نداء لازم يبعته عشان الداتا تيجي بلغة الواجهة.
function languageHeaders() {
  return { 'X-Language': getLang() }
}

function buildUrl(path, params) {
  const url = new URL(BASE_URL + path)
  if (params) {
    for (const [key, value] of Object.entries(params)) {
      if (value === undefined || value === null || value === '') continue
      url.searchParams.set(key, value)
    }
  }
  return url.toString()
}

async function request(method, path, options = {}) {
  const headers = { Accept: 'application/json', ...languageHeaders() }
  const token = getToken()
  if (token) headers.Authorization = `Bearer ${token}`
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'

  let response
  try {
    response = await fetch(buildUrl(path, options.params), {
      method,
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
    })
  } catch {
    throw new ApiError(translate('تعذر الاتصال بالسيرفر. تأكد إن الـAPI شغال على {{baseUrl}}', { baseUrl: BASE_URL }), 0, null)
  }

  const isLoginCall = path === '/api/auth/login' || path === '/api/auth/register'
  if (response.status === 401 && unauthorizedHandler && !isLoginCall) unauthorizedHandler()

  if (response.status === 204) return null

  const text = await response.text()
  let body = null
  if (text) {
    try {
      body = JSON.parse(text)
    } catch {
      body = null
    }
  }

  if (!response.ok) throw new ApiError(friendlyMessage(response.status, body), response.status, body)
  return body
}

export const api = {
  get: (path, params) => request('GET', path, { params }),
  post: (path, body) => request('POST', path, { body }),
  put: (path, body) => request('PUT', path, { body }),
  patch: (path, body) => request('PATCH', path, { body }),
  delete: (path) => request('DELETE', path),
}

// الـAPI بيرجع صفحات (PagedResult). الدالة دي بتجيب كل الصفحات وترجعهم كـ array واحد،
// عشان الصفحات تفضل بسيطة وفلترتها تبقى على العميل زي الديمو.
export async function getAllPages(path, params = {}, pageSize = 100) {
  const first = await api.get(path, { ...params, page: 1, pageSize })
  const items = [...(first?.items || [])]
  const totalPages = first?.totalPages || 1
  for (let page = 2; page <= totalPages; page++) {
    const next = await api.get(path, { ...params, page, pageSize })
    items.push(...(next?.items || []))
  }
  return items
}

// ===== طبقة توافق لكود Team 2 =====
// صفحات المشتريات اللي جاية من نسخة بنداري بتنادي apiRequest و apiGetAll.
// الدالتين دول بيستخدموا نفس BASE_URL ونفس التوكن ونفس معالجة الأخطاء اللي فوق،
// فأي تصليح في المكان ده بيسري على الاتنين. مفيش أي تصدير قديم اتغير.

export async function apiRequest(path, options = {}) {
  const { method = 'GET', body, headers = {}, auth = true } = options
  const requestHeaders = { Accept: 'application/json', ...headers, ...languageHeaders() }
  if (body !== undefined) requestHeaders['Content-Type'] = 'application/json'
  const token = auth ? getToken() : null
  if (token) requestHeaders.Authorization = `Bearer ${token}`

  let response
  try {
    response = await fetch(buildUrl(path, options.params), {
      method,
      headers: requestHeaders,
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(translate('تعذر الاتصال بالسيرفر. تأكد إن الـAPI شغال على {{baseUrl}}', { baseUrl: BASE_URL }), 0, null)
  }

  const isLoginCall = path === '/api/auth/login' || path === '/api/auth/register'
  if (response.status === 401 && unauthorizedHandler && !isLoginCall) unauthorizedHandler()
  if (response.status === 204) return null

  const text = await response.text()
  let payload = null
  if (text) {
    try {
      payload = JSON.parse(text)
    } catch {
      payload = null
    }
  }

  if (!response.ok) throw new ApiError(friendlyMessage(response.status, payload), response.status, payload)
  return payload
}

export async function apiGetAll(path, query = {}, pageSize = 100) {
  const items = []
  let page = 1
  let totalPages = 1

  do {
    const result = await apiRequest(path, { params: { ...query, page, pageSize } })
    if (Array.isArray(result)) return result
    items.push(...(result?.items || []))
    totalPages = Number(result?.totalPages || 1)
    page += 1
  } while (page <= totalPages)

  return items
}
