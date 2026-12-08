<script setup lang="ts">
import { ref, watch, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiMasterHeader from '@/components/mi/MiMasterHeader.vue'
import MiModalShell from '@/components/mi/MiModalShell.vue'
import MiRowActions from '@/components/mi/MiRowActions.vue'
import MiWorkflowPromptDialog, { type WorkflowPromptAction } from '@/components/mi/MiWorkflowPromptDialog.vue'
import type { ApiResponse, ApprovalStatus } from '@/types/api'
import type { MiBulkActionResult, MiListResult, MiStatusCounts } from '@/types/miCoreMaster'
import type { MiSignature } from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiSignature[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiSignature | null>(null)
const defaultForm = () => ({
  name: '', position: '', bitIsDefault1: false, bitIsDefault2: false,
  bitIsDefault3: false, bitIsDefault4: false, remarks: '',
})
const form = ref(defaultForm())

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiSignature | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.name.trim() && !!form.value.position.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Signatory Name', key: 'name', width: '230px' },
  { title: 'Position', key: 'position', width: '200px' },
  { title: 'Default Signatory Slots (Unique Approved)', key: 'slots', sortable: false, width: '240px' },
  { title: 'Status', key: 'approvalStatus', width: '135px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiSignature>>>('/mi/compliance/signatures', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Signatures', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => { editingItem.value = null; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiSignature) => {
  editingItem.value = item
  form.value = {
    name: item.name, position: item.position,
    bitIsDefault1: item.bitIsDefault1, bitIsDefault2: item.bitIsDefault2,
    bitIsDefault3: item.bitIsDefault3, bitIsDefault4: item.bitIsDefault4,
    remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/compliance/signatures/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/signatures/${editingItem.value.id}/submit`, { remarks: null })
    } else {
      await api.post('/mi/compliance/signatures', payload)
    }
    snackbar.notify(submitImmediately ? 'Signature saved & submitted.' : 'Signature saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiSignature) => {
  if (!confirm(`Delete draft Signature ${item.name}?`)) return
  try {
    await api.delete(`/mi/compliance/signatures/${item.id}`)
    snackbar.notify('Draft signature deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiSignature, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/signatures/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/signatures/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Signature ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(fetchList)
</script>

<template>
  <div>
    <MiMasterHeader
      title="Authorized Signature"
      subtitle="Official signatories for Trade Confirmations, OJK reports & Client Statements — Default Slot 1..4 strictly unique among Approved records"
      icon="mdi-draw-pen"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.ClientCompliance.Create')"
      :can-submit="auth.hasPermission('MI.ClientCompliance.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.ClientCompliance.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    />

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="headers" :items="items" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.name="{ item }"><span class="font-weight-semibold">{{ item.name }}</span></template>
        <template #item.slots="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip v-if="item.bitIsDefault1" size="x-small" color="primary" variant="flat">Slot 1</v-chip>
            <v-chip v-if="item.bitIsDefault2" size="x-small" color="info" variant="flat">Slot 2</v-chip>
            <v-chip v-if="item.bitIsDefault3" size="x-small" color="success" variant="flat">Slot 3</v-chip>
            <v-chip v-if="item.bitIsDefault4" size="x-small" color="warning" variant="flat">Slot 4</v-chip>
            <span v-if="!item.bitIsDefault1 && !item.bitIsDefault2 && !item.bitIsDefault3 && !item.bitIsDefault4" class="text-caption text-medium-emphasis">None</span>
          </div>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.ClientCompliance"
            @edit="openEdit(item)" @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Signature — ${editingItem.name}` : 'New Authorized Signature'"
      icon="mdi-draw-pen" max-width="680"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="6"><v-text-field v-model="form.name" label="Signatory Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.position" label="Position / Title *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" class="mt-1">
          <v-alert type="info" variant="tonal" density="compact" class="mb-2">
            Only one <strong>Approved</strong> signature may occupy each Default Slot (1–4) at any time. Void the previous holder before approving a replacement.
          </v-alert>
        </v-col>
        <v-col cols="6" sm="3"><v-switch v-model="form.bitIsDefault1" label="Default 1" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="3"><v-switch v-model="form.bitIsDefault2" label="Default 2" color="info" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="3"><v-switch v-model="form.bitIsDefault3" label="Default 3" color="success" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="3"><v-switch v-model="form.bitIsDefault4" label="Default 4" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" class="mt-2"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected signature(s)` : `${promptTarget?.name}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
