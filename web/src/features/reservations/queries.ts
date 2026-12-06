import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '@/lib/apiClient'
import * as api from './api'
import { removeReservationByToken, saveReservation } from './storage'
import type { CreateReservationInput, ReservationStatus } from './types'

export function useReservation(token: string) {
  return useQuery({
    queryKey: ['reservation', token],
    queryFn: () => api.getReservation(token),
    enabled: Boolean(token),
    retry: false,
  })
}

export function useCreateReservation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ itemId, input }: { itemId: string; input: CreateReservationInput }) =>
      api.createReservation(itemId, input),
    onSuccess: (data, variables) => {
      saveReservation(variables.itemId, data.manageToken)
      void queryClient.invalidateQueries({ queryKey: ['public', 'wishlist'] })
    },
    onError: (error) => {
      // 409 already_reserved: чужой кэш ещё считает позицию свободной.
      if (error instanceof ApiError && error.code === 'already_reserved') {
        void queryClient.invalidateQueries({ queryKey: ['public', 'wishlist'] })
      }
    },
  })
}

export function useUpdateReservation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ token, status }: { token: string; status: ReservationStatus }) =>
      api.updateReservation(token, status),
    onSuccess: (_data, variables) => {
      void queryClient.invalidateQueries({ queryKey: ['reservation', variables.token] })
      void queryClient.invalidateQueries({ queryKey: ['public', 'wishlist'] })
    },
  })
}

export function useDeleteReservation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (token: string) => api.deleteReservation(token),
    onSuccess: (_data, token) => {
      removeReservationByToken(token)
      queryClient.removeQueries({ queryKey: ['reservation', token] })
      void queryClient.invalidateQueries({ queryKey: ['public', 'wishlist'] })
    },
  })
}
