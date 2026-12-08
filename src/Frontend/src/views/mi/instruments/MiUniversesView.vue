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
import type { MiInstrumentMarketLookups, MiUniverse } from '@/types/miInstrumentMarket'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiUniverse[]>([])
const lookups = ref<MiInstrumentMarketLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref<'header' | 'items'>('header')
const editingItem = ref<MiUniverse | null>(null)
const form = ref({ code: '', name: '', description: '' })
const newItem = ref({
  instrumentTypeId: null as string | null,
  instrumentId: null as string | null,
  bankId: null as string | null,
  issuerId: null as string | null,
  valueDate: new Date().toISOString().slice(0, 10),
  bankLimit: 0,
  remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiUniverse | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Universe Code', key: 'code', width: '150px' },
  { title: 'Universe Name', key: 'name' },
  { title: 'Entries', key: 'itemCount', align: 'center' as const, width: '100px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiInstrumentMarketLookups>>('/mi/instruments/lookups')
    lookups.value = data.data
  } catch { /* silent */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiUniverse>>>('/mi/instruments/universes', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load universes', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  modalTab.value = 'header'
  form.value = { code: '', name: '', description: '' }
  dialogOpen.value = true
}

const openEdit = (item: MiUniverse) => {
  editingItem.value = item
  modalTab.value = 'header'
  form.value = { code: item.code, name: item.name, description: item.description ?? '' }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, description: form.value.description || null, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/instruments/universes/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/instruments/universes/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Universe updated & submitted!' : 'Draft universe updated.')
    } else {
      await api.post('/mi/instruments/universes', payload)
      snackbar.notify(submitImmediately ? 'Universe created & submitted!' : 'Universe saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const addUniverseItem = async () => {
  if (!editingItem.value) return
  try {
    const { data } = await api.post(`/mi/instruments/universes/${editingItem.value.id}/items`, newItem.value)
    editingItem.value.items = [data.data, ...editingItem.value.items]
    newItem.value = { instrumentTypeId: null, instrumentId: null, bankId: null, issuerId: null, valueDate: new Date().toISOString().slice(0, 10), bankLimit: 0, remarks: '' }
    snackbar.notify('Universe entry added.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add entry', 'error')
  }
}

const removeUniverseItem = async (itemId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/instruments/universes/${editingItem.value.id}/items/${itemId}`)
    editingItem.value.items = editingItem.value.items.filter(x => x.id !== itemId)
    snackbar.notify('Universe entry removed.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to remove entry', 'error')
  }
}

const deleteDraft = async (item: MiUniverse) => {
  if (!confirm(`Delete draft universe ${item.code}?`)) return
  try {
    await api.delete(`/mi/instruments/universes/${item.id}`)
    snackbar.notify('Draft universe deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiUniverse, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/instruments/universes/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`/mi/instruments/universes/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
      snackbar.notify(`Universe ${promptAction.value.toLowerCase()} completed.`)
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
onMounted(() => { loadLookups(); fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Instrument Universe"
      subtitle="Approved investment whitelist per instrument & bank placement limits for compliance"
      icon="mdi-orbit"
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
          <div class="font-weight-medium">{{ item.name }}</div>
          <div v-if="item.description" class="text-caption text-medium-emphasis">{{ item.description }}</div>
        </template>
        <template #item.itemCount="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal" class="mi-mono">{{ item.itemCount }}</v-chip>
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
      :title="editingItem ? `Universe — ${editingItem.code}` : 'New Instrument Universe'"
      subtitle="Investment whitelist header & child instrument / bank limit entries"
      icon="mdi-orbit"
      max-width="880"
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
      <v-tabs v-if="editingItem" v-model="modalTab" color="primary" class="mb-4 border-b">
        <v-tab value="header">Universe Header</v-tab>
        <v-tab value="items">Approved Entries ({{ editingItem.items.length }})</v-tab>
      </v-tabs>

      <v-row v-if="modalTab === 'header'" dense>
        <v-col cols="12" sm="4"><v-text-field v-model="form.code" label="Universe Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="form.name" label="Universe Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-textarea v-model="form.description" label="Description" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" /></v-col>
      </v-row>

      <div v-else-if="editingItem">
        <v-row dense class="mb-3">
          <v-col cols="12" sm="4">
            <v-autocomplete v-model="newItem.instrumentId" :items="lookups?.instruments ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Instrument (or leave blank for Bank)" clearable variant="outlined" density="compact" />
          </v-col>
          <v-col cols="12" sm="3">
            <v-autocomplete v-model="newItem.bankId" :items="lookups?.banks ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Bank (for TD Limit)" clearable variant="outlined" density="compact" />
          </v-col>
          <v-col cols="12" sm="2"><v-text-field v-model="newItem.valueDate" type="date" label="Value Date" variant="outlined" density="compact" /></v-col>
          <v-col cols="12" sm="2"><v-text-field v-model.number="newItem.bankLimit" type="number" label="Bank Limit" variant="outlined" density="compact" /></v-col>
          <v-col cols="12" sm="1"><v-btn color="primary" block variant="tonal" icon="mdi-plus" @click="addUniverseItem" /></v-col>
        </v-row>
        <v-table density="compact">
          <thead><tr><th>Value Date</th><th>Instrument</th><th>Bank</th><th class="text-end">Bank Limit</th><th>Remarks</th><th class="text-end">Action</th></tr></thead>
          <tbody>
            <tr v-for="u in editingItem.items" :key="u.id">
              <td class="mi-mono">{{ u.valueDate }}</td>
              <td><span v-if="u.instrumentCode" class="mi-mono font-weight-semibold">{{ u.instrumentCode }}</span><span v-else class="text-disabled">—</span></td>
              <td><span v-if="u.bankCode" class="mi-mono">{{ u.bankCode }}</span><span v-else class="text-disabled">—</span></td>
              <td class="text-end mi-mono">{{ Number(u.bankLimit).toLocaleString() }}</td>
              <td class="text-caption">{{ u.remarks || '—' }}</td>
              <td class="text-end"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="removeUniverseItem(u.id)" /></td>
            </tr>
            <tr v-if="!editingItem.items.length"><td colspan="6" class="text-center text-medium-emphasis py-4">No universe items yet.</td></tr>
          </tbody>
        </v-table>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="modalTab === 'header' && !isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="modalTab === 'header' && !isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">
          Save & Submit
        </v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected universe(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
