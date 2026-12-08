<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import { useTheme } from 'vuetify'
import { useAuthStore } from '@/stores/auth'
import { useClientConfigStore } from '@/stores/clientConfig'
import api from '@/services/api'
import type { ApiResponse, NavigationMenuItem } from '@/types/api'
import type { ActiveCompanySummary } from '@/types/miCoreMaster'

const router = useRouter()
const route = useRoute()
const theme = useTheme()
const authStore = useAuthStore()
const clientStore = useClientConfigStore()

const drawer = ref(true)
const rail = ref(false)
const customizerOpen = ref(false)
const quickSearchOpen = ref(false)
const quickSearchQuery = ref('')
const activeCompany = ref<ActiveCompanySummary | null>(null)

const loadActiveCompany = async () => {
  if (!authStore.isAuthenticated || !clientStore.isModuleEnabled('MiCoreMaster')) return
  try {
    const { data } = await api.get<ApiResponse<ActiveCompanySummary>>('/mi/core/companies/active')
    activeCompany.value = data.data
  } catch {
    // Fallback to client branding gracefully
  }
}

const primarySwatches = [
  { name: 'Materio Purple', hex: '#8C57FF' },
  { name: 'Emerald', hex: '#10B981' },
  { name: 'Ocean Blue', hex: '#0EA5E9' },
  { name: 'Sunset Orange', hex: '#F97316' },
  { name: 'Crimson', hex: '#EF4444' },
  { name: 'Indigo', hex: '#4F46E5' },
]

const isDark = computed(() => theme.global.name.value === 'dark')

const groupedMenuSections = computed(() => {
  const menus = authStore.user?.menus ?? []
  const sections: { title: string; items: NavigationMenuItem[] }[] = []

  for (const item of menus) {
    const sectionName = item.sectionTitle || 'NAVIGATION'
    let existing = sections.find((s) => s.title === sectionName)
    if (!existing) {
      existing = { title: sectionName, items: [] }
      sections.push(existing)
    }
    existing.items.push(item)
  }
  return sections
})

const flatSearchableMenus = computed(() => {
  const list: NavigationMenuItem[] = []
  const walk = (items: NavigationMenuItem[]) => {
    for (const item of items) {
      if (item.routePath) list.push(item)
      if (item.children?.length) walk(item.children)
    }
  }
  walk(authStore.user?.menus ?? [])
  if (!quickSearchQuery.value.trim()) return list
  const q = quickSearchQuery.value.toLowerCase()
  return list.filter((m) => m.title.toLowerCase().includes(q) || (m.routePath ?? '').toLowerCase().includes(q))
})

const userInitials = computed(() => {
  const name = authStore.user?.fullName ?? 'U'
  return name
    .split(' ')
    .slice(0, 2)
    .map((p) => p[0])
    .join('')
    .toUpperCase()
})

const toggleTheme = () => {
  clientStore.setThemeMode(isDark.value ? 'light' : 'dark')
}

const handleLogout = async () => {
  await authStore.logout()
  router.push('/login')
}

const navigateQuickSearch = (path?: string | null) => {
  if (!path) return
  quickSearchOpen.value = false
  quickSearchQuery.value = ''
  router.push(path)
}

const onKeyDown = (e: KeyboardEvent) => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
    e.preventDefault()
    if (clientStore.isFeatureEnabled('EnableQuickSearch', true)) {
      quickSearchOpen.value = !quickSearchOpen.value
    }
  }
}

onMounted(() => {
  window.addEventListener('keydown', onKeyDown)
  loadActiveCompany()
})
onUnmounted(() => window.removeEventListener('keydown', onKeyDown))
</script>

<template>
  <v-navigation-drawer
    v-model="drawer"
    :rail="rail"
    width="264"
    rail-width="76"
    color="surface"
    class="materio-nav-drawer"
  >
    <!-- Brand Header -->
    <div class="d-flex align-center justify-space-between px-5 py-4" style="min-height: 68px">
      <div class="d-flex align-center cursor-pointer" @click="router.push('/dashboard')">
        <div
          class="d-flex align-center justify-center rounded-lg flex-shrink-0"
          style="width: 34px; height: 34px; background: linear-gradient(135deg, rgb(var(--v-theme-primary)), rgba(var(--v-theme-primary), 0.65))"
        >
          <v-icon color="white" size="20">mdi-hexagon-multiple</v-icon>
        </div>
        <div v-if="!rail" class="ms-3 overflow-hidden">
          <div class="text-subtitle-1 font-weight-bold text-truncate" style="letter-spacing: 0.4px; line-height: 1.2">
            {{ clientStore.branding.logoText }}
          </div>
          <div class="text-caption text-medium-emphasis text-truncate" style="font-size: 11px">
            {{ clientStore.clientInfo?.clientCode ?? 'BASE' }}
          </div>
        </div>
      </div>

      <v-btn
        v-if="!rail"
        icon
        size="x-small"
        variant="text"
        color="medium-emphasis"
        @click="rail = !rail"
        title="Collapse sidebar"
      >
        <v-icon size="18">mdi-radiobox-marked</v-icon>
      </v-btn>
    </div>

    <!-- Dynamic RBAC Menu Tree -->
    <v-list density="comfortable" nav class="px-0 pt-1">
      <template v-for="section in groupedMenuSections" :key="section.title">
        <div v-if="!rail" class="materio-nav-section">
          <span>{{ section.title }}</span>
        </div>
        <v-divider v-else class="my-2 mx-4" />

        <template v-for="item in section.items" :key="item.id">
          <!-- Parent with children -->
          <v-list-group v-if="item.children && item.children.length > 0" :value="item.code">
            <template #activator="{ props }">
              <v-list-item
                v-bind="props"
                :prepend-icon="item.icon || 'mdi-folder-outline'"
                :title="item.title"
                class="materio-nav-item"
              />
            </template>
            <v-list-item
              v-for="child in item.children"
              :key="child.id"
              :to="child.routePath || undefined"
              :prepend-icon="child.icon || 'mdi-circle-small'"
              :title="child.title"
              class="materio-nav-item ps-8"
            >
              <template v-if="child.badgeText && !rail" #append>
                <v-chip size="x-small" :color="child.badgeColor || 'primary'" variant="tonal" class="font-weight-semibold">
                  {{ child.badgeText }}
                </v-chip>
              </template>
            </v-list-item>
          </v-list-group>

          <!-- Leaf navigation item -->
          <v-list-item
            v-else
            :to="item.routePath || undefined"
            :prepend-icon="item.icon || 'mdi-circle-outline'"
            :title="item.title"
            class="materio-nav-item"
          >
            <template v-if="item.badgeText && !rail" #append>
              <v-chip
                size="x-small"
                :color="route.path === item.routePath ? 'white' : (item.badgeColor || 'primary')"
                :variant="route.path === item.routePath ? 'flat' : 'tonal'"
                class="font-weight-semibold"
              >
                {{ item.badgeText }}
              </v-chip>
            </template>
          </v-list-item>
        </template>
      </template>
    </v-list>

    <template #append>
      <div v-if="rail" class="d-flex justify-center pa-3">
        <v-btn icon size="small" variant="tonal" color="primary" @click="rail = false" title="Expand sidebar">
          <v-icon size="18">mdi-chevron-right</v-icon>
        </v-btn>
      </div>
      <div v-else class="pa-4">
        <v-card variant="tonal" color="primary" class="pa-3 rounded-lg">
          <div class="d-flex align-center justify-space-between mb-1">
            <span class="text-caption font-weight-bold text-uppercase">{{ clientStore.clientInfo?.edition ?? 'Enterprise' }}</span>
            <v-icon size="16">mdi-database-check-outline</v-icon>
          </div>
          <div class="text-caption text-medium-emphasis">
            Provider: <strong>{{ clientStore.clientInfo?.databaseProvider ?? 'SqlServer' }}</strong>
          </div>
        </v-card>
      </div>
    </template>
  </v-navigation-drawer>

  <!-- Main Content Shell -->
  <v-main class="bg-background">
    <div class="px-6 pt-4 pb-8 mx-auto" style="max-width: 1440px">
      <!-- Floating Materio Top App Bar -->
      <v-card class="materio-topbar mb-6 px-4 py-2 d-flex align-center justify-space-between">
        <div class="d-flex align-center ga-2">
          <v-btn icon variant="text" size="small" class="d-lg-none" @click="drawer = !drawer">
            <v-icon>mdi-menu</v-icon>
          </v-btn>

          <v-btn
            v-if="clientStore.isFeatureEnabled('EnableQuickSearch', true)"
            variant="text"
            color="medium-emphasis"
            class="text-none px-2"
            @click="quickSearchOpen = true"
          >
            <v-icon start size="20">mdi-magnify</v-icon>
            <span class="d-none d-sm-inline me-3">Search pages...</span>
            <v-chip size="x-small" variant="outlined" class="d-none d-sm-inline-flex">Ctrl K</v-chip>
          </v-btn>
        </div>

        <div class="d-flex align-center ga-2">
          <v-chip
            size="small"
            color="primary"
            variant="tonal"
            prepend-icon="mdi-office-building-outline"
            class="d-none d-md-inline-flex font-weight-medium"
          >
            {{ clientStore.clientInfo?.clientName ?? 'Client Server' }}
          </v-chip>

          <v-btn icon variant="text" size="small" @click="toggleTheme" :title="isDark ? 'Switch to Light Mode' : 'Switch to Dark Mode'">
            <v-icon>{{ isDark ? 'mdi-weather-sunny' : 'mdi-weather-night' }}</v-icon>
          </v-btn>

          <v-menu location="bottom end" offset="10">
            <template #activator="{ props }">
              <v-btn v-bind="props" variant="text" class="px-2 text-none" rounded="pill">
                <v-avatar color="primary" size="34" class="me-2">
                  <span class="text-caption font-weight-bold text-white">{{ userInitials }}</span>
                </v-avatar>
                <div class="text-left d-none d-sm-block me-1">
                  <div class="text-body-2 font-weight-semibold" style="line-height: 1.2">
                    {{ authStore.user?.fullName }}
                  </div>
                  <div class="text-caption text-medium-emphasis" style="font-size: 11px">
                    {{ authStore.user?.roles?.[0] ?? 'User' }}
                  </div>
                </div>
                <v-icon size="16">mdi-chevron-down</v-icon>
              </v-btn>
            </template>

            <v-card width="240" class="materio-card pa-2">
              <div class="px-3 py-2">
                <div class="text-subtitle-2 font-weight-bold">{{ authStore.user?.fullName }}</div>
                <div class="text-caption text-medium-emphasis">{{ authStore.user?.email }}</div>
              </div>
              <v-divider class="my-1" />
              <v-list density="compact" nav>
                <v-list-item prepend-icon="mdi-view-dashboard-outline" title="Dashboard" to="/dashboard" />
                <v-list-item
                  v-if="authStore.hasPermission('System.ClientConfig.View')"
                  prepend-icon="mdi-server-security"
                  title="Client Server Setup"
                  to="/client-profile"
                />
                <v-divider class="my-1" />
                <v-list-item prepend-icon="mdi-logout" title="Sign Out" base-color="error" @click="handleLogout" />
              </v-list>
            </v-card>
          </v-menu>
        </div>
      </v-card>

      <!-- Active Route View -->
      <router-view />

      <!-- Footer (Clean 1-Line Active Company Footer) -->
      <div class="d-flex flex-wrap align-center justify-space-between mt-8 pt-3 border-t text-caption text-medium-emphasis">
        <div class="d-flex align-center ga-2">
          <v-icon size="14" color="primary">mdi-domain</v-icon>
          <span>
            © 2026 <strong>{{ activeCompany?.name || clientStore.clientInfo?.clientName || 'Product MI' }}</strong>
            <span v-if="activeCompany?.code"> ({{ activeCompany.code }})</span>
          </span>
          <span class="opacity-50">•</span>
          <span>{{ clientStore.branding.logoText }}</span>
        </div>
        <div class="d-flex align-center ga-4">
          <span v-if="activeCompany?.defaultCurrencyCode">
            Base CCY: <strong>{{ activeCompany.defaultCurrencyCode }}</strong>
          </span>
          <span>Client: <strong>{{ clientStore.clientInfo?.clientCode }}</strong></span>
          <span>Engine: <strong>.NET 10 Dapper + Vue 3</strong></span>
        </div>
      </div>
    </div>
  </v-main>

  <!-- Materio Floating Theme Customizer Trigger -->
  <v-btn
    v-if="clientStore.isFeatureEnabled('EnableThemeCustomizer', true)"
    color="primary"
    icon
    size="42"
    class="materio-customizer-fab"
    @click="customizerOpen = true"
    title="Materio Theme Customizer"
  >
    <v-icon>mdi-cog-outline</v-icon>
  </v-btn>

  <!-- Materio Theme Customizer Drawer -->
  <v-navigation-drawer v-model="customizerOpen" location="right" temporary width="340" color="surface">
    <div class="pa-5">
      <div class="d-flex align-center justify-space-between mb-1">
        <div>
          <div class="text-subtitle-1 font-weight-bold">Theme Customizer</div>
          <div class="text-caption text-medium-emphasis">Customize & preview Materio UI live</div>
        </div>
        <v-btn icon variant="text" size="small" @click="customizerOpen = false">
          <v-icon>mdi-close</v-icon>
        </v-btn>
      </div>

      <v-divider class="my-4" />

      <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-3">Primary Color</div>
      <div class="d-flex flex-wrap ga-2 mb-5">
        <v-btn
          v-for="swatch in primarySwatches"
          :key="swatch.hex"
          icon
          size="36"
          :style="{ backgroundColor: swatch.hex }"
          :variant="clientStore.activePrimaryColor === swatch.hex ? 'elevated' : 'flat'"
          @click="clientStore.setPrimaryColor(swatch.hex)"
          :title="swatch.name"
        >
          <v-icon v-if="clientStore.activePrimaryColor === swatch.hex" color="white" size="18">mdi-check</v-icon>
        </v-btn>
      </div>

      <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-3">Theme Mode</div>
      <v-btn-toggle
        :model-value="isDark ? 'dark' : 'light'"
        mandatory
        divided
        variant="outlined"
        color="primary"
        class="w-100 mb-5"
        @update:model-value="(val) => clientStore.setThemeMode(val as 'light' | 'dark')"
      >
        <v-btn value="light" class="flex-grow-1" prepend-icon="mdi-weather-sunny">Light</v-btn>
        <v-btn value="dark" class="flex-grow-1" prepend-icon="mdi-weather-night">Dark</v-btn>
      </v-btn-toggle>

      <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-3">Card Skin</div>
      <v-btn-toggle
        :model-value="clientStore.skin"
        mandatory
        divided
        variant="outlined"
        color="primary"
        class="w-100 mb-6"
        @update:model-value="(val) => clientStore.setSkin(val as 'default' | 'bordered')"
      >
        <v-btn value="default" class="flex-grow-1">Default Shadow</v-btn>
        <v-btn value="bordered" class="flex-grow-1">Bordered</v-btn>
      </v-btn-toggle>

      <v-btn block variant="tonal" color="secondary" prepend-icon="mdi-restore" @click="clientStore.resetBrandingOverrides">
        Reset to Client Default
      </v-btn>
    </div>
  </v-navigation-drawer>

  <!-- Quick Search Command Palette (Ctrl + K) -->
  <v-dialog v-model="quickSearchOpen" max-width="520">
    <v-card class="materio-card pa-4">
      <v-text-field
        v-model="quickSearchQuery"
        prepend-inner-icon="mdi-magnify"
        placeholder="Jump to page..."
        autofocus
        hide-details
        clearable
        class="mb-3"
      />
      <v-list density="compact" nav>
        <v-list-item
          v-for="item in flatSearchableMenus"
          :key="item.id"
          :prepend-icon="item.icon || 'mdi-arrow-right'"
          :title="item.title"
          :subtitle="item.routePath || ''"
          rounded="lg"
          @click="navigateQuickSearch(item.routePath)"
        />
        <div v-if="flatSearchableMenus.length === 0" class="text-center py-6 text-medium-emphasis text-body-2">
          No matching pages available for your permissions.
        </div>
      </v-list>
    </v-card>
  </v-dialog>
</template>
