import { lazy } from 'react'

// Ленивые чанки страниц: держим их отдельно, чтобы router.tsx экспортировал только роутер.
export const LandingPage = lazy(() =>
  import('@/pages/LandingPage').then((m) => ({ default: m.LandingPage })),
)
export const LoginPage = lazy(() => import('@/pages/LoginPage').then((m) => ({ default: m.LoginPage })))
export const RegisterPage = lazy(() =>
  import('@/pages/RegisterPage').then((m) => ({ default: m.RegisterPage })),
)
export const DashboardPage = lazy(() =>
  import('@/pages/DashboardPage').then((m) => ({ default: m.DashboardPage })),
)
export const WishlistEditorPage = lazy(() =>
  import('@/pages/WishlistEditorPage').then((m) => ({ default: m.WishlistEditorPage })),
)
export const PublicWishlistPage = lazy(() =>
  import('@/pages/PublicWishlistPage').then((m) => ({ default: m.PublicWishlistPage })),
)
export const ManageReservationPage = lazy(() =>
  import('@/pages/ManageReservationPage').then((m) => ({ default: m.ManageReservationPage })),
)
export const NotFoundPage = lazy(() =>
  import('@/pages/NotFoundPage').then((m) => ({ default: m.NotFoundPage })),
)
