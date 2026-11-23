# Frontend Client Customizations (`src/Frontend/src/clients/`)

To customize a specific page or add custom assets for a dedicated client server deployment without editing core views:

1. Create a folder matching the lowercase `ClientCode` from `appsettings.Client.json`, e.g.:
   - `src/Frontend/src/clients/materio-hq/`
   - `src/Frontend/src/clients/emerald-corp/`
2. Drop an override Vue component with the same filename, e.g.:
   - `src/Frontend/src/clients/emerald-corp/DashboardView.vue`
3. `clientViewResolver.ts` automatically loads the client-specific component when the backend reports `clientCode: "EMERALD-CORP"`, and falls back to `src/views/DashboardView.vue` for all other clients.
