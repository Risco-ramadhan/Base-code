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
import type { MiClientComplianceLookups, MiOffice } from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiOffice[]>([])
const lookups = ref<MiClientComplianceLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiOffice | null>(null)
const defaultForm = () => ({
  code: '', name: '', address: '', cityCode: '', countryCode: 'ID', zipCode: '',
  phone: '', faxNo: '', email: '', managerName: '', cashRefPaymentLabel: '',
  paymentInstruction: '', isGroup: false, parentOfficeId: null as string | null, remarks: '',
})
const form = ref(defaultForm())

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiOffice | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Office Code & Name', key: 'code', width: '250px' },
  { title: 'Hierarchy', key: 'parentOfficeCode', width: '165px' },
  { title: 'City / Country', key: 'cityCode', width: '140px' },
  { title: 'Manager & Contact', key: 'managerName', width: '185px' },
  { title: 'Status', key: 'approvalStatus', width: '135px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiClientComplianceLookups>>('/mi/compliance/lookups')
    lookups.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiOffice>>>('/mi/compliance/offices', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Offices', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => { editingItem.value = null; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiOffice) => {
  editingItem.value = item
  form.value = {
    code: item.code, name: item.name, address: item.address ?? '', cityCode: item.cityCode ?? '',
    countryCode: item.countryCode || 'ID', zipCode: item.zipCode ?? '', phone: item.phone ?? '',
    faxNo: item.faxNo ?? '', email: item.email ?? '', managerName: item.managerName ?? '',
    cashRefPaymentLabel: item.cashRefPaymentLabel ?? '', paymentInstruction: item.paymentInstruction ?? '',
    isGroup: item.isGroup, parentOfficeId: item.parentOfficeId ?? null, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/compliance/offices/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/offices/${editingItem.value.id}/submit`, { remarks: null })
    } else {
      await api.post('/mi/compliance/offices', payload)
    }
    snackbar.notify(submitImmediately ? 'Office saved & submitted.' : 'Office saved as Draft.')
    dialogOpen.value = false
    await Promise.all([fetchLookups(), fetchList()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiOffice) => {
  if (!confirm(`Delete draft Office ${item.code}?`)) return
  try {
    await api.delete(`/mi/compliance/offices/${item.id}`)
    snackbar.notify('Draft office deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiOffice, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/offices/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/offices/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Office ${ep} completed.`)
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
      title="Office & Branch"
      subtitle="Head Office & Regional Branch hierarchy with parent-child cycle protection, manager contact & payment reference"
      icon="mdi-office-building-marker-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.ClientCompliance.Create')"
      :can-submit="auth.hasPermission('MI.ClientCompliance.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.ClientCompliance.Void')"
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
          <div :style="{ paddingLeft: `${item.depth * 14}px` }">
            <v-icon v-if="item.depth > 0" size="x-small" class="mr-1 text-medium-emphasis">mdi-subdirectory-arrow-right</v-icon>
            <span class="mi-mono font-weight-bold text-primary">{{ item.code }}</span>
            <v-chip v-if="item.isGroup" size="x-small" color="warning" variant="tonal" class="ml-1">Group</v-chip>
            <div class="text-caption text-truncate" style="max-width: 225px">{{ item.name }}</div>
          </div>
        </template>
        <template #item.parentOfficeCode="{ item }">
          <div class="text-caption">
            <v-chip size="x-small" variant="outlined" class="mi-mono mr-1">D{{ item.depth }}</v-chip>
            <span>{{ item.parentOfficeCode || 'ROOT' }}</span>
          </div>
        </template>
        <template #item.cityCode="{ item }">
          <div class="text-caption">{{ item.cityCode || '—' }} <span class="text-medium-emphasis">({{ item.countryCode }})</span></div>
        </template>
        <template #item.managerName="{ item }">
          <div class="text-caption">
            <div class="font-weight-medium">{{ item.managerName || '—' }}</div>
            <div class="text-medium-emphasis">{{ item.email || item.phone || '' }}</div>
          </div>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.ClientCompliance"
            @edit="openEdit(item)" @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Office — ${editingItem.code}` : 'New Office / Branch'"
      icon="mdi-office-building-marker-outline" max-width="860"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="4"><v-text-field v-model="form.code" label="Office Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="form.name" label="Office Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6">
          <v-autocomplete
            v-model="form.parentOfficeId"
            :items="(lookups?.offices ?? []).filter(o => o.id !== editingItem?.id)"
            :item-title="(x: any) => `${x.code} — ${x.name}`"
            item-value="id" label="Parent Office (blank = Head Office)" clearable variant="outlined" density="compact" :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.countryCode" label="Country Code" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-switch v-model="form.isGroup" label="Is Group / HQ" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.cityCode" label="City" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model="form.zipCode" label="Zip Code" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.managerName" label="Branch Manager" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.phone" label="Phone" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.faxNo" label="Fax" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.email" label="Email" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.address" label="Office Address" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="5"><v-text-field v-model="form.cashRefPaymentLabel" label="Payment Cash Ref Label" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="7"><v-text-field v-model="form.paymentInstruction" label="Payment Instruction" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected office(s)` : `${promptTarget?.code} — ${promptTarget?.name}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
