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
import type { MiCutOffDateAperdDsc, MiFundAgentLookups, MiSwitchingFund } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<'switching' | 'cutoffs'>('switching')
const loading = ref(false)
const saving = ref(false)
const lookups = ref<MiFundAgentLookups | null>(null)
const switchItems = ref<MiSwitchingFund[]>([])
const cutoffItems = ref<MiCutOffDateAperdDsc[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingSwitch = ref<MiSwitchingFund | null>(null)
const editingCutoff = ref<MiCutOffDateAperdDsc | null>(null)
const swForm = ref({ fundFromId: '', fundToId: '', switchType: 'APERD', remarks: '' })
const cutForm = ref({ cutoffDate: new Date().toISOString().slice(0, 10), agentId: '', fundId: '', remarks: '' })

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTargetId = ref<string | null>(null)
const promptTargetLabel = ref('')
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const endpointBase = computed(() =>
  activeTab.value === 'switching' ? '/mi/fund/switching-cutoff/switching' : '/mi/fund/switching-cutoff/cutoffs',
)
const isReadOnly = computed(() => {
  const cur = activeTab.value === 'switching' ? editingSwitch.value : editingCutoff.value
  return !!cur && cur.approvalStatus !== 'Draft'
})
const sameFundError = computed(() =>
  activeTab.value === 'switching' && swForm.value.fundFromId && swForm.value.fundFromId === swForm.value.fundToId
    ? 'Fund From and Fund To cannot be the same Fund.'
    : '',
)

const switchHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Fund From', key: 'fundFromCode', width: '220px' },
  { title: 'Fund To', key: 'fundToCode', width: '220px' },
  { title: 'Channel', key: 'switchType', width: '120px' },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const cutoffHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Cut-Off Date', key: 'cutoffDate', width: '135px' },
  { title: 'Selling Agent (APERD)', key: 'agentCode', width: '230px' },
  { title: 'Fund', key: 'fundCode', width: '220px' },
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
    if (activeTab.value === 'switching') {
      const { data } = await api.get<ApiResponse<MiListResult<MiSwitchingFund>>>(endpointBase.value, { params })
      switchItems.value = data.data.page.items
      totalCount.value = data.data.page.totalCount
      counts.value = data.data.counts
      stepCount.value = data.data.approvalStepCount || 1
    } else {
      const { data } = await api.get<ApiResponse<MiListResult<MiCutOffDateAperdDsc>>>(endpointBase.value, { params })
      cutoffItems.value = data.data.page.items
      totalCount.value = data.data.page.totalCount
      counts.value = data.data.counts
      stepCount.value = data.data.approvalStepCount || 1
    }
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load data', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingSwitch.value = null
  editingCutoff.value = null
  const f1 = lookups.value?.funds?.[0]?.id ?? ''
  const f2 = lookups.value?.funds?.[1]?.id ?? ''
  const a1 = lookups.value?.agents?.[0]?.id ?? ''
  if (activeTab.value === 'switching') swForm.value = { fundFromId: f1, fundToId: f2, switchType: 'APERD', remarks: '' }
  else cutForm.value = { cutoffDate: new Date().toISOString().slice(0, 10), agentId: a1, fundId: f1, remarks: '' }
  dialogOpen.value = true
}

const openEditSwitch = (item: MiSwitchingFund) => {
  editingSwitch.value = item
  editingCutoff.value = null
  swForm.value = { fundFromId: item.fundFromId, fundToId: item.fundToId, switchType: item.switchType, remarks: item.remarks ?? '' }
  dialogOpen.value = true
}

const openEditCutoff = (item: MiCutOffDateAperdDsc) => {
  editingCutoff.value = item
  editingSwitch.value = null
  cutForm.value = { cutoffDate: item.cutoffDate, agentId: item.agentId, fundId: item.fundId, remarks: item.remarks ?? '' }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (sameFundError.value) return
  saving.value = true
  try {
    if (activeTab.value === 'switching') {
      const payload = { ...swForm.value, remarks: swForm.value.remarks || null, submitImmediately }
      if (editingSwitch.value) {
        await api.put(`${endpointBase.value}/${editingSwitch.value.id}`, payload)
        if (submitImmediately) await api.post(`${endpointBase.value}/${editingSwitch.value.id}/submit`, { remarks: null })
      } else await api.post(endpointBase.value, payload)
    } else {
      const payload = { ...cutForm.value, remarks: cutForm.value.remarks || null, submitImmediately }
      if (editingCutoff.value) {
        await api.put(`${endpointBase.value}/${editingCutoff.value.id}`, payload)
        if (submitImmediately) await api.post(`${endpointBase.value}/${editingCutoff.value.id}/submit`, { remarks: null })
      } else await api.post(endpointBase.value, payload)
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
  promptIsBulk.value = false; promptTargetId.value = id; promptTargetLabel.value = label; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTargetId.value = null; promptTargetLabel.value = `${selectedIds.value.length} selected item(s)`; promptAction.value = action; promptOpen.value = true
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
      title="Switching & APERD Cut-Off"
      subtitle="Inter-Fund switching eligibility matrix (rejects self-switching) and APERD/DSC special cut-off date schedule"
      icon="mdi-swap-horizontal-bold"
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
    />

    <v-card class="materio-card mb-3">
      <v-tabs v-model="activeTab" color="primary">
        <v-tab value="switching" prepend-icon="mdi-swap-horizontal">Fund Switching Matrix</v-tab>
        <v-tab value="cutoffs" prepend-icon="mdi-calendar-clock-outline">APERD / DSC Cut-Off Date</v-tab>
      </v-tabs>
    </v-card>

    <v-card v-if="activeTab === 'switching'" class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="switchHeaders" :items="switchItems" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.fundFromCode="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.fundFromCode }}</span> <span class="text-caption">{{ item.fundFromName }}</span></template>
        <template #item.fundToCode="{ item }"><v-icon size="small" class="mr-1">mdi-arrow-right</v-icon><span class="mi-mono font-weight-bold text-success">{{ item.fundToCode }}</span> <span class="text-caption">{{ item.fundToName }}</span></template>
        <template #item.switchType="{ item }"><v-chip size="x-small" color="info" variant="tonal">{{ item.switchType }}</v-chip></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEditSwitch(item)" @delete="deleteDraft(item.id, item.documentNumber)"
            @workflow="openWorkflow(item.id, `${item.fundFromCode} -> ${item.fundToCode}`, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <v-card v-else class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="cutoffHeaders" :items="cutoffItems" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.cutoffDate="{ item }"><span class="mi-mono font-weight-bold">{{ item.cutoffDate }}</span></template>
        <template #item.agentCode="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.agentCode }}</span> <span class="text-caption">{{ item.agentName }}</span></template>
        <template #item.fundCode="{ item }"><span class="mi-mono font-weight-semibold">{{ item.fundCode }}</span> <span class="text-caption">{{ item.fundName }}</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEditCutoff(item)" @delete="deleteDraft(item.id, item.documentNumber)"
            @workflow="openWorkflow(item.id, `${item.cutoffDate} ${item.agentCode}`, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="activeTab === 'switching' ? (editingSwitch ? 'Edit Switching Pair' : 'New Switching Pair') : (editingCutoff ? 'Edit APERD Cut-Off' : 'New APERD Cut-Off Date')"
      icon="mdi-swap-horizontal-bold" max-width="700"
      :document-number="activeTab === 'switching' ? editingSwitch?.documentNumber : editingCutoff?.documentNumber"
      :status="activeTab === 'switching' ? editingSwitch?.approvalStatus : editingCutoff?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row v-if="activeTab === 'switching'" dense>
        <v-col cols="12" sm="6"><v-autocomplete v-model="swForm.fundFromId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund From *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="swForm.fundToId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund To *" :error-messages="sameFundError" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="swForm.switchType" :items="['APERD','DIRECT','ONLINE']" label="Switch Channel *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="swForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <v-row v-else dense>
        <v-col cols="12" sm="4"><v-text-field v-model="cutForm.cutoffDate" type="date" label="Cut-Off Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="cutForm.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Selling Agent *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-autocomplete v-model="cutForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="cutForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!!sameFundError" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!!sameFundError" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptTargetLabel" :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
