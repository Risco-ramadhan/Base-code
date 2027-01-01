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

const kpiItems = computed(() => [
  {
    label: 'Active Users',
    value: `${stats.value?.activeUsers ?? 0} / ${stats.value?.totalUsers ?? 0}`,
    meta: 'Enabled accounts',
    route: '/users',
  },
  {
    label: 'Roles',
    value: `${stats.value?.totalRoles ?? 0}`,
    meta: `${stats.value?.totalPermissions ?? 0} assigned permissions`,
    route: '/roles',
  },
  {
    label: 'Navigation Menus',
    value: `${stats.value?.totalMenus ?? 0}`,
    meta: `${stats.value?.enabledModulesCount ?? 0} of ${stats.value?.totalModulesCount ?? 0} modules active`,
    route: '/menus',
  },
  {
    label: 'Changes (24h)',
    value: `${stats.value?.auditEventsLast24Hours ?? 0}`,
    meta: 'Recorded audit events',
    route: '/audit-logs',
  },
])

const actionDotColor = (action: string) => {
  if (action === 'CREATE') return 'rgb(var(--v-theme-success))'
  if (action === 'UPDATE') return 'rgb(var(--v-theme-info))'
  if (action === 'SOFT_DELETE' || action === 'DELETE') return 'rgb(var(--v-theme-error))'
  return 'rgb(var(--v-theme-secondary))'
}

const formatDate = (iso: string) =>
  new Date(iso).toLocaleString('en-GB', {
    day: '2-digit',
    month: 'short',
    hour: '2-digit',
    minute: '2-digit',
  })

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
    <!-- Page Header -->
    <div class="eb-page-header">
      <div>
        <h1 class="eb-page-title">Overview</h1>
        <p class="eb-page-subtitle">
          {{ authStore.user?.fullName }} · {{ clientStore.clientInfo?.clientName || clientStore.branding.appName }}
        </p>
      </div>
      <div class="d-flex flex-wrap ga-2">
        <v-btn variant="outlined" color="secondary" size="small" prepend-icon="mdi-inbox-outline" @click="router.push('/approvals')">
          Approval Inbox
        </v-btn>
        <v-btn color="primary" size="small" prepend-icon="mdi-plus" @click="router.push('/purchase-requests')">
          Purchase Requests
        </v-btn>
      </div>
    </div>

    <!-- Unified KPI Strip -->
    <section class="eb-kpi-strip mb-6" aria-label="Workspace metrics">
      <div
        v-for="item in kpiItems"
        :key="item.label"
        class="eb-kpi-cell eb-kpi-cell--link"
        @click="router.push(item.route)"
      >
        <div class="d-flex align-center justify-space-between">
          <span class="eb-kpi-label">{{ item.label }}</span>
          <v-icon size="14" color="medium-emphasis">mdi-arrow-top-right</v-icon>
        </div>
        <div v-if="loading" class="mt-2">
          <v-skeleton-loader type="text" width="72" />
        </div>
        <div v-else class="eb-kpi-value">{{ item.value }}</div>
        <div class="eb-kpi-meta eb-tabular">{{ item.meta }}</div>
      </div>
    </section>

    <!-- Main Two-Column Grid -->
    <v-row>
      <v-col cols="12" lg="7">
        <v-card class="eb-surface h-100">
          <div class="d-flex align-center justify-space-between px-5 py-4" style="border-bottom: var(--eb-border)">
            <div>
              <div class="text-body-1 font-weight-semibold">Recent Activity</div>
              <div class="text-caption text-medium-emphasis">Latest tracked record changes</div>
            </div>
            <v-btn size="x-small" variant="outlined" color="secondary" @click="router.push('/audit-logs')">
              View all
            </v-btn>
          </div>

          <div v-if="loading" class="pa-5">
            <v-skeleton-loader v-for="n in 4" :key="n" type="list-item-two-line" class="mb-1" />
          </div>

          <div v-else-if="stats?.recentActivities?.length">
            <div
              v-for="(act, idx) in stats.recentActivities"
              :key="act.id"
              class="d-flex align-center justify-space-between ga-3 px-5 py-3"
              :style="idx > 0 ? 'border-top: var(--eb-border)' : ''"
            >
              <div class="d-flex align-center ga-3" style="min-width: 0">
                <span class="eb-status-dot" :style="{ backgroundColor: actionDotColor(act.action) }" />
                <div style="min-width: 0">
                  <div class="text-body-2 font-weight-medium text-truncate">
                    <span class="eb-mono">{{ act.entityName }}</span>
                  </div>
                  <div class="text-caption text-medium-emphasis">
                    {{ act.userName || 'System' }}
                  </div>
                </div>
              </div>

              <div class="d-flex align-center ga-3 flex-shrink-0">
                <span class="eb-status-badge eb-status-badge--sm">{{ act.action }}</span>
                <span class="eb-mono text-caption text-medium-emphasis eb-tabular" style="min-width: 96px; text-align: right">
                  {{ formatDate(act.createdAt) }}
                </span>
              </div>
            </div>
          </div>

          <div v-else class="text-center py-10 px-4">
            <v-icon size="28" color="medium-emphasis" class="mb-2">mdi-history</v-icon>
            <div class="text-body-2 font-weight-medium">No activity recorded yet</div>
            <div class="text-caption text-medium-emphasis mt-1">Changes to records will appear here automatically.</div>
          </div>
        </v-card>
      </v-col>

      <v-col cols="12" lg="5" class="d-flex flex-column ga-4">
        <v-card class="eb-surface">
          <div class="d-flex align-center justify-space-between px-5 py-4" style="border-bottom: var(--eb-border)">
            <div>
              <div class="text-body-1 font-weight-semibold">Role Distribution</div>
              <div class="text-caption text-medium-emphasis">Users assigned per access role</div>
            </div>
            <v-btn size="x-small" variant="outlined" color="secondary" @click="router.push('/roles')">
              Manage
            </v-btn>
          </div>

          <div class="pa-5">
            <div v-if="loading">
              <v-skeleton-loader v-for="n in 3" :key="n" type="text" class="mb-3" />
            </div>
            <div v-else>
              <div
                v-for="(role, idx) in stats?.roleDistribution ?? []"
                :key="role.roleName"
                :class="idx < (stats?.roleDistribution?.length ?? 0) - 1 ? 'mb-4' : ''"
              >
                <div class="d-flex justify-space-between align-baseline text-body-2 mb-1">
                  <span class="font-weight-medium">{{ role.roleName }}</span>
                  <span class="eb-mono text-caption text-medium-emphasis eb-tabular">{{ role.userCount }}</span>
                </div>
                <v-progress-linear
                  :model-value="stats?.totalUsers ? (role.userCount / stats.totalUsers) * 100 : 0"
                  :color="role.accentColor || 'primary'"
                  height="6"
                  rounded="sm"
                  bg-opacity="0.12"
                />
              </div>
            </div>
          </div>
        </v-card>

        <v-card class="eb-surface">
          <div class="d-flex align-center justify-space-between px-5 py-4" style="border-bottom: var(--eb-border)">
            <div>
              <div class="text-body-1 font-weight-semibold">Workspace Notes</div>
              <div class="text-caption text-medium-emphasis">Active configuration summary</div>
            </div>
            <v-btn
              v-if="authStore.hasPermission('System.ClientConfig.View')"
              size="x-small"
              variant="outlined"
              color="secondary"
              @click="router.push('/client-profile')"
            >
              Details
            </v-btn>
          </div>

          <div class="pa-5">
            <div v-if="stats?.clientHighlights?.length" class="d-flex flex-column ga-3">
              <div v-for="(item, idx) in stats.clientHighlights" :key="idx" class="d-flex align-start ga-2 text-body-2">
                <v-icon size="16" color="success" class="mt-1 flex-shrink-0">mdi-check</v-icon>
                <span class="text-medium-emphasis">{{ item }}</span>
              </div>
            </div>
            <div v-else class="text-caption text-medium-emphasis">
              {{ clientStore.branding.appTagline }}
            </div>
          </div>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
