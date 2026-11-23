<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type { OvertimeListResult, OvertimeRequestItem } from '@/types/hrisTimeLeave'

const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<OvertimeRequestItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const search = ref('')
const statusFilter = ref<ApprovalStatus | null>(null)
const companyFilter = ref<string | null>(null)
const counts = ref({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 })
const menuRequiresApproval = ref(true)
const menuApprovalStepsCount = ref(1)

const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])

const createDialog = ref(false)
const form = ref({
  employeeId: '',
  workDate: new Date().toISOString().slice(0, 10),
  startTime: '18:00',
  endTime: '20:30',
  overtimeType: 'Workday',
  reason: '',
})

const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<OvertimeRequestItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)

const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const headers = [
  { title: 'Document & Employee', key: 'documentNumber', sortable: false },
  { title: 'Date & Hours', key: 'workDate', sortable: false },
  { title: 'Type & Reason', key: 'overtimeType', sortable: false },
  { title: 'Status', key: 'approvalStatus', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchList = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<OvertimeListResult>>('/hris/overtime', {
      params: {
        companyId: companyFilter.value || undefined,
        status: statusFilter.value || undefined,
        search: search.value || undefined,
        page: page.value,
        pageSize: pageSize.value,
      },
    })
    items.value = data.data.pageData.items
    totalCount.value = data.data.pageData.totalCount
    counts.value = data.data.counts
    menuRequiresApproval.value = data.data.menuRequiresApproval
    menuApprovalStepsCount.value = data.data.menuApprovalStepsCount
  } finally {
    loading.value = false
  }
}

const saveOvertime = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/overtime', { ...form.value, submitImmediately })
    snackbar.notify(submitImmediately ? 'Overtime submitted for approval!' : 'Overtime saved as Draft.')
    createDialog.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Operation failed', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (item: OvertimeRequestItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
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
    const { data } = await api.post(`/hris/overtime/${actionTarget.value.id}/${actionType.value}`, {
      remarks: actionRemarks.value.trim() || null,
    })
    snackbar.notify(data.message || 'Status updated.')
    actionDialog.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const deleteDraft = async (item: OvertimeRequestItem) => {
  if (!window.confirm(`Delete Draft "${item.documentNumber}"?`)) return
  await api.delete(`/hris/overtime/${item.id}`)
  snackbar.notify('Draft deleted.')
  await fetchList()
}

watch([statusFilter, companyFilter], () => {
  page.value = 1
  fetchList()
})

onMounted(async () => {
  const [orgRes, empRes] = await Promise.all([
    api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
  ])
  org.value = orgRes.data.data
  employees.value = empRes.data.data.items
  if (employees.value.length) form.value.employeeId = employees.value[0].id
  await fetchList()
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Overtime Requests</div>
        <div class="text-body-2 text-medium-emphasis">
          Approvable overtime hours synced automatically to Daily Attendance (and reverted cleanly upon Void)
        </div>
      </div>

      <div class="d-flex ga-2">
        <v-btn v-can="'System.Menus.ManageApprovalRules'" variant="tonal" color="secondary" prepend-icon="mdi-shield-check-outline" @click="router.push('/menus')">
          Menu Rules
        </v-btn>
        <v-btn v-can="'Hris.Overtime.Create'" color="primary" prepend-icon="mdi-timer-plus-outline" @click="createDialog = true">
          New Overtime
        </v-btn>
      </div>
    </div>

    <v-alert :type="menuRequiresApproval ? 'info' : 'success'" variant="tonal" density="compact" class="mb-5 rounded-lg">
      <span v-if="menuRequiresApproval">
        <strong>Active Policy (HR_OVERTIME):</strong> Multi-Level Approval Enabled (<strong>{{ menuApprovalStepsCount }} Step{{ menuApprovalStepsCount > 1 ? 's' : '' }}</strong>).
        Approved overtime adds hours to <strong>TRX_DailyAttendance</strong>; Void reverts it automatically.
      </span>
      <span v-else>
        <strong>Active Policy (HR_OVERTIME):</strong> Auto-Approve enabled.
      </span>
    </v-alert>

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

    <v-card class="materio-card">
      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="5">
            <v-text-field v-model="search" placeholder="Search doc number, employee, reason..." prepend-inner-icon="mdi-magnify" hide-details clearable @keyup.enter="fetchList" />
          </v-col>
          <v-col cols="12" sm="6" md="3">
            <v-select v-model="companyFilter" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" clearable hide-details />
          </v-col>
          <v-col cols="12" sm="6" md="2">
            <v-select v-model="statusFilter" :items="['Draft', 'Pending', 'Approved', 'Rejected', 'Void']" label="Status" clearable hide-details />
          </v-col>
          <v-col cols="12" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" @click="fetchList">Search</v-btn>
          </v-col>
        </v-row>
      </div>
      <v-divider />

      <v-data-table-server
        v-model:items-per-page="pageSize"
        v-model:page="page"
        :headers="headers"
        :items="items"
        :items-length="totalCount"
        :loading="loading"
        @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }">
          <div class="py-2">
            <div class="text-body-2 font-weight-bold text-primary">{{ item.documentNumber }}</div>
            <div class="text-body-2 font-weight-medium">{{ item.employeeName }} ({{ item.employeeNo }})</div>
            <div class="text-caption text-medium-emphasis">{{ item.companyName }}</div>
          </div>
        </template>

        <template #item.workDate="{ item }">
          <div class="font-weight-semibold">{{ new Date(item.workDate).toLocaleDateString() }}</div>
          <div class="text-caption text-medium-emphasis">
            {{ item.startTime }} – {{ item.endTime }} (<strong>{{ item.durationHours }}h</strong>)
          </div>
        </template>

        <template #item.overtimeType="{ item }">
          <v-chip size="x-small" color="info" variant="tonal" class="mb-1">{{ item.overtimeType }}</v-chip>
          <div class="text-caption text-medium-emphasis text-truncate" style="max-width: 240px">{{ item.reason }}</div>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
          <v-chip v-if="item.isAppliedToAttendance" size="x-small" color="success" variant="flat" class="ms-1">Synced</v-chip>
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end align-center ga-1 text-no-wrap">
            <template v-if="item.approvalStatus === 'Draft'">
              <v-btn v-can="'Hris.Overtime.Submit'" size="small" color="primary" variant="tonal" prepend-icon="mdi-send-outline" @click="openAction(item, 'submit')">Submit</v-btn>
              <v-btn v-can="'Hris.Overtime.Create'" icon size="small" variant="text" color="error" @click="deleteDraft(item)"><v-icon size="18">mdi-delete-outline</v-icon></v-btn>
            </template>
            <template v-else-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove">
              <v-btn v-can="'Workflow.Approvals.Act'" size="small" color="success" variant="tonal" prepend-icon="mdi-check" @click="openAction(item, 'approve')">Approve</v-btn>
              <v-btn v-can="'Workflow.Approvals.Act'" size="small" color="error" variant="tonal" prepend-icon="mdi-close" @click="openAction(item, 'reject')">Reject</v-btn>
            </template>
            <template v-else-if="item.approvalStatus === 'Approved'">
              <v-btn v-can="'Hris.Overtime.Void'" size="small" color="deep-purple-lighten-1" variant="tonal" prepend-icon="mdi-cancel" @click="openAction(item, 'void')">Void</v-btn>
            </template>
            <v-chip v-else size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-lock-outline">Final</v-chip>

            <v-btn v-if="item.approvalInstanceId" icon size="small" variant="text" color="info" @click="selectedInstanceId = item.approvalInstanceId; timelineOpen = true">
              <v-icon size="18">mdi-timeline-text-outline</v-icon>
            </v-btn>
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Create Overtime Dialog -->
    <v-dialog v-model="createDialog" max-width="540" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">New Overtime Request</div>
        <v-select v-model="form.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
        <v-row dense>
          <v-col cols="6"><v-text-field v-model="form.workDate" label="Work Date" type="date" /></v-col>
          <v-col cols="6"><v-select v-model="form.overtimeType" :items="['Workday', 'Weekend', 'Holiday']" label="Day Type" /></v-col>
          <v-col cols="6"><v-text-field v-model="form.startTime" label="Start Time (HH:mm)" /></v-col>
          <v-col cols="6"><v-text-field v-model="form.endTime" label="End Time (HH:mm)" /></v-col>
        </v-row>
        <v-textarea v-model="form.reason" label="Overtime Justification" rows="2" class="mt-2" />
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="createDialog = false">Cancel</v-btn>
          <v-btn variant="tonal" color="primary" :loading="saving" @click="saveOvertime(false)">Save Draft</v-btn>
          <v-btn v-can="'Hris.Overtime.Submit'" color="primary" :loading="saving" @click="saveOvertime(true)">Save &amp; Submit</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Workflow Action Dialog -->
    <v-dialog v-model="actionDialog" max-width="480" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-1 text-capitalize">{{ actionType }} Overtime Request</div>
        <div class="text-body-2 text-medium-emphasis mb-4">{{ actionTarget?.documentNumber }} — {{ actionTarget?.employeeName }} ({{ actionTarget?.durationHours }}h)</div>
        <v-textarea v-model="actionRemarks" :label="actionType === 'reject' || actionType === 'void' ? 'Reason (Mandatory)' : 'Remarks (Optional)'" rows="3" />
        <div class="d-flex justify-end ga-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="actionDialog = false">Cancel</v-btn>
          <v-btn :color="actionType === 'reject' ? 'error' : actionType === 'void' ? 'deep-purple-lighten-1' : actionType === 'approve' ? 'success' : 'primary'" :loading="actionLoading" @click="confirmAction">
            Confirm {{ actionType.toUpperCase() }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" @acted="fetchList" />
  </div>
</template>
