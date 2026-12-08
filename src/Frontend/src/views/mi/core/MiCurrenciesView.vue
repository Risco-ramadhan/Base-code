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
import type { MiBulkActionResult, MiCurrency, MiListResult, MiStatusCounts } from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiCurrency[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiCurrency | null>(null)
const form = ref({
  code: '',
  name: '',
  symbol: '',
  decimalPrecision: 2,
  isBaseCurrency: false,
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiCurrency | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => form.value.code.trim().length >= 3 && !!form.value.name.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'ISO Code', key: 'code', width: '140px' },
  { title: 'Currency Name', key: 'name' },
  { title: 'Symbol', key: 'symbol', width: '100px' },
  { title: 'Precision', key: 'decimalPrecision', width: '110px' },
  { title: 'Status', key: 'approvalStatus', width: '150px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiCurrency>>>('/mi/core/currencies', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load currencies', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = { code: '', name: '', symbol: '', decimalPrecision: 2, isBaseCurrency: false }
  dialogOpen.value = true
}

const openEdit = (item: MiCurrency) => {
  editingItem.value = item
  form.value = {
    code: item.code,
    name: item.name,
    symbol: item.symbol ?? '',
    decimalPrecision: item.decimalPrecision,
    isBaseCurrency: item.isBaseCurrency,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, decimalPrecision: Number(form.value.decimalPrecision) || 0, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/core/currencies/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/currencies/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Currency updated & submitted!' : 'Draft Currency updated.')
    } else {
      await api.post('/mi/core/currencies', payload)
      snackbar.notify(submitImmediately ? 'Currency created & submitted!' : 'Currency saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiCurrency) => {
  if (!confirm(`Delete draft currency ${item.code}?`)) return
  try {
    await api.delete(`/mi/core/currencies/${item.id}`)
    snackbar.notify('Draft currency deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiCurrency, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/currencies/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/currencies/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Currency ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, search], () => {
  page.value = 1
  fetchList()
})

onMounted(fetchList)
</script>

<template>
  <div>
    <MiMasterHeader
      title="Currency"
      subtitle="ISO 4217 master currencies, decimal precision, and base currency configuration"
      icon="mdi-currency-usd"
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

        <template #item.code="{ item }">
          <div class="d-flex align-center ga-2">
            <span class="mi-mono font-weight-bold">{{ item.code }}</span>
            <v-chip v-if="item.isBaseCurrency" size="x-small" color="primary" variant="flat">BASE</v-chip>
          </div>
        </template>

        <template #item.symbol="{ item }">
          <span class="font-weight-semibold">{{ item.symbol || '—' }}</span>
        </template>

        <template #item.decimalPrecision="{ item }">
          <v-chip size="x-small" variant="tonal" color="secondary">{{ item.decimalPrecision }} dec</v-chip>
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
      :title="editingItem ? `Currency — ${editingItem.code}` : 'New Currency'"
      subtitle="ISO 3-letter currency code; maximum 1 active Approved Base Currency"
      icon="mdi-currency-usd"
      max-width="580"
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
          <v-text-field v-model="form.code" label="ISO Code * (e.g. USD)" maxlength="10" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="form.name" label="Currency Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.symbol" label="Symbol (e.g. Rp, $, €)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model.number="form.decimalPrecision" type="number" min="0" max="6" label="Decimal Precision (0–6)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-switch v-model="form.isBaseCurrency" color="primary" label="Is Base / Functional Currency (max 1 active Approved)" hide-details :disabled="isReadOnly" />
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected currency record(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
