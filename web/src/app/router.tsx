import { createBrowserRouter } from 'react-router-dom'
import { Layout } from '@/app/Layout'
import {
  DashboardPage,
  LandingPage,
  LoginPage,
  ManageReservationPage,
  NotFoundPage,
  PublicWishlistPage,
  RegisterPage,
  WishlistEditorPage,
} from '@/app/lazyPages'
import { RequireAuth } from '@/features/auth/RequireAuth'

export const router = createBrowserRouter([
  {
    element: <Layout />,
    children: [
      { path: '/', element: <LandingPage /> },
      { path: '/login', element: <LoginPage /> },
      { path: '/register', element: <RegisterPage /> },
      { path: '/w/:slug', element: <PublicWishlistPage /> },
      { path: '/r/:token', element: <ManageReservationPage /> },
      {
        element: <RequireAuth />,
        children: [
          { path: '/app', element: <DashboardPage /> },
          { path: '/app/lists/:id', element: <WishlistEditorPage /> },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
