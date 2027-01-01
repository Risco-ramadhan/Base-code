<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useClientConfigStore } from '@/stores/clientConfig'
import type { ApiResponse, PublicClientInfo } from '@/types/api'

const clientStore = useClientConfigStore()
const serverDetails = ref<PublicClientInfo | null>(null)
const info = computed(() => serverDetails.value ?? clientStore.clientInfo)

onMounted(async () => {
  try {
    const { data } = await api.get<ApiResponse<PublicClientInfo>>('/system/server-details')
    serverDetails.value = data.data
  } catch {
    // Fall back to public client info if unavailable
  }
})

const customizationPaths = [
  {
    layer: '1. Pre-Startup Config Profile',
    path: 'clients/<client-code>.json  (or appsettings.Client.json)',
    purpose: 'Isolated DB provider, connection string, branding, modules & feature flags loaded before startup.',
  },
  {
    layer: '2. Backend DI / Business Logic Override',
    path: 'src/Backend/EnterpriseBase.Infrastructure/ClientCustomizations/Clients/<ClientCode>/',
    purpose: 'Implement IClientServiceInstaller to override core services exclusively for this ClientCode.',
  },
  {
    layer: '3. Backend Custom API Controller',
    path: 'src/Backend/EnterpriseBase.WebAPI/ClientCustomizations/<ClientCode>/',
    purpose: 'Dedicated client endpoints guarded by [RequiresClientCode("<CODE>")].',
  },
  {
    layer: '4. Frontend View / Asset Override',
    path: 'src/Frontend/src/clients/<client-code-lowercase>/<ViewName>.vue',
    purpose: 'Automatically replaces core views via clientViewResolver.ts when clientCode matches.',
  },
]
</script>

<template>
  <div>
    <div class="eb-page-header">
      <div>
        <h1 class="eb-page-title">System Profile</h1>
        <p class="eb-page-subtitle">
          Read-only inspection of this isolated client deployment configuration.
        </p>
      </div>
    </div>

    <v-row>
      <v-col cols="12" md="6">
        <v-card class="materio-card pa-6 h-100">
          <div class="d-flex align-center justify-space-between mb-4">
            <div class="text-subtitle-1 font-weight-bold">Server Identity & Database</div>
            <v-chip size="small" color="primary" variant="tonal">{{ info?.edition }}</v-chip>
          </div>

          <v-list density="compact" class="px-0">
            <v-list-item class="px-0" title="Client ID" :subtitle="info?.clientId" prepend-icon="mdi-card-account-details-outline" />
            <v-list-item class="px-0" title="Client Code" :subtitle="info?.clientCode" prepend-icon="mdi-identifier" />
            <v-list-item class="px-0" title="Organization Name" :subtitle="info?.clientName" prepend-icon="mdi-office-building-outline" />
            <v-list-item class="px-0" title="Environment Label" :subtitle="info?.environmentLabel" prepend-icon="mdi-server-network" />
            <v-list-item class="px-0" title="Active Database Provider" :subtitle="info?.databaseProvider" prepend-icon="mdi-database-check" />
          </v-list>

          <v-divider class="my-3" />

          <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">
            Active Backend Client Extensions (DI)
          </div>
          <div class="d-flex flex-wrap ga-2">
            <v-chip
              v-for="ext in info?.activeCustomizations ?? []"
              :key="ext"
              color="success"
              variant="tonal"
              size="small"
              prepend-icon="mdi-puzzle-check-outline"
            >
              {{ ext }}
            </v-chip>
            <span v-if="!info?.activeCustomizations?.length" class="text-caption text-medium-emphasis">
              None registered for this ClientCode
            </span>
          </div>
        </v-card>
      </v-col>

      <v-col cols="12" md="6">
        <v-card class="materio-card pa-6 h-100">
          <div class="text-subtitle-1 font-weight-bold mb-4">Modules & Feature Flags</div>

          <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">Client Modules</div>
          <div class="d-flex flex-wrap ga-2 mb-5">
            <v-chip
              v-for="(enabled, name) in info?.modules ?? {}"
              :key="name"
              :color="enabled ? 'success' : 'secondary'"
              variant="tonal"
              size="small"
              :prepend-icon="enabled ? 'mdi-check-circle' : 'mdi-cancel'"
            >
              {{ name }}: {{ enabled ? 'Enabled' : 'Disabled' }}
            </v-chip>
          </div>

          <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">Feature Flags</div>
          <div class="d-flex flex-wrap ga-2 mb-5">
            <v-chip
              v-for="(enabled, flag) in info?.featureFlags ?? {}"
              :key="flag"
              :color="enabled ? 'info' : 'secondary'"
              variant="tonal"
              size="small"
            >
              {{ flag }}: {{ enabled ? 'ON' : 'OFF' }}
            </v-chip>
          </div>

          <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">Default Branding Palette</div>
          <div class="d-flex align-center ga-3">
            <v-chip size="small" :style="{ backgroundColor: info?.branding.primaryColor, color: '#fff' }">
              Primary: {{ info?.branding.primaryColor }}
            </v-chip>
            <v-chip size="small" variant="outlined">Theme: {{ info?.branding.defaultTheme }}</v-chip>
            <v-chip size="small" variant="outlined">Skin: {{ info?.branding.skin }}</v-chip>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Custom Client Extension Path Reference -->
    <v-card class="materio-card pa-6 mt-5">
      <div class="text-subtitle-1 font-weight-bold mb-1">Custom Client Path Architecture</div>
      <div class="text-caption text-medium-emphasis mb-4">
        Where to place client-specific configuration, backend logic, endpoints, and frontend overrides without modifying core code:
      </div>

      <v-table density="comfortable">
        <thead>
          <tr>
            <th>Layer</th>
            <th>Directory Path</th>
            <th>Purpose</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in customizationPaths" :key="row.layer">
            <td class="font-weight-semibold text-no-wrap">{{ row.layer }}</td>
            <td><code class="text-primary">{{ row.path }}</code></td>
            <td class="text-body-2 text-medium-emphasis">{{ row.purpose }}</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>
  </div>
</template>
