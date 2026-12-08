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
import type { HolidayCheckResult, MiBulkActionResult, MiListResult, MiStatusCounts } from '@/types/miCoreMaster'
import type { BenchmarkControlResult, MiBenchmarkIndex, MiInstrumentMarketLookups, MiSimpleImportResult } from '@/types/miInstrumentMarket'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiBenchmarkIndex[]>([])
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
const editingItem = ref<MiBenchmarkIndex | null>(null)
const form = ref({ priceDate: new Date().toISOString().slice(0, 10), indexId: '', closeInd: 0, remarks: '' })
const holidayWarning = ref<HolidayCheckResult | null>(null)

const controlOpen = ref(false)
const controlDate = ref(new Date().toISOString().slice(0, 10))
const controlResult = ref<BenchmarkControlResult | null>(null)
const loadingControl = ref(false)

const importDialogOpen = ref(false)
const importFile = ref<File | null>(null)
const importSubmitImmediately = ref(false)
const importResult = ref<MiSimpleImportResult | null>(null)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiBenchmarkIndex | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.priceDate && !!form.value.indexId && form.value.closeInd > 0)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Price Date', key: 'priceDate', width: '125px' },
  { title: 'Benchmark Index', key: 'indexCode' },
  { title: 'Closing Level', key: 'closeInd', align: 'end' as const, width: '150px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiInstrumentMarketLookups>>('/mi/instruments/lookups')
    lookups.value = data.data
  } catch { /* silent */ }
}

const checkHoliday = async (date: string) => {
  if (!date) { holidayWarning.value = null; return }
  try {
    const { data } = await api.get<ApiResponse<HolidayCheckResult>>('/mi/instruments/benchmark-indices/check-holiday', { params: { date } })
    holidayWarning.value = data.data
  } catch { holidayWarning.value = null }
}

const loadControl = async () => {
  loadingControl.value = true
  try {
    const { data } = await api.get<ApiResponse<BenchmarkControlResult>>('/mi/instruments/benchmark-indices/control', { params: { reportDate: controlDate.value } })
    controlResult.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load benchmark control', 'error')
  } finally {
    loadingControl.value = false
  }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiBenchmarkIndex>>>('/mi/instruments/benchmark-indices', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load benchmark indices', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = { priceDate: new Date().toISOString().slice(0, 10), indexId: '', closeInd: 0, remarks: '' }
  checkHoliday(form.value.priceDate)
  dialogOpen.value = true
}

const openEdit = (item: MiBenchmarkIndex) => {
  editingItem.value = item
  form.value = { priceDate: item.priceDate, indexId: item.indexId, closeInd: item.closeInd, remarks: item.remarks ?? '' }
  checkHoliday(form.value.priceDate)
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, remarks: form.value.remarks || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/instruments/benchmark-indices/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/instruments/benchmark-indices/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Updated & submitted!' : 'Draft updated.')
    } else {
      await api.post('/mi/instruments/benchmark-indices', payload)
      snackbar.notify(submitImmediately ? 'Created & submitted!' : 'Saved as Draft.')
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
    const res = await api.get('/mi/instruments/benchmark-indices/template', { responseType: 'blob' })
    const url = URL.createObjectURL(res.data)
    const a = document.createElement('a')
    a.href = url; a.download = 'Benchmark_Indices_Template.xlsx'; a.click()
    URL.revokeObjectURL(url)
  } catch { snackbar.notify('Failed to download template', 'error') }
}

const uploadExcel = async () => {
  if (!importFile.value) return
  saving.value = true
  try {
    const fd = new FormData()
    fd.append('file', importFile.value)
    const { data } = await api.post<ApiResponse<MiSimpleImportResult>>(`/mi/instruments/benchmark-indices/import?submitImmediately=${importSubmitImmediately.value}`, fd)
    importResult.value = data.data
    snackbar.notify(`Imported ${data.data.importedCount}/${data.data.totalRows} benchmarks.`, data.data.failedCount > 0 ? 'warning' : 'success')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Import failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiBenchmarkIndex) => {
  if (!confirm(`Delete draft ${item.documentNumber}?`)) return
  try {
    await api.delete(`/mi/instruments/benchmark-indices/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiBenchmarkIndex, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/instruments/benchmark-indices/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`/mi/instruments/benchmark-indices/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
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

watch(() => form.value.priceDate, (d) => checkHoliday(d))
watch([activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(() => { loadLookups(); fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Benchmark Index"
      subtitle="Daily closing benchmark index levels with missing-data Benchmark Control & Excel import"
      icon="mdi-trending-up"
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
        <v-btn variant="tonal" color="info" prepend-icon="mdi-radar" @click="controlOpen = true; loadControl()">
          Benchmark Control
        </v-btn>
        <v-btn variant="tonal" color="success" prepend-icon="mdi-file-excel-outline" @click="importResult = null; importDialogOpen = true">
          Import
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
        <template #item.priceDate="{ item }"><span class="mi-mono">{{ item.priceDate }}</span></template>
        <template #item.indexCode="{ item }"><span class="mi-mono font-weight-bold">{{ item.indexCode }}</span> — {{ item.indexName }}</template>
        <template #item.closeInd="{ item }"><span class="mi-mono font-weight-bold">{{ Number(item.closeInd).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 6 }) }}</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.InstrumentMarket" @edit="openEdit(item)" @delete="deleteDraft(item)" @workflow="openWorkflowPrompt(item, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Benchmark — ${editingItem.indexCode}` : 'New Benchmark Index Level'"
      subtitle="Daily closing level for performance attribution"
      icon="mdi-trending-up"
      max-width="560"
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
      <v-alert v-if="holidayWarning && (holidayWarning.isHoliday || holidayWarning.isWeekend)" type="warning" variant="tonal" density="compact" class="mb-3 text-caption">
        {{ holidayWarning.isHoliday ? `Market Holiday: ${holidayWarning.holidayDescription}` : 'Selected date falls on a weekend.' }}
      </v-alert>
      <v-row dense>
        <v-col cols="12" sm="5"><v-text-field v-model="form.priceDate" type="date" label="Price Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="7"><v-autocomplete v-model="form.indexId" :items="lookups?.indices ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Index *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model.number="form.closeInd" type="number" step="0.0001" label="Closing Level (CloseInd) *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="form.remarks" label="Remarks" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Benchmark Control Dialog -->
    <v-dialog v-model="controlOpen" max-width="720">
      <v-card class="pa-5">
        <div class="d-flex justify-space-between align-center mb-4">
          <div>
            <div class="text-h6">Benchmark Control Dashboard</div>
            <div class="text-caption text-medium-emphasis">Detects missing closing levels across active master indices</div>
          </div>
          <div class="d-flex align-center gap-2">
            <v-text-field v-model="controlDate" type="date" density="compact" variant="outlined" hide-details style="max-width: 165px" />
            <v-btn color="primary" size="small" :loading="loadingControl" @click="loadControl">Check</v-btn>
          </div>
        </div>
        <div v-if="controlResult">
          <div class="d-flex gap-3 mb-4">
            <v-chip color="primary" variant="tonal">Active Indices: {{ controlResult.totalActiveIndices }}</v-chip>
            <v-chip :color="controlResult.totalMissing > 0 ? 'warning' : 'success'" variant="flat">Missing: {{ controlResult.totalMissing }}</v-chip>
          </div>
          <div class="text-subtitle-2 mb-2">Missing Benchmarks on {{ controlResult.reportDate }}</div>
          <v-table density="compact" class="mb-4">
            <thead><tr><th>Index</th><th>Last Available Date</th><th class="text-end">Last Close</th></tr></thead>
            <tbody>
              <tr v-for="m in controlResult.missingList" :key="m.indexId">
                <td><span class="mi-mono font-weight-bold">{{ m.indexCode }}</span> — {{ m.indexName }}</td>
                <td class="mi-mono">{{ m.lastAvailableDate || 'Never' }}</td>
                <td class="text-end mi-mono">{{ m.lastCloseInd ?? '—' }}</td>
              </tr>
              <tr v-if="!controlResult.missingList.length"><td colspan="3" class="text-center text-success py-3">All active benchmarks have closing levels for this date!</td></tr>
            </tbody>
          </v-table>
        </div>
        <div class="d-flex justify-end"><v-btn variant="tonal" @click="controlOpen = false">Close</v-btn></div>
      </v-card>
    </v-dialog>

    <v-dialog v-model="importDialogOpen" max-width="520">
      <v-card class="pa-5">
        <div class="text-h6 mb-1">Import Benchmark Indices (.xlsx)</div>
        <div class="text-caption text-medium-emphasis mb-4">Download template, fill PriceDate, IndexCode, CloseInd, then upload.</div>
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

    <MiWorkflowPromptDialog v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1" :target-label="promptIsBulk ? `${selectedIds.length} selected row(s)` : `${promptTarget?.documentNumber}`" :loading="promptLoading" @confirm="executeWorkflow" />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
