<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useClientConfigStore } from '@/stores/clientConfig'
import type { ApiResponse, DashboardStats } from '@/types/api'

const router = useRouter()
const authStore = useAuthStore()
const clientStore = useClientConfigStore()

const loading = ref(true)
const stats = ref<DashboardStats | null>(null)

const kpiCards = computed(() => [
  {
    title: 'Active Users',
    value: `${stats.value?.activeUsers ?? 0} / ${stats.value?.totalUsers ?? 0}`,
    subtitle: 'Seeded & registered identities',
    icon: 'mdi-account-group-outline',
    color: 'primary',
    route: '/users',
  },
  {
    title: 'RBAC Roles',
    value: `${stats.value?.totalRoles ?? 0}`,
    subtitle: `${stats.value?.totalPermissions ?? 0} granular permissions`,
    icon: 'mdi-shield-account-outline',
    color: 'success',
    route: '/roles',
  },
  {
    title: 'Dynamic Menus',
    value: `${stats.value?.totalMenus ?? 0}`,
    subtitle: `${stats.value?.enabledModulesCount ?? 0}/${stats.value?.totalModulesCount ?? 0} client modules active`,
    icon: 'mdi-file-tree-outline',
    color: 'info',
    route: '/menus',
  },
  {
    title: 'Audit Events (24h)',
    value: `${stats.value?.auditEventsLast24Hours ?? 0}`,
    subtitle: 'Automated EF Core tracking',
    icon: 'mdi-history',
    color: 'warning',
    route: '/audit-logs',
  },
])

const actionColor = (action: string) => {
  if (action === 'CREATE') return 'success'
  if (action === 'UPDATE') return 'info'
  if (action === 'SOFT_DELETE' || action === 'DELETE') return 'error'
  return 'primary'
}

const formatDate = (iso: string) => new Date(iso).toLocaleString()

onMounted(async () => {
  try {
    const { data } = await api.get<ApiResponse<DashboardStats>>('/system/dashboard-stats')
    stats.value = data.data
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <div>
    <!-- Row 1: Materio Trophy Welcome Card + KPI Summary Grid -->
    <v-row>
      <v-col cols="12" lg="4">
        <v-card class="materio-card pa-6 h-100 d-flex flex-column justify-space-between position-relative overflow-hidden">
          <div>
            <div class="d-flex align-center justify-space-between mb-2">
              <v-chip size="small" color="primary" variant="tonal" class="font-weight-semibold">
                {{ clientStore.clientInfo?.clientCode }} • {{ clientStore.clientInfo?.edition }}
              </v-chip>
              <v-avatar color="warning" variant="tonal" size="42">
                <v-icon color="warning" size="24">mdi-trophy-outline</v-icon>
              </v-avatar>
            </div>
            <div class="text-h6 font-weight-bold mt-2">
              Hello, {{ authStore.user?.fullName }}!
            </div>
            <p class="text-body-2 text-medium-emphasis mt-1 mb-4">
              {{ stats?.welcomeSubtitle || clientStore.branding.appTagline }}
            </p>
          </div>

          <div class="d-flex flex-wrap ga-2">
            <v-btn color="primary" size="small" prepend-icon="mdi-shield-edit-outline" @click="router.push('/roles')">
              Manage RBAC
            </v-btn>
            <v-btn variant="tonal" color="secondary" size="small" prepend-icon="mdi-server-security" @click="router.push('/client-profile')">
              Client Setup
            </v-btn>
          </div>
        </v-card>
      </v-col>

      <v-col cols="12" lg="8">
        <v-row>
          <v-col v-for="card in kpiCards" :key="card.title" cols="12" sm="6">
            <v-card class="materio-card pa-5 cursor-pointer" @click="router.push(card.route)">
              <div class="d-flex align-center justify-space-between mb-3">
                <v-avatar :color="card.color" variant="tonal" rounded="lg" size="44">
                  <v-icon :color="card.color" size="24">{{ card.icon }}</v-icon>
                </v-avatar>
                <v-icon size="18" color="medium-emphasis">mdi-arrow-top-right</v-icon>
              </div>
              <div class="text-h5 font-weight-bold">{{ loading ? '...' : card.value }}</div>
              <div class="text-subtitle-2 font-weight-medium mt-1">{{ card.title }}</div>
              <div class="text-caption text-medium-emphasis">{{ card.subtitle }}</div>
            </v-card>
          </v-col>
        </v-row>
      </v-col>
    </v-row>

    <!-- Row 2: Client Server Highlights + Role Distribution + Recent Audit Activity -->
    <v-row class="mt-2">
      <v-col cols="12" md="6" lg="4">
        <v-card class="materio-card pa-6 h-100">
          <div class="d-flex align-center justify-space-between mb-4">
            <div>
              <div class="text-subtitle-1 font-weight-bold">Client Extension Runtime</div>
              <div class="text-caption text-medium-emphasis">Active hooks & isolated server profile</div>
            </div>
            <v-icon color="primary">mdi-puzzle-outline</v-icon>
          </div>

          <v-list density="compact" class="px-0">
            <v-list-item
              v-for="(item, idx) in stats?.clientHighlights ?? []"
              :key="idx"
              class="px-0"
            >
              <template #prepend>
                <v-icon color="success" size="18" class="me-2">mdi-check-circle-outline</v-icon>
              </template>
              <v-list-item-title class="text-body-2 text-wrap">{{ item }}</v-list-item-title>
            </v-list-item>
          </v-list>

          <v-divider class="my-3" />

          <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">
            Loaded Client DI Installers
          </div>
          <div class="d-flex flex-wrap ga-2">
            <v-chip
              v-for="ext in clientStore.clientInfo?.activeCustomizations ?? []"
              :key="ext"
              size="small"
              color="primary"
              variant="tonal"
              prepend-icon="mdi-code-braces"
            >
              {{ ext }}
            </v-chip>
            <span v-if="!clientStore.clientInfo?.activeCustomizations?.length" class="text-caption text-medium-emphasis">
              Core services only
            </span>
          </div>
        </v-card>
      </v-col>

      <v-col cols="12" md="6" lg="4">
        <v-card class="materio-card pa-6 h-100">
          <div class="d-flex align-center justify-space-between mb-4">
            <div>
              <div class="text-subtitle-1 font-weight-bold">Role Distribution</div>
              <div class="text-caption text-medium-emphasis">Assigned users across RBAC roles</div>
            </div>
            <v-icon color="info">mdi-account-key-outline</v-icon>
          </div>

          <div v-for="role in stats?.roleDistribution ?? []" :key="role.roleName" class="mb-4">
            <div class="d-flex justify-space-between text-body-2 mb-1">
              <span class="font-weight-medium">{{ role.roleName }}</span>
              <span class="text-medium-emphasis">{{ role.userCount }} user(s)</span>
            </div>
            <v-progress-linear
              :model-value="stats?.totalUsers ? (role.userCount / stats.totalUsers) * 100 : 0"
              :color="role.accentColor || 'primary'"
              height="8"
              rounded
            />
          </div>
        </v-card>
      </v-col>

      <v-col cols="12" lg="4">
        <v-card class="materio-card pa-6 h-100">
          <div class="d-flex align-center justify-space-between mb-4">
            <div>
              <div class="text-subtitle-1 font-weight-bold">Recent Audit Activity</div>
              <div class="text-caption text-medium-emphasis">Latest automated entity changes</div>
            </div>
            <v-btn size="x-small" variant="tonal" color="primary" @click="router.push('/audit-logs')">View All</v-btn>
          </div>

          <v-timeline density="compact" side="end" truncate-line="both" class="mt-2">
            <v-timeline-item
              v-for="act in stats?.recentActivities ?? []"
              :key="act.id"
              :dot-color="actionColor(act.action)"
              size="x-small"
            >
              <div class="d-flex align-center justify-space-between ga-2">
                <span class="text-body-2 font-weight-semibold">{{ act.entityName }}</span>
                <v-chip size="x-small" :color="actionColor(act.action)" variant="tonal">{{ act.action }}</v-chip>
              </div>
              <div class="text-caption text-medium-emphasis">
                by {{ act.userName || 'SYSTEM' }} • {{ formatDate(act.createdAt) }}
              </div>
            </v-timeline-item>
          </v-timeline>

          <div v-if="!loading && !(stats?.recentActivities?.length)" class="text-center py-6 text-caption text-medium-emphasis">
            No audit events recorded yet.
          </div>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
