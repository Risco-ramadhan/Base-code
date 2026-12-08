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
import type { MiBulkActionResult, MiListResult, MiLookupOption, MiSinvestSetup, MiStatusCounts } from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiSinvestSetup[]>([])
const approvedFunds = ref<MiLookupOption[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiSinvestSetup | null>(null)
const form = ref({
  effectiveFrom: new Date().toISOString().slice(0, 10),
  fundId: null as string | null,
  fundLabel: 'Global Default (All Funds)',
  sinvestMoneyMarketFeePercent: 0.005,
  sinvestBondFeePercent: 0.01,
  sinvestEquityFeePercent: 0.015,
  sInvestFeeDays: 365,
  ojkFeePercent: 0.045,
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiSinvestSetup | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const daysError = computed(() => (Number(form.value.sInvestFeeDays) >= 1 ? '' : 'Fee Days must be at least 1 (e.g. 365)'))
const formValid = computed(() => !!form.value.effectiveFrom && !daysError.value && Number(form.value.ojkFeePercent) >= 0)

const fmt4 = (v: number) => `${Number(v).toFixed(4)}%`

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Effective From', key: 'effectiveFrom', width: '130px' },
  { title: 'Scope / Fund', key: 'fundLabel' },
  { title: 'S-INVEST Fees (MM / Bond / Eq)', key: 'fees', width: '250px' },
  { title: 'Day Basis', key: 'sInvestFeeDays', width: '100px' },
  { title: 'OJK Fee (4 dec)', key: 'ojkFeePercent', align: 'end' as const, width: '135px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiSinvestSetup>>>('/mi/core/sinvest-setups', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load S-INVEST fee setups', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    effectiveFrom: new Date().toISOString().slice(0, 10),
    fundId: null,
    fundLabel: 'Global Default (All Funds)',
    sinvestMoneyMarketFeePercent: 0.005,
    sinvestBondFeePercent: 0.01,
    sinvestEquityFeePercent: 0.015,
    sInvestFeeDays: 365,
    ojkFeePercent: 0.045,
  }
  dialogOpen.value = true
}

const openEdit = (item: MiSinvestSetup) => {
  editingItem.value = item
  form.value = {
    effectiveFrom: item.effectiveFrom,
    fundId: item.fundId ?? null,
    fundLabel: item.fundLabel ?? 'Global Default (All Funds)',
    sinvestMoneyMarketFeePercent: item.sinvestMoneyMarketFeePercent,
    sinvestBondFeePercent: item.sinvestBondFeePercent,
    sinvestEquityFeePercent: item.sinvestEquityFeePercent,
    sInvestFeeDays: item.sInvestFeeDays,
    ojkFeePercent: item.ojkFeePercent,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      effectiveFrom: form.value.effectiveFrom,
      fundId: form.value.fundId,
      fundLabel: form.value.fundLabel,
      sinvestMoneyMarketFeePercent: Number(form.value.sinvestMoneyMarketFeePercent),
      sinvestBondFeePercent: Number(form.value.sinvestBondFeePercent),
      sinvestEquityFeePercent: Number(form.value.sinvestEquityFeePercent),
      sInvestFeeDays: Number(form.value.sInvestFeeDays),
      ojkFeePercent: Number(form.value.ojkFeePercent),
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/core/sinvest-setups/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/sinvest-setups/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'S-INVEST Fee Setup updated & submitted!' : 'Draft setup updated.')
    } else {
      await api.post('/mi/core/sinvest-setups', payload)
      snackbar.notify(submitImmediately ? 'S-INVEST Fee Setup created & submitted!' : 'S-INVEST Fee Setup saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiSinvestSetup) => {
  if (!confirm(`Delete draft S-INVEST Setup ${item.documentNumber}?`)) return
  try {
    await api.delete(`/mi/core/sinvest-setups/${item.id}`)
    snackbar.notify('Draft setup deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiSinvestSetup, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/sinvest-setups/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/sinvest-setups/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`S-INVEST Fee Setup ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

const loadApprovedFunds = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiLookupOption[]>>('/mi/fund/lookups/approved-funds')
    approvedFunds.value = data.data
  } catch { /* fallback to Global Default */ }
}

const onFundSelected = (id: string | null) => {
  form.value.fundId = id
  const found = approvedFunds.value.find(f => f.id === id)
  form.value.fundLabel = found ? `${found.code} — ${found.name}` : 'Global Default (All Funds)'
}

watch([activeStatus, search], () => {
  page.value = 1
  fetchList()
})

onMounted(async () => {
  await Promise.all([loadApprovedFunds(), fetchList()])
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="S-INVEST & OJK Fee Setup"
      subtitle="KSEI S-INVEST daily fee basis (Money Market, Bond, Equity) and OJK regulatory levy rate (4 decimal precision)"
      icon="mdi-percent-box-outline"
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
    />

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

        <template #item.effectiveFrom="{ item }">
          <span class="mi-mono font-weight-semibold">{{ item.effectiveFrom }}</span>
        </template>

        <template #item.fundLabel="{ item }">
          <v-chip size="x-small" :color="item.fundId ? 'info' : 'primary'" variant="tonal">
            {{ item.fundLabel || 'Global Default (All Funds)' }}
          </v-chip>
        </template>

        <template #item.fees="{ item }">
          <div class="mi-mono text-caption">
            MM: <strong>{{ fmt4(item.sinvestMoneyMarketFeePercent) }}</strong> •
            Bond: <strong>{{ fmt4(item.sinvestBondFeePercent) }}</strong> •
            Eq: <strong>{{ fmt4(item.sinvestEquityFeePercent) }}</strong>
          </div>
        </template>

        <template #item.sInvestFeeDays="{ item }">
          <v-chip size="x-small" variant="outlined" class="mi-mono">{{ item.sInvestFeeDays }}d</v-chip>
        </template>

        <template #item.ojkFeePercent="{ item }">
          <span class="mi-mono font-weight-bold text-primary">{{ fmt4(item.ojkFeePercent) }}</span>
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

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `S-INVEST Setup — ${editingItem.effectiveFrom}` : 'New S-INVEST & OJK Fee Setup'"
      subtitle="OJK Fee Percent supports 4-decimal precision (e.g. 0.0450%); Fund override links to Fund Master in Sub 4"
      icon="mdi-percent-box-outline"
      max-width="720"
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
          <v-text-field v-model="form.effectiveFrom" type="date" label="Effective From *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="7">
          <v-autocomplete
            :model-value="form.fundId"
            :items="approvedFunds"
            :item-title="(f: MiLookupOption) => `${f.code} — ${f.name}`"
            item-value="id"
            label="Fund Override (Blank = Global Default / All Funds)"
            clearable
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
            @update:model-value="onFundSelected"
          />
        </v-col>
        <v-col cols="12" sm="4" class="mt-2">
          <v-text-field
            v-model.number="form.sinvestMoneyMarketFeePercent"
            type="number"
            step="0.0001"
            min="0"
            label="Money Market Fee (%) *"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4" class="mt-2">
          <v-text-field
            v-model.number="form.sinvestBondFeePercent"
            type="number"
            step="0.0001"
            min="0"
            label="Bond / Fixed Income Fee (%) *"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4" class="mt-2">
          <v-text-field
            v-model.number="form.sinvestEquityFeePercent"
            type="number"
            step="0.0001"
            min="0"
            label="Equity Fee (%) *"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field
            v-model.number="form.sInvestFeeDays"
            type="number"
            min="1"
            label="S-INVEST Annual Day Basis * (365/366)"
            :error-messages="daysError"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field
            v-model.number="form.ojkFeePercent"
            type="number"
            step="0.0001"
            min="0"
            label="OJK Levy Fee (%) — 4 Decimals *"
            :hint="`Formatted display: ${fmt4(form.ojkFeePercent)}`"
            persistent-hint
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

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected S-INVEST setup(s)` : `${promptTarget?.documentNumber} (${promptTarget?.effectiveFrom})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
