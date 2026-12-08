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
import type { MiBondPrice, MiClosePrice, MiInstrumentMarketLookups, MiInternalClosePrice, MiRangePrice, MiSimpleImportResult } from '@/types/miInstrumentMarket'

type TabKey = 'close' | 'internal' | 'bond' | 'range'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<TabKey>('close')
const loading = ref(false)
const saving = ref(false)
const items = ref<any[]>([])
const lookups = ref<MiInstrumentMarketLookups | null>(null)
const approvedFunds = ref<{ id: string; code: string; name: string }[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<any>(null)
const holidayWarning = ref<HolidayCheckResult | null>(null)

const cpForm = ref({
  priceDate: new Date().toISOString().slice(0, 10), instrumentId: '', closePriceValue: 0, lowPriceValue: 0,
  highPriceValue: 0, midPrice: 0, ibpaPriceValue: 0, totalNavReksadana: 0, priceSource: 'IDX', remarks: '',
})
const icpForm = ref({
  priceDate: new Date().toISOString().slice(0, 10), fundId: null as string | null, fundLabel: 'Global Default', instrumentId: '', closePriceValue: 0, remarks: '',
})
const rangeForm = ref({ minPrice: 50, maxPrice: 150, minPricePercent: -5, maxPricePercent: 5, remarks: '' })
const bpForm = ref({
  priceDate: new Date().toISOString().slice(0, 10), logMessage: '', remarks: '',
  details: [{ fundId: null as string | null, fundLabel: 'Global Bond Pool', instrumentId: '', holding: 1000000000, lastPrice: 100, todayPrice: 101 }] as { fundId: string | null; fundLabel: string; instrumentId: string; holding: number; lastPrice: number; todayPrice: number }[],
})

const importDialogOpen = ref(false)
const importFile = ref<File | null>(null)
const importSubmitImmediately = ref(false)
const importResult = ref<MiSimpleImportResult | null>(null)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<any>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const endpointBase = computed(() => {
  if (activeTab.value === 'internal') return '/mi/instruments/close-prices/internal'
  if (activeTab.value === 'bond') return '/mi/instruments/close-prices/bond-prices'
  if (activeTab.value === 'range') return '/mi/instruments/close-prices/ranges'
  return '/mi/instruments/close-prices'
})

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => {
  if (activeTab.value === 'close') return !!cpForm.value.priceDate && !!cpForm.value.instrumentId
  if (activeTab.value === 'internal') return !!icpForm.value.priceDate && !!icpForm.value.instrumentId
  if (activeTab.value === 'range') return rangeForm.value.minPricePercent <= rangeForm.value.maxPricePercent
  return !!bpForm.value.priceDate && bpForm.value.details.length > 0 && bpForm.value.details.every(d => !!d.instrumentId)
})

const headers = computed(() => {
  if (activeTab.value === 'close') return [
    { title: 'Doc No', key: 'documentNumber', width: '145px' },
    { title: 'Date', key: 'priceDate', width: '115px' },
    { title: 'Instrument', key: 'instrumentCode' },
    { title: 'Close Price', key: 'closePriceValue', align: 'end' as const, width: '130px' },
    { title: 'IBPA / Mid', key: 'ibpaPriceValue', align: 'end' as const, width: '120px' },
    { title: 'Source', key: 'priceSource', width: '100px' },
    { title: 'Status', key: 'approvalStatus', width: '140px' },
    { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
  ]
  if (activeTab.value === 'internal') return [
    { title: 'Doc No', key: 'documentNumber', width: '145px' },
    { title: 'Date', key: 'priceDate', width: '115px' },
    { title: 'Fund Scope', key: 'fundLabel', width: '170px' },
    { title: 'Instrument', key: 'instrumentCode' },
    { title: 'Override Price', key: 'closePriceValue', align: 'end' as const, width: '135px' },
    { title: 'Status', key: 'approvalStatus', width: '140px' },
    { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
  ]
  if (activeTab.value === 'bond') return [
    { title: 'Doc No', key: 'documentNumber', width: '145px' },
    { title: 'Date', key: 'priceDate', width: '115px' },
    { title: 'Validation / Log', key: 'logMessage' },
    { title: 'Lines', key: 'detailCount', align: 'center' as const, width: '80px' },
    { title: 'Range Alerts', key: 'outOfRangeCount', align: 'center' as const, width: '120px' },
    { title: 'Total Change', key: 'totalChangeAmount', align: 'end' as const, width: '150px' },
    { title: 'Status', key: 'approvalStatus', width: '140px' },
    { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
  ]
  return [
    { title: 'Doc No', key: 'documentNumber', width: '150px' },
    { title: 'Min / Max Price', key: 'priceBounds' },
    { title: 'Min / Max % Change', key: 'pctBounds' },
    { title: 'Remarks', key: 'remarks' },
    { title: 'Status', key: 'approvalStatus', width: '145px' },
    { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
  ]
})

const loadLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiInstrumentMarketLookups>>('/mi/instruments/lookups')
    lookups.value = data.data
  } catch { /* silent */ }
  try {
    const { data } = await api.get<ApiResponse<{ id: string; code: string; name: string }[]>>('/mi/fund/lookups/approved-funds')
    approvedFunds.value = data.data
  } catch { /* silent */ }
}

const onIcpFundSelected = (id: string | null) => {
  icpForm.value.fundId = id
  const f = approvedFunds.value.find(x => x.id === id)
  icpForm.value.fundLabel = f ? `${f.code} — ${f.name}` : 'Global Default'
}

const onBpDetailFundSelected = (idx: number, id: string | null) => {
  const row = bpForm.value.details[idx]
  if (!row) return
  row.fundId = id
  const f = approvedFunds.value.find(x => x.id === id)
  row.fundLabel = f ? `${f.code} — ${f.name}` : 'Global Bond Pool'
}

const checkHoliday = async (date: string) => {
  if (!date) { holidayWarning.value = null; return }
  try {
    const { data } = await api.get<ApiResponse<HolidayCheckResult>>('/mi/instruments/close-prices/check-holiday', { params: { date } })
    holidayWarning.value = data.data
  } catch { holidayWarning.value = null }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<any>>>(endpointBase.value, { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load pricing data', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  const today = new Date().toISOString().slice(0, 10)
  cpForm.value = { priceDate: today, instrumentId: '', closePriceValue: 0, lowPriceValue: 0, highPriceValue: 0, midPrice: 0, ibpaPriceValue: 0, totalNavReksadana: 0, priceSource: 'IDX', remarks: '' }
  icpForm.value = { priceDate: today, fundId: null, fundLabel: 'Global Default', instrumentId: '', closePriceValue: 0, remarks: '' }
  rangeForm.value = { minPrice: 50, maxPrice: 150, minPricePercent: -5, maxPricePercent: 5, remarks: '' }
  bpForm.value = { priceDate: today, logMessage: '', remarks: '', details: [{ fundId: null, fundLabel: 'Global Bond Pool', instrumentId: '', holding: 1000000000, lastPrice: 100, todayPrice: 101 }] }
  if (activeTab.value === 'close') checkHoliday(today)
  dialogOpen.value = true
}

const openEdit = (item: any) => {
  editingItem.value = item
  if (activeTab.value === 'close') {
    const x = item as MiClosePrice
    cpForm.value = { priceDate: x.priceDate, instrumentId: x.instrumentId, closePriceValue: x.closePriceValue, lowPriceValue: x.lowPriceValue, highPriceValue: x.highPriceValue, midPrice: x.midPrice, ibpaPriceValue: x.ibpaPriceValue, totalNavReksadana: x.totalNavReksadana, priceSource: x.priceSource, remarks: x.remarks ?? '' }
  } else if (activeTab.value === 'internal') {
    const x = item as MiInternalClosePrice
    icpForm.value = { priceDate: x.priceDate, fundId: x.fundId ?? null, fundLabel: x.fundLabel, instrumentId: x.instrumentId, closePriceValue: x.closePriceValue, remarks: x.remarks ?? '' }
  } else if (activeTab.value === 'range') {
    const x = item as MiRangePrice
    rangeForm.value = { minPrice: x.minPrice, maxPrice: x.maxPrice, minPricePercent: x.minPricePercent, maxPricePercent: x.maxPricePercent, remarks: x.remarks ?? '' }
  } else {
    const x = item as MiBondPrice
    bpForm.value = {
      priceDate: x.priceDate, logMessage: x.logMessage ?? '', remarks: x.remarks ?? '',
      details: x.details.map(d => ({ fundId: d.fundId ?? null, fundLabel: d.fundLabel, instrumentId: d.instrumentId, holding: d.holding, lastPrice: d.lastPrice, todayPrice: d.todayPrice })),
    }
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    let payload: any
    if (activeTab.value === 'close') payload = { ...cpForm.value, remarks: cpForm.value.remarks || null, submitImmediately }
    else if (activeTab.value === 'internal') payload = { ...icpForm.value, remarks: icpForm.value.remarks || null, submitImmediately }
    else if (activeTab.value === 'range') payload = { ...rangeForm.value, remarks: rangeForm.value.remarks || null, submitImmediately }
    else payload = { ...bpForm.value, logMessage: bpForm.value.logMessage || null, remarks: bpForm.value.remarks || null, details: bpForm.value.details.map(d => ({ ...d })), submitImmediately }

    if (editingItem.value) {
      await api.put(`${endpointBase.value}/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`${endpointBase.value}/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Updated & submitted!' : 'Draft updated.')
    } else {
      await api.post(endpointBase.value, payload)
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
    const res = await api.get('/mi/instruments/close-prices/template', { responseType: 'blob' })
    const url = URL.createObjectURL(res.data)
    const a = document.createElement('a')
    a.href = url; a.download = 'Close_Prices_Template.xlsx'; a.click()
    URL.revokeObjectURL(url)
  } catch { snackbar.notify('Failed to download template', 'error') }
}

const uploadExcel = async () => {
  if (!importFile.value) return
  saving.value = true
  try {
    const fd = new FormData()
    fd.append('file', importFile.value)
    const { data } = await api.post<ApiResponse<MiSimpleImportResult>>(`/mi/instruments/close-prices/import?submitImmediately=${importSubmitImmediately.value}`, fd)
    importResult.value = data.data
    snackbar.notify(`Imported ${data.data.importedCount}/${data.data.totalRows} close prices.`, data.data.failedCount > 0 ? 'warning' : 'success')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Import failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: any) => {
  if (!confirm(`Delete draft ${item.documentNumber}?`)) return
  try {
    await api.delete(`${endpointBase.value}/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: any, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value && (activeTab.value === 'close' || activeTab.value === 'internal')) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>(`${endpointBase.value}/bulk`, {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`${endpointBase.value}/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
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

watch(() => cpForm.value.priceDate, (d) => { if (activeTab.value === 'close') checkHoliday(d) })
watch([activeTab, activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(() => { loadLookups(); fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Close Price & Valuation"
      subtitle="Market Close Price (IDX/IBPA/NAV), Internal Per-Fund Overrides, MI Bond Valuation & Range Price Guard"
      icon="mdi-cash-multiple"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="activeTab === 'close' || activeTab === 'internal' ? selectedIds.length : 0"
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
        <v-btn v-if="activeTab === 'close'" variant="tonal" color="success" prepend-icon="mdi-file-excel-outline" @click="importResult = null; importDialogOpen = true">
          Import Close Price
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="close" prepend-icon="mdi-chart-bar">Close Price</v-tab>
        <v-tab value="internal" prepend-icon="mdi-lock-outline">Internal Override</v-tab>
        <v-tab value="bond" prepend-icon="mdi-shield-alert-outline">MI Bond Price</v-tab>
        <v-tab value="range" prepend-icon="mdi-arrow-expand-horizontal">Range Price Guard</v-tab>
      </v-tabs>

      <v-data-table-server
        v-model="selectedIds"
        v-model:page="page"
        v-model:items-per-page="pageSize"
        :headers="headers"
        :items="items"
        :items-length="totalCount"
        :loading="loading"
        item-value="id"
        :show-select="activeTab === 'close' || activeTab === 'internal'"
        hover
        @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.priceDate="{ item }"><span class="mi-mono">{{ item.priceDate }}</span></template>
        <template #item.instrumentCode="{ item }"><span class="mi-mono font-weight-bold">{{ item.instrumentCode }}</span> — {{ item.instrumentName }}</template>
        <template #item.closePriceValue="{ item }"><span class="mi-mono font-weight-bold">{{ Number(item.closePriceValue).toLocaleString(undefined, { maximumFractionDigits: 4 }) }}</span></template>
        <template #item.ibpaPriceValue="{ item }"><span class="mi-mono text-caption">{{ item.ibpaPriceValue > 0 ? item.ibpaPriceValue : (item.midPrice > 0 ? item.midPrice : '—') }}</span></template>
        <template #item.priceSource="{ item }"><v-chip size="x-small" color="info" variant="tonal" class="mi-mono">{{ item.priceSource }}</v-chip></template>
        <template #item.outOfRangeCount="{ item }">
          <v-chip size="x-small" :color="item.outOfRangeCount > 0 ? 'error' : 'success'" variant="flat" class="mi-mono">
            {{ item.outOfRangeCount > 0 ? `${item.outOfRangeCount} Out of Range` : 'OK' }}
          </v-chip>
        </template>
        <template #item.totalChangeAmount="{ item }"><span class="mi-mono font-weight-semibold">{{ Number(item.totalChangeAmount).toLocaleString() }}</span></template>
        <template #item.priceBounds="{ item }"><span class="mi-mono font-weight-semibold">{{ item.minPrice }} — {{ item.maxPrice }}</span></template>
        <template #item.pctBounds="{ item }"><span class="mi-mono">{{ item.minPricePercent }}% to +{{ item.maxPricePercent }}%</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.InstrumentMarket" @edit="openEdit(item)" @delete="deleteDraft(item)" @workflow="openWorkflowPrompt(item, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `${editingItem.documentNumber}` : 'New Valuation Entry'"
      subtitle="Market pricing & tolerance validation"
      icon="mdi-cash-multiple"
      :max-width="activeTab === 'bond' ? '880' : '640'"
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
      <v-alert v-if="activeTab === 'close' && holidayWarning && (holidayWarning.isHoliday || holidayWarning.isWeekend)" type="warning" variant="tonal" density="compact" class="mb-3 text-caption">
        {{ holidayWarning.isHoliday ? `Market Holiday: ${holidayWarning.holidayDescription}` : 'Selected date falls on a weekend.' }}
      </v-alert>

      <v-row v-if="activeTab === 'close'" dense>
        <v-col cols="12" sm="4"><v-text-field v-model="cpForm.priceDate" type="date" label="Price Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="cpForm.instrumentId" :items="lookups?.instruments ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Instrument *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="cpForm.closePriceValue" type="number" step="0.0001" label="Close Price *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="cpForm.lowPriceValue" type="number" step="0.0001" label="Low Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="cpForm.highPriceValue" type="number" step="0.0001" label="High Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="cpForm.midPrice" type="number" step="0.0001" label="Mid Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="cpForm.ibpaPriceValue" type="number" step="0.0001" label="IBPA Fair Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-combobox v-model="cpForm.priceSource" :items="['IDX', 'IBPA', 'Bloomberg', 'Manual']" label="Source" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model.number="cpForm.totalNavReksadana" type="number" label="Total NAV Reksadana (Mutual Fund only)" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>

      <v-row v-else-if="activeTab === 'internal'" dense>
        <v-col cols="12" sm="4"><v-text-field v-model="icpForm.priceDate" type="date" label="Price Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8">
          <v-autocomplete
            :model-value="icpForm.fundId"
            :items="approvedFunds"
            item-value="id"
            :item-title="(x: any) => `${x.code} — ${x.name}`"
            label="Fund Override (Blank = Global Default)"
            clearable
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
            @update:model-value="onIcpFundSelected"
          />
        </v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="icpForm.instrumentId" :items="lookups?.instruments ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Instrument *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="icpForm.closePriceValue" type="number" step="0.0001" label="Override Price *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="icpForm.remarks" label="Remarks" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>

      <v-row v-else-if="activeTab === 'range'" dense>
        <v-col cols="12" sm="6"><v-text-field v-model.number="rangeForm.minPrice" type="number" step="0.01" label="Min Allowed Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model.number="rangeForm.maxPrice" type="number" step="0.01" label="Max Allowed Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model.number="rangeForm.minPricePercent" type="number" step="0.01" label="Min Daily Change (%)" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model.number="rangeForm.maxPricePercent" type="number" step="0.01" label="Max Daily Change (%)" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="rangeForm.remarks" label="Rule Remarks" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>

      <div v-else>
        <v-row dense class="mb-3">
          <v-col cols="12" sm="4"><v-text-field v-model="bpForm.priceDate" type="date" label="Valuation Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="8"><v-text-field v-model="bpForm.remarks" label="Batch Remarks" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        </v-row>
        <div class="d-flex justify-space-between align-center mb-2">
          <div class="text-subtitle-2">Bond Price Lines (auto-validated against Approved Range Price Guard)</div>
          <v-btn v-if="!isReadOnly" size="x-small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="bpForm.details.push({ fundId: null, fundLabel: 'Global Bond Pool', instrumentId: '', holding: 1000000000, lastPrice: 100, todayPrice: 100 })">Add Line</v-btn>
        </div>
        <div v-for="(d, idx) in bpForm.details" :key="idx" class="d-flex gap-2 align-center mb-2">
          <v-autocomplete :model-value="d.fundId" :items="approvedFunds" item-value="id" :item-title="(x: any) => x.code" label="Fund" clearable density="compact" variant="outlined" hide-details style="min-width: 140px" :disabled="isReadOnly" @update:model-value="onBpDetailFundSelected(idx, $event)" />
          <v-autocomplete v-model="d.instrumentId" :items="lookups?.instruments ?? []" item-value="id" :item-title="(x: any) => x.code" label="Bond *" density="compact" variant="outlined" hide-details style="min-width: 150px" :disabled="isReadOnly" />
          <v-text-field v-model.number="d.holding" type="number" label="Holding" density="compact" variant="outlined" hide-details :disabled="isReadOnly" />
          <v-text-field v-model.number="d.lastPrice" type="number" step="0.01" label="Last" density="compact" variant="outlined" hide-details style="max-width: 105px" :disabled="isReadOnly" />
          <v-text-field v-model.number="d.todayPrice" type="number" step="0.01" label="Today" density="compact" variant="outlined" hide-details style="max-width: 105px" :disabled="isReadOnly" />
          <v-btn v-if="!isReadOnly && bpForm.details.length > 1" icon="mdi-close" size="x-small" color="error" variant="text" @click="bpForm.details.splice(idx, 1)" />
        </div>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <v-dialog v-model="importDialogOpen" max-width="520">
      <v-card class="pa-5">
        <div class="text-h6 mb-1">Import Close Prices (.xlsx)</div>
        <div class="text-caption text-medium-emphasis mb-4">Download template, fill daily IDX/IBPA/NAV close prices, then upload.</div>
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
