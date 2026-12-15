# MeelTech Frontend — Project Structure & Team Guide

This guide explains the directory layout, file responsibilities, and integration points of the **MeelTech Fleet Management Dashboard** (`React 19 + TypeScript + Vite + Tailwind CSS + Leaflet`).

It is written so that **Backend (.NET)**, **AI & Data Science (Python)**, **Cyber Security**, and **Frontend** team members can immediately find where each feature, API contract, and UI screen lives.

---

## 1. Quick Guide by Team (Where to Look)

| Team | Primary Files to Inspect / Integrate With | Purpose |
| :--- | :--- | :--- |
| **Backend (.NET)** | `vite.config.ts`, `src/api/client.ts`, `src/api/dto.ts`, `src/api/adapters.ts`, `src/api/DataProvider.tsx`, `dev/BACKEND.md`, `dev/seed.mjs`, `dev/simulate.mjs` | Microservice proxy ports (`5101–5105`), raw DTO contracts, response mapping, polling & live/demo fallback, seeding and simulation scripts. |
| **AI & Data Science** | `src/pages/Alerts.tsx`, `src/pages/Fuel.tsx`, `src/pages/Drivers.tsx`, `src/components/alertMeta.ts`, `src/api/adapters.ts`, `dev/docker-compose.ml-alerts.yml`, `dev/demo-fuel-drop.mjs` | Fuel anomaly alerts (`possible_fuel_loss`, `high_consumption`, `driving_behavior`, `sensor_check`), anomaly scores, review workflow (`New → UnderReview → Confirmed / Dismissed`), driver risk scoring UI, and ML sidecar alert persistence override. |
| **Cyber Security** | `src/pages/Login.tsx`, `src/pages/Users.tsx`, `src/pages/Security.tsx`, `src/api/client.ts`, `src/components/layout/Topbar.tsx`, `src/components/layout/SystemStatus.tsx` | Login & password-reset UI, RBAC Users & Roles page, Security/Audit logs view, tenant header (`X-Tenant-ID`) and HTTP client where JWT `Authorization` headers will be attached. |
| **Frontend / UI-UX** | `src/index.css`, `src/main.tsx`, `src/lib/i18n.tsx`, `src/pages/*`, `src/components/layout/*`, `src/components/ui/*`, `src/components/FleetMap.tsx` | MeelTech design tokens (`#141517`, `#FFFFFF`, `#EEF0F3`, `#6B7280`, `#5ED3D1`), Arabic (`RTL`) / English (`LTR`) i18n, unified typography (`Inter Variable` + `IBM Plex Sans Arabic`), map rendering, and reusable UI primitives. |

---

## 2. Directory Tree

```text
frontend/
├── index.html                        # HTML entry point, favicon, page title
├── package.json                      # Dependencies & npm scripts (dev, build, lint, backend, seed, simulate)
├── vite.config.ts                    # Vite build config + dev proxy (/svc/<service> -> localhost:5101-5105)
├── tsconfig.json / tsconfig.*.json   # TypeScript compiler configurations
├── .oxlintrc.json                    # Oxlint linter rules
├── README.md / CREDITS.md            # Project overview and third-party credits
├── FRONTEND_STRUCTURE.md             # This file
│
├── public/
│   └── brand/                        # Official MeelTech SVGs & favicons (light/dark logos & compact mark)
│
├── dev/                              # Local integration, seeding, and demo simulation utilities
│   ├── BACKEND.md                    # Step-by-step guide to run the frontend against the live .NET backend
│   ├── DEMO.md                       # Demo script and talking points
│   ├── docker-compose.ml-alerts.yml  # Compose override enabling Ml__WriteAlerts=true for the Fuel ML sidecar
│   ├── seed.mjs                      # Seeds demo vehicles, drivers, trips, GPS pings, and anomalous OBD readings
│   ├── simulate.mjs                  # Continuously publishes live GPS movement and OBD readings
│   ├── demo-fuel-drop.mjs            # Triggers a live parked fuel-drop anomaly event for demos
│   └── osrm.mjs                      # Snaps route coordinates onto real Cairo roads via OSRM
│
└── src/
    ├── main.tsx                      # React root, I18nProvider, and React Router route definitions
    ├── index.css                     # Tailwind v4 theme tokens (MeelTech brand colors & fonts) + RTL styles
    │
    ├── api/                          # Backend communication & data orchestration layer
    │   ├── client.ts                 # Typed fetch wrapper attaching X-Tenant-ID and normalizing API errors
    │   ├── dto.ts                    # TypeScript interfaces matching raw .NET microservice JSON responses
    │   ├── adapters.ts               # Maps backend DTOs -> frontend domain models + alert review PATCH calls
    │   ├── DataProvider.tsx          # React Context managing Live API polling (5s), Demo fallback, and mutations
    │   └── routing.ts                # Client-side OSRM route snapping and caching
    │
    ├── data/                         # Domain models & local demo dataset
    │   ├── types.ts                  # Core domain types (Vehicle, Driver, Trip, Alert, ObdReading, Maintenance)
    │   └── mock.ts                   # Built-in 50-vehicle Cairo demo dataset + dataset swap & add helpers
    │
    ├── lib/                          # Shared utilities
    │   ├── cn.ts                     # Tailwind class-merging helper + date/time/number formatters
    │   └── i18n.tsx                  # Arabic (RTL) / English (LTR) provider, dictionary, and useI18n() hook
    │
    ├── pages/                        # Top-level application screens (11 routes)
    │   ├── Overview.tsx              # Main dashboard: KPIs, expandable Fleet map, AI alerts queue, fuel, risk, table
    │   ├── LiveTracking.tsx          # Full-screen live trip tracking, route progress, and live OBD panel
    │   ├── Alerts.tsx                # AI alert inbox, filtering, anomaly breakdown, and Confirm/Dismiss workflow
    │   ├── Vehicles.tsx              # Fleet vehicle cards grid, status filters, search, and Add Vehicle trigger
    │   ├── VehicleDetail.tsx         # Single vehicle deep-dive: telemetry, trip history, DTCs, service schedule
    │   ├── Drivers.tsx               # Driver directory, risk score cards, safety trend sparklines, Add Driver trigger
    │   ├── Fuel.tsx                  # Fleet fuel analytics: observed vs. expected L/100km and fuel-loss summary
    │   ├── Maintenance.tsx           # Service records, upcoming maintenance intervals, and active ECU fault codes
    │   ├── Users.tsx                 # Users & Roles management (RBAC view — ready for Identity Service)
    │   ├── Security.tsx              # Security & audit log viewer (ready for SIEM / Security backend)
    │   └── Login.tsx                 # Centered MeelTech sign-in & password-reset screen (EN/AR)
    │
    └── components/                   # Reusable UI, map, chart, layout, and modal components
        ├── FleetMap.tsx              # Leaflet + MapLibre GL vector map, rotating trucks, solid black/gray routes
        ├── mapStyle.ts               # Custom OpenFreeMap vector style recolored to the MeelTech palette
        ├── Telemetry.tsx             # Live OBD-II gauge & sensor panel displayed beside the map
        ├── alertMeta.ts              # Alert type icons, display titles, and open-status helper
        ├── Provenance.tsx            # Data provenance indicator (live vs. sample fields)
        │
        ├── layout/
        │   ├── AppLayout.tsx         # Main authenticated shell wrapping DataProvider, Sidebar, Topbar, Outlet
        │   ├── Sidebar.tsx           # Collapsible icon rail (68px <-> 220px) with zero scrollbars & alert badge
        │   ├── Topbar.tsx            # Global search, EN/AR language toggle, notifications, and user dropdown
        │   ├── nav.ts                # Navigation groups, route paths, labels, and icons
        │   ├── AlertToasts.tsx       # Real-time toast notifications for incoming high-severity alerts
        │   └── SystemStatus.tsx      # Service health & connectivity diagnostics panel
        │
        ├── modals/
        │   └── AddEntityModals.tsx   # Bilingual modals for creating new Vehicles and Drivers
        │
        ├── ui/
        │   ├── Badges.tsx            # Solid MeelTech tags (StatusPill, SeverityTag, AlertStatusPill)
        │   ├── Card.tsx              # Base Card, CardHeader, and IconButton components
        │   ├── Page.tsx              # PageTitle, KpiStrip, Segmented control, SearchBox, SampleBadge
        │   ├── Avatar.tsx            # Driver avatar with photo fallback to initials
        │   ├── Logo.tsx              # Full MeelTech wordmark and compact "M" road mark
        │   └── icons.tsx             # Unified Heroicons (16px solid) + custom vehicle/OBD SVG glyphs
        │
        ├── charts/
        │   ├── FuelBars.tsx          # Weekly consumed vs. expected fuel bar chart
        │   └── StatusBar.tsx         # Proportional fleet status breakdown bar
        │
        └── art/
            ├── truck3d.ts            # Top-down rotating SVG cargo truck marker for Leaflet maps
            ├── truckTop.ts           # Secondary top-view truck SVG helper
            └── VehicleArt.tsx        # Side-profile vector illustrations for Pickup, Van, Light truck, Minibus
```

---

## 3. Microservice Proxy & API Mapping (`vite.config.ts`)

During local development, the frontend talks to all five `.NET` microservices through a single origin via Vite's dev proxy:

| Proxy Prefix | Target Service | Local Port |
| :--- | :--- | :---: |
| `/svc/vehicle` | Vehicle Service | `5101` |
| `/svc/driver` | Driver Service | `5102` |
| `/svc/gps` | GPS Tracking Service | `5103` |
| `/svc/trip` | Trip Service | `5104` |
| `/svc/fuel` | Fuel & OBD Service (connects to Python ML Sidecar on `:8001`) | `5105` |

> When an API Gateway (e.g., YARP/Ocelot) is deployed in production, only `src/api/client.ts` needs to be updated to point to the gateway base URL.

---

## 4. Running Locally

```bash
cd frontend
npm install
npm run dev          # Starts dashboard at http://localhost:5173
```

To run with the full Docker backend stack (requires Docker Desktop running):

```bash
npm run backend      # Starts Postgres, RabbitMQ, Mosquitto, 5 .NET services & Python ML sidecar
npm run seed         # Seeds demo fleet, trips, GPS tracks & anomalous OBD readings
npm run simulate     # Streams continuous vehicle movement & OBD telemetry
```
