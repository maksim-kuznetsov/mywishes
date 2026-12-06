const API_BASE = '/api'

/** Ошибка API. Бэкенд отдаёт машиночитаемый код, текст локализует фронт. */
export class ApiError extends Error {
  status: number
  code?: string
  fields?: Record<string, string[]>

  constructor(
    status: number,
    code: string | undefined,
    message: string,
    fields?: Record<string, string[]>,
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fields = fields
  }
}

export type ApiFetchOptions = {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  headers?: Record<string, string>
  signal?: AbortSignal
}

// Antiforgery-токен привязан к текущей личности: после логина/логаута его надо перевыпустить.
let csrfToken: string | null = null

export function resetCsrfToken(): void {
  csrfToken = null
}

async function fetchCsrfToken(): Promise<string> {
  const response = await fetch(`${API_BASE}/auth/csrf`, { credentials: 'include' })
  if (!response.ok) {
    throw new ApiError(response.status, 'csrf_fetch_failed', 'Failed to fetch CSRF token')
  }
  const data = (await response.json()) as { token: string }
  csrfToken = data.token
  return csrfToken
}

export async function apiFetch<T>(path: string, options: ApiFetchOptions = {}): Promise<T> {
  return send<T>(path, options, true)
}

/** Загрузка файла (multipart/form-data) с antiforgery-токеном. */
export async function apiUpload<T>(path: string, form: FormData): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, {
    method: 'POST',
    credentials: 'include',
    headers: { 'X-CSRF-TOKEN': csrfToken ?? (await fetchCsrfToken()) },
    body: form,
  })

  if (!response.ok) {
    const { code, message, fields } = await parseError(response)
    throw new ApiError(response.status, code, message, fields)
  }

  return (await response.json()) as T
}

async function send<T>(path: string, options: ApiFetchOptions, allowRetry: boolean): Promise<T> {
  const { method = 'GET', body, headers, signal } = options

  const requestHeaders: Record<string, string> = { Accept: 'application/json', ...headers }
  if (body !== undefined) {
    requestHeaders['Content-Type'] = 'application/json'
  }
  if (method !== 'GET') {
    requestHeaders['X-CSRF-TOKEN'] = csrfToken ?? (await fetchCsrfToken())
  }

  const response = await fetch(`${API_BASE}${path}`, {
    method,
    credentials: 'include',
    headers: requestHeaders,
    body: body !== undefined ? JSON.stringify(body) : undefined,
    signal,
  })

  if (!response.ok) {
    const { code, message, fields } = await parseError(response)

    if (code === 'antiforgery_failed' && allowRetry) {
      resetCsrfToken()
      return send<T>(path, options, false)
    }

    throw new ApiError(response.status, code, message, fields)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

async function parseError(
  response: Response,
): Promise<{ code?: string; message: string; fields?: Record<string, string[]> }> {
  let code: string | undefined
  let message = response.statusText
  let fields: Record<string, string[]> | undefined

  try {
    const payload = (await response.json()) as {
      error?: { code?: string; message?: string; fields?: Record<string, string[]> }
    }
    code = payload.error?.code
    message = payload.error?.message ?? message
    fields = payload.error?.fields
  } catch {
    // тело не JSON — оставляем статус-текст
  }

  return { code, message, fields }
}
