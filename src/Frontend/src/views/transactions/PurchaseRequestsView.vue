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
  { title: 'Document & Title', key: 'documentNumber', sortable: false, minWidth: '240px' },
  { title: 'Department & Vendor', key: 'department', sortable: false },
  { title: 'Total Amount', key: 'totalAmount', sortable: false, align: 'end' as const },
  { title: 'Status', key: 'approvalStatus', sortable: false },
  { title: 'Remarks', key: 'statusRemarks', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const handleRowClick = (_event: Event, payload: { item: PurchaseRequestItem }) => {
  if (payload.item.approvalInstanceId) {
    openTimeline(payload.item)
  }
}

const clearFilters = () => {
  search.value = ''
  statusFilter.value = null
  page.value = 1
  fetchList()
}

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
    <div class="eb-page-header">
      <div>
        <h1 class="eb-page-title">Purchase Requests</h1>
        <p class="eb-page-subtitle">
          <span v-if="menuRequiresApproval">
            Multi-level approval active · {{ menuApprovalStepsCount }} step{{ menuApprovalStepsCount > 1 ? 's' : '' }} required before approval.
          </span>
          <span v-else>
            Direct approval active · submitted drafts are approved immediately.
          </span>
        </p>
      </div>

      <div class="d-flex ga-2">
        <v-btn
          v-can="'System.Menus.ManageApprovalRules'"
          variant="outlined"
          color="secondary"
          size="small"
          prepend-icon="mdi-shield-check-outline"
          @click="router.push('/menus')"
        >
          Approval Rules
        </v-btn>
        <v-btn v-can="'Transactions.PurchaseRequests.Create'" color="primary" size="small" prepend-icon="mdi-plus" @click="openCreate">
          New Request
        </v-btn>
      </div>
    </div>

    <!-- Inline Status Filter Segments (replaces 5 colorful KPI cards) -->
    <div class="eb-segment-bar mb-4" role="tablist" aria-label="Filter by status">
      <button
        type="button"
        class="eb-segment-btn"
        :class="{ 'eb-segment-btn--active': statusFilter === null }"
        @click="statusFilter = null"
      >
        <span>All</span>
        <span class="eb-segment-count">{{ counts.draft + counts.pending + counts.approved + counts.rejected + counts.void }}</span>
      </button>
      <button
        v-for="seg in [
          { status: 'Draft' as ApprovalStatus, count: counts.draft },
          { status: 'Pending' as ApprovalStatus, count: counts.pending },
          { status: 'Approved' as ApprovalStatus, count: counts.approved },
          { status: 'Rejected' as ApprovalStatus, count: counts.rejected },
          { status: 'Void' as ApprovalStatus, count: counts.void },
        ]"
        :key="seg.status"
        type="button"
        class="eb-segment-btn"
        :class="{ 'eb-segment-btn--active': statusFilter === seg.status }"
        @click="toggleStatusCard(seg.status)"
      >
        <span>{{ seg.status }}</span>
        <span class="eb-segment-count">{{ seg.count }}</span>
      </button>
    </div>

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
        class="eb-table-clickable"
        @update:options="fetchList"
        @click:row="handleRowClick"
      >
        <template #item.documentNumber="{ item }">
          <div class="py-2" style="max-width: 280px">
            <div class="eb-mono font-weight-medium text-primary text-no-wrap">{{ item.documentNumber }}</div>
            <div class="text-body-2 font-weight-medium eb-clamp-2" :title="item.title">{{ item.title }}</div>
          </div>
        </template>

        <template #item.department="{ item }">
          <div class="text-body-2 font-weight-medium text-no-wrap">{{ item.department }}</div>
          <div class="text-caption text-medium-emphasis text-no-wrap">{{ item.vendorName }}</div>
        </template>

        <template #item.totalAmount="{ item }">
          <span class="eb-mono eb-tabular font-weight-medium text-no-wrap">{{ formatCurrency(item.totalAmount, item.currency) }}</span>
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
            <span v-else class="eb-status-badge eb-status-badge--sm text-medium-emphasis">
              <v-icon size="11">mdi-lock-outline</v-icon>
              <span>Final</span>
            </span>

            <!-- Timeline inspection button for all non-Draft documents -->
            <v-btn
              v-if="item.approvalInstanceId"
              icon
              size="small"
              variant="text"
              color="medium-emphasis"
              title="Open review drawer"
              @click.stop="openTimeline(item)"
            >
              <v-icon size="18">mdi-dock-right</v-icon>
            </v-btn>
          </div>
        </template>

        <template #no-data>
          <div class="text-center py-10 px-4">
            <v-icon size="28" color="medium-emphasis" class="mb-2">mdi-file-document-outline</v-icon>
            <div class="text-body-2 font-weight-medium">No purchase requests match</div>
            <div class="text-caption text-medium-emphasis mt-1 mb-4">
              <span v-if="search || statusFilter">Try adjusting your search or status filter.</span>
              <span v-else>Create a new request to start an approval workflow.</span>
            </div>
            <v-btn v-if="search || statusFilter" variant="outlined" color="secondary" size="small" @click="clearFilters">
              Clear filters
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
