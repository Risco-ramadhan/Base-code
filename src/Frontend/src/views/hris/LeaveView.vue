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
  EmployeeListResult,
  LeaveBalanceItem,
  LeaveLedgerEntryItem,
  LeavePolicyItem,
  LeaveRequestItem,
  LeaveTypeItem,
  PagedResponse,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const canManage = computed(() => authStore.hasPermission('Hris.Leave.ManagePolicies'))
const canAdjust = computed(() => authStore.hasPermission('Hris.Leave.AdjustBalance'))
const canAct = computed(() => authStore.hasPermission('Workflow.Approvals.Act'))

const activeTab = ref<'requests' | 'policies'>('requests')
const loading = ref(false)
const saving = ref(false)

const balances = ref<LeaveBalanceItem[]>([])
const leaveTypes = ref<LeaveTypeItem[]>([])
const policies = ref<LeavePolicyItem[]>([])
const requests = ref<LeaveRequestItem[]>([])
const employees = ref<{ id: string; fullName: string; employeeNumber: string }[]>([])

// Leave request dialog
const reqDialog = ref(false)
const todayIso = new Date().toISOString().slice(0, 10)
const reqForm = ref({
  leaveTypeId: '',
  startDate: todayIso,
  endDate: todayIso,
  isHalfDay: false,
  halfDaySession: 'Morning',
  delegateEmployeeId: '' as string,
  reason: '',
})

// Ledger History Drawer
const ledgerOpen = ref(false)
const ledgerLoading = ref(false)
const ledgerEntries = ref<LeaveLedgerEntryItem[]>([])
const ledgerTitle = ref('')

// Adjustment dialog
const adjDialog = ref(false)
const adjForm = ref({
  employeeId: '',
  leaveTypeId: '',
  daysDelta: 1,
  notes: '',
})

// Approval action dialog
const actDialog = ref(false)
const actTarget = ref<LeaveRequestItem | null>(null)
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

const fetchAll = async () => {
  loading.value = true
  try {
    const [balRes, typeRes, polRes, reqRes, empRes] = await Promise.all([
      api.get<ApiResponse<LeaveBalanceItem[]>>('/hris/leave/balances').catch(() => null),
      api.get<ApiResponse<LeaveTypeItem[]>>('/hris/leave/types'),
      api.get<ApiResponse<LeavePolicyItem[]>>('/hris/leave/policies'),
      api.get<ApiResponse<PagedResponse<LeaveRequestItem>>>('/hris/leave/requests', { params: { page: 1, pageSize: 30 } }),
      api.get<ApiResponse<EmployeeListResult>>('/hris/employees', { params: { page: 1, pageSize: 100 } }).catch(() => null),
    ])
    if (balRes) balances.value = balRes.data.data
    leaveTypes.value = typeRes.data.data
    policies.value = polRes.data.data
    requests.value = reqRes.data.data.items
    if (empRes) {
      employees.value = empRes.data.data.pageData.items.map((e) => ({
        id: e.id,
        fullName: e.fullName,
        employeeNumber: e.employeeNumber,
      }))
    }
    if (!reqForm.value.leaveTypeId && leaveTypes.value.length > 0) {
      reqForm.value.leaveTypeId = leaveTypes.value[0].id
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load leave data'), 'error')
  } finally {
    loading.value = false
  }
}

const submitRequest = async () => {
  if (!reqForm.value.reason.trim()) {
    snackbar.notify('Reason is required.', 'warning')
    return
  }
  saving.value = true
  try {
    await api.post('/hris/leave/requests', {
      employeeId: null,
      leaveTypeId: reqForm.value.leaveTypeId,
      startDate: reqForm.value.startDate,
      endDate: reqForm.value.isHalfDay ? reqForm.value.startDate : reqForm.value.endDate,
      isHalfDay: reqForm.value.isHalfDay,
      halfDaySession: reqForm.value.isHalfDay ? reqForm.value.halfDaySession : null,
      reason: reqForm.value.reason.trim(),
      attachmentUrl: null,
      delegateEmployeeId: reqForm.value.delegateEmployeeId || null,
      submitImmediately: true,
    })
    snackbar.notify('Leave request submitted.')
    reqDialog.value = false
    reqForm.value.reason = ''
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to submit leave request'), 'error')
  } finally {
    saving.value = false
  }
}

const openLedger = async (b: LeaveBalanceItem) => {
  ledgerTitle.value = `${b.leaveTypeName} Ledger`
  ledgerOpen.value = true
  ledgerLoading.value = true
  ledgerEntries.value = []
  try {
    const { data } = await api.get<ApiResponse<LeaveLedgerEntryItem[]>>('/hris/leave/ledger', {
      params: { employeeId: b.employeeId, leaveTypeId: b.leaveTypeId },
    })
    ledgerEntries.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load ledger history'), 'error')
  } finally {
    ledgerLoading.value = false
  }
}

const postAdjustment = async () => {
  if (!adjForm.value.employeeId || !adjForm.value.leaveTypeId || !adjForm.value.notes.trim()) {
    snackbar.notify('Employee, leave type, and notes are required.', 'warning')
    return
  }
  saving.value = true
  try {
    await api.post('/hris/leave/adjustments', {
      employeeId: adjForm.value.employeeId,
      leaveTypeId: adjForm.value.leaveTypeId,
      daysDelta: Number(adjForm.value.daysDelta),
      expiryDate: null,
      notes: adjForm.value.notes.trim(),
    })
    snackbar.notify('Ledger adjustment posted.')
    adjDialog.value = false
    adjForm.value.notes = ''
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to post adjustment'), 'error')
  } finally {
    saving.value = false
  }
}

const runAccrual = async () => {
  const now = new Date()
  saving.value = true
  try {
    const { data } = await api.post<ApiResponse<number>>('/hris/leave/run-accrual', {
      year: now.getFullYear(),
      month: now.getMonth() + 1,
    })
    snackbar.notify(data.message || `Posted ${data.data} accrual entry(s).`)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to run monthly accrual'), 'error')
  } finally {
    saving.value = false
  }
}

const openDecision = (item: LeaveRequestItem, decision: 'Approve' | 'Reject') => {
  actTarget.value = item
  actDecision.value = decision
  actComments.value = ''
  actDialog.value = true
}

const submitDecision = async () => {
  if (!actTarget.value) return
  saving.value = true
  try {
    await api.post(`/hris/leave/requests/${actTarget.value.id}/act`, {
      decision: actDecision.value,
      comments: actComments.value.trim() || null,
    })
    snackbar.notify(`Leave request ${actDecision.value.toLowerCase()}d.`)
    actDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to process decision'), 'error')
  } finally {
    saving.value = false
  }
}

const voidRequest = async (item: LeaveRequestItem) => {
  const reason = prompt(`Void approved leave ${item.documentNumber}? Enter reason:`)
  if (!reason) return
  try {
    await api.post(`/hris/leave/requests/${item.id}/void`, { reason })
    snackbar.notify('Leave voided and ledger balance reversed.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to void leave'), 'error')
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Leave & TOIL"
      subtitle="Immutable double-entry leave ledger, half-day & auto-delegation requests, and monthly accrual policies."
    >
      <template #actions>
        <v-btn v-if="canManage" variant="outlined" color="secondary" size="small" prepend-icon="mdi-calendar-refresh" :loading="saving" @click="runAccrual">
          Run Monthly Accrual
        </v-btn>
        <v-btn v-if="canAdjust" variant="outlined" color="secondary" size="small" prepend-icon="mdi-scale-balance" @click="adjDialog = true">
          Adjust Balance
        </v-btn>
        <v-btn color="primary" size="small" prepend-icon="mdi-plus" @click="reqDialog = true">
          New Leave Request
        </v-btn>
      </template>
    </PageHeader>

    <!-- Real-time Ledger Balance Strip -->
    <v-card v-if="balances.length > 0" class="eb-surface mb-4">
      <div class="d-flex flex-wrap">
        <div
          v-for="(b, idx) in balances"
          :key="b.leaveTypeId"
          class="flex-grow-1 pa-4"
          :class="{ 'border-e': idx < balances.length - 1 }"
          style="cursor: pointer; min-width: 150px"
          @click="openLedger(b)"
        >
          <div class="d-flex align-center ga-2 text-caption text-medium-emphasis">
            <span class="eb-status-dot" :style="{ backgroundColor: b.colorHex }" />
            <span>{{ b.leaveTypeName }}</span>
          </div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">
            {{ b.deductsBalance ? b.availableBalance.toFixed(1) : '∞' }}
            <span class="text-caption text-medium-emphasis font-weight-regular">days</span>
          </div>
          <div class="text-caption text-medium-emphasis eb-tabular">
            Reserved: {{ b.pendingReserved.toFixed(1) }} · Used: {{ b.totalUsed.toFixed(1) }}
          </div>
        </div>
      </div>
    </v-card>

    <v-card class="eb-surface">
      <div class="pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="requests">Requests ({{ requests.length }})</v-tab>
          <v-tab value="policies">Types &amp; Policies ({{ leaveTypes.length }})</v-tab>
        </v-tabs>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <template v-if="activeTab === 'requests'">
        <v-table v-if="requests.length > 0">
          <thead>
            <tr>
              <th>Document</th>
              <th>Employee</th>
              <th>Leave Type</th>
              <th>Dates</th>
              <th class="text-end">Days</th>
              <th>Delegate</th>
              <th>Status</th>
              <th class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in requests" :key="r.id">
              <td class="eb-mono text-caption">{{ r.documentNumber }}</td>
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ r.employeeName }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ r.employeeNumber }}</div>
              </td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">
                  <span class="eb-status-dot" :style="{ backgroundColor: r.colorHex }" />
                  <span>{{ r.leaveTypeName }}</span>
                </span>
              </td>
              <td class="eb-mono text-caption text-no-wrap">
                {{ r.startDate }}<template v-if="r.endDate !== r.startDate"> → {{ r.endDate }}</template>
                <span v-if="r.isHalfDay" class="text-medium-emphasis"> ({{ r.halfDaySession }})</span>
              </td>
              <td class="text-end eb-tabular text-caption font-weight-medium">{{ r.totalDays.toFixed(1) }}</td>
              <td class="text-caption text-medium-emphasis">{{ r.delegateEmployeeName || '—' }}</td>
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
                <v-btn v-else-if="canAdjust && r.approvalStatus === 'Approved'" size="x-small" variant="text" color="error" @click="voidRequest(r)">
                  Void
                </v-btn>
                <span v-else class="text-caption text-medium-emphasis">—</span>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState
          v-else-if="!loading"
          icon="mdi-calendar-account-outline"
          title="No leave requests yet"
          description="Submit annual, sick, special, or TOIL leave requests with automatic manager delegation."
          action-label="New Leave Request"
          @action="reqDialog = true"
        />
      </template>

      <template v-else>
        <v-table>
          <thead>
            <tr>
              <th>Leave Type</th>
              <th>Paid</th>
              <th>Ledger Deduct</th>
              <th>Half Day</th>
              <th>Attachment</th>
              <th>Default Policy</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="t in leaveTypes" :key="t.id">
              <td class="py-3">
                <div class="d-flex align-center ga-2">
                  <span class="eb-status-dot" :style="{ backgroundColor: t.colorHex }" />
                  <div>
                    <div class="text-body-2 font-weight-medium">{{ t.name }}</div>
                    <div class="eb-mono text-caption text-medium-emphasis">{{ t.code }}</div>
                  </div>
                </div>
              </td>
              <td class="text-caption">{{ t.isPaid ? 'Paid' : 'Unpaid' }}</td>
              <td class="text-caption">{{ t.deductsBalance ? 'Yes' : 'No' }}</td>
              <td class="text-caption">{{ t.allowHalfDay ? 'Allowed' : 'Full day' }}</td>
              <td class="text-caption">{{ t.requiresAttachment ? `After ${t.attachmentRequiredAfterDays ?? 0}d` : 'Optional' }}</td>
              <td class="text-caption text-medium-emphasis">
                {{ policies.find(p => p.leaveTypeId === t.id && p.isDefault)?.name || '—' }}
              </td>
            </tr>
          </tbody>
        </v-table>
      </template>
    </v-card>

    <!-- Ledger History Slide-Over Drawer -->
    <v-navigation-drawer v-model="ledgerOpen" location="right" temporary width="440">
      <div class="pa-5">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">{{ ledgerTitle }}</div>
          <v-btn icon variant="text" size="x-small" @click="ledgerOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>
        <v-progress-linear v-if="ledgerLoading" indeterminate color="primary" height="2" class="mb-3" />
        <div v-else-if="ledgerEntries.length === 0" class="text-caption text-medium-emphasis">
          No ledger entries recorded yet.
        </div>
        <div v-else class="d-flex flex-column ga-2">
          <div v-for="e in ledgerEntries" :key="e.id" class="eb-surface pa-3 rounded">
            <div class="d-flex justify-space-between align-center">
              <span class="text-caption font-weight-medium">{{ e.transactionType }}</span>
              <span
                class="eb-mono eb-tabular text-caption font-weight-semibold"
                :style="{ color: e.daysDelta >= 0 ? '#15803D' : '#DC2626' }"
              >
                {{ e.daysDelta >= 0 ? '+' : '' }}{{ e.daysDelta.toFixed(2) }} d
              </span>
            </div>
            <div class="eb-mono text-caption text-medium-emphasis mt-1">
              {{ e.effectiveDate }}<span v-if="e.expiryDate"> · Exp {{ e.expiryDate }}</span>
            </div>
            <div v-if="e.notes" class="text-caption mt-1">{{ e.notes }}</div>
          </div>
        </div>
      </div>
    </v-navigation-drawer>

    <!-- New Leave Request Dialog -->
    <v-dialog v-model="reqDialog" max-width="500" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">New Leave Request</div>
        <v-form @submit.prevent="submitRequest">
          <v-select v-model="reqForm.leaveTypeId" :items="leaveTypes" item-title="name" item-value="id" label="Leave Type" required class="mb-2" />
          <v-row dense>
            <v-col cols="12" sm="6"><v-text-field v-model="reqForm.startDate" type="date" label="Start Date" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="reqForm.endDate" type="date" label="End Date" :disabled="reqForm.isHalfDay" required /></v-col>
            <v-col cols="12" sm="6"><v-switch v-model="reqForm.isHalfDay" label="Half-day leave" color="primary" hide-details /></v-col>
            <v-col v-if="reqForm.isHalfDay" cols="12" sm="6">
              <v-select v-model="reqForm.halfDaySession" :items="['Morning', 'Afternoon']" label="Session" />
            </v-col>
          </v-row>
          <v-select
            v-if="employees.length > 0"
            v-model="reqForm.delegateEmployeeId"
            :items="employees"
            item-title="fullName"
            item-value="id"
            label="Auto-Delegate Approvals To (optional)"
            clearable
            class="mt-2 mb-2"
          />
          <v-textarea v-model="reqForm.reason" label="Reason" rows="2" required class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="reqDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Submit Request</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Adjustment Dialog -->
    <v-dialog v-model="adjDialog" max-width="460" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">Manual Ledger Adjustment</div>
        <v-form @submit.prevent="postAdjustment">
          <v-select v-model="adjForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" required class="mb-2" />
          <v-select v-model="adjForm.leaveTypeId" :items="leaveTypes" item-title="name" item-value="id" label="Leave Type" required class="mb-2" />
          <v-text-field v-model.number="adjForm.daysDelta" type="number" step="0.5" label="Days Delta (+ credit / - debit)" required class="mb-2" />
          <v-textarea v-model="adjForm.notes" label="Audit Notes" rows="2" required class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="adjDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Post Entry</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Approval Decision Dialog -->
    <v-dialog v-model="actDialog" max-width="420" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-2">
          {{ actDecision }} Leave {{ actTarget?.documentNumber }}
        </div>
        <div class="text-caption text-medium-emphasis mb-4">
          {{ actTarget?.employeeName }} · {{ actTarget?.totalDays }} day(s)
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
