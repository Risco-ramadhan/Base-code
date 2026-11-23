<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type {
  ApiResponse,
  ApprovalStatus,
  PurchaseRequestItem,
  PurchaseRequestListResult,
  PurchaseRequestSummaryCounts,
} from '@/types/api'

const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<PurchaseRequestItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(10)
const search = ref('')
const statusFilter = ref<ApprovalStatus | null>(null)
const counts = ref<PurchaseRequestSummaryCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 })
const menuRequiresApproval = ref(true)
const menuApprovalStepsCount = ref(2)

// Create / Edit Draft Dialog
const formDialogOpen = ref(false)
const editingItem = ref<PurchaseRequestItem | null>(null)
const form = ref({
  title: '',
  department: 'Engineering',
  vendorName: '',
  totalAmount: 15000000,
  currency: 'IDR',
  notes: '',
})

// Workflow Action Modal (Submit / Approve / Reject / Void)
const actionDialogOpen = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<PurchaseRequestItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)

// Timeline Dialog
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const headers = [
  { title: 'Document & Title', key: 'documentNumber', sortable: false },
  { title: 'Department & Vendor', key: 'department', sortable: false },
  { title: 'Total Amount', key: 'totalAmount', sortable: false },
  { title: 'Lifecycle Status', key: 'approvalStatus', sortable: false },
  { title: 'Remarks / Finalized', key: 'statusRemarks', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const formatCurrency = (amount: number, currency: string) =>
  `${currency} ${new Intl.NumberFormat('id-ID').format(amount)}`

const fetchList = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PurchaseRequestListResult>>('/purchase-requests', {
      params: {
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
    snackbar.notify(err?.response?.data?.message || 'Failed to load purchase requests', 'error')
  } finally {
    loading.value = false
  }
}

const toggleStatusCard = (status: ApprovalStatus) => {
  statusFilter.value = statusFilter.value === status ? null : status
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    title: '',
    department: 'Engineering',
    vendorName: '',
    totalAmount: 15000000,
    currency: 'IDR',
    notes: '',
  }
  formDialogOpen.value = true
}

const openEdit = (item: PurchaseRequestItem) => {
  editingItem.value = item
  form.value = {
    title: item.title,
    department: item.department,
    vendorName: item.vendorName,
    totalAmount: item.totalAmount,
    currency: item.currency,
    notes: item.notes || '',
  }
  formDialogOpen.value = true
}

const saveDraftOrSubmit = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    if (editingItem.value) {
      await api.put(`/purchase-requests/${editingItem.value.id}`, {
        title: form.value.title,
        department: form.value.department,
        vendorName: form.value.vendorName,
        totalAmount: Number(form.value.totalAmount),
        currency: form.value.currency,
        notes: form.value.notes || null,
      })
      snackbar.notify('Draft purchase request updated.')
    } else {
      await api.post('/purchase-requests', {
        title: form.value.title,
        department: form.value.department,
        vendorName: form.value.vendorName,
        totalAmount: Number(form.value.totalAmount),
        currency: form.value.currency,
        notes: form.value.notes || null,
        submitImmediately,
      })
      snackbar.notify(submitImmediately ? 'Created and submitted to approval workflow!' : 'Saved as Draft.')
    }
    formDialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Operation failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: PurchaseRequestItem) => {
  if (!window.confirm(`Delete Draft "${item.documentNumber}"?`)) return
  try {
    await api.delete(`/purchase-requests/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Cannot delete document', 'error')
  }
}

const openActionModal = (item: PurchaseRequestItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = item
  actionType.value = type
  actionRemarks.value = ''
  actionDialogOpen.value = true
}

const executeWorkflowAction = async () => {
  if (!actionTarget.value) return
  if ((actionType.value === 'reject' || actionType.value === 'void') && !actionRemarks.value.trim()) {
    snackbar.notify(`Reason is mandatory to ${actionType.value} this document.`, 'warning')
    return
  }

  actionLoading.value = true
  try {
    const { data } = await api.post<ApiResponse<PurchaseRequestItem>>(
      `/purchase-requests/${actionTarget.value.id}/${actionType.value}`,
      { remarks: actionRemarks.value.trim() || null },
    )
    snackbar.notify(data.message || 'Status updated.')
    actionDialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const openTimeline = (item: PurchaseRequestItem) => {
  if (!item.approvalInstanceId) return
  selectedInstanceId.value = item.approvalInstanceId
  timelineOpen.value = true
}

watch(statusFilter, () => {
  page.value = 1
  fetchList()
})

onMounted(fetchList)
</script>

<template>
  <div>
    <!-- Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-4">
      <div>
        <div class="text-h5 font-weight-bold">Purchase Requests (Approvable Menu Sample)</div>
        <div class="text-body-2 text-medium-emphasis">
          Demonstrates full Menu-Bound Approval Lifecycle: Draft → Pending (Multi-Level) → Approved → Void / Rejected (Final)
        </div>
      </div>

      <div class="d-flex ga-2">
        <v-btn
          v-can="'System.Menus.ManageApprovalRules'"
          variant="tonal"
          color="secondary"
          prepend-icon="mdi-shield-check-outline"
          @click="router.push('/menus')"
        >
          Configure Menu Rules
        </v-btn>
        <v-btn v-can="'Transactions.PurchaseRequests.Create'" color="primary" prepend-icon="mdi-plus" @click="openCreate">
          New Purchase Request
        </v-btn>
      </div>
    </div>

    <!-- Live Menu Approval Rule Banner -->
    <v-alert
      :type="menuRequiresApproval ? 'info' : 'success'"
      variant="tonal"
      density="compact"
      class="mb-5 rounded-lg"
    >
      <div class="d-flex flex-wrap align-center justify-space-between ga-2">
        <span v-if="menuRequiresApproval">
          <strong>Active Menu Policy (PURCHASE_REQUESTS):</strong> Multi-Level Approval Enabled
          (<strong>{{ menuApprovalStepsCount }} Step{{ menuApprovalStepsCount > 1 ? 's' : '' }}</strong>).
          Drafts enter <strong>Pending</strong> upon submission; <strong>Rejected</strong> &amp; <strong>Void</strong> are Final.
        </span>
        <span v-else>
          <strong>Active Menu Policy (PURCHASE_REQUESTS):</strong> Approval Disabled — Submitting a Draft automatically sets status to <strong>Approved</strong>.
        </span>
      </div>
    </v-alert>

    <!-- Clickable 5-State KPI Filter Cards -->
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
          @click="toggleStatusCard(card.status)"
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

    <!-- Data Table -->
    <v-card class="materio-card">
      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="6">
            <v-text-field
              v-model="search"
              placeholder="Search document number, title, vendor, department..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchList()"
              @click:clear="search = ''; page = 1; fetchList()"
            />
          </v-col>
          <v-col cols="12" sm="6" md="4">
            <v-select
              v-model="statusFilter"
              :items="['Draft', 'Pending', 'Approved', 'Rejected', 'Void']"
              label="Lifecycle Status"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" sm="6" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" prepend-icon="mdi-magnify" @click="page = 1; fetchList()">
              Search
            </v-btn>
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
            <div class="text-body-2 font-weight-medium">{{ item.title }}</div>
          </div>
        </template>

        <template #item.department="{ item }">
          <div class="text-body-2 font-weight-medium">{{ item.department }}</div>
          <div class="text-caption text-medium-emphasis">{{ item.vendorName }}</div>
        </template>

        <template #item.totalAmount="{ item }">
          <span class="text-body-2 font-weight-semibold">{{ formatCurrency(item.totalAmount, item.currency) }}</span>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip
            :status="item.approvalStatus"
            :current-step="item.currentStepOrder"
            :total-steps="item.totalSteps"
          />
        </template>

        <template #item.statusRemarks="{ item }">
          <div class="text-caption text-medium-emphasis" style="max-width: 240px">
            <div v-if="item.statusRemarks" class="text-truncate" :title="item.statusRemarks">{{ item.statusRemarks }}</div>
            <div v-else-if="item.approvalStatus === 'Draft'">Editable draft (not yet submitted)</div>
            <div v-else-if="item.submittedBy">Submitted by {{ item.submittedBy }}</div>
            <div v-if="item.finalizedBy" class="font-weight-medium">By: {{ item.finalizedBy }}</div>
          </div>
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end align-center ga-1 text-no-wrap">
            <!-- DRAFT actions -->
            <template v-if="item.approvalStatus === 'Draft'">
              <v-btn
                v-can="'Transactions.PurchaseRequests.Submit'"
                size="small"
                color="primary"
                variant="tonal"
                prepend-icon="mdi-send-outline"
                @click="openActionModal(item, 'submit')"
              >
                Submit
              </v-btn>
              <v-btn
                v-can="'Transactions.PurchaseRequests.Edit'"
                icon
                size="small"
                variant="text"
                color="primary"
                title="Edit Draft"
                @click="openEdit(item)"
              >
                <v-icon size="18">mdi-pencil-outline</v-icon>
              </v-btn>
              <v-btn
                v-can="'Transactions.PurchaseRequests.Delete'"
                icon
                size="small"
                variant="text"
                color="error"
                title="Delete Draft"
                @click="deleteDraft(item)"
              >
                <v-icon size="18">mdi-delete-outline</v-icon>
              </v-btn>
            </template>

            <!-- PENDING actions -->
            <template v-else-if="item.approvalStatus === 'Pending'">
              <v-btn
                v-if="item.canCurrentUserApprove"
                v-can="'Workflow.Approvals.Act'"
                size="small"
                color="success"
                variant="tonal"
                prepend-icon="mdi-check"
                @click="openActionModal(item, 'approve')"
              >
                Approve
              </v-btn>
              <v-btn
                v-if="item.canCurrentUserApprove"
                v-can="'Workflow.Approvals.Act'"
                size="small"
                color="error"
                variant="tonal"
                prepend-icon="mdi-close"
                @click="openActionModal(item, 'reject')"
              >
                Reject
              </v-btn>
            </template>

            <!-- APPROVED action: VOID -->
            <template v-else-if="item.approvalStatus === 'Approved'">
              <v-btn
                v-can="'Transactions.PurchaseRequests.Void'"
                size="small"
                color="deep-purple-lighten-1"
                variant="tonal"
                prepend-icon="mdi-cancel"
                @click="openActionModal(item, 'void')"
              >
                Void
              </v-btn>
            </template>

            <!-- Terminal badge for REJECTED / VOID -->
            <v-chip
              v-else
              size="x-small"
              variant="outlined"
              color="secondary"
              prepend-icon="mdi-lock-outline"
            >
              Final
            </v-chip>

            <!-- Timeline inspection button for all non-Draft documents -->
            <v-btn
              v-if="item.approvalInstanceId"
              icon
              size="small"
              variant="text"
              color="info"
              title="View Approval Timeline"
              @click="openTimeline(item)"
            >
              <v-icon size="18">mdi-timeline-text-outline</v-icon>
            </v-btn>
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Create / Edit Draft Dialog -->
    <v-dialog v-model="formDialogOpen" max-width="600" persistent>
      <v-card class="materio-card pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-h6 font-weight-bold">
            {{ editingItem ? `Edit Draft (${editingItem.documentNumber})` : 'New Purchase Request' }}
          </div>
          <v-btn icon variant="text" size="small" @click="formDialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </div>

        <v-form @submit.prevent="saveDraftOrSubmit(false)">
          <v-row dense>
            <v-col cols="12">
              <v-text-field v-model="form.title" label="Request Title" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.department" label="Department" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.vendorName" label="Vendor Name" required />
            </v-col>
            <v-col cols="12" sm="8">
              <v-text-field v-model.number="form.totalAmount" label="Total Amount" type="number" required />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.currency" :items="['IDR', 'USD', 'SGD']" label="Currency" />
            </v-col>
            <v-col cols="12">
              <v-textarea v-model="form.notes" label="Notes / Justification" rows="2" />
            </v-col>
          </v-row>

          <div class="d-flex justify-end flex-wrap ga-2 mt-6">
            <v-btn variant="tonal" color="secondary" @click="formDialogOpen = false">Cancel</v-btn>
            <v-btn type="submit" variant="tonal" color="primary" :loading="saving">
              {{ editingItem ? 'Update Draft' : 'Save as Draft' }}
            </v-btn>
            <v-btn
              v-if="!editingItem"
              v-can="'Transactions.PurchaseRequests.Submit'"
              color="primary"
              prepend-icon="mdi-send-outline"
              :loading="saving"
              @click="saveDraftOrSubmit(true)"
            >
              Save &amp; Submit
            </v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Workflow Transition Modal (Submit / Approve / Reject / Void) -->
    <v-dialog v-model="actionDialogOpen" max-width="520" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-1 text-capitalize">
          {{
            actionType === 'submit'
              ? 'Submit Document for Approval'
              : actionType === 'approve'
                ? `Approve Step ${actionTarget?.currentStepOrder} of ${actionTarget?.totalSteps}`
                : actionType === 'reject'
                  ? 'Reject Document (Final)'
                  : 'Void Approved Document (Final)'
          }}
        </div>
        <div class="text-body-2 text-medium-emphasis mb-4">
          {{ actionTarget?.documentNumber }} — {{ actionTarget?.title }}
        </div>

        <v-alert v-if="actionType === 'reject'" type="error" variant="tonal" density="compact" class="mb-4">
          Rejecting sets this document to <strong>Rejected (Final)</strong>. It cannot be edited or resubmitted.
        </v-alert>
        <v-alert v-else-if="actionType === 'void'" type="warning" variant="tonal" density="compact" class="mb-4">
          Voiding cancels this <strong>Approved</strong> document permanently as <strong>Void (Final)</strong> while keeping audit history.
        </v-alert>

        <v-textarea
          v-model="actionRemarks"
          :label="actionType === 'reject' || actionType === 'void' ? 'Reason / Remarks (Mandatory)' : 'Remarks (Optional)'"
          rows="3"
        />

        <div class="d-flex justify-end ga-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="actionDialogOpen = false">Cancel</v-btn>
          <v-btn
            :color="actionType === 'reject' ? 'error' : actionType === 'void' ? 'deep-purple-lighten-1' : actionType === 'approve' ? 'success' : 'primary'"
            :loading="actionLoading"
            @click="executeWorkflowAction"
          >
            Confirm {{ actionType.toUpperCase() }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" @acted="fetchList" />
  </div>
</template>
