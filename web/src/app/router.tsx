import { createBrowserRouter } from 'react-router-dom'
import { Layout } from '@/app/Layout'
import { RequireAuth } from '@/features/auth/RequireAuth'
import { DashboardPage } from '@/pages/DashboardPage'
import { LandingPage } from '@/pages/LandingPage'
import { LoginPage } from '@/pages/LoginPage'
import { ManageReservationPage } from '@/pages/ManageReservationPage'
import { NotFoundPage } from '@/pages/NotFoundPage'
import { PublicWishlistPage } from '@/pages/PublicWishlistPage'
import { RegisterPage } from '@/pages/RegisterPage'
import { WishlistEditorPage } from '@/pages/WishlistEditorPage'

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
