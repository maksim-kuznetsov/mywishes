import { createContext, useContext, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { resetCsrfToken } from '@/lib/apiClient'
import {
  getMe,
  login as loginRequest,
  logout as logoutRequest,
  register as registerRequest,
  type AuthUser,
  type LoginInput,
  type RegisterInput,
} from './api'

const ME_KEY = ['me'] as const

type AuthContextValue = {
  user: AuthUser | null
  isLoading: boolean
  login: (input: LoginInput) => Promise<AuthUser>
  register: (input: RegisterInput) => Promise<AuthUser>
  logout: () => Promise<void>
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()

  const { data, isLoading } = useQuery({
    queryKey: ME_KEY,
    queryFn: getMe,
    retry: false,
    staleTime: 5 * 60_000,
  })

  const handleAuthenticated = (user: AuthUser) => {
    // Смена личности: чистим кэш прежнего пользователя и выпускаем новый CSRF-токен.
    resetCsrfToken()
    queryClient.clear()
    queryClient.setQueryData(ME_KEY, user)
  }

  const loginMutation = useMutation({ mutationFn: loginRequest, onSuccess: handleAuthenticated })
  const registerMutation = useMutation({ mutationFn: registerRequest, onSuccess: handleAuthenticated })
  const logoutMutation = useMutation({
    mutationFn: logoutRequest,
    onSuccess: () => {
      resetCsrfToken()
      queryClient.clear()
      queryClient.setQueryData(ME_KEY, null)
    },
  })

  const value: AuthContextValue = {
    user: data ?? null,
    isLoading,
    login: (input) => loginMutation.mutateAsync(input),
    register: (input) => registerMutation.mutateAsync(input),
    logout: () => logoutMutation.mutateAsync(),
  }

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used within AuthProvider')
  }
  return context
}
