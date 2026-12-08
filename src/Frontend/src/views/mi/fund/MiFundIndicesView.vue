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
import type { FundIndexWeightCheck, MiFundAgentLookups, MiFundIndex, MiFundIndexSetup } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<'indices' | 'setups'>('indices')
const loading = ref(false)
const saving = ref(false)
const lookups = ref<MiFundAgentLookups | null>(null)
const indexItems = ref<MiFundIndex[]>([])
const setupItems = ref<MiFundIndexSetup[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingIndex = ref<MiFundIndex | null>(null)
const editingSetup = ref<MiFundIndexSetup | null>(null)
const idxForm = ref({ fundId: '', indexId: '', isPrimary: true, remarks: '' })
const setupForm = ref({
  effectiveDate: new Date().toISOString().slice(0, 10), fundId: '', indexId: '',
  weightPercent: 100, taxPercent: 0, additionalPercent: 0, remarks: '',
})

const weightDialogOpen = ref(false)
const weightDate = ref('2026-01-01')
const weightRows = ref<FundIndexWeightCheck[]>([])
const weightLoading = ref(false)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTargetId = ref<string | null>(null)
const promptTargetLabel = ref('')
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const endpointBase = computed(() => (activeTab.value === 'indices' ? '/mi/fund/indices' : '/mi/fund/indices/setups'))
const isReadOnly = computed(() => {
  const cur = activeTab.value === 'indices' ? editingIndex.value : editingSetup.value
  return !!cur && cur.approvalStatus !== 'Draft'
})

const indexHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Fund', key: 'fundCode', width: '230px' },
  { title: 'Benchmark Index', key: 'indexCode', width: '230px' },
  { title: 'Primary', key: 'isPrimary', width: '110px' },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const setupHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Effective Date', key: 'effectiveDate', width: '130px' },
  { title: 'Fund', key: 'fundCode', width: '210px' },
  { title: 'Index', key: 'indexCode', width: '190px' },
  { title: 'Weight %', key: 'weightPercent', align: 'end' as const, width: '115px' },
  { title: 'Tax / Add %', key: 'taxAdd', align: 'end' as const, width: '125px' },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiFundAgentLookups>>('/mi/fund/lookups')
    lookups.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    if (activeTab.value === 'indices') {
      const { data } = await api.get<ApiResponse<MiListResult<MiFundIndex>>>('/mi/fund/indices', { params })
      indexItems.value = data.data.page.items
      totalCount.value = data.data.page.totalCount
      counts.value = data.data.counts
      stepCount.value = data.data.approvalStepCount || 1
    } else {
      const { data } = await api.get<ApiResponse<MiListResult<MiFundIndexSetup>>>('/mi/fund/indices/setups', { params })
      setupItems.value = data.data.page.items
      totalCount.value = data.data.page.totalCount
      counts.value = data.data.counts
      stepCount.value = data.data.approvalStepCount || 1
    }
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load benchmark data', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingIndex.value = null
  editingSetup.value = null
  const firstFund = lookups.value?.funds?.[0]?.id ?? ''
  const firstIdx = lookups.value?.indices?.[0]?.id ?? ''
  if (activeTab.value === 'indices') idxForm.value = { fundId: firstFund, indexId: firstIdx, isPrimary: true, remarks: '' }
  else setupForm.value = { effectiveDate: new Date().toISOString().slice(0, 10), fundId: firstFund, indexId: firstIdx, weightPercent: 100, taxPercent: 0, additionalPercent: 0, remarks: '' }
  dialogOpen.value = true
}

const openEditIndex = (item: MiFundIndex) => {
  editingIndex.value = item
  editingSetup.value = null
  idxForm.value = { fundId: item.fundId, indexId: item.indexId, isPrimary: item.isPrimary, remarks: item.remarks ?? '' }
  dialogOpen.value = true
}

const openEditSetup = (item: MiFundIndexSetup) => {
  editingSetup.value = item
  editingIndex.value = null
  setupForm.value = {
    effectiveDate: item.effectiveDate, fundId: item.fundId, indexId: item.indexId,
    weightPercent: item.weightPercent, taxPercent: item.taxPercent, additionalPercent: item.additionalPercent, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    if (activeTab.value === 'indices') {
      const payload = { ...idxForm.value, remarks: idxForm.value.remarks || null, submitImmediately }
      if (editingIndex.value) {
        await api.put(`/mi/fund/indices/${editingIndex.value.id}`, payload)
        if (submitImmediately) await api.post(`/mi/fund/indices/${editingIndex.value.id}/submit`, { remarks: null })
      } else await api.post('/mi/fund/indices', payload)
    } else {
      const payload = { ...setupForm.value, remarks: setupForm.value.remarks || null, submitImmediately }
      if (editingSetup.value) {
        await api.put(`/mi/fund/indices/setups/${editingSetup.value.id}`, payload)
        if (submitImmediately) await api.post(`/mi/fund/indices/setups/${editingSetup.value.id}/submit`, { remarks: null })
      } else await api.post('/mi/fund/indices/setups', payload)
    }
    snackbar.notify(submitImmediately ? 'Saved & submitted.' : 'Saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const openWeightCheck = async () => {
  weightDialogOpen.value = true
  await runWeightCheck()
}

const runWeightCheck = async () => {
  weightLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<FundIndexWeightCheck[]>>('/mi/fund/indices/setups/check-weights', { params: { effectiveDate: weightDate.value } })
    weightRows.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Weight check failed', 'error')
  } finally {
    weightLoading.value = false
  }
}

const deleteDraft = async (id: string, docNo: string) => {
  if (!confirm(`Delete draft ${docNo}?`)) return
  try {
    await api.delete(`${endpointBase.value}/${id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflow = (id: string, label: string, action: WorkflowPromptAction) => {
  promptIsBulk.value = false
  promptTargetId.value = id
  promptTargetLabel.value = label
  promptAction.value = action
  promptOpen.value = true
}

const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true
  promptTargetId.value = null
  promptTargetLabel.value = `${selectedIds.value.length} selected item(s)`
  promptAction.value = action
  promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>(`${endpointBase.value}/bulk`, {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTargetId.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`${endpointBase.value}/${promptTargetId.value}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Action ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeTab, activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Fund Index & Benchmark"
      subtitle="Primary benchmark assignment per Fund and composite weighted index breakdown (verify total weight = 100%)"
      icon="mdi-chart-bell-curve-cumulative"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.FundAgent.Create')"
      :can-submit="auth.hasPermission('MI.FundAgent.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.FundAgent.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #extra-actions>
        <v-btn variant="tonal" color="info" prepend-icon="mdi-scale-balance" size="small" @click="openWeightCheck">
          Check Weight = 100%
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card mb-3">
      <v-tabs v-model="activeTab" color="primary">
        <v-tab value="indices" prepend-icon="mdi-star-outline">Fund Index Assignment</v-tab>
        <v-tab value="setups" prepend-icon="mdi-percent-box-outline">Composite Benchmark Weights</v-tab>
      </v-tabs>
    </v-card>

    <v-card v-if="activeTab === 'indices'" class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="indexHeaders" :items="indexItems" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.fundCode="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.fundCode }}</span> <span class="text-caption">{{ item.fundName }}</span></template>
        <template #item.indexCode="{ item }"><span class="mi-mono font-weight-semibold">{{ item.indexCode }}</span> <span class="text-caption">{{ item.indexName }}</span></template>
        <template #item.isPrimary="{ item }"><v-chip size="x-small" :color="item.isPrimary ? 'success' : 'secondary'" variant="tonal">{{ item.isPrimary ? 'Primary' : 'Secondary' }}</v-chip></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEditIndex(item)" @delete="deleteDraft(item.id, item.documentNumber)"
            @workflow="openWorkflow(item.id, `${item.fundCode} / ${item.indexCode}`, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <v-card v-else class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="setupHeaders" :items="setupItems" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.effectiveDate="{ item }"><span class="mi-mono">{{ item.effectiveDate }}</span></template>
        <template #item.fundCode="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.fundCode }}</span></template>
        <template #item.indexCode="{ item }"><span class="mi-mono font-weight-semibold">{{ item.indexCode }}</span> <span class="text-caption">{{ item.indexName }}</span></template>
        <template #item.weightPercent="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.weightPercent }}%</span></template>
        <template #item.taxAdd="{ item }"><span class="mi-mono text-caption">{{ item.taxPercent }}% / +{{ item.additionalPercent }}%</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEditSetup(item)" @delete="deleteDraft(item.id, item.documentNumber)"
            @workflow="openWorkflow(item.id, `${item.fundCode} / ${item.indexCode}`, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="activeTab === 'indices' ? (editingIndex ? 'Edit Fund Index' : 'Assign Fund Index') : (editingSetup ? 'Edit Composite Weight' : 'New Composite Benchmark Weight')"
      icon="mdi-chart-bell-curve-cumulative"
      max-width="700"
      :document-number="activeTab === 'indices' ? editingIndex?.documentNumber : editingSetup?.documentNumber"
      :status="activeTab === 'indices' ? editingIndex?.approvalStatus : editingSetup?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row v-if="activeTab === 'indices'" dense>
        <v-col cols="12" sm="6"><v-autocomplete v-model="idxForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="idxForm.indexId" :items="lookups?.indices ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Benchmark Index *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-switch v-model="idxForm.isPrimary" label="Primary Benchmark (automatically unsets other primary indices for this Fund)" color="success" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="idxForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <v-row v-else dense>
        <v-col cols="12" sm="4"><v-text-field v-model="setupForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="setupForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="setupForm.indexId" :items="lookups?.indices ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Index Component *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="setupForm.weightPercent" type="number" step="0.01" label="Weight % *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="setupForm.taxPercent" type="number" step="0.01" label="Tax %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="setupForm.additionalPercent" type="number" step="0.01" label="Add %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="setupForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <v-dialog v-model="weightDialogOpen" max-width="720">
      <v-card class="materio-card pa-4">
        <div class="d-flex justify-space-between align-center mb-3">
          <div>
            <div class="text-h6">Composite Benchmark Weight Check</div>
            <div class="text-caption text-medium-emphasis">Verifies Approved benchmark component weights sum to 100% per Fund</div>
          </div>
          <div class="d-flex align-center ga-2">
            <v-text-field v-model="weightDate" type="date" density="compact" variant="outlined" hide-details style="width: 170px" />
            <v-btn color="primary" size="small" :loading="weightLoading" @click="runWeightCheck">Check</v-btn>
          </div>
        </div>
        <v-table density="compact">
          <thead><tr><th>Fund</th><th>Name</th><th class="text-end">Components</th><th class="text-end">Total Weight</th><th class="text-center">Status</th></tr></thead>
          <tbody>
            <tr v-for="w in weightRows" :key="w.fundId">
              <td class="mi-mono font-weight-bold">{{ w.fundCode }}</td>
              <td>{{ w.fundName }}</td>
              <td class="text-end mi-mono">{{ w.indexCount }}</td>
              <td class="text-end mi-mono font-weight-bold">{{ w.totalWeightPercent }}%</td>
              <td class="text-center">
                <v-chip size="x-small" :color="w.isBalanced ? 'success' : 'warning'" variant="tonal">
                  {{ w.isBalanced ? '100% OK' : 'Unbalanced' }}
                </v-chip>
              </td>
            </tr>
          </tbody>
        </v-table>
        <div class="d-flex justify-end mt-3"><v-btn variant="tonal" @click="weightDialogOpen = false">Close</v-btn></div>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptTargetLabel" :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
