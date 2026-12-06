export type ReservationStatus = 'Reserved' | 'Purchased'

export type ReservationDetail = {
  id: string
  wishItemId: string
  itemTitle: string
  wishlistTitle: string
  reserverName: string
  note: string | null
  status: ReservationStatus
  createdAt: string
  updatedAt: string | null
}

export type CreateReservationInput = {
  name: string
  email?: string | null
  note?: string | null
}
