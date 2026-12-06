const STORAGE_KEY = 'mywishes.reservations'

export type StoredReservation = {
  itemId: string
  token: string
}

function read(): StoredReservation[] {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    return raw ? (JSON.parse(raw) as StoredReservation[]) : []
  } catch {
    return []
  }
}

function write(reservations: StoredReservation[]): void {
  window.localStorage.setItem(STORAGE_KEY, JSON.stringify(reservations))
}

export function getTokenForItem(itemId: string): string | null {
  return read().find((reservation) => reservation.itemId === itemId)?.token ?? null
}

export function saveReservation(itemId: string, token: string): void {
  const rest = read().filter((reservation) => reservation.itemId !== itemId)
  rest.push({ itemId, token })
  write(rest)
}

export function removeReservation(itemId: string): void {
  write(read().filter((reservation) => reservation.itemId !== itemId))
}

export function removeReservationByToken(token: string): void {
  write(read().filter((reservation) => reservation.token !== token))
}
