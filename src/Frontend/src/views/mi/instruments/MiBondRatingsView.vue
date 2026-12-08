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
import type { MiBondRating, MiInstrumentMarketLookups, MiSimpleImportResult } from '@/types/miInstrumentMarket'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiBondRating[]>([])
const lookups = ref<MiInstrumentMarketLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiBondRating | null>(null)
const form = ref({ effectiveDate: new Date().toISOString().slice(0, 10), instrumentId: '', sourceFrom: 'PEFINDO', rating: 'idAAA', outlook: 'Stable', remarks: '' })

const importDialogOpen = ref(false)
const importFile = ref<File | null>(null)
const importSubmitImmediately = ref(false)
const importResult = ref<MiSimpleImportResult | null>(null)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiBondRating | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const agencies = ['PEFINDO', 'FITCH', 'MOODYS', 'SNP']
const ratings = ['idAAA', 'idAA+', 'idAA', 'idAA-', 'idA+', 'idA', 'idBBB+', 'idBBB', 'AAA', 'AA', 'A', 'BBB']
const outlooks = ['Stable', 'Positive', 'Negative', 'CreditWatch']

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.effectiveDate && !!form.value.instrumentId && !!form.value.sourceFrom && !!form.value.rating)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Effective Date', key: 'effectiveDate', width: '125px' },
  { title: 'Bond Instrument', key: 'instrumentCode' },
  { title: 'Agency', key: 'sourceFrom', width: '120px' },
  { title: 'Rating', key: 'rating', width: '105px' },
  { title: 'Outlook', key: 'outlook', width: '110px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiInstrumentMarketLookups>>('/mi/instruments/lookups')
    lookups.value = data.data
  } catch { /* silent */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiBondRating>>>('/mi/instruments/bond-ratings', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load bond ratings', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = { effectiveDate: new Date().toISOString().slice(0, 10), instrumentId: '', sourceFrom: 'PEFINDO', rating: 'idAAA', outlook: 'Stable', remarks: '' }
  dialogOpen.value = true
}

const openEdit = (item: MiBondRating) => {
  editingItem.value = item
  form.value = {
    effectiveDate: item.effectiveDate, instrumentId: item.instrumentId, sourceFrom: item.sourceFrom,
    rating: item.rating, outlook: item.outlook ?? '', remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, outlook: form.value.outlook || null, remarks: form.value.remarks || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/instruments/bond-ratings/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/instruments/bond-ratings/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Bond rating updated & submitted!' : 'Draft updated.')
    } else {
      await api.post('/mi/instruments/bond-ratings', payload)
      snackbar.notify(submitImmediately ? 'Bond rating created & submitted!' : 'Saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const downloadTemplate = async () => {
  try {
    const res = await api.get('/mi/instruments/bond-ratings/template', { responseType: 'blob' })
    const url = URL.createObjectURL(res.data)
    const a = document.createElement('a')
    a.href = url; a.download = 'Bond_Ratings_Template.xlsx'; a.click()
    URL.revokeObjectURL(url)
  } catch { snackbar.notify('Failed to download template', 'error') }
}

const uploadExcel = async () => {
  if (!importFile.value) return
  saving.value = true
  try {
    const fd = new FormData()
    fd.append('file', importFile.value)
    const { data } = await api.post<ApiResponse<MiSimpleImportResult>>(`/mi/instruments/bond-ratings/import?submitImmediately=${importSubmitImmediately.value}`, fd)
    importResult.value = data.data
    snackbar.notify(`Imported ${data.data.importedCount}/${data.data.totalRows} ratings.`, data.data.failedCount > 0 ? 'warning' : 'success')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Import failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiBondRating) => {
  if (!confirm(`Delete draft rating ${item.documentNumber}?`)) return
  try {
    await api.delete(`/mi/instruments/bond-ratings/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiBondRating, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/instruments/bond-ratings/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`/mi/instruments/bond-ratings/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
      snackbar.notify(`${promptAction.value} completed.`)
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
onMounted(() => { loadLookups(); fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Bond Rating"
      subtitle="Historical credit ratings from PEFINDO, Fitch, Moody's & S&P for fixed income compliance"
      icon="mdi-shield-star-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.InstrumentMarket.Create')"
      :can-submit="auth.hasPermission('MI.InstrumentMarket.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.InstrumentMarket.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #extra-actions>
        <v-btn variant="tonal" color="success" prepend-icon="mdi-file-excel-outline" @click="importResult = null; importDialogOpen = true">
          Import Ratings
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds"
        v-model:page="page"
        v-model:items-per-page="pageSize"
        :headers="headers"
        :items="items"
        :items-length="totalCount"
        :loading="loading"
        item-value="id"
        show-select
        hover
        @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.effectiveDate="{ item }"><span class="mi-mono">{{ item.effectiveDate }}</span></template>
        <template #item.instrumentCode="{ item }">
          <span class="mi-mono font-weight-bold">{{ item.instrumentCode }}</span> — {{ item.instrumentName }}
        </template>
        <template #item.sourceFrom="{ item }"><v-chip size="x-small" color="secondary" variant="tonal" class="mi-mono">{{ item.sourceFrom }}</v-chip></template>
        <template #item.rating="{ item }"><v-chip size="x-small" color="primary" variant="flat" class="mi-mono font-weight-bold">{{ item.rating }}</v-chip></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.InstrumentMarket" @edit="openEdit(item)" @delete="deleteDraft(item)" @workflow="openWorkflowPrompt(item, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Bond Rating — ${editingItem.instrumentCode}` : 'New Bond Rating'"
      subtitle="Credit agency rating record"
      icon="mdi-shield-star-outline"
      max-width="580"
      :document-number="editingItem?.documentNumber"
      :status="editingItem?.approvalStatus"
      :current-step="editingItem?.currentStepOrder"
      :total-steps="editingItem?.totalSteps"
      :created-by="editingItem?.createdBy"
      :created-at="editingItem?.createdAt"
      :updated-by="editingItem?.updatedBy"
      :updated-at="editingItem?.updatedAt"
      :loading="saving"
      :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="5"><v-text-field v-model="form.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="7">
          <v-autocomplete v-model="form.instrumentId" :items="lookups?.instruments ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Instrument *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4"><v-combobox v-model="form.sourceFrom" :items="agencies" label="Agency *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-combobox v-model="form.rating" :items="ratings" label="Rating *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-combobox v-model="form.outlook" :items="outlooks" label="Outlook" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="form.remarks" label="Remarks" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <v-dialog v-model="importDialogOpen" max-width="520">
      <v-card class="pa-5">
        <div class="text-h6 mb-1">Import Bond Ratings (.xlsx)</div>
        <div class="text-caption text-medium-emphasis mb-4">Download template, fill EffectiveDate, InstrumentCode, SourceFrom, Rating, then upload.</div>
        <v-btn variant="tonal" color="info" size="small" prepend-icon="mdi-download" class="mb-4" @click="downloadTemplate">Download Excel Template</v-btn>
        <v-file-input v-model="importFile" accept=".xlsx" label="Select .xlsx File" variant="outlined" density="comfortable" prepend-icon="mdi-file-excel" />
        <v-checkbox v-model="importSubmitImmediately" label="Submit imported rows for approval immediately" density="compact" hide-details />
        <v-alert v-if="importResult" :type="importResult.failedCount ? 'warning' : 'success'" variant="tonal" class="mt-3 text-caption">
          Imported {{ importResult.importedCount }} / {{ importResult.totalRows }} rows.
          <div v-for="(e, i) in importResult.rowErrors.slice(0, 5)" :key="i">{{ e }}</div>
        </v-alert>
        <div class="d-flex justify-end gap-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="importDialogOpen = false">Close</v-btn>
          <v-btn variant="flat" color="primary" :loading="saving" :disabled="!importFile" @click="uploadExcel">Upload & Import</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1" :target-label="promptIsBulk ? `${selectedIds.length} selected rating(s)` : `${promptTarget?.documentNumber}`" :loading="promptLoading" @confirm="executeWorkflow" />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
