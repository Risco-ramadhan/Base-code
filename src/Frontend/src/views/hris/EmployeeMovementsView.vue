<script setup lang="ts">
import { ref, onMounted, watch, computed } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus, PagedResponse } from '@/types/api'
import type {
  EmployeeListItem,
  EmployeeMovementItem,
  EmployeeMovementListResult,
  JobPositionOverview,
  OrganizationOverview,
} from '@/types/hris'

const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<EmployeeMovementItem[]>([])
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
const jp = ref<JobPositionOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])

const createDialog = ref(false)
const form = ref({
  employeeId: '',
  movementType: 'Promotion',
  effectiveDate: new Date().toISOString().slice(0, 10),
  toCompanyId: '',
  toDepartmentId: '',
  toPositionId: '',
  reason: '',
})

const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<EmployeeMovementItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)

const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const filteredDepts = computed(() =>
  (org.value?.departments ?? []).filter((d) => !form.value.toCompanyId || d.companyId === form.value.toCompanyId),
)
const filteredPositions = computed(() =>
  (jp.value?.positions ?? []).filter((p) => !form.value.toCompanyId || p.companyId === form.value.toCompanyId),
)

const headers = [
  { title: 'Document & Employee', key: 'documentNumber', sortable: false },
  { title: 'Movement Type', key: 'movementType', sortable: false },
  { title: 'From → To Placement', key: 'toPositionName', sortable: false },
  { title: 'Effective Date', key: 'effectiveDate', sortable: false },
  { title: 'Status', key: 'approvalStatus', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchMaster = async () => {
  const [orgRes, jpRes, empRes] = await Promise.all([
    api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    api.get<ApiResponse<JobPositionOverview>>('/hris/jobs/overview'),
    api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
  ])
  org.value = orgRes.data.data
  jp.value = jpRes.data.data
  employees.value = empRes.data.data.items
}

const fetchList = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<EmployeeMovementListResult>>('/hris/movements', {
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
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load career movements', 'error')
  } finally {
    loading.value = false
  }
}

const saveMovement = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/movements', {
      ...form.value,
      toEmploymentTypeId: null,
      toWorkLocationId: null,
      newContractEndDate: null,
      submitImmediately,
    })
    snackbar.notify(submitImmediately ? 'Movement submitted for approval!' : 'Movement saved as Draft.')
    createDialog.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Operation failed', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (item: EmployeeMovementItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = item
  actionType.value = type
  actionRemarks.value = ''
  actionDialog.value = true
}

const confirmAction = async () => {
  if (!actionTarget.value) return
  if ((actionType.value === 'reject' || actionType.value === 'void') && !actionRemarks.value.trim()) {
    snackbar.notify(`Reason is required to ${actionType.value}.`, 'warning')
    return
  }
  actionLoading.value = true
  try {
    const { data } = await api.post(`/hris/movements/${actionTarget.value.id}/${actionType.value}`, {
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

const deleteDraft = async (item: EmployeeMovementItem) => {
  if (!window.confirm(`Delete Draft "${item.documentNumber}"?`)) return
  await api.delete(`/hris/movements/${item.id}`)
  snackbar.notify('Draft deleted.')
  await fetchList()
}

watch([statusFilter, companyFilter], () => {
  page.value = 1
  fetchList()
})

onMounted(async () => {
  await fetchMaster()
  await fetchList()
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">HR Career Movements (Promotions &amp; Transfers)</div>
        <div class="text-body-2 text-medium-emphasis">
          Multi-company Promotions, Mutations, Demotions &amp; Transfers governed by the Menu-Bound Approval Workflow Engine
        </div>
      </div>

      <div class="d-flex ga-2">
        <v-btn v-can="'System.Menus.ManageApprovalRules'" variant="tonal" color="secondary" prepend-icon="mdi-shield-check-outline" @click="router.push('/menus')">
          Menu Rules
        </v-btn>
        <v-btn v-can="'Hris.Movements.Create'" color="primary" prepend-icon="mdi-plus" @click="createDialog = true">
          New Movement
        </v-btn>
      </div>
    </div>

    <v-alert :type="menuRequiresApproval ? 'info' : 'success'" variant="tonal" density="compact" class="mb-5 rounded-lg">
      <span v-if="menuRequiresApproval">
        <strong>Active Policy (HR_MOVEMENTS):</strong> Multi-Level Approval Enabled (<strong>{{ menuApprovalStepsCount }} Steps</strong>).
        Once <strong>Approved</strong>, the employee's primary <strong>Company / Department / Position</strong> is automatically updated!
      </span>
      <span v-else>
        <strong>Active Policy (HR_MOVEMENTS):</strong> Auto-Approve enabled — submissions apply immediately to employment records.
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
            <v-text-field
              v-model="search"
              placeholder="Search document, employee name, NIK..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchList()"
              @click:clear="search = ''; page = 1; fetchList()"
            />
          </v-col>
          <v-col cols="12" sm="6" md="3">
            <v-select v-model="companyFilter" :items="org?.companies ?? []" item-title="name" item-value="id" label="Filter Company" clearable hide-details />
          </v-col>
          <v-col cols="12" sm="6" md="2">
            <v-select v-model="statusFilter" :items="['Draft', 'Pending', 'Approved', 'Rejected', 'Void']" label="Status" clearable hide-details />
          </v-col>
          <v-col cols="12" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" prepend-icon="mdi-magnify" @click="page = 1; fetchList()">Search</v-btn>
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
          </div>
        </template>

        <template #item.movementType="{ item }">
          <v-chip size="small" color="info" variant="tonal" class="font-weight-semibold">{{ item.movementType }}</v-chip>
        </template>

        <template #item.toPositionName="{ item }">
          <div class="text-caption text-medium-emphasis">From: {{ item.fromCompanyName }} • {{ item.fromPositionName || '—' }}</div>
          <div class="text-body-2 font-weight-semibold">
            To: {{ item.toCompanyName }} • {{ item.toPositionName }}
            <v-chip v-if="item.isAppliedToEmployment" size="x-small" color="success" variant="flat" class="ms-1">Applied</v-chip>
          </div>
        </template>

        <template #item.effectiveDate="{ item }">
          <span class="text-caption">{{ new Date(item.effectiveDate).toLocaleDateString() }}</span>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end align-center ga-1 text-no-wrap">
            <template v-if="item.approvalStatus === 'Draft'">
              <v-btn v-can="'Hris.Movements.Submit'" size="small" color="primary" variant="tonal" prepend-icon="mdi-send-outline" @click="openAction(item, 'submit')">
                Submit
              </v-btn>
              <v-btn v-can="'Hris.Movements.Edit'" icon size="small" variant="text" color="error" @click="deleteDraft(item)">
                <v-icon size="18">mdi-delete-outline</v-icon>
              </v-btn>
            </template>
            <template v-else-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove">
              <v-btn v-can="'Workflow.Approvals.Act'" size="small" color="success" variant="tonal" prepend-icon="mdi-check" @click="openAction(item, 'approve')">
                Approve
              </v-btn>
              <v-btn v-can="'Workflow.Approvals.Act'" size="small" color="error" variant="tonal" prepend-icon="mdi-close" @click="openAction(item, 'reject')">
                Reject
              </v-btn>
            </template>
            <template v-else-if="item.approvalStatus === 'Approved'">
              <v-btn v-can="'Hris.Movements.Void'" size="small" color="deep-purple-lighten-1" variant="tonal" prepend-icon="mdi-cancel" @click="openAction(item, 'void')">
                Void
              </v-btn>
            </template>
            <v-chip v-else size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-lock-outline">Final</v-chip>

            <v-btn v-if="item.approvalInstanceId" icon size="small" variant="text" color="info" title="View Timeline" @click="selectedInstanceId = item.approvalInstanceId; timelineOpen = true">
              <v-icon size="18">mdi-timeline-text-outline</v-icon>
            </v-btn>
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- New Movement Dialog -->
    <v-dialog v-model="createDialog" max-width="620" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Create Career Movement</div>
        <v-row dense>
          <v-col cols="12">
            <v-select v-model="form.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" required />
          </v-col>
          <v-col cols="12" sm="6">
            <v-select v-model="form.movementType" :items="['Promotion', 'Mutation', 'CompanyTransfer', 'Demotion', 'ContractRenewal']" label="Movement Type" />
          </v-col>
          <v-col cols="12" sm="6">
            <v-text-field v-model="form.effectiveDate" label="Effective Date" type="date" />
          </v-col>
          <v-col cols="12">
            <v-select v-model="form.toCompanyId" :items="org?.companies ?? []" item-title="name" item-value="id" label="Target Company" required />
          </v-col>
          <v-col cols="12" sm="6">
            <v-select v-model="form.toDepartmentId" :items="filteredDepts" item-title="name" item-value="id" label="Target Department" required />
          </v-col>
          <v-col cols="12" sm="6">
            <v-select v-model="form.toPositionId" :items="filteredPositions" item-title="name" item-value="id" label="Target Position" required />
          </v-col>
          <v-col cols="12"><v-textarea v-model="form.reason" label="Justification / Reason" rows="2" /></v-col>
        </v-row>
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="createDialog = false">Cancel</v-btn>
          <v-btn variant="tonal" color="primary" :loading="saving" @click="saveMovement(false)">Save as Draft</v-btn>
          <v-btn v-can="'Hris.Movements.Submit'" color="primary" prepend-icon="mdi-send-outline" :loading="saving" @click="saveMovement(true)">Save &amp; Submit</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Action Dialog -->
    <v-dialog v-model="actionDialog" max-width="500" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-1 text-capitalize">{{ actionType }} Career Movement</div>
        <div class="text-body-2 text-medium-emphasis mb-4">{{ actionTarget?.documentNumber }} — {{ actionTarget?.employeeName }}</div>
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
