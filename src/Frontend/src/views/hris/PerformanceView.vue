<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type { PerformanceAppraisalItem, PerformanceOverview } from '@/types/hrisTalent'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const activeTab = ref('appraisals')
const companyFilter = ref<string | null>(null)
const statusFilter = ref<ApprovalStatus | null>(null)

const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const data = ref<PerformanceOverview>({
  cycles: [],
  kpiTemplates: [],
  appraisals: [],
  appraisalCounts: { draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 },
  menuRequiresApproval: true,
  menuApprovalStepsCount: 2,
})

// Scorecard inspection modal
const detailDialog = ref(false)
const selectedAppraisal = ref<PerformanceAppraisalItem | null>(null)

// Create Appraisal Modal with dynamic KPI builder
const createDialog = ref(false)
const aprForm = ref({
  appraisalCycleId: '',
  employeeId: '',
  reviewerName: 'Nadia Kusuma',
  employeeSelfComment: '',
  managerSummary: '',
  kpiGoals: [
    { kpiTemplateId: null as string | null, kpiName: 'On-Time Project Delivery', category: 'Operational', weightPercent: 40, targetValue: '95%', actualValue: '97%', score: 90, notes: '' },
    { kpiTemplateId: null as string | null, kpiName: 'Work Quality & Accuracy', category: 'Customer', weightPercent: 35, targetValue: '0 Critical Defects', actualValue: '0 Critical Defects', score: 88, notes: '' },
    { kpiTemplateId: null as string | null, kpiName: 'Learning & Collaboration', category: 'Learning', weightPercent: 25, targetValue: '16 hrs', actualValue: '18 hrs', score: 85, notes: '' },
  ],
})

const totalWeight = computed(() => aprForm.value.kpiGoals.reduce((s, g) => s + (Number(g.weightPercent) || 0), 0))
const previewScore = computed(() =>
  Number(aprForm.value.kpiGoals.reduce((s, g) => s + ((Number(g.score) || 0) * (Number(g.weightPercent) || 0)) / 100, 0).toFixed(2)),
)

// Workflow Action Modal
const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<PerformanceAppraisalItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const fetchOverview = async () => {
  loading.value = true
  try {
    const res = await api.get<ApiResponse<PerformanceOverview>>('/hris/performance', {
      params: { companyId: companyFilter.value || undefined, status: statusFilter.value || undefined },
    })
    data.value = res.data.data
    if (data.value.cycles.length && !aprForm.value.appraisalCycleId) {
      aprForm.value.appraisalCycleId = data.value.cycles[0].id
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load performance data', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, empRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
    ])
    org.value = orgRes.data.data
    employees.value = empRes.data.data.items
    if (employees.value.length) aprForm.value.employeeId = employees.value[0].id
  } catch {
    // ignore
  }
}

const saveAppraisal = async (submitImmediately: boolean) => {
  if (Math.abs(totalWeight.value - 100) > 0.01) {
    snackbar.notify(`Total KPI weight must equal 100% (currently ${totalWeight.value}%).`, 'warning')
    return
  }
  saving.value = true
  try {
    await api.post('/hris/performance/appraisals', { ...aprForm.value, submitImmediately })
    snackbar.notify(submitImmediately ? 'Appraisal submitted for calibration!' : 'Appraisal saved as Draft.')
    createDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create appraisal', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (a: PerformanceAppraisalItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = a
  actionType.value = type
  actionRemarks.value = ''
  actionDialog.value = true
}

const confirmAction = async () => {
  if (!actionTarget.value) return
  if ((actionType.value === 'reject' || actionType.value === 'void') && !actionRemarks.value.trim()) {
    snackbar.notify('Reason is required.', 'warning')
    return
  }
  actionLoading.value = true
  try {
    const res = await api.post(`/hris/performance/appraisals/${actionTarget.value.id}/${actionType.value}`, {
      remarks: actionRemarks.value.trim() || null,
    })
    snackbar.notify(res.data.message || 'Status updated.')
    actionDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const deleteAppraisal = async (id: string) => {
  try {
    await api.delete(`/hris/performance/appraisals/${id}`)
    snackbar.notify('Draft appraisal deleted.')
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const ratingColor = (score: number) => (score >= 90 ? 'success' : score >= 80 ? 'primary' : score >= 70 ? 'info' : 'warning')

watch([companyFilter, statusFilter], fetchOverview)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchOverview()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Performance Management &amp; KPI Scorecards</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Weighted KPI goal scorecards (100% weight validation), auto rating grade, and 2-level calibration approval.
        </p>
      </div>
      <div class="d-flex align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          style="min-width: 220px"
        />
        <v-btn
          v-if="authStore.hasPermission('Hris.Performance.Manage')"
          color="primary"
          prepend-icon="mdi-clipboard-check-outline"
          @click="createDialog = true"
        >
          New Appraisal
        </v-btn>
      </div>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="appraisals" prepend-icon="mdi-star-box-outline">
          Appraisals ({{ data.appraisals.length }})
        </v-tab>
        <v-tab value="cycles" prepend-icon="mdi-calendar-range">
          Cycles &amp; KPI Library ({{ data.cycles.length }})
        </v-tab>
      </v-tabs>

      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <v-window-item value="appraisals">
          <v-table hover>
            <thead>
              <tr>
                <th>Appraisal &amp; Employee</th>
                <th>Cycle &amp; Reviewer</th>
                <th class="text-center">Weighted Score</th>
                <th>Rating Grade</th>
                <th>Status</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="a in data.appraisals" :key="a.id">
                <td class="py-2">
                  <div class="font-weight-bold text-primary cursor-pointer" @click="selectedAppraisal = a; detailDialog = true">
                    {{ a.employeeName }} ({{ a.employeeNo }})
                  </div>
                  <div class="text-caption text-medium-emphasis">{{ a.documentNumber }} • {{ a.companyName }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ a.cycleCode }} — {{ a.cycleName }}</div>
                  <div class="text-caption text-medium-emphasis">Reviewer: {{ a.reviewerName }} • {{ a.kpiResults.length }} KPIs</div>
                </td>
                <td class="text-center">
                  <v-chip :color="ratingColor(a.totalScore)" variant="flat" class="font-weight-bold">
                    {{ a.totalScore }} / 100
                  </v-chip>
                </td>
                <td>
                  <span class="font-weight-medium">{{ a.finalRating }}</span>
                </td>
                <td>
                  <ApprovalStatusChip :status="a.approvalStatus" :current-step="a.currentStepOrder" :total-steps="a.totalSteps" />
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn size="small" variant="tonal" color="primary" prepend-icon="mdi-eye-outline" @click="selectedAppraisal = a; detailDialog = true">
                      KPIs
                    </v-btn>
                    <v-btn v-if="a.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Performance.Submit')" icon="mdi-send-outline" size="small" variant="text" color="primary" @click="openAction(a, 'submit')" />
                    <v-btn v-if="a.approvalStatus === 'Pending' && a.canCurrentUserApprove" icon="mdi-check-circle-outline" size="small" variant="text" color="success" @click="openAction(a, 'approve')" />
                    <v-btn v-if="a.approvalStatus === 'Pending' && a.canCurrentUserApprove" icon="mdi-close-circle-outline" size="small" variant="text" color="error" @click="openAction(a, 'reject')" />
                    <v-btn v-if="a.approvalStatus === 'Approved' && authStore.hasPermission('Hris.Performance.Void')" icon="mdi-cancel" size="small" variant="text" color="warning" @click="openAction(a, 'void')" />
                    <v-btn v-if="a.approvalInstanceId" icon="mdi-timeline-clock-outline" size="small" variant="text" @click="selectedInstanceId = a.approvalInstanceId; timelineOpen = true" />
                    <v-btn v-if="a.approvalStatus === 'Draft'" icon="mdi-delete-outline" size="small" variant="text" color="error" @click="deleteAppraisal(a.id)" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="cycles">
          <v-card-text>
            <h6 class="text-h6 font-weight-bold mb-3">Active Appraisal Cycles</h6>
            <v-table density="compact" class="mb-6">
              <thead>
                <tr><th>Code</th><th>Cycle Name</th><th>Company</th><th>Window</th></tr>
              </thead>
              <tbody>
                <tr v-for="c in data.cycles" :key="c.id">
                  <td class="font-weight-bold">{{ c.code }}</td>
                  <td>{{ c.name }}</td>
                  <td>{{ c.companyName }}</td>
                  <td>{{ c.startDate.slice(0, 10) }} → {{ c.endDate.slice(0, 10) }}</td>
                </tr>
              </tbody>
            </v-table>

            <h6 class="text-h6 font-weight-bold mb-3">Master KPI Templates</h6>
            <v-table density="compact">
              <thead>
                <tr><th>Code</th><th>KPI Name</th><th>Category</th><th class="text-right">Default Weight</th><th>Unit</th></tr>
              </thead>
              <tbody>
                <tr v-for="k in data.kpiTemplates" :key="k.id">
                  <td class="font-weight-bold">{{ k.code }}</td>
                  <td>{{ k.name }}</td>
                  <td><v-chip size="x-small" color="info" variant="tonal">{{ k.category }}</v-chip></td>
                  <td class="text-right font-weight-bold">{{ k.defaultWeightPercent }}%</td>
                  <td>{{ k.measurementUnit }}</td>
                </tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- KPI Scorecard Detail Modal -->
    <v-dialog v-model="detailDialog" max-width="860">
      <v-card v-if="selectedAppraisal">
        <v-card-title class="d-flex align-center justify-space-between pa-5 border-b">
          <div>
            <div class="text-h6 font-weight-bold">{{ selectedAppraisal.employeeName }} — {{ selectedAppraisal.cycleCode }}</div>
            <div class="text-caption text-medium-emphasis">
              {{ selectedAppraisal.documentNumber }} • Reviewer: {{ selectedAppraisal.reviewerName }} • Rating: <strong>{{ selectedAppraisal.finalRating }}</strong>
            </div>
          </div>
          <v-chip :color="ratingColor(selectedAppraisal.totalScore)" size="large" variant="flat" class="font-weight-bold">
            Score: {{ selectedAppraisal.totalScore }}
          </v-chip>
        </v-card-title>
        <v-card-text class="pa-5">
          <v-table density="compact" class="mb-4">
            <thead>
              <tr>
                <th>KPI Goal</th>
                <th>Category</th>
                <th class="text-right">Weight</th>
                <th>Target vs Actual</th>
                <th class="text-right">Score</th>
                <th class="text-right">Weighted</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="k in selectedAppraisal.kpiResults" :key="k.id">
                <td class="font-weight-medium">{{ k.kpiName }}</td>
                <td><v-chip size="x-small" variant="tonal" color="info">{{ k.category }}</v-chip></td>
                <td class="text-right">{{ k.weightPercent }}%</td>
                <td class="text-caption">Target: {{ k.targetValue }} • Actual: <strong>{{ k.actualValue }}</strong></td>
                <td class="text-right">{{ k.score }}</td>
                <td class="text-right font-weight-bold text-primary">{{ k.weightedScore }}</td>
              </tr>
            </tbody>
          </v-table>
          <v-alert v-if="selectedAppraisal.managerSummary" type="info" variant="tonal" density="compact">
            <strong>Manager Summary:</strong> {{ selectedAppraisal.managerSummary }}
          </v-alert>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">Close</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Create Appraisal Dialog -->
    <v-dialog v-model="createDialog" max-width="760" scrollable>
      <v-card>
        <v-card-title class="pa-5 pb-2">New Performance Appraisal</v-card-title>
        <v-card-text class="pt-3">
          <v-row class="mb-2">
            <v-col cols="12" sm="4"><v-select v-model="aprForm.appraisalCycleId" :items="data.cycles" item-title="name" item-value="id" label="Appraisal Cycle" /></v-col>
            <v-col cols="12" sm="4"><v-select v-model="aprForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="aprForm.reviewerName" label="Reviewer" /></v-col>
          </v-row>
          <v-alert :type="Math.abs(totalWeight - 100) < 0.01 ? 'success' : 'warning'" variant="tonal" density="compact" class="mb-3">
            Total Weight: <strong>{{ totalWeight }}%</strong> (must equal 100%) • Live Weighted Score Preview: <strong>{{ previewScore }} / 100</strong>
          </v-alert>
          <v-row v-for="(g, idx) in aprForm.kpiGoals" :key="idx" dense class="mb-2 align-center">
            <v-col cols="12" sm="4"><v-text-field v-model="g.kpiName" label="KPI Name" density="compact" hide-details /></v-col>
            <v-col cols="4" sm="2"><v-text-field v-model.number="g.weightPercent" label="Wt %" type="number" density="compact" hide-details /></v-col>
            <v-col cols="4" sm="2"><v-text-field v-model="g.targetValue" label="Target" density="compact" hide-details /></v-col>
            <v-col cols="4" sm="2"><v-text-field v-model="g.actualValue" label="Actual" density="compact" hide-details /></v-col>
            <v-col cols="12" sm="2"><v-text-field v-model.number="g.score" label="Score" type="number" min="0" max="100" density="compact" hide-details /></v-col>
          </v-row>
          <v-textarea v-model="aprForm.managerSummary" label="Manager Calibration Notes" rows="2" class="mt-3" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="saveAppraisal(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveAppraisal(true)">Submit for Calibration</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Action Dialog -->
    <v-dialog v-model="actionDialog" max-width="440">
      <v-card>
        <v-card-title class="pa-5 pb-2 text-capitalize">{{ actionType }} Appraisal</v-card-title>
        <v-card-text>
          <v-textarea v-model="actionRemarks" :label="actionType === 'reject' || actionType === 'void' ? 'Reason (Required)' : 'Comments'" rows="3" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="actionDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="actionLoading" @click="confirmAction">Confirm</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" />
  </div>
</template>
