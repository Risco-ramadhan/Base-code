<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalInboxItem, ApprovalStatus, PagedResponse } from '@/types/api'

const snackbar = useSnackbarStore()

const activeMode = ref<'MyPending' | 'MySubmitted' | 'AllHistory'>('MyPending')
const statusFilter = ref<ApprovalStatus | null>(null)
const search = ref('')
const loading = ref(false)
const items = ref<ApprovalInboxItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)

const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const quickActionDialog = ref(false)
const quickDecision = ref<'APPROVE' | 'REJECT'>('APPROVE')
const quickTarget = ref<ApprovalInboxItem | null>(null)
const quickComments = ref('')
const acting = ref(false)

const headers = [
  { title: 'Document', key: 'documentNumber', sortable: false },
  { title: 'Menu / Source', key: 'menuTitle', sortable: false },
  { title: 'Requester', key: 'requestedByName', sortable: false },
  { title: 'Status & Step', key: 'status', sortable: false },
  { title: 'Current Approver', key: 'currentApproverLabel', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchInbox = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PagedResponse<ApprovalInboxItem>>>('/approvals/inbox', {
      params: {
        mode: activeMode.value,
        status: statusFilter.value || undefined,
        search: search.value || undefined,
        page: page.value,
        pageSize: pageSize.value,
      },
    })
    items.value = data.data.items
    totalCount.value = data.data.totalCount
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load approval inbox', 'error')
  } finally {
    loading.value = false
  }
}

const openTimeline = (item: ApprovalInboxItem) => {
  selectedInstanceId.value = item.instanceId
  timelineOpen.value = true
}

const openQuickDecision = (item: ApprovalInboxItem, decision: 'APPROVE' | 'REJECT') => {
  quickTarget.value = item
  quickDecision.value = decision
  quickComments.value = ''
  quickActionDialog.value = true
}

const confirmQuickDecision = async () => {
  if (!quickTarget.value) return
  if (quickDecision.value === 'REJECT' && !quickComments.value.trim()) {
    snackbar.notify('Rejection reason is mandatory.', 'warning')
    return
  }
  acting.value = true
  try {
    await api.post(`/approvals/instances/${quickTarget.value.instanceId}/act`, {
      decision: quickDecision.value,
      comments: quickComments.value.trim() || null,
    })
    snackbar.notify(quickDecision.value === 'APPROVE' ? 'Approved successfully!' : 'Document rejected (Final).')
    quickActionDialog.value = false
    await fetchInbox()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    acting.value = false
  }
}

const handleRowClick = (_event: Event, payload: { item: ApprovalInboxItem }) => {
  openTimeline(payload.item)
}

const clearFilters = () => {
  search.value = ''
  statusFilter.value = null
  page.value = 1
  fetchInbox()
}

watch([activeMode, statusFilter], () => {
  page.value = 1
  fetchInbox()
})

onMounted(fetchInbox)
</script>

<template>
  <div>
    <div class="eb-page-header">
      <div>
        <h1 class="eb-page-title">Approval Inbox</h1>
        <p class="eb-page-subtitle">
          Review pending decisions assigned to your role or account and inspect workflow timelines.
        </p>
      </div>
    </div>

    <v-card class="materio-card">
      <v-tabs v-model="activeMode" color="primary" class="px-4 pt-2">
        <v-tab value="MyPending" prepend-icon="mdi-inbox-arrow-down-outline">Waiting My Approval</v-tab>
        <v-tab value="MySubmitted" prepend-icon="mdi-send-clock-outline">My Submissions</v-tab>
        <v-tab value="AllHistory" prepend-icon="mdi-history">All Workflow History</v-tab>
      </v-tabs>
      <v-divider />

      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="6">
            <v-text-field
              v-model="search"
              placeholder="Search document number, title, menu, requester..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchInbox()"
              @click:clear="search = ''; page = 1; fetchInbox()"
            />
          </v-col>
          <v-col cols="12" sm="6" md="4">
            <v-select
              v-if="activeMode !== 'MyPending'"
              v-model="statusFilter"
              :items="['Pending', 'Approved', 'Rejected', 'Void']"
              label="Filter Status"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" sm="6" md="2" class="d-flex align-center">
            <v-btn block variant="outlined" color="secondary" prepend-icon="mdi-refresh" @click="fetchInbox">Refresh</v-btn>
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
        @update:options="fetchInbox"
        @click:row="handleRowClick"
      >
        <template #item.documentNumber="{ item }">
          <div class="py-2" style="max-width: 280px">
            <div class="eb-mono font-weight-medium text-primary text-no-wrap">{{ item.documentNumber }}</div>
            <div class="text-body-2 font-weight-medium eb-clamp-2" :title="item.documentTitle">{{ item.documentTitle }}</div>
            <div v-if="item.documentSummary" class="text-caption text-medium-emphasis text-truncate">{{ item.documentSummary }}</div>
          </div>
        </template>

        <template #item.menuTitle="{ item }">
          <span class="eb-status-badge eb-status-badge--sm">{{ item.menuTitle }}</span>
        </template>

        <template #item.requestedByName="{ item }">
          <div class="text-body-2 font-weight-medium">{{ item.requestedByName }}</div>
          <div class="eb-mono eb-tabular text-caption text-medium-emphasis">{{ new Date(item.requestedAt).toLocaleString() }}</div>
        </template>

        <template #item.status="{ item }">
          <ApprovalStatusChip
            :status="item.status"
            :current-step="item.currentStepOrder"
            :total-steps="item.totalSteps"
          />
          <div v-if="item.currentStepName && item.status === 'Pending'" class="text-caption text-medium-emphasis mt-1">
            {{ item.currentStepName }}
          </div>
        </template>

        <template #item.currentApproverLabel="{ item }">
          <span v-if="item.status === 'Pending'" class="text-caption font-weight-medium">
            {{ item.currentApproverLabel || '—' }}
          </span>
          <span v-else class="text-caption text-medium-emphasis">
            {{ item.completedAt ? `Finalized ${new Date(item.completedAt).toLocaleDateString()}` : 'Completed' }}
          </span>
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end ga-1">
            <v-btn
              v-if="item.canCurrentUserAct && item.status === 'Pending'"
              v-can="'Workflow.Approvals.Act'"
              size="small"
              color="success"
              variant="tonal"
              prepend-icon="mdi-check"
              @click.stop="openQuickDecision(item, 'APPROVE')"
            >
              Approve
            </v-btn>
            <v-btn
              v-if="item.canCurrentUserAct && item.status === 'Pending'"
              v-can="'Workflow.Approvals.Act'"
              size="small"
              color="error"
              variant="tonal"
              prepend-icon="mdi-close"
              @click.stop="openQuickDecision(item, 'REJECT')"
            >
              Reject
            </v-btn>
            <v-btn size="small" variant="text" color="medium-emphasis" icon title="Open review drawer" @click.stop="openTimeline(item)">
              <v-icon size="18">mdi-dock-right</v-icon>
            </v-btn>
          </div>
        </template>

        <template #no-data>
          <div class="text-center py-10 px-4">
            <v-icon size="28" color="medium-emphasis" class="mb-2">mdi-check-circle-outline</v-icon>
            <div class="text-body-2 font-weight-medium">
              {{ activeMode === 'MyPending' ? 'All caught up' : 'No approval records found' }}
            </div>
            <div class="text-caption text-medium-emphasis mt-1 mb-4">
              <span v-if="search || statusFilter">No entries match your active search or filter.</span>
              <span v-else-if="activeMode === 'MyPending'">There are no documents currently awaiting your approval.</span>
              <span v-else>Submitted approval workflows will appear here automatically.</span>
            </div>
            <v-btn v-if="search || statusFilter" variant="outlined" color="secondary" size="small" @click="clearFilters">
              Clear filters
            </v-btn>
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Quick Approve / Reject Dialog -->
    <v-dialog v-model="quickActionDialog" max-width="500" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-1">
          {{ quickDecision === 'APPROVE' ? 'Approve Document Step' : 'Reject Document (Final)' }}
        </div>
        <div class="text-body-2 text-medium-emphasis mb-4">
          {{ quickTarget?.documentNumber }} — {{ quickTarget?.documentTitle }}
        </div>

        <v-alert v-if="quickDecision === 'REJECT'" type="error" variant="tonal" density="compact" class="mb-4">
          Rejected documents are <strong>FINAL</strong> and cannot be edited or resubmitted.
        </v-alert>

        <v-textarea
          v-model="quickComments"
          :label="quickDecision === 'REJECT' ? 'Rejection Reason (Required)' : 'Approval Remarks (Optional)'"
          rows="3"
          required
        />

        <div class="d-flex justify-end ga-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="quickActionDialog = false">Cancel</v-btn>
          <v-btn :color="quickDecision === 'APPROVE' ? 'success' : 'error'" :loading="acting" @click="confirmQuickDecision">
            Confirm {{ quickDecision === 'APPROVE' ? 'Approval' : 'Rejection' }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" @acted="fetchInbox" />
  </div>
</template>
