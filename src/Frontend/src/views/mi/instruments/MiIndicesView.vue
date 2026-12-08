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
import type { IndexWeightCheck, MiIndex, MiInstrumentIndex, MiInstrumentMarketLookups } from '@/types/miInstrumentMarket'

type TabKey = 'master' | 'constituents'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<TabKey>('master')
const loading = ref(false)
const saving = ref(false)
const items = ref<(MiIndex | MiInstrumentIndex)[]>([])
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
const editingItem = ref<any>(null)
const idxForm = ref({ code: '', name: '', provider: 'IDX', description: '' })
const constForm = ref({
  effectiveDate: new Date().toISOString().slice(0, 10),
  indexId: '', instrumentId: '', sharesForIndex: 0, lastPrice: 0, marketCap: 0, weightPercent: 0, remarks: '',
})

const weightDialogOpen = ref(false)
const weightDate = ref(new Date().toISOString().slice(0, 10))
const weightRows = ref<IndexWeightCheck[]>([])
const checkingWeights = ref(false)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<any>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const endpointBase = computed(() => activeTab.value === 'master' ? '/mi/instruments/indices' : '/mi/instruments/indices/constituents')
const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => activeTab.value === 'master'
  ? !!idxForm.value.code.trim() && !!idxForm.value.name.trim()
  : !!constForm.value.effectiveDate && !!constForm.value.indexId && !!constForm.value.instrumentId)

const masterHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Index Code', key: 'code', width: '130px' },
  { title: 'Index Name', key: 'name' },
  { title: 'Provider', key: 'provider', width: '130px' },
  { title: 'Constituents', key: 'constituentCount', align: 'center' as const, width: '115px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const constHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Effective Date', key: 'effectiveDate', width: '125px' },
  { title: 'Index', key: 'indexCode', width: '115px' },
  { title: 'Instrument', key: 'instrumentCode' },
  { title: 'Weight %', key: 'weightPercent', align: 'end' as const, width: '110px' },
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
    const { data } = await api.get<ApiResponse<MiListResult<any>>>(endpointBase.value, { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load data', 'error')
  } finally {
    loading.value = false
  }
}

const checkWeights = async () => {
  checkingWeights.value = true
  try {
    const { data } = await api.get<ApiResponse<IndexWeightCheck[]>>('/mi/instruments/indices/constituents/check-weights', { params: { effectiveDate: weightDate.value } })
    weightRows.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to check weights', 'error')
  } finally {
    checkingWeights.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  idxForm.value = { code: '', name: '', provider: 'IDX', description: '' }
  constForm.value = { effectiveDate: new Date().toISOString().slice(0, 10), indexId: '', instrumentId: '', sharesForIndex: 0, lastPrice: 0, marketCap: 0, weightPercent: 0, remarks: '' }
  dialogOpen.value = true
}

const openEdit = (item: any) => {
  editingItem.value = item
  if (activeTab.value === 'master') {
    idxForm.value = { code: item.code, name: item.name, provider: item.provider ?? '', description: item.description ?? '' }
  } else {
    constForm.value = {
      effectiveDate: item.effectiveDate, indexId: item.indexId, instrumentId: item.instrumentId,
      sharesForIndex: item.sharesForIndex, lastPrice: item.lastPrice, marketCap: item.marketCap,
      weightPercent: item.weightPercent, remarks: item.remarks ?? '',
    }
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = activeTab.value === 'master'
      ? { ...idxForm.value, provider: idxForm.value.provider || null, description: idxForm.value.description || null, submitImmediately }
      : { ...constForm.value, remarks: constForm.value.remarks || null, submitImmediately }

    if (editingItem.value) {
      await api.put(`${endpointBase.value}/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`${endpointBase.value}/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Updated & submitted!' : 'Draft updated.')
    } else {
      await api.post(endpointBase.value, payload)
      snackbar.notify(submitImmediately ? 'Created & submitted!' : 'Saved as Draft.')
    }
    dialogOpen.value = false
    await Promise.all([fetchList(), loadLookups()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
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
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>(`${endpointBase.value}/bulk`, {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`${endpointBase.value}/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
      snackbar.notify(`${promptAction.value} completed.`)
    }
    promptOpen.value = false
    await Promise.all([fetchList(), loadLookups()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeTab, activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(() => { loadLookups(); fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Index & Constituents"
      subtitle="Master market indices (IHSG, LQ45, INDOBEX) & daily constituent weights with 100% balance check"
      icon="mdi-chart-line-variant"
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
        <v-btn variant="tonal" color="info" prepend-icon="mdi-scale-balance" @click="weightDialogOpen = true; checkWeights()">
          Check Weight %
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="master" prepend-icon="mdi-chart-areaspline">Master Index</v-tab>
        <v-tab value="constituents" prepend-icon="mdi-chart-pie-outline">Instrument Index (Weights)</v-tab>
      </v-tabs>

      <v-data-table-server
        v-model="selectedIds"
        v-model:page="page"
        v-model:items-per-page="pageSize"
        :headers="activeTab === 'master' ? masterHeaders : constHeaders"
        :items="items"
        :items-length="totalCount"
        :loading="loading"
        item-value="id"
        show-select
        hover
        @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.code="{ item }"><span class="mi-mono font-weight-bold">{{ (item as MiIndex).code }}</span></template>
        <template #item.indexCode="{ item }"><v-chip size="x-small" color="primary" variant="tonal" class="mi-mono">{{ (item as MiInstrumentIndex).indexCode }}</v-chip></template>
        <template #item.instrumentCode="{ item }"><span class="mi-mono font-weight-bold">{{ (item as MiInstrumentIndex).instrumentCode }}</span> — {{ (item as MiInstrumentIndex).instrumentName }}</template>
        <template #item.weightPercent="{ item }"><span class="mi-mono font-weight-semibold">{{ Number((item as MiInstrumentIndex).weightPercent).toFixed(4) }}%</span></template>
        <template #item.constituentCount="{ item }"><v-chip size="x-small" color="primary" variant="tonal" class="mi-mono">{{ (item as MiIndex).constituentCount }}</v-chip></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.InstrumentMarket" @edit="openEdit(item)" @delete="deleteDraft(item)" @workflow="openWorkflowPrompt(item, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `${activeTab === 'master' ? 'Index' : 'Constituent'} — ${editingItem.documentNumber}` : (activeTab === 'master' ? 'New Master Index' : 'New Index Constituent')"
      subtitle="Market index & constituent weighting record"
      icon="mdi-chart-line-variant"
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
      <v-row v-if="activeTab === 'master'" dense>
        <v-col cols="12" sm="4"><v-text-field v-model="idxForm.code" label="Index Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="idxForm.name" label="Index Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="idxForm.provider" label="Index Provider (e.g. IDX, IBPA)" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="idxForm.description" label="Description" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>

      <v-row v-else dense>
        <v-col cols="12" sm="4"><v-text-field v-model="constForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="constForm.indexId" :items="lookups?.indices ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Index *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-autocomplete v-model="constForm.instrumentId" :items="lookups?.instruments ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Instrument *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="constForm.sharesForIndex" type="number" label="Shares for Index" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="constForm.lastPrice" type="number" label="Last Price" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="constForm.weightPercent" type="number" step="0.0001" label="Weight (%) *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="constForm.remarks" label="Remarks" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Check Weight % Modal -->
    <v-dialog v-model="weightDialogOpen" max-width="640">
      <v-card class="pa-5">
        <div class="d-flex justify-space-between align-center mb-4">
          <div>
            <div class="text-h6">Index Weight Balance Check</div>
            <div class="text-caption text-medium-emphasis">Checks Approved constituent weights per index against 100.00%</div>
          </div>
          <div class="d-flex align-center gap-2">
            <v-text-field v-model="weightDate" type="date" density="compact" variant="outlined" hide-details style="max-width: 165px" />
            <v-btn color="primary" size="small" :loading="checkingWeights" @click="checkWeights">Check</v-btn>
          </div>
        </div>
        <v-table density="compact">
          <thead><tr><th>Index</th><th class="text-center">Constituents</th><th class="text-end">Total Weight</th><th class="text-center">Status</th></tr></thead>
          <tbody>
            <tr v-for="w in weightRows" :key="w.indexId">
              <td><span class="mi-mono font-weight-bold">{{ w.indexCode }}</span> — {{ w.indexName }}</td>
              <td class="text-center mi-mono">{{ w.constituentCount }}</td>
              <td class="text-end mi-mono font-weight-semibold">{{ Number(w.totalWeightPercent).toFixed(4) }}%</td>
              <td class="text-center">
                <v-chip size="x-small" :color="w.isBalanced ? 'success' : 'warning'" variant="tonal">{{ w.isBalanced ? 'Balanced (100%)' : 'Unbalanced' }}</v-chip>
              </td>
            </tr>
          </tbody>
        </v-table>
        <div class="d-flex justify-end mt-4"><v-btn variant="tonal" @click="weightDialogOpen = false">Close</v-btn></div>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1" :target-label="promptIsBulk ? `${selectedIds.length} selected row(s)` : `${promptTarget?.documentNumber}`" :loading="promptLoading" @confirm="executeWorkflow" />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
