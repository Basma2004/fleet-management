# MeelTech dashboard (frontend)

React 19 + Vite + TypeScript + Tailwind CSS v4, react-router, Heroicons micro (16px filled), Leaflet + OpenStreetMap.

```bash
npm install
npm run dev      # http://localhost:5173
```

- `src/index.css`: design tokens (palette 60/30/10, status colours, fonts)
- `src/data/types.ts`: data shapes for OBD-II readings (ESP32), AI alerts, drivers, fuel
- `src/data/mock.ts`: mock data until the backend exists. Swap for API calls later.
- `src/components/layout`: sidebar, top bar, app shell
- `src/pages/`: Overview, LiveTracking, Alerts, Vehicles, Drivers, Fuel, Maintenance, Users, Security, Login
- `src/components/alertMeta.ts`: alert labels and icons. Alert types follow the Fuel service (possible_fuel_loss, high_consumption, driving_behavior, sensor_check) and the review flow New → In review → Confirmed / Dismissed.
- `screenshots/`: one PNG per page
- `src/components/art/`: vehicle artwork drawn for MeelTech (no third-party images, no licence needed): `VehicleArt.tsx` side views for Pickup, Van, Light truck and Minibus; `truckTop.ts` the top-down truck map marker.

## v5 changes
- Driver photos (`photoUrl` on Driver, `Avatar` component with initials fallback). Credits in `CREDITS.md`.
- Map recoloured to the dashboard palette: MapLibre GL vector tiles (OpenFreeMap) inside Leaflet, colours in `src/components/mapStyle.ts`. Falls back to OSM raster if the style or WebGL is unavailable.
