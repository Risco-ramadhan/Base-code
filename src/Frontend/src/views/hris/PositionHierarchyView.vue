<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import PositionHierarchyNodeCard from '@/components/hris/PositionHierarchyNode.vue'
import type { ApiResponse } from '@/types/api'
import type {
  JobPositionOverview,
  OrganizationOverview,
  PositionHierarchyNode,
  PositionHierarchyOverview,
} from '@/types/hris'

const router = useRouter()
const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const activeTab = ref<'chart' | 'table' | 'history'>('chart')
const zoom = ref(1)
const companyFilter = ref<string | null>(null)
const departmentFilter = ref<string | null>(null)
const searchQuery = ref('')

const org = ref<OrganizationOverview | null>(null)
const jobsOverview = ref<JobPositionOverview | null>(null)
const data = ref<PositionHierarchyOverview>({
  roots: [],
  totalPositions: 0,
  totalBudgetHeadcount: 0,
  totalFilledHeadcount: 0,
  vacantSlots: 0,
  recentHistories: [],
})

const selectedNode = ref<PositionHierarchyNode | null>(null)
const detailDialog = ref(false)
const reparentForm = ref({
  newParentPositionId: null as string | null,
  effectiveDate: new Date().toISOString().slice(0, 10),
})

const filteredDepartments = computed(() =>
  (org.value?.departments ?? []).filter((d) => !companyFilter.value || d.companyId === companyFilter.value),
)

// Flatten tree for Compact Tree Table view
interface FlatTreeRow {
  node: PositionHierarchyNode
  depth: number
}
const flatRows = computed<FlatTreeRow[]>(() => {
  const result: FlatTreeRow[] = []
  const walk = (nodes: PositionHierarchyNode[], depth: number) => {
    for (const n of nodes) {
      result.push({ node: n, depth })
      if (n.children.length) walk(n.children, depth + 1)
    }
  }
  walk(data.value.roots, 0)
  return result
})

const reparentCandidates = computed(() => {
  if (!selectedNode.value) return []
  return (jobsOverview.value?.positions ?? [])
    .filter((p) => p.companyId === selectedNode.value!.companyId && p.id !== selectedNode.value!.id)
    .map((p) => ({
      title: `${p.code} — ${p.name} (${p.gradeCode})`,
      value: p.id,
    }))
})

const fetchHierarchy = async () => {
  loading.value = true
  try {
    const res = await api.get<ApiResponse<PositionHierarchyOverview>>('/hris/jobs/hierarchy', {
      params: {
        companyId: companyFilter.value || undefined,
        departmentId: departmentFilter.value || undefined,
      },
    })
    data.value = res.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load position hierarchy', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, jobsRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<JobPositionOverview>>('/hris/jobs/overview'),
    ])
    org.value = orgRes.data.data
    jobsOverview.value = jobsRes.data.data
  } catch {
    // ignore optional ref failure
  }
}

const openNodeDetail = (node: PositionHierarchyNode) => {
  selectedNode.value = node
  reparentForm.value = {
    newParentPositionId: node.parentPositionId ?? null,
    effectiveDate: new Date().toISOString().slice(0, 10),
  }
  detailDialog.value = true
}

const saveReparent = async () => {
  if (!selectedNode.value) return
  saving.value = true
  try {
    await api.put(`/hris/jobs/positions/${selectedNode.value.id}/parent`, reparentForm.value)
    snackbar.notify('Position reporting line updated.', 'success')
    detailDialog.value = false
    await Promise.all([fetchHierarchy(), fetchRefs()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to update reporting line', 'error')
  } finally {
    saving.value = false
  }
}

watch(companyFilter, () => {
  departmentFilter.value = null
  fetchHierarchy()
})
watch(departmentFilter, fetchHierarchy)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchHierarchy()])
})
</script>

<template>
  <div>
    <!-- Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Company Position Hierarchy &amp; Org Chart</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Interactive reporting-line tree per legal entity, active position holders, vacant headcount tracking, and effective-dated hierarchy history.
        </p>
      </div>
      <div class="d-flex flex-wrap align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          style="min-width: 210px"
        />
        <v-select
          v-model="departmentFilter"
          :items="filteredDepartments"
          item-title="name"
          item-value="id"
          label="Filter Department"
          clearable
          hide-details
          style="min-width: 190px"
        />
        <v-text-field
          v-model="searchQuery"
          prepend-inner-icon="mdi-magnify"
          placeholder="Highlight position / employee..."
          clearable
          hide-details
          style="min-width: 230px"
        />
      </div>
    </div>

    <!-- 4 Summary KPI Cards -->
    <v-row class="mb-5">
      <v-col cols="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Total Positions</div>
              <div class="text-h5 font-weight-bold text-primary mt-1">{{ data.totalPositions }}</div>
            </div>
            <v-avatar color="primary" variant="tonal" rounded><v-icon icon="mdi-sitemap-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Budget Headcount</div>
              <div class="text-h5 font-weight-bold mt-1">{{ data.totalBudgetHeadcount }}</div>
            </div>
            <v-avatar color="info" variant="tonal" rounded><v-icon icon="mdi-account-group-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Filled Positions</div>
              <div class="text-h5 font-weight-bold text-success mt-1">{{ data.totalFilledHeadcount }}</div>
            </div>
            <v-avatar color="success" variant="tonal" rounded><v-icon icon="mdi-account-check-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Vacant Slots</div>
              <div class="text-h5 font-weight-bold text-warning mt-1">{{ data.vacantSlots }}</div>
            </div>
            <v-avatar color="warning" variant="tonal" rounded><v-icon icon="mdi-account-search-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- Main Chart / Table Card -->
    <v-card>
      <div class="d-flex flex-wrap align-center justify-space-between px-4 pt-2 border-b ga-2">
        <v-tabs v-model="activeTab" color="primary">
          <v-tab value="chart" prepend-icon="mdi-family-tree">Visual Org Chart</v-tab>
          <v-tab value="table" prepend-icon="mdi-format-list-bulleted-type">Compact Tree Table</v-tab>
          <v-tab value="history" prepend-icon="mdi-history">Reporting History ({{ data.recentHistories.length }})</v-tab>
        </v-tabs>

        <div v-if="activeTab === 'chart'" class="d-flex align-center ga-1 pb-2">
          <v-btn size="x-small" variant="tonal" icon="mdi-magnify-minus-outline" @click="zoom = Math.max(0.7, Number((zoom - 0.1).toFixed(2)))" title="Zoom Out" />
          <v-chip size="x-small" variant="outlined">{{ Math.round(zoom * 100) }}%</v-chip>
          <v-btn size="x-small" variant="tonal" icon="mdi-magnify-plus-outline" @click="zoom = Math.min(1.3, Number((zoom + 0.1).toFixed(2)))" title="Zoom In" />
          <v-btn size="x-small" variant="text" @click="zoom = 1">Reset</v-btn>
        </div>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <!-- TAB 1: VISUAL ORG CHART -->
        <v-window-item value="chart">
          <v-card-text class="pa-6 overflow-x-auto" style="min-height: 420px">
            <div v-if="data.roots.length === 0 && !loading" class="text-center py-12 text-medium-emphasis">
              No positions matched the selected filter.
            </div>
            <div
              v-else
              class="d-flex justify-center align-start ga-10 pb-4"
              :style="{ transform: `scale(${zoom})`, transformOrigin: 'top center' }"
            >
              <PositionHierarchyNodeCard
                v-for="root in data.roots"
                :key="root.id"
                :node="root"
                :search-query="searchQuery"
                @select="openNodeDetail"
              />
            </div>
          </v-card-text>
        </v-window-item>

        <!-- TAB 2: COMPACT INDENTED TREE TABLE -->
        <v-window-item value="table">
          <v-table hover>
            <thead>
              <tr>
                <th>Position Hierarchy</th>
                <th>Company &amp; Department</th>
                <th>Grade</th>
                <th>Current Occupants</th>
                <th class="text-center">Headcount</th>
                <th class="text-right">Action</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="row in flatRows" :key="row.node.id" class="cursor-pointer" @click="openNodeDetail(row.node)">
                <td class="py-2">
                  <div class="d-flex align-center" :style="{ paddingLeft: `${row.depth * 24}px` }">
                    <v-icon
                      v-if="row.depth > 0"
                      icon="mdi-subdirectory-arrow-right"
                      size="16"
                      class="me-2 text-primary"
                    />
                    <div>
                      <div class="font-weight-bold">{{ row.node.name }}</div>
                      <div class="text-caption text-medium-emphasis">{{ row.node.code }} • {{ row.node.jobTitle }}</div>
                    </div>
                  </div>
                </td>
                <td>
                  <div>{{ row.node.companyName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ row.node.departmentName || 'Corporate' }}</div>
                </td>
                <td>
                  <v-chip size="x-small" color="primary" variant="tonal">
                    {{ row.node.gradeCode }} (L{{ row.node.gradeLevel }})
                  </v-chip>
                </td>
                <td>
                  <span v-if="row.node.occupants.length > 0" class="text-body-2">
                    {{ row.node.occupants.map((o) => o.fullName).join(', ') }}
                  </span>
                  <span v-else class="text-caption text-error">Vacant</span>
                </td>
                <td class="text-center">
                  <v-chip
                    size="x-small"
                    variant="tonal"
                    :color="row.node.filledHeadcount >= row.node.budgetHeadcount ? 'success' : 'warning'"
                  >
                    {{ row.node.filledHeadcount }} / {{ row.node.budgetHeadcount }}
                  </v-chip>
                </td>
                <td class="text-right">
                  <v-btn size="small" variant="tonal" color="primary" @click.stop="openNodeDetail(row.node)">
                    Inspect / Reparent
                  </v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- TAB 3: REPORTING LINE HISTORY -->
        <v-window-item value="history">
          <v-table hover>
            <thead>
              <tr>
                <th>Position</th>
                <th>Reports To (Parent Position)</th>
                <th>Effective Window</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="h in data.recentHistories" :key="h.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ h.positionName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ h.positionCode }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ h.parentPositionName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ h.parentPositionCode }}</div>
                </td>
                <td class="text-caption">
                  {{ h.startDate.slice(0, 10) }} → {{ h.endDate ? h.endDate.slice(0, 10) : 'Present' }}
                </td>
                <td>
                  <v-chip :color="h.isActive ? 'success' : 'secondary'" size="x-small" variant="tonal">
                    {{ h.isActive ? 'Active' : 'Historical' }}
                  </v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Node Detail & Reparenting Modal -->
    <v-dialog v-model="detailDialog" max-width="640">
      <v-card v-if="selectedNode">
        <v-card-title class="d-flex align-center justify-space-between pa-5 border-b">
          <div>
            <div class="text-h6 font-weight-bold">{{ selectedNode.name }}</div>
            <div class="text-caption text-medium-emphasis">
              {{ selectedNode.code }} • {{ selectedNode.companyName }} • {{ selectedNode.departmentName || 'Corporate' }}
            </div>
          </div>
          <v-chip color="primary" variant="tonal">{{ selectedNode.gradeCode }} ({{ selectedNode.gradeName }})</v-chip>
        </v-card-title>

        <v-card-text class="pa-5">
          <div class="d-flex align-center justify-space-between mb-3">
            <div class="text-subtitle-2 font-weight-bold">
              Active Position Holders ({{ selectedNode.filledHeadcount }} / {{ selectedNode.budgetHeadcount }} Budgeted)
            </div>
            <v-chip
              :color="selectedNode.filledHeadcount >= selectedNode.budgetHeadcount ? 'success' : 'warning'"
              size="small"
              variant="tonal"
            >
              {{ Math.max(0, selectedNode.budgetHeadcount - selectedNode.filledHeadcount) }} Vacant Slot(s)
            </v-chip>
          </div>

          <v-list v-if="selectedNode.occupants.length > 0" border rounded class="mb-5" density="compact">
            <v-list-item
              v-for="occ in selectedNode.occupants"
              :key="occ.employeeId"
              prepend-icon="mdi-account-tie-outline"
              :title="occ.fullName"
              :subtitle="`${occ.employeeNo} • ${occ.employmentType || 'Permanent'} • Joined ${occ.joinDate.slice(0, 10)}`"
              @click="detailDialog = false; router.push(`/hris/employees/${occ.employeeId}`)"
            >
              <template #append>
                <v-btn size="x-small" variant="text" color="primary" append-icon="mdi-open-in-new">360°</v-btn>
              </template>
            </v-list-item>
          </v-list>
          <v-alert v-else type="warning" variant="tonal" density="compact" class="mb-5">
            No active employee currently holds this position.
          </v-alert>

          <template v-if="authStore.hasPermission('Hris.JobPosition.Manage')">
            <v-divider class="mb-4" />
            <div class="text-subtitle-2 font-weight-bold mb-3">Change Supervisor / Reporting Line</div>
            <v-row>
              <v-col cols="12" sm="7">
                <v-select
                  v-model="reparentForm.newParentPositionId"
                  :items="reparentCandidates"
                  item-title="title"
                  item-value="value"
                  label="Reports To (Top-Level if empty)"
                  clearable
                />
              </v-col>
              <v-col cols="12" sm="5">
                <v-text-field v-model="reparentForm.effectiveDate" label="Effective Date" type="date" />
              </v-col>
            </v-row>
          </template>
        </v-card-text>

        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">Close</v-btn>
          <v-btn
            v-if="authStore.hasPermission('Hris.JobPosition.Manage')"
            color="primary"
            :loading="saving"
            @click="saveReparent"
          >
            Save Reporting Line
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
