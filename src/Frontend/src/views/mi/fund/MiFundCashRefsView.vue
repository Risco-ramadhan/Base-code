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
import type { MiFundAgentLookups, MiFundCashRef } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiFundCashRef[]>([])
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
const editingItem = ref<MiFundCashRef | null>(null)
const form = ref({
  code: '', name: '', fundId: '', accountType: 'OPERATING', currencyId: '', bankBranchId: '',
  bankAccountNo: '', bankAccountName: '', safeKeepingAccountNo: '', agentId: null as string | null,
  fundJournalAccountLabel: '', isPublic: true, isDefaultInvestment: false, defaultAutoDebit: false, remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiFundCashRef | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim() && !!form.value.fundId && !!form.value.currencyId && !!form.value.bankBranchId && !!form.value.bankAccountNo.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Code & Name', key: 'code', width: '210px' },
  { title: 'Fund', key: 'fundCode', width: '150px' },
  { title: 'Type / Ccy', key: 'accountType', width: '145px' },
  { title: 'Bank Branch & Account', key: 'bankAccountNo', width: '220px' },
  { title: 'Flags', key: 'flags', width: '130px', sortable: false },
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
    const { data } = await api.get<ApiResponse<MiListResult<MiFundCashRef>>>('/mi/fund/cash-refs', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Fund Cash References', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    code: '', name: '',
    fundId: lookups.value?.funds?.[0]?.id ?? '',
    accountType: 'OPERATING',
    currencyId: lookups.value?.currencies?.find(c => c.code === 'IDR')?.id ?? '',
    bankBranchId: lookups.value?.bankBranches?.[0]?.id ?? '',
    bankAccountNo: '', bankAccountName: '', safeKeepingAccountNo: '', agentId: null,
    fundJournalAccountLabel: '', isPublic: true, isDefaultInvestment: false, defaultAutoDebit: false, remarks: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiFundCashRef) => {
  editingItem.value = item
  form.value = {
    code: item.code, name: item.name, fundId: item.fundId, accountType: item.accountType,
    currencyId: item.currencyId, bankBranchId: item.bankBranchId, bankAccountNo: item.bankAccountNo,
    bankAccountName: item.bankAccountName ?? '', safeKeepingAccountNo: item.safeKeepingAccountNo ?? '',
    agentId: item.agentId ?? null, fundJournalAccountLabel: item.fundJournalAccountLabel ?? '',
    isPublic: item.isPublic, isDefaultInvestment: item.isDefaultInvestment, defaultAutoDebit: item.defaultAutoDebit,
    remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, remarks: form.value.remarks || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/fund/cash-refs/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/fund/cash-refs/${editingItem.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/fund/cash-refs', payload)
    snackbar.notify(submitImmediately ? 'Saved & submitted.' : 'Saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiFundCashRef) => {
  if (!confirm(`Delete draft cash reference ${item.code}?`)) return
  try {
    await api.delete(`/mi/fund/cash-refs/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiFundCashRef, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/fund/cash-refs/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/fund/cash-refs/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Cash Reference ${ep} completed.`)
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
      title="Fund Cash Reference"
      subtitle="Operating, Subscription, Redemption & Dividend custodian bank accounts linked per Fund and optional APERD agent"
      icon="mdi-bank-transfer"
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
        <template #item.code="{ item }">
          <div><span class="mi-mono font-weight-bold text-primary">{{ item.code }}</span><div class="text-caption text-truncate" style="max-width: 195px">{{ item.name }}</div></div>
        </template>
        <template #item.fundCode="{ item }"><span class="mi-mono font-weight-semibold">{{ item.fundCode }}</span></template>
        <template #item.accountType="{ item }">
          <div class="d-flex ga-1">
            <v-chip size="x-small" color="info" variant="tonal">{{ item.accountType }}</v-chip>
            <v-chip size="x-small" variant="outlined" class="mi-mono">{{ item.currencyCode }}</v-chip>
          </div>
        </template>
        <template #item.bankAccountNo="{ item }">
          <div>
            <span class="mi-mono font-weight-semibold">{{ item.bankAccountNo }}</span>
            <div class="text-caption text-medium-emphasis">{{ item.bankBranchCode }} — {{ item.bankBranchName }}</div>
          </div>
        </template>
        <template #item.flags="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip v-if="item.isDefaultInvestment" size="x-small" color="success" variant="tonal">Default Inv</v-chip>
            <v-chip v-if="item.defaultAutoDebit" size="x-small" color="warning" variant="tonal">AutoDebit</v-chip>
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
      :title="editingItem ? `Cash Ref — ${editingItem.code}` : 'New Fund Cash Reference'"
      icon="mdi-bank-transfer" max-width="820"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="4"><v-text-field v-model="form.code" label="Cash Ref Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="form.name" label="Account Title *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="form.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.accountType" :items="lookups?.masterValues?.['UnitRegistryAccountType'] ?? []" item-title="label" item-value="code" label="Account Type *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.currencyId" :items="lookups?.currencies ?? []" item-title="code" item-value="id" label="Currency *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="form.bankBranchId" :items="lookups?.bankBranches ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Bank Branch *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.bankAccountNo" label="Bank Account No *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.bankAccountName" label="Account Holder Name" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.safeKeepingAccountNo" label="Safekeeping Account No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="form.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Dedicated Agent (Optional)" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.fundJournalAccountLabel" label="Journal COA Account Label" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-switch v-model="form.isPublic" label="Public Account" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-switch v-model="form.isDefaultInvestment" label="Default Investment" color="success" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-switch v-model="form.defaultAutoDebit" label="Default Auto-Debit" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" class="mt-2"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected cash ref(s)` : `${promptTarget?.code} — ${promptTarget?.bankAccountNo}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
