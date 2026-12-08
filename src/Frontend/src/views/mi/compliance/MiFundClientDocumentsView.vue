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
import type { MiClientComplianceLookups, MiFundClientDocument } from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const uploading = ref(false)
const items = ref<MiFundClientDocument[]>([])
const lookups = ref<MiClientComplianceLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiFundClientDocument | null>(null)
const selectedFile = ref<File | File[] | null>(null)
const defaultForm = () => ({
  fundClientMasterId: null as string | null,
  documentTypeCode: 'KTP',
  documentTitle: '',
  expiredDate: null as string | null,
  remarks: '',
})
const form = ref(defaultForm())

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiFundClientDocument | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.fundClientMasterId && !!form.value.documentTypeCode && !!form.value.documentTitle.trim())
const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Investor', key: 'clientCode', width: '215px' },
  { title: 'Type & Title', key: 'documentTitle', width: '230px' },
  { title: 'Attachment', key: 'fileName', width: '190px' },
  { title: 'Expiry', key: 'expiredDate', width: '115px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '185px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiClientComplianceLookups>>('/mi/compliance/lookups')
    lookups.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiFundClientDocument>>>('/mi/compliance/fund-client-documents', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load KYC Documents', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => { editingItem.value = null; selectedFile.value = null; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiFundClientDocument) => {
  editingItem.value = item
  selectedFile.value = null
  form.value = {
    fundClientMasterId: item.fundClientMasterId,
    documentTypeCode: item.documentTypeCode,
    documentTitle: item.documentTitle,
    expiredDate: item.expiredDate ?? null,
    remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const getFirstFile = (): File | null => {
  if (!selectedFile.value) return null
  return Array.isArray(selectedFile.value) ? (selectedFile.value[0] ?? null) : selectedFile.value
}

const uploadFileFor = async (docId: string, file: File) => {
  uploading.value = true
  try {
    const fd = new FormData()
    fd.append('file', file)
    const { data } = await api.post<ApiResponse<MiFundClientDocument>>(
      `/mi/compliance/fund-client-documents/${docId}/upload`,
      fd,
      { headers: { 'Content-Type': 'multipart/form-data' } },
    )
    editingItem.value = data.data
    selectedFile.value = null
    snackbar.notify(`Uploaded ${file.name}.`)
  } finally {
    uploading.value = false
  }
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      fundClientMasterId: form.value.fundClientMasterId,
      documentTypeCode: form.value.documentTypeCode,
      documentTitle: form.value.documentTitle,
      expiredDate: form.value.expiredDate || null,
      remarks: form.value.remarks || null,
      submitImmediately: false,
    }
    let docId = editingItem.value?.id
    if (docId) {
      await api.put(`/mi/compliance/fund-client-documents/${docId}`, payload)
    } else {
      const { data } = await api.post<ApiResponse<MiFundClientDocument>>('/mi/compliance/fund-client-documents', payload)
      docId = data.data.id
    }
    const file = getFirstFile()
    if (file && docId) {
      await uploadFileFor(docId, file)
    }
    if (submitImmediately && docId) {
      await api.post(`/mi/compliance/fund-client-documents/${docId}/submit`, { remarks: null })
    }
    snackbar.notify(submitImmediately ? 'KYC Document saved & submitted.' : 'KYC Document saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const downloadFile = async (item: MiFundClientDocument) => {
  try {
    const resp = await api.get(`/mi/compliance/fund-client-documents/${item.id}/download`, { responseType: 'blob' })
    const url = URL.createObjectURL(resp.data)
    const a = document.createElement('a')
    a.href = url
    a.download = item.fileName || `${item.documentNumber}.bin`
    a.click()
    URL.revokeObjectURL(url)
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Download failed', 'error')
  }
}

const deleteDraft = async (item: MiFundClientDocument) => {
  if (!confirm(`Delete draft KYC document ${item.documentTitle}?`)) return
  try {
    await api.delete(`/mi/compliance/fund-client-documents/${item.id}`)
    snackbar.notify('Draft document deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiFundClientDocument, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/fund-client-documents/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/fund-client-documents/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Document ${ep} completed.`)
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
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Investor KYC Document"
      subtitle="Upload & manage investor KTP, NPWP, Deed of Establishment, SKD, W-8BEN & FATCA KYC scans with approval control"
      icon="mdi-file-document-check-outline"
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
        <template #item.clientCode="{ item }">
          <div>
            <span class="mi-mono font-weight-bold text-primary">{{ item.clientCode }}</span>
            <div class="text-caption text-truncate" style="max-width: 195px">{{ item.clientName }}</div>
          </div>
        </template>
        <template #item.documentTitle="{ item }">
          <div>
            <v-chip size="x-small" color="info" variant="tonal" class="mr-1">{{ item.documentTypeCode }}</v-chip>
            <span class="text-caption font-weight-medium">{{ item.documentTitle }}</span>
          </div>
        </template>
        <template #item.fileName="{ item }">
          <div v-if="item.hasFile" class="d-flex align-center ga-1">
            <v-btn size="x-small" variant="tonal" color="primary" prepend-icon="mdi-download" @click="downloadFile(item)">
              {{ item.fileName }}
            </v-btn>
          </div>
          <span v-else class="text-caption text-medium-emphasis">No file attached</span>
        </template>
        <template #item.expiredDate="{ item }"><span class="mi-mono text-caption">{{ item.expiredDate || '—' }}</span></template>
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
      :title="editingItem ? `KYC Document — ${editingItem.documentTitle}` : 'New Investor KYC Document'"
      icon="mdi-file-document-check-outline" max-width="760"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving || uploading" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12">
          <v-autocomplete
            v-model="form.fundClientMasterId"
            :items="lookups?.directClients ?? []"
            :item-title="(x: any) => `${x.code} — ${x.name}`"
            item-value="id" label="Direct Investor *" variant="outlined" density="compact" :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-select v-model="form.documentTypeCode" :items="mv('FundClientDocType')" item-title="label" item-value="code" label="Document Type *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="5">
          <v-text-field v-model="form.documentTitle" label="Document Title *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.expiredDate" type="date" label="Expired Date" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-file-input
            v-model="selectedFile"
            label="Upload KYC Scan (PDF / JPG / PNG / Max 20MB)"
            variant="outlined" density="compact" prepend-icon="" prepend-inner-icon="mdi-paperclip"
            show-size :disabled="isReadOnly"
          />
          <div v-if="editingItem?.hasFile" class="text-caption text-success mb-2">
            Current file: <strong>{{ editingItem.fileName }}</strong> ({{ Math.round(editingItem.fileSizeBytes / 1024) }} KB)
          </div>
        </v-col>
        <v-col cols="12"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving || uploading" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving || uploading" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected document(s)` : `${promptTarget?.documentTitle}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
