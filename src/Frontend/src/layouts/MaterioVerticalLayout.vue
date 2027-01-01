<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import { useTheme, useDisplay } from 'vuetify'
import { useAuthStore } from '@/stores/auth'
import { useClientConfigStore } from '@/stores/clientConfig'
import type { NavigationMenuItem } from '@/types/api'

const router = useRouter()
const route = useRoute()
const theme = useTheme()
const display = useDisplay()
const authStore = useAuthStore()
const clientStore = useClientConfigStore()

const drawer = ref(display.lgAndUp.value)
const rail = ref(false)
const customizerOpen = ref(false)
const quickSearchOpen = ref(false)
const quickSearchQuery = ref('')

const primarySwatches = [
  { name: 'Slate Navy', hex: '#1E3A5F' },
  { name: 'Forest', hex: '#0F766E' },
  { name: 'Graphite', hex: '#27272A' },
  { name: 'Royal Blue', hex: '#1D4ED8' },
  { name: 'Burgundy', hex: '#9F1239' },
  { name: 'Violet', hex: '#6D28D9' },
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

onMounted(() => window.addEventListener('keydown', onKeyDown))
onUnmounted(() => window.removeEventListener('keydown', onKeyDown))
</script>

<template>
  <v-navigation-drawer
    v-model="drawer"
    :rail="rail"
    width="264"
    rail-width="64"
    color="surface"
    class="eb-nav-drawer"
  >
    <!-- Brand Header -->
    <div
      class="d-flex align-center justify-space-between px-4"
      style="height: 56px; border-bottom: var(--eb-border)"
    >
      <div class="d-flex align-center cursor-pointer overflow-hidden" @click="router.push('/dashboard')">
        <svg
          width="26"
          height="26"
          viewBox="0 0 28 28"
          fill="none"
          class="flex-shrink-0"
          aria-hidden="true"
        >
          <rect width="28" height="28" rx="6" fill="rgb(var(--v-theme-primary))" />
          <path d="M8 9.5H20M8 14H15.5M8 18.5H18" stroke="white" stroke-width="2" stroke-linecap="round" />
        </svg>
        <div v-if="!rail" class="ms-3 overflow-hidden">
          <div class="text-body-2 font-weight-semibold text-truncate" style="line-height: 1.2">
            {{ clientStore.branding.logoText }}
          </div>
          <div class="eb-mono text-medium-emphasis text-truncate" style="font-size: 10px; line-height: 1.2">
            {{ clientStore.clientInfo?.clientCode ?? 'WORKSPACE' }}
          </div>
        </div>
      </div>

      <v-btn
        v-if="!rail"
        icon
        size="x-small"
        variant="text"
        color="medium-emphasis"
        @click="rail = true"
        title="Collapse sidebar"
      >
        <v-icon size="16">mdi-dock-left</v-icon>
      </v-btn>
    </div>

    <!-- Dynamic RBAC Menu Tree -->
    <v-list density="compact" nav class="px-0 py-2">
      <template v-for="section in groupedMenuSections" :key="section.title">
        <div v-if="!rail" class="eb-nav-section">
          {{ section.title }}
        </div>
        <v-divider v-else class="my-2 mx-3" />

        <template v-for="item in section.items" :key="item.id">
          <v-list-group v-if="item.children && item.children.length > 0" :value="item.code">
            <template #activator="{ props }">
              <v-list-item
                v-bind="props"
                :prepend-icon="item.icon || 'mdi-folder-outline'"
                :title="item.title"
                class="eb-nav-item"
              />
            </template>
            <v-list-item
              v-for="child in item.children"
              :key="child.id"
              :to="child.routePath || undefined"
              :prepend-icon="child.icon || 'mdi-circle-small'"
              :title="child.title"
              class="eb-nav-item ps-7"
            >
              <template v-if="child.badgeText && !rail" #append>
                <span class="eb-nav-badge">{{ child.badgeText }}</span>
              </template>
            </v-list-item>
          </v-list-group>

          <v-list-item
            v-else
            :to="item.routePath || undefined"
            :prepend-icon="item.icon || 'mdi-circle-outline'"
            :title="item.title"
            class="eb-nav-item"
          >
            <template v-if="item.badgeText && !rail" #append>
              <span
                class="eb-nav-badge"
                :style="route.path === item.routePath ? 'background: rgba(var(--v-theme-primary), 0.14); color: rgb(var(--v-theme-primary))' : ''"
              >
                {{ item.badgeText }}
              </span>
            </template>
          </v-list-item>
        </template>
      </template>
    </v-list>

    <template #append>
      <div v-if="rail" class="d-flex justify-center py-3" style="border-top: var(--eb-border)">
        <v-btn icon size="x-small" variant="text" color="medium-emphasis" @click="rail = false" title="Expand sidebar">
          <v-icon size="16">mdi-dock-left</v-icon>
        </v-btn>
      </div>
    </template>
  </v-navigation-drawer>

  <!-- Main Content Shell -->
  <v-main class="bg-background d-flex flex-column">
    <!-- Minimal sticky topbar -->
    <header class="eb-topbar px-6 d-flex align-center justify-space-between">
      <div class="d-flex align-center ga-3">
        <v-btn icon variant="text" size="small" class="d-lg-none" @click="drawer = !drawer">
          <v-icon size="20">mdi-menu</v-icon>
        </v-btn>

        <button
          v-if="clientStore.isFeatureEnabled('EnableQuickSearch', true)"
          type="button"
          class="eb-search-trigger d-inline-flex align-center ga-2"
          @click="quickSearchOpen = true"
        >
          <v-icon size="16">mdi-magnify</v-icon>
          <span class="d-none d-sm-inline me-4">Jump to page...</span>
          <span class="eb-kbd d-none d-sm-inline">Ctrl K</span>
        </button>
      </div>

      <div class="d-flex align-center ga-1">
        <span class="text-caption text-medium-emphasis d-none d-md-inline me-2">
          {{ clientStore.clientInfo?.clientName ?? '' }}
        </span>

        <v-divider vertical class="d-none d-md-inline my-4 me-1" />

        <v-btn
          icon
          variant="text"
          size="small"
          color="medium-emphasis"
          @click="toggleTheme"
          :title="isDark ? 'Switch to light mode' : 'Switch to dark mode'"
        >
          <v-icon size="18">{{ isDark ? 'mdi-weather-sunny' : 'mdi-weather-night' }}</v-icon>
        </v-btn>

        <v-btn
          v-if="clientStore.isFeatureEnabled('EnableThemeCustomizer', true)"
          icon
          variant="text"
          size="small"
          color="medium-emphasis"
          @click="customizerOpen = true"
          title="Appearance"
        >
          <v-icon size="18">mdi-tune-variant</v-icon>
        </v-btn>

        <v-menu location="bottom end" offset="8">
          <template #activator="{ props }">
            <v-btn v-bind="props" variant="text" class="px-2 ms-1" height="36">
              <v-avatar color="primary" size="26" class="me-2" rounded="md">
                <span class="text-caption font-weight-semibold" style="font-size: 11px">{{ userInitials }}</span>
              </v-avatar>
              <span class="text-body-2 font-weight-medium d-none d-sm-inline me-1">
                {{ authStore.user?.fullName }}
              </span>
              <v-icon size="15" color="medium-emphasis">mdi-chevron-down</v-icon>
            </v-btn>
          </template>

          <v-card width="232" class="eb-surface pa-2">
            <div class="px-3 py-2">
              <div class="text-body-2 font-weight-semibold">{{ authStore.user?.fullName }}</div>
              <div class="text-caption text-medium-emphasis">{{ authStore.user?.email }}</div>
              <div class="text-caption text-medium-emphasis mt-1" style="font-size: 11px">
                {{ authStore.user?.roles?.[0] ?? 'User' }}
              </div>
            </div>
            <v-divider class="my-1" />
            <v-list density="compact" nav class="pa-0">
              <v-list-item prepend-icon="mdi-view-dashboard-outline" title="Dashboard" to="/dashboard" rounded="md" />
              <v-list-item
                v-if="authStore.hasPermission('System.ClientConfig.View')"
                prepend-icon="mdi-tune"
                title="System Profile"
                to="/client-profile"
                rounded="md"
              />
              <v-divider class="my-1" />
              <v-list-item prepend-icon="mdi-logout" title="Sign out" base-color="error" rounded="md" @click="handleLogout" />
            </v-list>
          </v-card>
        </v-menu>
      </div>
    </header>

    <!-- Active Route View -->
    <div class="px-6 py-6 mx-auto w-100 d-flex flex-column flex-grow-1" style="max-width: 1380px">
      <div class="flex-grow-1">
        <router-view />
      </div>

      <footer class="materio-footer d-flex flex-wrap align-center justify-space-between ga-2 mt-10 pt-4 text-caption text-medium-emphasis">
        <div>{{ clientStore.branding.footerCopyright }}</div>
        <div class="d-flex align-center ga-3">
          <span class="eb-mono">{{ clientStore.clientInfo?.clientCode ?? 'WORKSPACE' }}</span>
          <span>·</span>
          <span>{{ clientStore.clientInfo?.environmentLabel ?? 'Production' }}</span>
        </div>
      </footer>
    </div>
  </v-main>

  <!-- Appearance Drawer (opened from topbar button, no floating FAB) -->
  <v-navigation-drawer v-model="customizerOpen" location="right" temporary width="320" color="surface">
    <div class="pa-5">
      <div class="d-flex align-center justify-space-between mb-1">
        <div>
          <div class="text-subtitle-2 font-weight-semibold">Appearance</div>
          <div class="text-caption text-medium-emphasis">Preview workspace colors &amp; surface</div>
        </div>
        <v-btn icon variant="text" size="x-small" @click="customizerOpen = false">
          <v-icon size="18">mdi-close</v-icon>
        </v-btn>
      </div>

      <v-divider class="my-4" />

      <div class="text-caption font-weight-semibold text-medium-emphasis mb-2">Accent Color</div>
      <div class="d-flex flex-wrap ga-2 mb-5">
        <v-btn
          v-for="swatch in primarySwatches"
          :key="swatch.hex"
          icon
          size="32"
          rounded="md"
          :style="{ backgroundColor: swatch.hex }"
          @click="clientStore.setPrimaryColor(swatch.hex)"
          :title="swatch.name"
        >
          <v-icon v-if="clientStore.activePrimaryColor === swatch.hex" color="white" size="16">mdi-check</v-icon>
        </v-btn>
      </div>

      <div class="text-caption font-weight-semibold text-medium-emphasis mb-2">Theme Mode</div>
      <v-btn-toggle
        :model-value="isDark ? 'dark' : 'light'"
        mandatory
        divided
        density="compact"
        variant="outlined"
        color="primary"
        class="w-100 mb-5"
        @update:model-value="(val) => clientStore.setThemeMode(val as 'light' | 'dark')"
      >
        <v-btn value="light" class="flex-grow-1" prepend-icon="mdi-weather-sunny">Light</v-btn>
        <v-btn value="dark" class="flex-grow-1" prepend-icon="mdi-weather-night">Dark</v-btn>
      </v-btn-toggle>

      <div class="text-caption font-weight-semibold text-medium-emphasis mb-2">Surface Style</div>
      <v-btn-toggle
        :model-value="clientStore.skin"
        mandatory
        divided
        density="compact"
        variant="outlined"
        color="primary"
        class="w-100 mb-5"
        @update:model-value="(val) => clientStore.setSkin(val as 'default' | 'bordered')"
      >
        <v-btn value="bordered" class="flex-grow-1">Flat Bordered</v-btn>
        <v-btn value="default" class="flex-grow-1">Subtle Lift</v-btn>
      </v-btn-toggle>

      <div class="text-caption font-weight-semibold text-medium-emphasis mb-2">Table Density</div>
      <v-btn-toggle
        :model-value="clientStore.density"
        mandatory
        divided
        density="compact"
        variant="outlined"
        color="primary"
        class="w-100 mb-6"
        @update:model-value="(val) => clientStore.setDensity(val as 'comfortable' | 'compact')"
      >
        <v-btn value="comfortable" class="flex-grow-1">Comfortable</v-btn>
        <v-btn value="compact" class="flex-grow-1">Compact</v-btn>
      </v-btn-toggle>

      <v-btn block variant="outlined" color="secondary" size="small" prepend-icon="mdi-restore" @click="clientStore.resetBrandingOverrides">
        Reset to default
      </v-btn>
    </div>
  </v-navigation-drawer>

  <!-- Quick Search Command Palette (Ctrl + K) -->
  <v-dialog v-model="quickSearchOpen" max-width="480">
    <v-card class="eb-surface pa-3">
      <v-text-field
        v-model="quickSearchQuery"
        prepend-inner-icon="mdi-magnify"
        placeholder="Jump to page..."
        autofocus
        hide-details
        clearable
        class="mb-2"
      />
      <v-list density="compact" nav class="pa-0">
        <v-list-item
          v-for="item in flatSearchableMenus"
          :key="item.id"
          :prepend-icon="item.icon || 'mdi-arrow-right'"
          :title="item.title"
          :subtitle="item.routePath || ''"
          rounded="md"
          @click="navigateQuickSearch(item.routePath)"
        />
        <div v-if="flatSearchableMenus.length === 0" class="text-center py-6 text-medium-emphasis text-body-2">
          No matching pages available.
        </div>
      </v-list>
    </v-card>
  </v-dialog>
</template>
