<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type {
  LeaveBalanceDto,
  LeaveLedgerItem,
  LeaveRequestItem,
  LeaveRequestListResult,
  LeaveTypeDto,
  TimeLeaveSetupDto,
} from '@/types/hrisTimeLeave'

const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const balances = ref<LeaveBalanceDto[]>([])
const requests = ref<LeaveRequestItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const search = ref('')
const statusFilter = ref<ApprovalStatus | null>(null)
const companyFilter = ref<string | null>(null)
const counts = ref({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 })
const menuRequiresApproval = ref(true)
const menuApprovalStepsCount = ref(2)

const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const leaveTypes = ref<LeaveTypeDto[]>([])

const createDialog = ref(false)
const form = ref({
  employeeId: '',
  leaveTypeId: '',
  startDate: new Date(Date.now() + 86400000 * 3).toISOString().slice(0, 10),
  endDate: new Date(Date.now() + 86400000 * 4).toISOString().slice(0, 10),
  dayPortion: 'FullDay',
  reason: '',
})

const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<LeaveRequestItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)

const ledgerDialog = ref(false)
const selectedBalance = ref<LeaveBalanceDto | null>(null)
const ledgerItems = ref<LeaveLedgerItem[]>([])

const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const headers = [
  { title: 'Document & Employee', key: 'documentNumber', sortable: false },
  { title: 'Leave Type & Period', key: 'leaveTypeName', sortable: false },
  { title: 'Days', key: 'totalDays', sortable: false },
  { title: 'Status', key: 'approvalStatus', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchAll = async () => {
  loading.value = true
  try {
    const [balRes, reqRes] = await Promise.all([
      api.get<ApiResponse<LeaveBalanceDto[]>>('/hris/leave/balances', {
        params: { companyId: companyFilter.value || undefined },
      }),
      api.get<ApiResponse<LeaveRequestListResult>>('/hris/leave/requests', {
        params: {
          companyId: companyFilter.value || undefined,
          status: statusFilter.value || undefined,
          search: search.value || undefined,
          page: page.value,
          pageSize: pageSize.value,
        },
      }),
    ])
    balances.value = balRes.data.data
    requests.value = reqRes.data.data.pageData.items
    totalCount.value = reqRes.data.data.pageData.totalCount
    counts.value = reqRes.data.data.counts
    menuRequiresApproval.value = reqRes.data.data.menuRequiresApproval
    menuApprovalStepsCount.value = reqRes.data.data.menuApprovalStepsCount
  } finally {
    loading.value = false
  }
}

const openLedger = async (bal: LeaveBalanceDto) => {
  selectedBalance.value = bal
  ledgerDialog.value = true
  const { data } = await api.get<ApiResponse<LeaveLedgerItem[]>>(`/hris/leave/balances/${bal.id}/ledger`)
  ledgerItems.value = data.data
}

const saveLeave = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/leave/requests', {
      ...form.value,
      attachmentUrl: null,
      submitImmediately,
    })
    snackbar.notify(submitImmediately ? 'Leave submitted & balance reserved!' : 'Leave saved as Draft.')
    createDialog.value = false
    await fetchAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Leave request failed', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (item: LeaveRequestItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = item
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
    const { data } = await api.post(`/hris/leave/requests/${actionTarget.value.id}/${actionType.value}`, {
      remarks: actionRemarks.value.trim() || null,
    })
    snackbar.notify(data.message || 'Leave status updated.')
    actionDialog.value = false
    await fetchAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const deleteDraft = async (item: LeaveRequestItem) => {
  if (!window.confirm(`Delete Draft "${item.documentNumber}"?`)) return
  await api.delete(`/hris/leave/requests/${item.id}`)
  snackbar.notify('Draft deleted.')
  await fetchAll()
}

watch([statusFilter, companyFilter], () => {
  page.value = 1
  fetchAll()
})

onMounted(async () => {
  const [orgRes, empRes, setupRes] = await Promise.all([
    api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
    api.get<ApiResponse<TimeLeaveSetupDto>>('/hris/time-setup'),
  ])
  org.value = orgRes.data.data
  employees.value = empRes.data.data.items
  leaveTypes.value = setupRes.data.data.leaveTypes
  if (employees.value.length) form.value.employeeId = employees.value[0].id
  if (leaveTypes.value.length) form.value.leaveTypeId = leaveTypes.value[0].id
  await fetchAll()
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Leave Management &amp; Balance Ledger</div>
        <div class="text-body-2 text-medium-emphasis">
          Real-time quota reservation on Submit, attendance sync on Approve, and automatic balance refund on Void
        </div>
      </div>

      <div class="d-flex ga-2">
        <v-btn v-can="'System.Menus.ManageApprovalRules'" variant="tonal" color="secondary" prepend-icon="mdi-shield-check-outline" @click="router.push('/menus')">
          Menu Rules
        </v-btn>
        <v-btn v-can="'Hris.Leave.Create'" color="primary" prepend-icon="mdi-beach" @click="createDialog = true">
          Apply Leave
        </v-btn>
      </div>
    </div>

    <v-alert :type="menuRequiresApproval ? 'info' : 'success'" variant="tonal" density="compact" class="mb-5 rounded-lg">
      <span v-if="menuRequiresApproval">
        <strong>Active Policy (HR_LEAVE_REQUESTS):</strong> Multi-Level Approval Enabled (<strong>{{ menuApprovalStepsCount }} Steps</strong>).
        Submit reserves quota • Reject releases quota • Approved syncs Attendance • Void auto-refunds quota!
      </span>
      <span v-else>
        <strong>Active Policy (HR_LEAVE_REQUESTS):</strong> Auto-Approve enabled.
      </span>
    </v-alert>

    <!-- Annual Leave Balances Strip -->
    <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">
      Employee Annual Leave Balances (Click to inspect Ledger)
    </div>
    <v-row dense class="mb-5">
      <v-col v-for="b in balances.filter((x) => x.leaveTypeCode === 'ANNUAL')" :key="b.id" cols="12" sm="6" lg="3">
        <v-card class="materio-card pa-4 cursor-pointer" @click="openLedger(b)">
          <div class="d-flex align-center justify-space-between mb-1">
            <span class="text-body-2 font-weight-bold text-truncate">{{ b.employeeName }}</span>
            <v-chip size="x-small" color="primary" variant="tonal">{{ b.periodYear }}</v-chip>
          </div>
          <div class="d-flex align-baseline ga-2 my-1">
            <span class="text-h5 font-weight-bold text-success">{{ b.availableBalance }}</span>
            <span class="text-caption text-medium-emphasis">days available</span>
          </div>
          <div class="text-caption text-medium-emphasis">
            Quota: {{ b.entitlement + b.carryForward }} • Reserved: <strong class="text-warning">{{ b.pendingReserved }}</strong> • Taken: <strong>{{ b.taken }}</strong>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- 5 Status KPI Cards -->
    <v-row dense class="mb-5">
      <v-col
        v-for="card in [
          { status: 'Draft' as ApprovalStatus, count: counts.draft, color: 'secondary', icon: 'mdi-file-edit-outline' },
          { status: 'Pending' as ApprovalStatus, count: counts.pending, color: 'warning', icon: 'mdi-clock-outline' },
          { status: 'Approved' as ApprovalStatus, count: counts.approved, color: 'success', icon: 'mdi-check-circle-outline' },
          { status: 'Rejected' as ApprovalStatus, count: counts.rejected, color: 'error', icon: 'mdi-close-circle-outline' },
          { status: 'Void' as ApprovalStatus, count: counts.void, color: 'deep-purple-lighten-1', icon: 'mdi-cancel' },
        ]"
        :key="card.status"
        cols="6"
        sm="4"
        md
      >
        <v-card
          class="materio-card pa-4 cursor-pointer"
          :style="statusFilter === card.status ? 'outline: 2px solid rgb(var(--v-theme-primary))' : ''"
          @click="statusFilter = statusFilter === card.status ? null : card.status"
        >
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="text-h5 font-weight-bold">{{ card.count }}</div>
              <div class="text-caption font-weight-semibold text-medium-emphasis">{{ card.status }}</div>
            </div>
            <v-avatar :color="card.color" variant="tonal" size="38" rounded="lg">
              <v-icon :color="card.color" size="20">{{ card.icon }}</v-icon>
            </v-avatar>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Leave Requests Table -->
    <v-card class="materio-card">
      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="5">
            <v-text-field v-model="search" placeholder="Search document, employee, leave type..." prepend-inner-icon="mdi-magnify" hide-details clearable @keyup.enter="fetchAll" />
          </v-col>
          <v-col cols="12" sm="6" md="3">
            <v-select v-model="companyFilter" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" clearable hide-details />
          </v-col>
          <v-col cols="12" sm="6" md="2">
            <v-select v-model="statusFilter" :items="['Draft', 'Pending', 'Approved', 'Rejected', 'Void']" label="Status" clearable hide-details />
          </v-col>
          <v-col cols="12" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" @click="fetchAll">Search</v-btn>
          </v-col>
        </v-row>
      </div>
      <v-divider />

      <v-data-table-server
        v-model:items-per-page="pageSize"
        v-model:page="page"
        :headers="headers"
        :items="requests"
        :items-length="totalCount"
        :loading="loading"
        @update:options="fetchAll"
      >
        <template #item.documentNumber="{ item }">
          <div class="py-2">
            <div class="text-body-2 font-weight-bold text-primary">{{ item.documentNumber }}</div>
            <div class="text-body-2 font-weight-medium">{{ item.employeeName }} ({{ item.employeeNo }})</div>
            <div class="text-caption text-medium-emphasis">{{ item.companyName }}</div>
          </div>
        </template>

        <template #item.leaveTypeName="{ item }">
          <div class="font-weight-semibold">{{ item.leaveTypeName }}</div>
          <div class="text-caption text-medium-emphasis">
            {{ new Date(item.startDate).toLocaleDateString() }} → {{ new Date(item.endDate).toLocaleDateString() }} ({{ item.dayPortion }})
          </div>
          <div class="text-caption text-medium-emphasis text-truncate" style="max-width: 240px">{{ item.reason }}</div>
        </template>

        <template #item.totalDays="{ item }">
          <v-chip size="small" color="info" variant="tonal" class="font-weight-bold">{{ item.totalDays }} d</v-chip>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end align-center ga-1 text-no-wrap">
            <template v-if="item.approvalStatus === 'Draft'">
              <v-btn v-can="'Hris.Leave.Submit'" size="small" color="primary" variant="tonal" prepend-icon="mdi-send-outline" @click="openAction(item, 'submit')">Submit</v-btn>
              <v-btn v-can="'Hris.Leave.Create'" icon size="small" variant="text" color="error" @click="deleteDraft(item)"><v-icon size="18">mdi-delete-outline</v-icon></v-btn>
            </template>
            <template v-else-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove">
              <v-btn v-can="'Workflow.Approvals.Act'" size="small" color="success" variant="tonal" prepend-icon="mdi-check" @click="openAction(item, 'approve')">Approve</v-btn>
              <v-btn v-can="'Workflow.Approvals.Act'" size="small" color="error" variant="tonal" prepend-icon="mdi-close" @click="openAction(item, 'reject')">Reject</v-btn>
            </template>
            <template v-else-if="item.approvalStatus === 'Approved'">
              <v-btn v-can="'Hris.Leave.Void'" size="small" color="deep-purple-lighten-1" variant="tonal" prepend-icon="mdi-cancel" @click="openAction(item, 'void')">Void &amp; Refund</v-btn>
            </template>
            <v-chip v-else size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-lock-outline">Final</v-chip>

            <v-btn v-if="item.approvalInstanceId" icon size="small" variant="text" color="info" @click="selectedInstanceId = item.approvalInstanceId; timelineOpen = true">
              <v-icon size="18">mdi-timeline-text-outline</v-icon>
            </v-btn>
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Apply Leave Dialog -->
    <v-dialog v-model="createDialog" max-width="560" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Apply Leave Request</div>
        <v-select v-model="form.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
        <v-select v-model="form.leaveTypeId" :items="leaveTypes" item-title="name" item-value="id" label="Leave Type" class="mb-3" />
        <v-row dense>
          <v-col cols="6"><v-text-field v-model="form.startDate" label="Start Date" type="date" /></v-col>
          <v-col cols="6"><v-text-field v-model="form.endDate" label="End Date" type="date" /></v-col>
        </v-row>
        <v-select v-model="form.dayPortion" :items="['FullDay', 'FirstHalf', 'SecondHalf']" label="Day Portion" class="mt-2 mb-3" />
        <v-textarea v-model="form.reason" label="Leave Reason" rows="2" />
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="createDialog = false">Cancel</v-btn>
          <v-btn variant="tonal" color="primary" :loading="saving" @click="saveLeave(false)">Save Draft</v-btn>
          <v-btn v-can="'Hris.Leave.Submit'" color="primary" :loading="saving" @click="saveLeave(true)">Submit &amp; Reserve Quota</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Workflow Action Dialog -->
    <v-dialog v-model="actionDialog" max-width="500" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-1 text-capitalize">{{ actionType }} Leave Request</div>
        <div class="text-body-2 text-medium-emphasis mb-4">
          {{ actionTarget?.documentNumber }} — {{ actionTarget?.employeeName }} ({{ actionTarget?.totalDays }} day(s))
        </div>
        <v-alert v-if="actionType === 'void'" type="warning" variant="tonal" density="compact" class="mb-3">
          Voiding cancels this Approved leave permanently (Final) and automatically refunds <strong>{{ actionTarget?.totalDays }} day(s)</strong> back to the employee's balance!
        </v-alert>
        <v-textarea v-model="actionRemarks" :label="actionType === 'reject' || actionType === 'void' ? 'Reason (Mandatory)' : 'Remarks (Optional)'" rows="3" />
        <div class="d-flex justify-end ga-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="actionDialog = false">Cancel</v-btn>
          <v-btn :color="actionType === 'reject' ? 'error' : actionType === 'void' ? 'deep-purple-lighten-1' : actionType === 'approve' ? 'success' : 'primary'" :loading="actionLoading" @click="confirmAction">
            Confirm {{ actionType.toUpperCase() }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Leave Balance Ledger Dialog -->
    <v-dialog v-model="ledgerDialog" max-width="720" scrollable>
      <v-card class="materio-card">
        <v-card-title class="pa-5 d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Leave Balance Ledger — {{ selectedBalance?.employeeName }}</div>
            <div class="text-caption text-medium-emphasis">
              {{ selectedBalance?.leaveTypeName }} ({{ selectedBalance?.periodYear }}) • Available: <strong>{{ selectedBalance?.availableBalance }}d</strong>
            </div>
          </div>
          <v-btn icon variant="text" size="small" @click="ledgerDialog = false"><v-icon>mdi-close</v-icon></v-btn>
        </v-card-title>
        <v-divider />
        <v-card-text class="pa-5">
          <v-table density="compact" class="border rounded-lg">
            <thead><tr><th>Timestamp</th><th>Event</th><th>Delta</th><th>Available After</th><th>Notes</th></tr></thead>
            <tbody>
              <tr v-for="l in ledgerItems" :key="l.id">
                <td class="text-caption">{{ new Date(l.createdAt).toLocaleString() }}</td>
                <td><v-chip size="x-small" color="primary" variant="tonal">{{ l.entryType }}</v-chip></td>
                <td :class="l.daysDelta > 0 ? 'text-success font-weight-bold' : l.daysDelta < 0 ? 'text-error font-weight-bold' : ''">
                  {{ l.daysDelta > 0 ? `+${l.daysDelta}` : l.daysDelta }}
                </td>
                <td class="font-weight-semibold">{{ l.balanceAfter }}d</td>
                <td class="text-caption text-medium-emphasis">{{ l.notes }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" @acted="fetchAll" />
  </div>
</template>
