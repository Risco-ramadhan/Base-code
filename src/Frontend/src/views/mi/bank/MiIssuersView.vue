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
import type { MiBankCounterpartyLookups, MiIssuer } from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiIssuer[]>([])
const holdingOptions = ref<MiLookupOption[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterHoldingId = ref<string | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiIssuer | null>(null)
const form = ref({ code: '', name: '', holdingId: null as string | null, description: '' })

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiIssuer | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Issuer Code', key: 'code', width: '130px' },
  { title: 'Issuer Name', key: 'name' },
  { title: 'Parent Holding', key: 'holdingCode', width: '210px' },
  { title: 'Status', key: 'approvalStatus', width: '150px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiBankCounterpartyLookups>>('/mi/bank/lookups')
    holdingOptions.value = data.data.holdings
  } catch {
    // ignore lookup fallback
  }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterHoldingId.value) params.holdingId = filterHoldingId.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiIssuer>>>('/mi/bank/issuers', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load issuers', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = { code: '', name: '', holdingId: null, description: '' }
  dialogOpen.value = true
}

const openEdit = (item: MiIssuer) => {
  editingItem.value = item
  form.value = {
    code: item.code,
    name: item.name,
    holdingId: item.holdingId ?? null,
    description: item.description ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, description: form.value.description || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/bank/issuers/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/issuers/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Issuer updated & submitted!' : 'Draft issuer updated.')
    } else {
      await api.post('/mi/bank/issuers', payload)
      snackbar.notify(submitImmediately ? 'Issuer created & submitted!' : 'Issuer saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiIssuer) => {
  if (!confirm(`Delete draft issuer ${item.code}?`)) return
  try {
    await api.delete(`/mi/bank/issuers/${item.id}`)
    snackbar.notify('Draft issuer deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiIssuer, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/issuers/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/issuers/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Issuer ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterHoldingId, search], () => {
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
      title="Issuer"
      subtitle="Securities and banking issuers linked to Parent Holding groups (referenced by Bank & Securities)"
      icon="mdi-certificate-outline"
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
        <v-select
          v-model="filterHoldingId"
          :items="holdingOptions"
          :item-title="(h: MiLookupOption) => `${h.code} — ${h.name}`"
          item-value="id"
          label="Holding Group"
          density="compact"
          variant="outlined"
          clearable
          hide-details
          style="min-width: 230px; max-width: 260px"
        />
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
        <template #item.code="{ item }">
          <span class="mi-mono font-weight-bold">{{ item.code }}</span>
        </template>
        <template #item.name="{ item }">
          <div>
            <div class="font-weight-medium">{{ item.name }}</div>
            <div v-if="item.description" class="text-caption text-medium-emphasis">{{ item.description }}</div>
          </div>
        </template>
        <template #item.holdingCode="{ item }">
          <v-chip v-if="item.holdingCode" size="x-small" color="info" variant="tonal">
            <span class="mi-mono font-weight-semibold mr-1">{{ item.holdingCode }}</span>
            {{ item.holdingName }}
          </v-chip>
          <span v-else class="text-caption text-medium-emphasis">Standalone</span>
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
      :title="editingItem ? `Issuer — ${editingItem.code}` : 'New Issuer'"
      subtitle="Securities / banking issuer entity linked to optional Parent Holding"
      icon="mdi-certificate-outline"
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
          <v-text-field v-model="form.code" label="Issuer Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="form.name" label="Issuer Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-autocomplete
            v-model="form.holdingId"
            :items="holdingOptions"
            :item-title="(h: MiLookupOption) => `${h.code} — ${h.name}`"
            item-value="id"
            label="Parent Holding Group (Optional)"
            clearable
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12">
          <v-textarea v-model="form.description" label="Description / Issuer Notes" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected issuer(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
