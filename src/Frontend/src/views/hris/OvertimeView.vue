<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  OvertimePolicyItem,
  OvertimeRequestItem,
  PagedResponse,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const canManage = computed(() => authStore.hasPermission('Hris.Overtime.ManagePolicies'))
const canAct = computed(() => authStore.hasPermission('Workflow.Approvals.Act'))

const activeTab = ref<'requests' | 'policies'>('requests')
const loading = ref(false)
const saving = ref(false)

const policies = ref<OvertimePolicyItem[]>([])
const requests = ref<OvertimeRequestItem[]>([])

const reqDialog = ref(false)
const todayIso = new Date().toISOString().slice(0, 10)
const reqForm = ref({
  overtimePolicyId: '',
  workDate: todayIso,
  startLocal: '17:30',
  endLocal: '21:30',
  compensationMode: 'CashPayroll',
  reason: '',
})

const actDialog = ref(false)
const actTarget = ref<OvertimeRequestItem | null>(null)
const actDecision = ref<'Approve' | 'Reject'>('Approve')
const actComments = ref('')

const approvalDot = (s: string) => {
  switch (s) {
    case 'Pending': return '#B45309'
    case 'Approved': return '#15803D'
    case 'Rejected': return '#DC2626'
    case 'Void': return '#64748B'
    default: return '#71717A'
  }
}

const fmtTime = (iso?: string | null) => {
  if (!iso) return '—'
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? '—' : d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', hour12: false })
}

const fetchAll = async () => {
  loading.value = true
  try {
    const [polRes, reqRes] = await Promise.all([
      api.get<ApiResponse<OvertimePolicyItem[]>>('/hris/overtime/policies'),
      api.get<ApiResponse<PagedResponse<OvertimeRequestItem>>>('/hris/overtime/requests', { params: { page: 1, pageSize: 30 } }),
    ])
    policies.value = polRes.data.data
    requests.value = reqRes.data.data.items
    if (!reqForm.value.overtimePolicyId && policies.value.length > 0) {
      const def = policies.value.find((p) => p.isDefault) ?? policies.value[0]
      reqForm.value.overtimePolicyId = def.id
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load overtime data'), 'error')
  } finally {
    loading.value = false
  }
}

const toUtcIso = (dateIso: string, hhmm: string) => new Date(`${dateIso}T${hhmm}:00`).toISOString()

const submitRequest = async () => {
  if (!reqForm.value.reason.trim()) {
    snackbar.notify('Overtime reason is required.', 'warning')
    return
  }
  saving.value = true
  try {
    const startUtc = toUtcIso(reqForm.value.workDate, reqForm.value.startLocal)
    let endDate = reqForm.value.workDate
    if (reqForm.value.endLocal <= reqForm.value.startLocal) {
      const next = new Date(reqForm.value.workDate)
      next.setDate(next.getDate() + 1)
      endDate = next.toISOString().slice(0, 10)
    }
    const endUtc = toUtcIso(endDate, reqForm.value.endLocal)

    await api.post('/hris/overtime/requests', {
      employeeId: null,
      overtimePolicyId: reqForm.value.overtimePolicyId || null,
      workDate: reqForm.value.workDate,
      startTimeUtc: startUtc,
      endTimeUtc: endUtc,
      compensationMode: reqForm.value.compensationMode,
      reason: reqForm.value.reason.trim(),
      submitImmediately: true,
    })
    snackbar.notify('Overtime request (SPL) submitted.')
    reqDialog.value = false
    reqForm.value.reason = ''
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to submit overtime request'), 'error')
  } finally {
    saving.value = false
  }
}

const openDecision = (item: OvertimeRequestItem, decision: 'Approve' | 'Reject') => {
  actTarget.value = item
  actDecision.value = decision
  actComments.value = ''
  actDialog.value = true
}

const submitDecision = async () => {
  if (!actTarget.value) return
  saving.value = true
  try {
    await api.post(`/hris/overtime/requests/${actTarget.value.id}/act`, {
      decision: actDecision.value,
      comments: actComments.value.trim() || null,
    })
    snackbar.notify(`Overtime request ${actDecision.value.toLowerCase()}d.`)
    actDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to process decision'), 'error')
  } finally {
    saving.value = false
  }
}

const voidRequest = async (item: OvertimeRequestItem) => {
  const reason = prompt(`Void overtime ${item.documentNumber}? Enter reason:`)
  if (!reason) return
  try {
    await api.post(`/hris/overtime/requests/${item.id}/void`, { reason })
    snackbar.notify('Overtime request voided.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to void overtime request'), 'error')
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Overtime (SPL)"
      subtitle="PP 35/2021 tiered multiplier calculator, 4h/18h cap monitoring, meal allowance eligibility, and TOIL conversion."
    >
      <template #actions>
        <v-btn color="primary" size="small" prepend-icon="mdi-plus" @click="reqDialog = true">
          New SPL Request
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface">
      <div class="pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="requests">SPL Requests ({{ requests.length }})</v-tab>
          <v-tab value="policies">Calculation Policies ({{ policies.length }})</v-tab>
        </v-tabs>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <template v-if="activeTab === 'requests'">
        <v-table v-if="requests.length > 0">
          <thead>
            <tr>
              <th>Document</th>
              <th>Employee</th>
              <th>Date &amp; Window</th>
              <th class="text-end">Duration</th>
              <th class="text-end">Index Units</th>
              <th>Mode &amp; Flags</th>
              <th>Status</th>
              <th class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in requests" :key="r.id">
              <td class="eb-mono text-caption">{{ r.documentNumber }}</td>
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ r.employeeName }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ r.employeeNumber }} · {{ r.dayType }}</div>
              </td>
              <td class="eb-mono eb-tabular text-caption text-no-wrap">
                {{ r.workDate }} · {{ fmtTime(r.startTimeUtc) }}—{{ fmtTime(r.endTimeUtc) }}
              </td>
              <td class="text-end eb-tabular text-caption">{{ (r.plannedMinutes / 60).toFixed(1) }}h</td>
              <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">
                {{ r.calculatedIndexUnits.toFixed(2) }}
              </td>
              <td>
                <div class="d-flex flex-wrap ga-1">
                  <span class="eb-status-badge eb-status-badge--sm">
                    {{ r.compensationMode === 'ToilConversion' ? `TOIL ${r.toilHoursCredited}h` : 'Cash' }}
                  </span>
                  <span v-if="r.mealAllowanceEligible" class="eb-status-badge eb-status-badge--sm">Meal 1400kcal</span>
                  <span
                    v-if="r.exceedsRegulatoryCap"
                    class="eb-status-badge eb-status-badge--sm"
                    style="color: #B45309"
                    :title="r.capWarningMessage || 'Exceeds PP 35/2021 limit'"
                  >
                    Cap Warning
                  </span>
                </div>
              </td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">
                  <span class="eb-status-dot" :style="{ backgroundColor: approvalDot(r.approvalStatus) }" />
                  <span>{{ r.approvalStatus }}</span>
                </span>
              </td>
              <td class="text-end text-no-wrap">
                <template v-if="canAct && r.canCurrentUserApprove && r.approvalStatus === 'Pending'">
                  <v-btn size="x-small" variant="outlined" color="primary" class="me-1" @click="openDecision(r, 'Approve')">Approve</v-btn>
                  <v-btn size="x-small" variant="outlined" color="error" @click="openDecision(r, 'Reject')">Reject</v-btn>
                </template>
                <v-btn v-else-if="canManage && r.approvalStatus === 'Approved'" size="x-small" variant="text" color="error" @click="voidRequest(r)">
                  Void
                </v-btn>
                <span v-else class="text-caption text-medium-emphasis">—</span>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState
          v-else-if="!loading"
          icon="mdi-timer-plus-outline"
          title="No overtime requests yet"
          description="Submit SPL requests to automatically calculate PP 35/2021 index units, meal eligibility, and TOIL conversion."
          action-label="New SPL Request"
          @action="reqDialog = true"
        />
      </template>

      <template v-else>
        <v-table>
          <thead>
            <tr>
              <th>Policy</th>
              <th>Mode</th>
              <th class="text-end">Daily / Weekly Cap</th>
              <th class="text-end">Meal Threshold</th>
              <th class="text-end">Min / Round</th>
              <th>TOIL</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="p in policies" :key="p.id">
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ p.name }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ p.code }}<span v-if="p.isDefault"> · Default</span></div>
              </td>
              <td><span class="eb-status-badge eb-status-badge--sm">{{ p.calculationMode }}</span></td>
              <td class="text-end eb-tabular text-caption">{{ p.dailyCapHours }}h / {{ p.weeklyCapHours }}h</td>
              <td class="text-end eb-tabular text-caption">{{ p.mealAllowanceThresholdHours }}h</td>
              <td class="text-end eb-tabular text-caption">{{ p.minOvertimeMinutes }}m / {{ p.roundingMinutes }}m</td>
              <td class="text-caption">{{ p.allowToilConversion ? `${p.toilConversionRatio}x (exp ${p.toilExpiryDays}d)` : 'Disabled' }}</td>
            </tr>
          </tbody>
        </v-table>
      </template>
    </v-card>

    <!-- New SPL Request Dialog -->
    <v-dialog v-model="reqDialog" max-width="480" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">New Overtime Request (SPL)</div>
        <v-form @submit.prevent="submitRequest">
          <v-select v-model="reqForm.overtimePolicyId" :items="policies" item-title="name" item-value="id" label="Policy" class="mb-2" />
          <v-text-field v-model="reqForm.workDate" type="date" label="Work Date" required class="mb-2" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="reqForm.startLocal" type="time" label="Start Time" required /></v-col>
            <v-col cols="6"><v-text-field v-model="reqForm.endLocal" type="time" label="End Time" required /></v-col>
          </v-row>
          <v-select
            v-model="reqForm.compensationMode"
            :items="[
              { title: 'Cash Payroll (PP 35/2021 Index)', value: 'CashPayroll' },
              { title: 'Convert to TOIL Leave Credit', value: 'ToilConversion' },
            ]"
            item-title="title"
            item-value="value"
            label="Compensation Mode"
            class="mt-2 mb-2"
          />
          <v-textarea v-model="reqForm.reason" label="Justification / Task" rows="2" required class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="reqDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Submit SPL</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Approval Decision Dialog -->
    <v-dialog v-model="actDialog" max-width="420" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-2">
          {{ actDecision }} Overtime {{ actTarget?.documentNumber }}
        </div>
        <div class="text-caption text-medium-emphasis mb-4">
          {{ actTarget?.employeeName }} · {{ actTarget?.calculatedIndexUnits.toFixed(2) }} index units
        </div>
        <v-textarea v-model="actComments" label="Comments (optional)" rows="2" class="mb-4" />
        <div class="d-flex justify-end ga-2">
          <v-btn variant="outlined" color="secondary" size="small" @click="actDialog = false">Cancel</v-btn>
          <v-btn :color="actDecision === 'Approve' ? 'primary' : 'error'" size="small" :loading="saving" @click="submitDecision">
            Confirm {{ actDecision }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>
  </div>
</template>
