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
import type { MiBulkActionResult, MiListResult, MiLookupOption, MiStatusCounts } from '@/types/miCoreMaster'
import type { MiBankCounterpartyLookups, MiBankInterestSetup } from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiBankInterestSetup[]>([])
const lookups = ref<MiBankCounterpartyLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterFeeType = ref<'ALL' | 'Flat' | 'Tiering'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiBankInterestSetup | null>(null)
const form = ref({
  effectiveDate: new Date().toISOString().slice(0, 10),
  bankBranchId: null as string | null,
  feeType: 'Flat' as 'Flat' | 'Tiering',
  minimumBalance: 0,
  interestPercent: 4.5,
  interestDays: 365,
  rangeFrom: null as number | null,
  rangeTo: null as number | null,
  remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiBankInterestSetup | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const isTiering = computed(() => form.value.feeType === 'Tiering')
const daysError = computed(() => (Number(form.value.interestDays) >= 1 && Number(form.value.interestDays) <= 366 ? '' : 'Must be between 1 and 366'))
const rangeError = computed(() => {
  if (!isTiering.value) return ''
  if (form.value.rangeFrom === null || form.value.rangeFrom === undefined || Number(form.value.rangeFrom) < 0)
    return 'Range From (>= 0) is required for Tiering'
  if (form.value.rangeTo !== null && form.value.rangeTo !== undefined && Number(form.value.rangeTo) <= Number(form.value.rangeFrom))
    return 'Range To must be greater than Range From'
  return ''
})
const formValid = computed(() => !!form.value.effectiveDate && !daysError.value && !rangeError.value && Number(form.value.interestPercent) >= 0)

const fmtMoney = (v?: number | null) => (v === null || v === undefined ? '∞' : Number(v).toLocaleString('id-ID', { maximumFractionDigits: 2 }))

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Effective Date', key: 'effectiveDate', width: '125px' },
  { title: 'Bank Branch Scope', key: 'bankBranchCode', width: '220px' },
  { title: 'Scheme & Range', key: 'feeType', width: '215px' },
  { title: 'Min Balance', key: 'minimumBalance', align: 'end' as const, width: '140px' },
  { title: 'Rate / Basis', key: 'interestPercent', align: 'end' as const, width: '130px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiBankCounterpartyLookups>>('/mi/bank/lookups')
    lookups.value = data.data
  } catch {
    // ignore
  }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterFeeType.value !== 'ALL') params.feeType = filterFeeType.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiBankInterestSetup>>>('/mi/bank/bank-interest-setups', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load bank interest setups', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    effectiveDate: new Date().toISOString().slice(0, 10),
    bankBranchId: null,
    feeType: 'Flat',
    minimumBalance: 0,
    interestPercent: 4.5,
    interestDays: 365,
    rangeFrom: null,
    rangeTo: null,
    remarks: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiBankInterestSetup) => {
  editingItem.value = item
  form.value = {
    effectiveDate: item.effectiveDate,
    bankBranchId: item.bankBranchId ?? null,
    feeType: item.feeType === 'Tiering' ? 'Tiering' : 'Flat',
    minimumBalance: item.minimumBalance,
    interestPercent: item.interestPercent,
    interestDays: item.interestDays,
    rangeFrom: item.rangeFrom ?? null,
    rangeTo: item.rangeTo ?? null,
    remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      effectiveDate: form.value.effectiveDate,
      bankBranchId: form.value.bankBranchId,
      feeType: form.value.feeType,
      minimumBalance: Number(form.value.minimumBalance),
      interestPercent: Number(form.value.interestPercent),
      interestDays: Number(form.value.interestDays),
      rangeFrom: isTiering.value ? Number(form.value.rangeFrom) : null,
      rangeTo: isTiering.value && form.value.rangeTo !== null && String(form.value.rangeTo) !== '' ? Number(form.value.rangeTo) : null,
      remarks: form.value.remarks || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/bank/bank-interest-setups/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/bank-interest-setups/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Bank Interest Setup updated & submitted!' : 'Draft interest setup updated.')
    } else {
      await api.post('/mi/bank/bank-interest-setups', payload)
      snackbar.notify(submitImmediately ? 'Bank Interest Setup created & submitted!' : 'Bank Interest Setup saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiBankInterestSetup) => {
  if (!confirm(`Delete draft interest setup ${item.documentNumber}?`)) return
  try {
    await api.delete(`/mi/bank/bank-interest-setups/${item.id}`)
    snackbar.notify('Draft interest setup deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiBankInterestSetup, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/bank-interest-setups/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/bank-interest-setups/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Bank Interest Setup ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterFeeType, search], () => {
  page.value = 1
  fetchList()
})

onMounted(async () => {
  await Promise.all([fetchLookups(), fetchList()])
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Bank Interest Setup"
      subtitle="Effective-date Giro & Call Deposit interest rates per Bank Branch (or Global All Branches) with Flat & Tiering schemes"
      icon="mdi-percent-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.BankCounterparty.Create')"
      :can-submit="auth.hasPermission('MI.BankCounterparty.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.BankCounterparty.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #filters>
        <v-btn-toggle v-model="filterFeeType" density="compact" variant="outlined" color="primary" mandatory>
          <v-btn value="ALL" size="small">All</v-btn>
          <v-btn value="Flat" size="small">Flat</v-btn>
          <v-btn value="Tiering" size="small">Tiering</v-btn>
        </v-btn-toggle>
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
        <template #item.effectiveDate="{ item }">
          <span class="mi-mono font-weight-semibold">{{ item.effectiveDate }}</span>
        </template>
        <template #item.bankBranchCode="{ item }">
          <v-chip v-if="!item.bankBranchId" size="x-small" color="primary" variant="tonal">All Bank Branches</v-chip>
          <div v-else class="text-caption">
            <span class="mi-mono font-weight-bold">{{ item.bankBranchCode }}</span>
            <div class="text-medium-emphasis">{{ item.bankBranchName }}</div>
          </div>
        </template>
        <template #item.feeType="{ item }">
          <div>
            <v-chip size="x-small" :color="item.feeType === 'Tiering' ? 'warning' : 'info'" variant="tonal">
              {{ item.feeType }}
            </v-chip>
            <div v-if="item.feeType === 'Tiering'" class="mi-mono text-caption text-medium-emphasis mt-1">
              {{ fmtMoney(item.rangeFrom) }} – {{ fmtMoney(item.rangeTo) }}
            </div>
          </div>
        </template>
        <template #item.minimumBalance="{ item }">
          <span class="mi-mono text-caption">{{ fmtMoney(item.minimumBalance) }}</span>
        </template>
        <template #item.interestPercent="{ item }">
          <div class="mi-mono">
            <strong class="text-primary">{{ Number(item.interestPercent).toFixed(4) }}%</strong>
            <div class="text-caption text-medium-emphasis">{{ item.interestDays }}d</div>
          </div>
        </template>
        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item"
            permission-prefix="MI.BankCounterparty"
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
      :title="editingItem ? `Interest Setup — ${editingItem.documentNumber}` : 'New Bank Interest Setup'"
      subtitle="Leave Bank Branch empty to apply globally across All Bank Branches; select Tiering to specify balance brackets"
      icon="mdi-percent-outline"
      max-width="700"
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
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-autocomplete
            v-model="form.bankBranchId"
            :items="lookups?.bankBranches ?? []"
            :item-title="(b: MiLookupOption) => `${b.code} — ${b.name}${b.extra ? ' (' + b.extra + ')' : ''}`"
            item-value="id"
            label="Bank Branch (Leave empty = All Branches)"
            clearable
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-select
            v-model="form.feeType"
            :items="[
              { title: 'Flat Rate', value: 'Flat' },
              { title: 'Tiering (Balance Range)', value: 'Tiering' },
            ]"
            label="Rate Scheme *"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model.number="form.interestPercent" type="number" step="0.01" min="0" max="100" label="Interest Rate (%) *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model.number="form.interestDays" type="number" min="1" max="366" label="Interest Days Basis *" :error-messages="daysError" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model.number="form.minimumBalance" type="number" min="0" label="Minimum Balance" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <template v-if="isTiering">
          <v-col cols="12" sm="6">
            <v-text-field v-model.number="form.rangeFrom" type="number" min="0" label="Tier Range From *" :error-messages="rangeError" variant="outlined" density="compact" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="6">
            <v-text-field v-model.number="form.rangeTo" type="number" min="0" label="Tier Range To (Blank = Unlimited)" variant="outlined" density="compact" :disabled="isReadOnly" />
          </v-col>
        </template>
        <v-col cols="12">
          <v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">
          Save Draft
        </v-btn>
        <v-btn
          v-if="!isReadOnly && auth.hasPermission('MI.BankCounterparty.Submit')"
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected interest setup(s)` : `${promptTarget?.documentNumber} (${promptTarget?.effectiveDate})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
