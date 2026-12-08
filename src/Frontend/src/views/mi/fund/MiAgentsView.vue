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
import type { AgentRestructureResult, MiAgent, MiFundAgentLookups } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const restructuring = ref(false)
const items = ref<MiAgent[]>([])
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
const editingItem = ref<MiAgent | null>(null)
const defaultForm = () => ({
  code: '', name: '', typeCode: 'APERD', businessType: 'BANK', mFeeMethod: 'NET', sharingFeeCalculation: 'DAILY',
  agentFeePercent: 0.5, email: '', phone: '', fax: '', address: '', npwpNo: '',
  bankAccountNo: '', bankInformation: '', beneficiaryName: '',
  parentAgentId: null as string | null, parentEffectiveDate: null as string | null,
  hierarchyLevel: 1, isGroup: false, departmentId: null as string | null,
  bitIsAgentBank: true, bitIsAgentCsr: false, bitAllowedFifo: true, enableTransaction: true,
  bitPpn: true, bitPph23: true, pph23Percent: 2.0, bitPph21: false, bitNotActive: false,
  joinDate: new Date().toISOString().slice(0, 10) as string | null,
  waperdNo: '', waperdExpiredDate: null as string | null, aajiNo: '', aajiExpiredDate: null as string | null, description: '',
})
const form = ref(defaultForm())

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiAgent | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())
const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Agent Code & Name', key: 'code', width: '240px' },
  { title: 'Type / Business', key: 'typeCode', width: '150px' },
  { title: 'Hierarchy / Parent', key: 'parentAgentCode', width: '195px' },
  { title: 'Tax & Fee %', key: 'taxFee', width: '165px' },
  { title: 'WAPERD / AAJI', key: 'license', width: '145px' },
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
    const { data } = await api.get<ApiResponse<MiListResult<MiAgent>>>('/mi/fund/agents', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Selling Agents', 'error')
  } finally {
    loading.value = false
  }
}

const runRestructure = async () => {
  restructuring.value = true
  try {
    const { data } = await api.post<ApiResponse<AgentRestructureResult>>('/mi/fund/agents/restructure')
    snackbar.notify(`Hierarchy restructured: ${data.data.agentsUpdated} agent(s), max depth ${data.data.maxDepth}.`)
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Restructure failed', 'error')
  } finally {
    restructuring.value = false
  }
}

const openCreate = () => { editingItem.value = null; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiAgent) => {
  editingItem.value = item
  form.value = {
    code: item.code, name: item.name, typeCode: item.typeCode, businessType: item.businessType,
    mFeeMethod: item.mFeeMethod, sharingFeeCalculation: item.sharingFeeCalculation, agentFeePercent: item.agentFeePercent,
    email: item.email ?? '', phone: item.phone ?? '', fax: item.fax ?? '', address: item.address ?? '',
    npwpNo: item.npwpNo ?? '', bankAccountNo: item.bankAccountNo ?? '', bankInformation: item.bankInformation ?? '',
    beneficiaryName: item.beneficiaryName ?? '', parentAgentId: item.parentAgentId ?? null,
    parentEffectiveDate: item.parentEffectiveDate ?? null, hierarchyLevel: item.hierarchyLevel, isGroup: item.isGroup,
    departmentId: item.departmentId ?? null, bitIsAgentBank: item.bitIsAgentBank, bitIsAgentCsr: item.bitIsAgentCsr,
    bitAllowedFifo: item.bitAllowedFifo, enableTransaction: item.enableTransaction,
    bitPpn: item.bitPpn, bitPph23: item.bitPph23, pph23Percent: item.pph23Percent, bitPph21: item.bitPph21,
    bitNotActive: item.bitNotActive, joinDate: item.joinDate ?? null, waperdNo: item.waperdNo ?? '',
    waperdExpiredDate: item.waperdExpiredDate ?? null, aajiNo: item.aajiNo ?? '', aajiExpiredDate: item.aajiExpiredDate ?? null,
    description: item.description ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      parentEffectiveDate: form.value.parentEffectiveDate || null,
      joinDate: form.value.joinDate || null,
      waperdExpiredDate: form.value.waperdExpiredDate || null,
      aajiExpiredDate: form.value.aajiExpiredDate || null,
      description: form.value.description || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/fund/agents/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/fund/agents/${editingItem.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/fund/agents', payload)
    snackbar.notify(submitImmediately ? 'Agent saved & submitted.' : 'Agent saved as Draft.')
    dialogOpen.value = false
    await Promise.all([fetchLookups(), fetchList()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiAgent) => {
  if (!confirm(`Delete draft Selling Agent ${item.code}?`)) return
  try {
    await api.delete(`/mi/fund/agents/${item.id}`)
    snackbar.notify('Draft agent deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiAgent, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/fund/agents/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/fund/agents/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Agent ${ep} completed.`)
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
      title="Selling Agent (APERD)"
      subtitle="APERD, Bank, Fintech & Institutional distribution hierarchy with PPN/PPh tax flags, WAPERD/AAJI licenses & Recursive CTE Restructure"
      icon="mdi-account-tie-outline"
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
        <v-btn
          v-if="auth.hasPermission('MI.FundAgent.Edit')"
          variant="tonal"
          color="secondary"
          prepend-icon="mdi-file-tree-outline"
          size="small"
          :loading="restructuring"
          @click="runRestructure"
        >
          Restructure Hierarchy
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="headers" :items="items" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.code="{ item }">
          <div :style="{ paddingLeft: `${item.depth * 14}px` }">
            <v-icon v-if="item.depth > 0" size="x-small" class="mr-1 text-medium-emphasis">mdi-subdirectory-arrow-right</v-icon>
            <span class="mi-mono font-weight-bold text-primary">{{ item.code }}</span>
            <v-chip v-if="item.isGroup" size="x-small" color="warning" variant="tonal" class="ml-1">Group</v-chip>
            <div class="text-caption text-truncate" style="max-width: 215px">{{ item.name }}</div>
          </div>
        </template>
        <template #item.typeCode="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip size="x-small" color="info" variant="tonal">{{ item.typeCode }}</v-chip>
            <v-chip size="x-small" variant="outlined">{{ item.businessType }}</v-chip>
          </div>
        </template>
        <template #item.parentAgentCode="{ item }">
          <div class="text-caption">
            <v-chip size="x-small" variant="outlined" class="mi-mono mr-1">D{{ item.depth }} / L{{ item.hierarchyLevel }}</v-chip>
            <span>{{ item.parentAgentCode || 'ROOT' }}</span>
          </div>
        </template>
        <template #item.taxFee="{ item }">
          <div class="mi-mono text-caption">
            <strong>{{ item.agentFeePercent }}%</strong>
            <div class="text-medium-emphasis">
              {{ item.bitPpn ? 'PPN' : '' }} {{ item.bitPph23 ? `PPh23(${item.pph23Percent}%)` : '' }} {{ item.bitPph21 ? 'PPh21' : '' }}
            </div>
          </div>
        </template>
        <template #item.license="{ item }">
          <div class="mi-mono text-caption">
            <div>{{ item.waperdNo || '—' }}</div>
            <div class="text-medium-emphasis">{{ item.waperdExpiredDate || '' }}</div>
          </div>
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
      :title="editingItem ? `Selling Agent — ${editingItem.code}` : 'New Selling Agent (APERD)'"
      icon="mdi-account-tie-outline" max-width="940"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="4"><v-text-field v-model="form.code" label="Agent Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="form.name" label="Agent Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.typeCode" :items="mv('SDIClientType')" item-title="label" item-value="code" label="Agent Type" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.businessType" :items="mv('BusinessTypeAgent')" item-title="label" item-value="code" label="Business Type" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.mFeeMethod" :items="mv('MFeeMethod')" item-title="label" item-value="code" label="M-Fee Method" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model.number="form.agentFeePercent" type="number" step="0.01" label="Agent Fee %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="5"><v-autocomplete v-model="form.parentAgentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Parent Agent (blank = Root)" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.parentEffectiveDate" type="date" label="Parent Effective Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="form.hierarchyLevel" type="number" min="0" label="Level" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-switch v-model="form.isGroup" label="Is Group" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.npwpNo" label="NPWP" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.email" label="Email" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.phone" label="Phone" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.waperdNo" label="WAPERD No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.waperdExpiredDate" type="date" label="WAPERD Expiry" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.aajiNo" label="AAJI No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.aajiExpiredDate" type="date" label="AAJI Expiry" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.bankAccountNo" label="Bank Account No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.bankInformation" label="Bank Info" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.beneficiaryName" label="Beneficiary Name" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-switch v-model="form.bitPpn" label="PPN" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-switch v-model="form.bitPph23" label="PPh 23" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="form.pph23Percent" type="number" step="0.1" label="PPh23 %" variant="outlined" density="compact" :disabled="isReadOnly || !form.bitPph23" /></v-col>
        <v-col cols="12" sm="2"><v-switch v-model="form.bitPph21" label="PPh 21" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-switch v-model="form.bitIsAgentBank" label="Bank Agent" color="info" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-switch v-model="form.enableTransaction" label="Allow Trx" color="success" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" class="mt-2"><v-text-field v-model="form.description" label="Description / Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected agent(s)` : `${promptTarget?.code} — ${promptTarget?.name}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
