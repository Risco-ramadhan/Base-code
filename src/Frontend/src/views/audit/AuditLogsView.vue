<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse, AuditLogItem, PagedResponse } from '@/types/api'

const snackbar = useSnackbarStore()

const loading = ref(false)
const logs = ref<AuditLogItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const search = ref('')
const actionFilter = ref<string | null>(null)
const selectedLog = ref<AuditLogItem | null>(null)
const diffDialogOpen = ref(false)

const headers = [
  { title: 'Timestamp', key: 'createdAt', sortable: false },
  { title: 'Actor', key: 'userName', sortable: false },
  { title: 'Action', key: 'action', sortable: false },
  { title: 'Entity', key: 'entityName', sortable: false },
  { title: 'Affected Columns', key: 'affectedColumns', sortable: false },
  { title: 'Diff', key: 'actions', sortable: false, align: 'end' as const },
]

const actionColor = (action: string) => {
  if (action === 'CREATE') return 'success'
  if (action === 'UPDATE') return 'info'
  if (action === 'SOFT_DELETE' || action === 'DELETE') return 'error'
  return 'primary'
}

const prettyJson = (raw?: string | null) => {
  if (!raw) return '— (no data)'
  try {
    return JSON.stringify(JSON.parse(raw), null, 2)
  } catch {
    return raw
  }
}

const fetchLogs = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PagedResponse<AuditLogItem>>>('/audit-logs', {
      params: {
        page: page.value,
        pageSize: pageSize.value,
        search: search.value || undefined,
        actionType: actionFilter.value || undefined,
      },
    })
    logs.value = data.data.items
    totalCount.value = data.data.totalCount
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to fetch audit trail', 'error')
  } finally {
    loading.value = false
  }
}

const openDiff = (log: AuditLogItem) => {
  selectedLog.value = log
  diffDialogOpen.value = true
}

watch(actionFilter, () => {
  page.value = 1
  fetchLogs()
})

onMounted(fetchLogs)
</script>

<template>
  <div>
    <div class="mb-5">
      <div class="text-h5 font-weight-bold">Automated Audit Trail</div>
      <div class="text-body-2 text-medium-emphasis">
        Captured automatically by EF Core AuditableEntityInterceptor with sensitive fields redacted
      </div>
    </div>

    <v-card class="materio-card">
      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="6">
            <v-text-field
              v-model="search"
              placeholder="Search actor, entity name, entity id, columns..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchLogs()"
              @click:clear="search = ''; page = 1; fetchLogs()"
            />
          </v-col>
          <v-col cols="12" sm="6" md="4">
            <v-select
              v-model="actionFilter"
              :items="['CREATE', 'UPDATE', 'SOFT_DELETE', 'DELETE']"
              label="Filter by Action"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" sm="6" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="fetchLogs">
              Refresh
            </v-btn>
          </v-col>
        </v-row>
      </div>

      <v-divider />

      <v-data-table-server
        v-model:items-per-page="pageSize"
        v-model:page="page"
        :headers="headers"
        :items="logs"
        :items-length="totalCount"
        :loading="loading"
        @update:options="fetchLogs"
      >
        <template #item.createdAt="{ item }">
          <span class="text-caption">{{ new Date(item.createdAt).toLocaleString() }}</span>
        </template>

        <template #item.userName="{ item }">
          <div class="text-body-2 font-weight-medium">{{ item.userName || 'SYSTEM' }}</div>
          <div class="text-caption text-medium-emphasis">{{ item.ipAddress || 'local' }}</div>
        </template>

        <template #item.action="{ item }">
          <v-chip size="small" :color="actionColor(item.action)" variant="tonal" class="font-weight-semibold">
            {{ item.action }}
          </v-chip>
        </template>

        <template #item.entityName="{ item }">
          <div class="text-body-2 font-weight-semibold">{{ item.entityName }}</div>
          <div class="text-caption text-medium-emphasis text-truncate" style="max-width: 180px">{{ item.entityId }}</div>
        </template>

        <template #item.affectedColumns="{ item }">
          <span class="text-caption text-medium-emphasis">{{ item.affectedColumns || 'Full Entity Snapshot' }}</span>
        </template>

        <template #item.actions="{ item }">
          <v-btn size="small" variant="tonal" color="primary" prepend-icon="mdi-code-json" @click="openDiff(item)">
            Inspect JSON
          </v-btn>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Before / After JSON Diff Dialog -->
    <v-dialog v-model="diffDialogOpen" max-width="820">
      <v-card v-if="selectedLog" class="materio-card pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div>
            <div class="text-h6 font-weight-bold">
              {{ selectedLog.entityName }} — {{ selectedLog.action }}
            </div>
            <div class="text-caption text-medium-emphasis">
              Client: {{ selectedLog.clientCode }} • Actor: {{ selectedLog.userName }} • {{ new Date(selectedLog.createdAt).toLocaleString() }}
            </div>
          </div>
          <v-btn icon variant="text" size="small" @click="diffDialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </div>

        <v-row>
          <v-col cols="12" md="6">
            <div class="text-caption font-weight-bold text-uppercase text-error mb-2">Before (OldValues)</div>
            <pre class="materio-json-pre">{{ prettyJson(selectedLog.oldValues) }}</pre>
          </v-col>
          <v-col cols="12" md="6">
            <div class="text-caption font-weight-bold text-uppercase text-success mb-2">After (NewValues)</div>
            <pre class="materio-json-pre">{{ prettyJson(selectedLog.newValues) }}</pre>
          </v-col>
        </v-row>
      </v-card>
    </v-dialog>
  </div>
</template>
