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
import type {
  HolidayCheckResult,
  ImportCurrencyRateResult,
  MiBulkActionResult,
  MiCurrencyRate,
  MiListResult,
  MiLookupOption,
  MiStatusCounts,
} from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiCurrencyRate[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const filterFromDate = ref('')
const filterToDate = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])
const currencyOptions = ref<MiLookupOption[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiCurrencyRate | null>(null)
const holidayWarning = ref<HolidayCheckResult | null>(null)
const form = ref({
  rateDate: new Date().toISOString().slice(0, 10),
  fromCurrencyId: null as string | null,
  toCurrencyId: null as string | null,
  rate: 0,
  rateSource: 'Manual',
})

// Import Modal state
const importOpen = ref(false)
const importMode = ref<'Standard' | 'BIMiddleRate'>('Standard')
const importSubmitImmediately = ref(false)
const importFile = ref<File | File[] | null>(null)
const importing = ref(false)
const importResult = ref<ImportCurrencyRateResult | null>(null)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiCurrencyRate | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const pairError = computed(() =>
  form.value.fromCurrencyId && form.value.toCurrencyId && form.value.fromCurrencyId === form.value.toCurrencyId
    ? 'From Currency and To Currency must be different'
    : '',
)
const formValid = computed(
  () =>
    !!form.value.rateDate &&
    !!form.value.fromCurrencyId &&
    !!form.value.toCurrencyId &&
    !pairError.value &&
    Number(form.value.rate) > 0,
)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Rate Date', key: 'rateDate', width: '125px' },
  { title: 'Currency Pair', key: 'pair', width: '160px' },
  { title: 'Exchange Rate', key: 'rate', align: 'end' as const, width: '165px' },
  { title: 'Source', key: 'rateSource', width: '135px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadCurrencies = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiLookupOption[]>>('/mi/core/currencies/lookup')
    currencyOptions.value = data.data
  } catch { /* ignore */ }
}

const checkHolidayForDate = async (dateStr: string) => {
  if (!dateStr) {
    holidayWarning.value = null
    return
  }
  try {
    const { data } = await api.get<ApiResponse<HolidayCheckResult>>('/mi/core/currency-rates/check-holiday', {
      params: { date: dateStr },
    })
    holidayWarning.value = data.data
  } catch {
    holidayWarning.value = null
  }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterFromDate.value) params.fromDate = filterFromDate.value
    if (filterToDate.value) params.toDate = filterToDate.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiCurrencyRate>>>('/mi/core/currency-rates', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load currency rates', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  // Default FromCurrency = USD (still freely selectable to any other currency per user request), ToCurrency = IDR/Base
  const usd = currencyOptions.value.find((c) => c.code === 'USD')
  const base = currencyOptions.value.find((c) => c.extra === 'BASE') || currencyOptions.value.find((c) => c.code === 'IDR')
  const today = new Date().toISOString().slice(0, 10)
  form.value = {
    rateDate: today,
    fromCurrencyId: usd?.id ?? null,
    toCurrencyId: base?.id ?? null,
    rate: 0,
    rateSource: 'Manual',
  }
  dialogOpen.value = true
  checkHolidayForDate(today)
}

const openEdit = (item: MiCurrencyRate) => {
  editingItem.value = item
  form.value = {
    rateDate: item.rateDate,
    fromCurrencyId: item.fromCurrencyId,
    toCurrencyId: item.toCurrencyId,
    rate: item.rate,
    rateSource: item.rateSource,
  }
  dialogOpen.value = true
  checkHolidayForDate(item.rateDate)
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      rateDate: form.value.rateDate,
      fromCurrencyId: form.value.fromCurrencyId,
      toCurrencyId: form.value.toCurrencyId,
      rate: Number(form.value.rate),
      rateSource: form.value.rateSource,
      ignoreHolidayWarning: true,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/core/currency-rates/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/currency-rates/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Currency Rate updated & submitted!' : 'Draft Currency Rate updated.')
    } else {
      await api.post('/mi/core/currency-rates', payload)
      snackbar.notify(submitImmediately ? 'Currency Rate created & submitted!' : 'Currency Rate saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiCurrencyRate) => {
  if (!confirm(`Delete draft rate ${item.rateDate} ${item.fromCurrencyCode}/${item.toCurrencyCode}?`)) return
  try {
    await api.delete(`/mi/core/currency-rates/${item.id}`)
    snackbar.notify('Draft Currency Rate deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const downloadTemplate = async (type: 'Standard' | 'BIMiddleRate') => {
  try {
    const res = await api.get('/mi/core/currency-rates/template', {
      params: { type },
      responseType: 'blob',
    })
    const url = window.URL.createObjectURL(new Blob([res.data]))
    const a = document.createElement('a')
    a.href = url
    a.download = type === 'BIMiddleRate' ? 'CurrencyRate_BI_MiddleRate_Template.xlsx' : 'CurrencyRate_Standard_Template.xlsx'
    a.click()
    window.URL.revokeObjectURL(url)
  } catch {
    snackbar.notify('Failed to download template', 'error')
  }
}

const runImport = async () => {
  const f = Array.isArray(importFile.value) ? importFile.value[0] : importFile.value
  if (!f) {
    snackbar.notify('Please select an .xlsx or .csv file first.', 'warning')
    return
  }
  importing.value = true
  try {
    const fd = new FormData()
    fd.append('file', f)
    fd.append('importMode', importMode.value)
    fd.append('submitImmediately', String(importSubmitImmediately.value))
    const { data } = await api.post<ApiResponse<ImportCurrencyRateResult>>('/mi/core/currency-rates/import', fd, {
      headers: { 'Content-Type': 'multipart/form-data' },
    })
    importResult.value = data.data
    snackbar.notify(
      `Imported ${data.data.importedCount}/${data.data.totalRows} currency rate(s).`,
      data.data.failedCount > 0 ? 'warning' : 'success',
    )
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Import failed', 'error')
  } finally {
    importing.value = false
  }
}

const openWorkflowPrompt = (item: MiCurrencyRate, action: WorkflowPromptAction) => {
  promptIsBulk.value = false
  promptTarget.value = item
  promptAction.value = action
  promptOpen.value = true
}

const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true
  promptTarget.value = null
  promptAction.value = action
  promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/currency-rates/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/currency-rates/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Currency Rate ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch(() => form.value.rateDate, (val) => {
  if (dialogOpen.value && val) checkHolidayForDate(val)
})

watch([activeStatus, filterFromDate, filterToDate, search], () => {
  page.value = 1
  fetchList()
})

onMounted(() => {
  loadCurrencies()
  fetchList()
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Currency Rate"
      subtitle="Daily FX rates (From Currency defaults to USD & remains selectable) with BI Middle Rate Excel/CSV import"
      icon="mdi-chart-line"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.CoreMaster.Create')"
      :can-submit="auth.hasPermission('MI.CoreMaster.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.CoreMaster.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #header-actions>
        <v-btn
          v-if="auth.hasPermission('MI.CoreMaster.Manage')"
          color="success"
          variant="tonal"
          prepend-icon="mdi-microsoft-excel"
          @click="importResult = null; importFile = null; importOpen = true"
        >
          Import Excel / BI Rate
        </v-btn>
      </template>

      <template #filters>
        <v-text-field v-model="filterFromDate" type="date" label="From Date" density="compact" variant="outlined" hide-details style="max-width: 155px" />
        <v-text-field v-model="filterToDate" type="date" label="To Date" density="compact" variant="outlined" hide-details style="max-width: 155px" />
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
        <template #item.documentNumber="{ item }">
          <span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span>
        </template>

        <template #item.rateDate="{ item }">
          <span class="mi-mono font-weight-medium">{{ item.rateDate }}</span>
        </template>

        <template #item.pair="{ item }">
          <div class="d-flex align-center ga-1">
            <v-chip size="x-small" color="primary" variant="tonal" class="mi-mono font-weight-bold">{{ item.fromCurrencyCode }}</v-chip>
            <v-icon size="14">mdi-arrow-right</v-icon>
            <v-chip size="x-small" color="secondary" variant="tonal" class="mi-mono font-weight-bold">{{ item.toCurrencyCode }}</v-chip>
          </div>
        </template>

        <template #item.rate="{ item }">
          <span class="mi-mono font-weight-bold">{{ item.rate.toLocaleString('en-US', { minimumFractionDigits: 4, maximumFractionDigits: 6 }) }}</span>
        </template>

        <template #item.rateSource="{ item }">
          <v-chip size="x-small" :color="item.rateSource === 'BIMiddleRate' ? 'info' : 'secondary'" variant="tonal">
            {{ item.rateSource }}
          </v-chip>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>

        <template #item.actions="{ item }">
          <MiRowActions
            :item="item"
            @edit="openEdit(item)"
            @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Upsert Modal -->
    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Currency Rate — ${editingItem.fromCurrencyCode}/${editingItem.toCurrencyCode}` : 'New Currency Rate'"
      subtitle="From Currency defaults to USD and can be changed to any approved currency"
      icon="mdi-chart-line"
      max-width="640"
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
      <v-alert
        v-if="holidayWarning && (holidayWarning.isHoliday || holidayWarning.isWeekend)"
        type="warning"
        variant="tonal"
        density="compact"
        class="mb-4"
      >
        <strong>Non-Working Day Notice:</strong>
        {{ holidayWarning.isHoliday ? `Market Holiday (${holidayWarning.holidayDescription})` : 'Selected date falls on a weekend.' }}
      </v-alert>

      <v-row dense>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.rateDate" type="date" label="Rate Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-select
            v-model="form.rateSource"
            :items="['Manual', 'BIMiddleRate', 'Import']"
            label="Rate Source *"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="6">
          <v-select
            v-model="form.fromCurrencyId"
            :items="currencyOptions"
            :item-title="(c) => `${c.code} — ${c.name}`"
            item-value="id"
            label="From Currency * (Default: USD)"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="6">
          <v-select
            v-model="form.toCurrencyId"
            :items="currencyOptions"
            :item-title="(c) => `${c.code} — ${c.name}`"
            item-value="id"
            label="To Currency *"
            :error-messages="pairError"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12">
          <v-text-field
            v-model.number="form.rate"
            type="number"
            step="0.0001"
            min="0.000001"
            label="Exchange Rate * (up to 6 decimals)"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">
          Save Draft
        </v-btn>
        <v-btn
          v-if="!isReadOnly && auth.hasPermission('MI.CoreMaster.Submit')"
          variant="flat"
          color="primary"
          prepend-icon="mdi-send-check-outline"
          :loading="saving"
          :disabled="!formValid"
          @click="saveRecord(true)"
        >
          Save & Submit
        </v-btn>
      </template>
    </MiModalShell>

    <!-- Import Excel / CSV Dialog -->
    <MiModalShell
      v-model="importOpen"
      title="Import Currency Rates (Excel / CSV)"
      subtitle="Supports Standard Template & Bank Indonesia (BI) Middle Rate — all imported rates go through approval"
      icon="mdi-microsoft-excel"
      max-width="720"
      :loading="importing"
    >
      <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-4">
        <v-btn-toggle v-model="importMode" mandatory divided variant="outlined" color="primary" density="compact">
          <v-btn value="Standard">Standard Rate</v-btn>
          <v-btn value="BIMiddleRate">BI Middle Rate (Buy/Sell Avg)</v-btn>
        </v-btn-toggle>
        <v-btn size="small" variant="tonal" color="info" prepend-icon="mdi-download" @click="downloadTemplate(importMode)">
          Download {{ importMode }} Template (.xlsx)
        </v-btn>
      </div>

      <v-file-input
        v-model="importFile"
        label="Upload Excel (.xlsx) or CSV (.csv) file *"
        accept=".xlsx,.csv"
        prepend-icon="mdi-file-excel-outline"
        variant="outlined"
        density="comfortable"
        show-size
        class="mb-2"
      />

      <v-switch
        v-model="importSubmitImmediately"
        color="primary"
        label="Auto-Submit imported rates to Approval Workflow (otherwise saved as Draft)"
        hide-details
        class="mb-4"
      />

      <div v-if="importResult" class="mi-section-box">
        <div class="d-flex align-center ga-2 mb-2">
          <v-chip size="small" color="success" variant="tonal">Imported: {{ importResult.importedCount }}</v-chip>
          <v-chip size="small" color="error" variant="tonal">Failed: {{ importResult.failedCount }}</v-chip>
          <span class="text-caption text-medium-emphasis">Total rows processed: {{ importResult.totalRows }}</span>
        </div>
        <v-table density="compact">
          <thead>
            <tr>
              <th>Row</th>
              <th>Date</th>
              <th>Pair</th>
              <th class="text-end">Rate</th>
              <th>Result</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in importResult.rows" :key="r.rowNumber">
              <td>{{ r.rowNumber }}</td>
              <td class="mi-mono">{{ r.rateDate }}</td>
              <td class="mi-mono">{{ r.fromCode }}/{{ r.toCode }}</td>
              <td class="text-end mi-mono">{{ r.rate ?? '—' }}</td>
              <td>
                <v-chip size="x-small" :color="r.success ? 'success' : 'error'" variant="tonal">
                  {{ r.documentNumber ? `${r.documentNumber}: ` : '' }}{{ r.message }}
                </v-chip>
              </td>
            </tr>
          </tbody>
        </v-table>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="importing" @click="importOpen = false">Close</v-btn>
        <v-btn color="success" variant="flat" prepend-icon="mdi-upload" :loading="importing" @click="runImport">
          Upload & Import
        </v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected rate(s)` : `${promptTarget?.documentNumber} (${promptTarget?.fromCurrencyCode}/${promptTarget?.toCurrencyCode})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
