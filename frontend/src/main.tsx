import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter, RouterProvider } from 'react-router-dom'
import './index.css'
import { I18nProvider } from './lib/i18n'
import { AppLayout } from './components/layout/AppLayout'
import Overview from './pages/Overview'
import LiveTracking from './pages/LiveTracking'
import Alerts from './pages/Alerts'
import Vehicles from './pages/Vehicles'
import VehicleDetail from './pages/VehicleDetail'
import Drivers from './pages/Drivers'
import Fuel from './pages/Fuel'
import Maintenance from './pages/Maintenance'
import Users from './pages/Users'
import Security from './pages/Security'
import Login from './pages/Login'

const router = createBrowserRouter([
  { path: '/login', element: <Login /> },
  {
    element: <AppLayout />,
    children: [
      { path: '/', element: <Overview /> },
      { path: '/live', element: <LiveTracking /> },
      { path: '/alerts', element: <Alerts /> },
      { path: '/vehicles', element: <Vehicles /> },
      { path: '/vehicles/:id', element: <VehicleDetail /> },
      { path: '/drivers', element: <Drivers /> },
      { path: '/fuel', element: <Fuel /> },
      { path: '/maintenance', element: <Maintenance /> },
      { path: '/users', element: <Users /> },
      { path: '/security', element: <Security /> },
    ],
  },
])

createRoot(document.getElementById('root')!).render(
  <StrictMode><I18nProvider><RouterProvider router={router} /></I18nProvider></StrictMode>,
)
