import { ApiError, apiFetch } from '@/lib/apiClient'

export type AuthUser = {
  id: string
  email: string
  displayName: string
}

export type LoginInput = {
  email: string
  password: string
}

export type RegisterInput = {
  email: string
  displayName: string
  password: string
}

export async function getMe(): Promise<AuthUser | null> {
  try {
    return await apiFetch<AuthUser>('/auth/me')
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return null
    }
    throw error
  }
}

export function login(input: LoginInput): Promise<AuthUser> {
  return apiFetch<AuthUser>('/auth/login', { method: 'POST', body: input })
}

export function register(input: RegisterInput): Promise<AuthUser> {
  return apiFetch<AuthUser>('/auth/register', { method: 'POST', body: input })
}

export function logout(): Promise<void> {
  return apiFetch<void>('/auth/logout', { method: 'POST' })
}
