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
  GenerateWorkingDaysResult,
  MiBulkActionResult,
  MiListResult,
  MiLookupOption,
  MiMarketHoliday,
  MiStatusCounts,
  WorkingDayCalendar,
} from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiMarketHoliday[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterMarketId = ref<string | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])
const marketOptions = ref<MiLookupOption[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiMarketHoliday | null>(null)
const form = ref({
  holidayDate: new Date().toISOString().slice(0, 10),
  marketId: null as string | null,
  description: '',
  isTradingHoliday: true,
  isSettlementHoliday: true,
})

// Generate Working Days dialog
const genOpen = ref(false)
const generating = ref(false)
const genForm = ref({
  marketId: null as string | null,
  fromDate: `${new Date().getFullYear()}-01-01`,
  toDate: `${new Date().getFullYear()}-12-31`,
})
const genResult = ref<GenerateWorkingDaysResult | null>(null)
const workingDayPreview = ref<WorkingDayCalendar[]>([])

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiMarketHoliday | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.holidayDate && !!form.value.marketId && !!form.value.description.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Holiday Date', key: 'holidayDate', width: '130px' },
  { title: 'Market', key: 'marketCode', width: '120px' },
  { title: 'Description', key: 'description' },
  { title: 'Impact', key: 'impact', width: '165px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadMarkets = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiLookupOption[]>>('/mi/core/markets/lookup')
    marketOptions.value = data.data
    if (!genForm.value.marketId && marketOptions.value.length > 0) {
      genForm.value.marketId = marketOptions.value.find((m) => m.code === 'IDX')?.id ?? marketOptions.value[0].id
    }
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterMarketId.value) params.marketId = filterMarketId.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiMarketHoliday>>>('/mi/core/market-holidays', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load market holidays', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  const idx = marketOptions.value.find((m) => m.code === 'IDX')
  form.value = {
    holidayDate: new Date().toISOString().slice(0, 10),
    marketId: filterMarketId.value ?? idx?.id ?? null,
    description: '',
    isTradingHoliday: true,
    isSettlementHoliday: true,
  }
  dialogOpen.value = true
}

const openEdit = (item: MiMarketHoliday) => {
  editingItem.value = item
  form.value = {
    holidayDate: item.holidayDate,
    marketId: item.marketId,
    description: item.description,
    isTradingHoliday: item.isTradingHoliday,
    isSettlementHoliday: item.isSettlementHoliday,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/core/market-holidays/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/market-holidays/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Market Holiday updated & submitted!' : 'Draft Holiday updated.')
    } else {
      await api.post('/mi/core/market-holidays', payload)
      snackbar.notify(submitImmediately ? 'Market Holiday created & submitted!' : 'Market Holiday saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiMarketHoliday) => {
  if (!confirm(`Delete draft holiday ${item.holidayDate} (${item.marketCode})?`)) return
  try {
    await api.delete(`/mi/core/market-holidays/${item.id}`)
    snackbar.notify('Draft Market Holiday deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const runGenerateWorkingDays = async () => {
  if (!genForm.value.marketId) return
  generating.value = true
  try {
    const { data } = await api.post<ApiResponse<GenerateWorkingDaysResult>>('/mi/core/market-holidays/generate-working-days', genForm.value)
    genResult.value = data.data
    snackbar.notify(`Generated ${data.data.totalDaysGenerated} working calendar days for ${data.data.marketCode}.`)

    // Load first 15 days preview
    const previewTo = new Date(genForm.value.fromDate)
    previewTo.setDate(previewTo.getDate() + 14)
    const previewRes = await api.get<ApiResponse<WorkingDayCalendar[]>>('/mi/core/market-holidays/working-days', {
      params: {
        marketId: genForm.value.marketId,
        fromDate: genForm.value.fromDate,
        toDate: previewTo.toISOString().slice(0, 10),
      },
    })
    workingDayPreview.value = previewRes.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to generate working days', 'error')
  } finally {
    generating.value = false
  }
}

const openWorkflowPrompt = (item: MiMarketHoliday, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/market-holidays/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/market-holidays/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Market Holiday ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterMarketId, search], () => {
  page.value = 1
  fetchList()
})

onMounted(() => {
  loadMarkets()
  fetchList()
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Market Holiday"
      subtitle="Exchange & settlement holidays with T+1..T+3 / T-1..T-3 Working Day Calendar generator"
      icon="mdi-calendar-remove-outline"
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
          color="info"
          variant="tonal"
          prepend-icon="mdi-calendar-sync-outline"
          @click="genOpen = true"
        >
          Generate Working Days
        </v-btn>
      </template>

      <template #filters>
        <v-select
          v-model="filterMarketId"
          :items="marketOptions"
          :item-title="(m) => `${m.code} — ${m.name}`"
          item-value="id"
          placeholder="All Markets"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          style="min-width: 195px"
        />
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
        <template #item.holidayDate="{ item }">
          <span class="mi-mono font-weight-semibold">{{ item.holidayDate }}</span>
        </template>
        <template #item.marketCode="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal" class="mi-mono font-weight-bold">{{ item.marketCode }}</v-chip>
        </template>
        <template #item.impact="{ item }">
          <div class="d-flex ga-1">
            <v-chip v-if="item.isTradingHoliday" size="x-small" color="error" variant="tonal">Trading</v-chip>
            <v-chip v-if="item.isSettlementHoliday" size="x-small" color="warning" variant="tonal">Settlement</v-chip>
          </div>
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

    <!-- Upsert Holiday Modal -->
    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Market Holiday — ${editingItem.holidayDate}` : 'New Market Holiday'"
      subtitle="Only Approved holidays affect Working Day Calendar generation and T+N settlement dates"
      icon="mdi-calendar-remove-outline"
      max-width="600"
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
        <v-col cols="12" sm="5">
          <v-text-field v-model="form.holidayDate" type="date" label="Holiday Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="7">
          <v-select
            v-model="form.marketId"
            :items="marketOptions"
            :item-title="(m) => `${m.code} — ${m.name}`"
            item-value="id"
            label="Market *"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12">
          <v-text-field v-model="form.description" label="Holiday Description *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-switch v-model="form.isTradingHoliday" color="error" label="Trading Holiday" hide-details :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-switch v-model="form.isSettlementHoliday" color="warning" label="Settlement Holiday" hide-details :disabled="isReadOnly" />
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

    <!-- Generate Working Days Modal -->
    <MiModalShell
      v-model="genOpen"
      title="Generate Working Day Calendar"
      subtitle="Computes DT1..DT3 (T+1..T+3) and DTM1..DTM3 (T-1..T-3) skipping weekends & Approved market holidays"
      icon="mdi-calendar-sync-outline"
      max-width="780"
      :loading="generating"
    >
      <v-row dense class="mb-3">
        <v-col cols="12" sm="4">
          <v-select
            v-model="genForm.marketId"
            :items="marketOptions"
            :item-title="(m) => `${m.code} — ${m.name}`"
            item-value="id"
            label="Market *"
            variant="outlined"
            density="comfortable"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="genForm.fromDate" type="date" label="From Date *" variant="outlined" density="comfortable" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="genForm.toDate" type="date" label="To Date *" variant="outlined" density="comfortable" />
        </v-col>
      </v-row>

      <v-alert v-if="genResult" type="success" variant="tonal" density="compact" class="mb-4">
        Generated <strong>{{ genResult.totalDaysGenerated }}</strong> days for <strong>{{ genResult.marketCode }}</strong>
        ({{ genResult.holidayCount }} holidays, {{ genResult.weekendCount }} weekend days).
      </v-alert>

      <div v-if="workingDayPreview.length > 0" class="mi-section-box">
        <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">
          Sample Generated Calendar (First 15 Days)
        </div>
        <v-table density="compact">
          <thead>
            <tr>
              <th>Date</th>
              <th>Type</th>
              <th>T+1 (DT1)</th>
              <th>T+2 (DT2)</th>
              <th>T+3 (DT3)</th>
              <th>T-1 (DTM1)</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="w in workingDayPreview" :key="w.calendarDate">
              <td class="mi-mono font-weight-semibold">{{ w.calendarDate }}</td>
              <td>
                <v-chip v-if="w.isHoliday" size="x-small" color="error" variant="tonal">Holiday</v-chip>
                <v-chip v-else-if="w.isWeekend" size="x-small" color="warning" variant="tonal">Weekend</v-chip>
                <v-chip v-else size="x-small" color="success" variant="tonal">Working</v-chip>
              </td>
              <td class="mi-mono">{{ w.dT1 }}</td>
              <td class="mi-mono">{{ w.dT2 }}</td>
              <td class="mi-mono">{{ w.dT3 }}</td>
              <td class="mi-mono">{{ w.dtM1 }}</td>
            </tr>
          </tbody>
        </v-table>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="generating" @click="genOpen = false">Close</v-btn>
        <v-btn color="info" variant="flat" prepend-icon="mdi-calendar-sync-outline" :loading="generating" :disabled="!genForm.marketId" @click="runGenerateWorkingDays">
          Generate Calendar
        </v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected holiday(s)` : `${promptTarget?.documentNumber} (${promptTarget?.holidayDate})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
