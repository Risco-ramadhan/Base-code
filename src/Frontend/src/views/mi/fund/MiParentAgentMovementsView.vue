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
import type { MiFundAgentLookups, MiParentAgentMovement } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiParentAgentMovement[]>([])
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
const editingItem = ref<MiParentAgentMovement | null>(null)
const form = ref({
  movementDate: new Date().toISOString().slice(0, 10),
  agentId: '',
  newParentAgentId: '',
  memo: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiParentAgentMovement | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const sameAgentError = computed(() =>
  form.value.agentId && form.value.agentId === form.value.newParentAgentId
    ? 'An Agent cannot be moved under itself.'
    : '',
)
const formValid = computed(() => !!form.value.movementDate && !!form.value.agentId && !!form.value.newParentAgentId && !sameAgentError.value)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Effective Date', key: 'movementDate', width: '125px' },
  { title: 'Agent Moved', key: 'agentCode', width: '215px' },
  { title: 'Old Parent -> New Parent', key: 'transition', width: '260px' },
  { title: 'Applied', key: 'isApplied', width: '110px' },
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
    const { data } = await api.get<ApiResponse<MiListResult<MiParentAgentMovement>>>('/mi/fund/agent-movements', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Parent Agent Movements', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    movementDate: new Date().toISOString().slice(0, 10),
    agentId: lookups.value?.agents?.[1]?.id ?? '',
    newParentAgentId: lookups.value?.agents?.[0]?.id ?? '',
    memo: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiParentAgentMovement) => {
  editingItem.value = item
  form.value = {
    movementDate: item.movementDate,
    agentId: item.agentId,
    newParentAgentId: item.newParentAgentId,
    memo: item.memo ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, memo: form.value.memo || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/fund/agent-movements/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/fund/agent-movements/${editingItem.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/fund/agent-movements', payload)
    snackbar.notify(submitImmediately ? 'Movement created & submitted.' : 'Movement saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiParentAgentMovement) => {
  if (!confirm(`Delete draft movement ${item.documentNumber}?`)) return
  try {
    await api.delete(`/mi/fund/agent-movements/${item.id}`)
    snackbar.notify('Draft movement deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiParentAgentMovement, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/fund/agent-movements/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/fund/agent-movements/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(ep === 'approve' ? 'Movement approved and agent hierarchy updated!' : `Movement ${ep} completed.`)
    }
    promptOpen.value = false
    await Promise.all([fetchLookups(), fetchList()])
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
      title="Parent Agent Movement"
      subtitle="Transfer a Selling Agent under a new Parent Agent with cycle prevention — approving automatically updates hierarchy & depth"
      icon="mdi-family-tree"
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
        <template #item.movementDate="{ item }"><span class="mi-mono">{{ item.movementDate }}</span></template>
        <template #item.agentCode="{ item }">
          <div><span class="mi-mono font-weight-bold text-primary">{{ item.agentCode }}</span><div class="text-caption text-truncate" style="max-width: 195px">{{ item.agentName }}</div></div>
        </template>
        <template #item.transition="{ item }">
          <div class="d-flex align-center ga-1 flex-wrap mi-mono text-caption">
            <v-chip size="x-small" variant="outlined">{{ item.oldParentAgentCode || 'ROOT' }}</v-chip>
            <v-icon size="x-small">mdi-arrow-right-bold</v-icon>
            <v-chip size="x-small" color="success" variant="tonal">{{ item.newParentAgentCode }}</v-chip>
          </div>
        </template>
        <template #item.isApplied="{ item }">
          <v-chip size="x-small" :color="item.isApplied ? 'success' : 'secondary'" variant="tonal">
            {{ item.isApplied ? 'Applied' : 'Pending' }}
          </v-chip>
        </template>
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
      :title="editingItem ? `Movement — ${editingItem.documentNumber}` : 'New Parent Agent Movement'"
      subtitle="Upon final approval (inline, bulk, or via Approval Center), the Agent's parent and subtree depths are atomically updated"
      icon="mdi-family-tree" max-width="700"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="4"><v-text-field v-model="form.movementDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="form.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Agent to Move *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-autocomplete v-model="form.newParentAgentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="New Parent Agent *" :error-messages="sameAgentError" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="form.memo" label="Movement Justification / Memo" rows="2" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected movement(s)` : `${promptTarget?.agentCode} -> ${promptTarget?.newParentAgentCode}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
