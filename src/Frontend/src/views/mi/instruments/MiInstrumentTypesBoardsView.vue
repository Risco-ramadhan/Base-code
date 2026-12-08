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
import type { MiBoard, MiInstrumentType } from '@/types/miInstrumentMarket'

type TabKey = 'types' | 'boards'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<TabKey>('types')
const loading = ref(false)
const saving = ref(false)
const page = ref(1)
const pageSize = ref(20)
const totalCount = ref(0)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])
const items = ref<(MiInstrumentType | MiBoard)[]>([])

const dialogOpen = ref(false)
const editingItem = ref<any>(null)
const typeForm = ref({ code: '', name: '', typeCode: 'EQUITY', groupType: 1, bondType: 'Coupon', description: '' })
const boardForm = ref({ code: '', name: '', boardType: 'RG', description: '' })

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<any>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const groupTypes = [
  { value: 1, title: '1 — Equity (Saham / ETF)' },
  { value: 2, title: '2 — Bond (Obligasi / Sukuk / SRBI)' },
  { value: 3, title: '3 — Time Deposit (Deposito)' },
  { value: 4, title: '4 — Mutual Fund (Reksadana)' },
]
const bondTypes = ['Coupon', 'ZeroCoupon', 'Discounted', 'Sukuk']
const boardTypes = ['RG', 'NG', 'TN', 'OTC']

const typeHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Code', key: 'code', width: '120px' },
  { title: 'Instrument Type Name', key: 'name' },
  { title: 'Asset Group', key: 'groupTypeName', width: '140px' },
  { title: 'Bond Type', key: 'bondType', width: '125px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const boardHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Board Code', key: 'code', width: '130px' },
  { title: 'Board Name', key: 'name' },
  { title: 'Board Type', key: 'boardType', width: '130px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => activeTab.value === 'types'
  ? !!typeForm.value.code.trim() && !!typeForm.value.name.trim() && !!typeForm.value.typeCode.trim()
  : !!boardForm.value.code.trim() && !!boardForm.value.name.trim())

const endpointBase = computed(() => activeTab.value === 'types' ? '/mi/instruments/types' : '/mi/instruments/boards')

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

const openCreate = () => {
  editingItem.value = null
  typeForm.value = { code: '', name: '', typeCode: 'EQUITY', groupType: 1, bondType: 'Coupon', description: '' }
  boardForm.value = { code: '', name: '', boardType: 'RG', description: '' }
  dialogOpen.value = true
}

const openEdit = (item: any) => {
  editingItem.value = item
  if (activeTab.value === 'types') {
    typeForm.value = {
      code: item.code, name: item.name, typeCode: item.typeCode,
      groupType: item.groupType, bondType: item.bondType ?? 'Coupon', description: item.description ?? '',
    }
  } else {
    boardForm.value = { code: item.code, name: item.name, boardType: item.boardType, description: item.description ?? '' }
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = activeTab.value === 'types'
      ? { ...typeForm.value, bondType: typeForm.value.groupType === 2 ? typeForm.value.bondType : null, description: typeForm.value.description || null, submitImmediately }
      : { ...boardForm.value, description: boardForm.value.description || null, submitImmediately }

    if (editingItem.value) {
      await api.put(`${endpointBase.value}/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`${endpointBase.value}/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Updated & submitted!' : 'Draft updated.')
    } else {
      await api.post(endpointBase.value, payload)
      snackbar.notify(submitImmediately ? 'Created & submitted!' : 'Saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: any) => {
  if (!confirm(`Delete draft ${item.code}?`)) return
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
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeTab, activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(fetchList)
</script>

<template>
  <div>
    <MiMasterHeader
      title="Instrument Type & Board"
      subtitle="Asset class definitions driving dynamic Instrument forms & IDX / OTC trading boards"
      icon="mdi-shape-outline"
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
    />

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="types" prepend-icon="mdi-shape-plus-outline">Instrument Type</v-tab>
        <v-tab value="boards" prepend-icon="mdi-bulletin-board">Trading Board</v-tab>
      </v-tabs>

      <v-data-table-server
        v-model="selectedIds"
        v-model:page="page"
        v-model:items-per-page="pageSize"
        :headers="activeTab === 'types' ? typeHeaders : boardHeaders"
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
          <span class="mi-mono font-weight-bold">{{ item.code }}</span>
        </template>
        <template #item.groupTypeName="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal">{{ (item as MiInstrumentType).groupTypeName }}</v-chip>
        </template>
        <template #item.bondType="{ item }">
          <span v-if="(item as MiInstrumentType).bondType" class="text-caption mi-mono">{{ (item as MiInstrumentType).bondType }}</span>
          <span v-else class="text-caption text-disabled">—</span>
        </template>
        <template #item.boardType="{ item }">
          <v-chip size="x-small" color="info" variant="tonal" class="mi-mono">{{ (item as MiBoard).boardType }}</v-chip>
        </template>
        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item"
            permission-prefix="MI.InstrumentMarket"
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
      :title="editingItem ? `${activeTab === 'types' ? 'Instrument Type' : 'Board'} — ${editingItem.code}` : (activeTab === 'types' ? 'New Instrument Type' : 'New Trading Board')"
      subtitle="Asset group configuration & trading board setup"
      icon="mdi-shape-outline"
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
      <v-row v-if="activeTab === 'types'" dense>
        <v-col cols="12" sm="4">
          <v-text-field v-model="typeForm.code" label="Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="typeForm.name" label="Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-select v-model="typeForm.groupType" :items="groupTypes" item-value="value" item-title="title" label="Asset Group *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="typeForm.typeCode" label="Type Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col v-if="typeForm.groupType === 2" cols="12" sm="6">
          <v-select v-model="typeForm.bondType" :items="bondTypes" label="Bond Type *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-textarea v-model="typeForm.description" label="Description" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <v-row v-else dense>
        <v-col cols="12" sm="4">
          <v-text-field v-model="boardForm.code" label="Board Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="boardForm.name" label="Board Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-select v-model="boardForm.boardType" :items="boardTypes" label="Board Type *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-textarea v-model="boardForm.description" label="Description" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">
          Save & Submit
        </v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected item(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
