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
import type { MiAgentFeeSetup, MiFundAgentLookups } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiAgentFeeSetup[]>([])
const lookups = ref<MiFundAgentLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiAgentFeeSetup | null>(null)
const form = ref({
  effectiveDate: new Date().toISOString().slice(0, 10), fundId: '', agentId: '',
  typeTrx: 'SHARING_FEE', feeType: 'Tiering', dateAmortize: null as string | null,
  rangeFrom: 0, rangeTo: 100000000000 as number | null, miFeePercent: 0.5, miFeeAmount: 0,
  ojkFee: 0, pksNumber: '', minimumDays: 0, remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiAgentFeeSetup | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const isAmortization = computed(() => form.value.feeType.toLowerCase() === 'amortization')
const isFlatAmount = computed(() => form.value.feeType.toLowerCase() === 'flatamount')
const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Effective', key: 'effectiveDate', width: '115px' },
  { title: 'Agent / Fund', key: 'agentCode', width: '220px' },
  { title: 'Trx / Fee Mode', key: 'typeTrx', width: '170px' },
  { title: 'Range & Rate', key: 'rate', align: 'end' as const, width: '195px' },
  { title: 'PKS Ref', key: 'pksNumber', width: '140px' },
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
    const { data } = await api.get<ApiResponse<MiListResult<MiAgentFeeSetup>>>('/mi/fund/agent-fees', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Agent Fee Setups', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    effectiveDate: new Date().toISOString().slice(0, 10),
    fundId: lookups.value?.funds?.[0]?.id ?? '',
    agentId: lookups.value?.agents?.[0]?.id ?? '',
    typeTrx: 'SHARING_FEE', feeType: 'Tiering', dateAmortize: null,
    rangeFrom: 0, rangeTo: 100000000000, miFeePercent: 0.5, miFeeAmount: 0,
    ojkFee: 0, pksNumber: '', minimumDays: 0, remarks: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiAgentFeeSetup) => {
  editingItem.value = item
  form.value = {
    effectiveDate: item.effectiveDate, fundId: item.fundId, agentId: item.agentId,
    typeTrx: item.typeTrx, feeType: item.feeType, dateAmortize: item.dateAmortize ?? null,
    rangeFrom: item.rangeFrom, rangeTo: item.rangeTo ?? null, miFeePercent: item.miFeePercent,
    miFeeAmount: item.miFeeAmount, ojkFee: item.ojkFee, pksNumber: item.pksNumber ?? '',
    minimumDays: item.minimumDays, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    const payload = { ...form.value, dateAmortize: form.value.dateAmortize || null, remarks: form.value.remarks || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/fund/agent-fees/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/fund/agent-fees/${editingItem.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/fund/agent-fees', payload)
    snackbar.notify(submitImmediately ? 'Saved & submitted.' : 'Saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiAgentFeeSetup) => {
  if (!confirm(`Delete draft Agent Fee ${item.documentNumber}?`)) return
  try {
    await api.delete(`/mi/fund/agent-fees/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiAgentFeeSetup, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/fund/agent-fees/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/fund/agent-fees/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Agent Fee Setup ${ep} completed.`)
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
      title="Agent Fee Setup"
      subtitle="APERD commission & sharing fee schedules per Fund with dynamic Tiering, Progressive, Flat & Amortization rules"
      icon="mdi-handshake-outline"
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

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="headers" :items="items" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.effectiveDate="{ item }"><span class="mi-mono">{{ item.effectiveDate }}</span></template>
        <template #item.agentCode="{ item }">
          <div>
            <span class="mi-mono font-weight-bold text-primary">{{ item.agentCode }}</span>
            <div class="text-caption text-medium-emphasis">Fund: <span class="mi-mono">{{ item.fundCode }}</span></div>
          </div>
        </template>
        <template #item.typeTrx="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip size="x-small" color="info" variant="tonal">{{ item.typeTrx }}</v-chip>
            <v-chip size="x-small" color="secondary" variant="outlined">{{ item.feeType }}</v-chip>
          </div>
        </template>
        <template #item.rate="{ item }">
          <div class="mi-mono text-caption">
            <strong v-if="item.feeType === 'FlatAmount'">{{ item.miFeeAmount.toLocaleString() }}</strong>
            <strong v-else>{{ item.miFeePercent }}%</strong>
            <div class="text-medium-emphasis">{{ item.rangeFrom.toLocaleString() }} – {{ item.rangeTo?.toLocaleString() ?? '∞' }}</div>
          </div>
        </template>
        <template #item.pksNumber="{ item }"><span class="mi-mono text-caption">{{ item.pksNumber || '—' }}</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEdit(item)" @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Agent Fee — ${editingItem.agentCode}` : 'New Agent Fee Setup'"
      icon="mdi-handshake-outline" max-width="820"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="4"><v-text-field v-model="form.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-autocomplete v-model="form.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Selling Agent *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-autocomplete v-model="form.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.typeTrx" :items="mv('AgentFeeTrxType')" item-title="label" item-value="code" label="Transaction Type *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.feeType" :items="mv('AgentFeeType')" item-title="label" item-value="code" label="Fee Method *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-if="isAmortization" v-model="form.dateAmortize" type="date" label="Amortization Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="form.rangeFrom" type="number" label="AUM / Volume From" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="form.rangeTo" type="number" label="AUM / Volume To" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-if="isFlatAmount" v-model.number="form.miFeeAmount" type="number" label="Flat Fee Amount *" variant="outlined" density="compact" :disabled="isReadOnly" />
          <v-text-field v-else v-model.number="form.miFeePercent" type="number" step="0.01" label="Sharing Fee (%) *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.pksNumber" label="PKS / Agreement No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="form.minimumDays" type="number" min="0" label="Minimum Holding Days" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model.number="form.ojkFee" type="number" step="0.0001" label="OJK Fee Offset (%)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected fee setup(s)` : `${promptTarget?.documentNumber} (${promptTarget?.agentCode})`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
