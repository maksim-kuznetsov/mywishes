import { apiFetch } from '@/lib/apiClient'
import type { CreateReservationInput, ReservationDetail, ReservationStatus } from './types'

export function createReservation(
  itemId: string,
  input: CreateReservationInput,
): Promise<{ manageToken: string }> {
  return apiFetch<{ manageToken: string }>(`/public/items/${itemId}/reservations`, {
    method: 'POST',
    body: input,
  })
}

export function getReservation(token: string): Promise<ReservationDetail> {
  return apiFetch<ReservationDetail>(`/public/reservations/${token}`)
}

export function updateReservation(token: string, status: ReservationStatus): Promise<ReservationDetail> {
  return apiFetch<ReservationDetail>(`/public/reservations/${token}`, {
    method: 'PATCH',
    body: { status },
  })
}

export function deleteReservation(token: string): Promise<void> {
  return apiFetch<void>(`/public/reservations/${token}`, { method: 'DELETE' })
}
