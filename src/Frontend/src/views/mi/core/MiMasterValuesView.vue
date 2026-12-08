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
import type { MiBulkActionResult, MiListResult, MiMasterValue, MiStatusCounts } from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiMasterValue[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const selectedCategory = ref<string | null>(null)
const categories = ref<string[]>([])
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiMasterValue | null>(null)
const form = ref({
  categoryCode: '',
  subType: '',
  code: '',
  parentCode: '',
  descOne: '',
  descTwo: '',
  descThree: '',
  priority: 0,
  score: null as number | null,
  isHighRisk: false,
  frontCode: '',
  frontSync: false,
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiMasterValue | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.categoryCode.trim() && !!form.value.code.trim() && !!form.value.descOne.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Category / Code', key: 'categoryCode', width: '190px' },
  { title: 'Description', key: 'descOne' },
  { title: 'KYC Score / Risk', key: 'score', width: '145px' },
  { title: 'Front Sync', key: 'frontSync', width: '110px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadCategories = async () => {
  try {
    const { data } = await api.get<ApiResponse<string[]>>('/mi/core/master-values/categories')
    categories.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (selectedCategory.value) params.categoryCode = selectedCategory.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiMasterValue>>>('/mi/core/master-values', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load master values', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    categoryCode: selectedCategory.value ?? '',
    subType: '',
    code: '',
    parentCode: '',
    descOne: '',
    descTwo: '',
    descThree: '',
    priority: 0,
    score: null,
    isHighRisk: false,
    frontCode: '',
    frontSync: false,
  }
  dialogOpen.value = true
}

const openEdit = (item: MiMasterValue) => {
  editingItem.value = item
  form.value = {
    categoryCode: item.categoryCode,
    subType: item.subType ?? '',
    code: item.code,
    parentCode: item.parentCode ?? '',
    descOne: item.descOne,
    descTwo: item.descTwo ?? '',
    descThree: item.descThree ?? '',
    priority: item.priority,
    score: item.score ?? null,
    isHighRisk: item.isHighRisk,
    frontCode: item.frontCode ?? '',
    frontSync: item.frontSync,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      priority: Number(form.value.priority) || 0,
      score: form.value.score === null || (form.value.score as unknown) === '' ? null : Number(form.value.score),
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/core/master-values/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/master-values/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Master Value updated & submitted!' : 'Draft Master Value updated.')
    } else {
      await api.post('/mi/core/master-values', payload)
      snackbar.notify(submitImmediately ? 'Master Value created & submitted!' : 'Master Value saved as Draft.')
    }
    dialogOpen.value = false
    await Promise.all([fetchList(), loadCategories()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiMasterValue) => {
  if (!confirm(`Delete draft Master Value ${item.categoryCode}/${item.code}?`)) return
  try {
    await api.delete(`/mi/core/master-values/${item.id}`)
    snackbar.notify('Draft deleted.')
    await Promise.all([fetchList(), loadCategories()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiMasterValue, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/master-values/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/master-values/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Master Value ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, selectedCategory, search], () => {
  page.value = 1
  fetchList()
})

onMounted(() => {
  loadCategories()
  fetchList()
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Master Value"
      subtitle="Generic reference dictionary (Country, Religion, Occupation, Source of Fund, KYC Risk Scoring)"
      icon="mdi-format-list-bulleted-type"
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
    >
      <template #filters>
        <v-select
          v-model="selectedCategory"
          :items="categories"
          placeholder="All Categories"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          style="min-width: 190px"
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

        <template #item.categoryCode="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal" class="mb-1">{{ item.categoryCode }}</v-chip>
          <div class="mi-mono text-caption font-weight-bold">{{ item.code }} <span v-if="item.subType" class="text-medium-emphasis">({{ item.subType }})</span></div>
        </template>

        <template #item.descOne="{ item }">
          <div class="font-weight-semibold">{{ item.descOne }}</div>
          <div v-if="item.descTwo" class="text-caption text-medium-emphasis">{{ item.descTwo }}</div>
        </template>

        <template #item.score="{ item }">
          <div class="d-flex align-center ga-1">
            <span class="mi-mono text-body-2">{{ item.score !== null && item.score !== undefined ? item.score.toFixed(2) : '—' }}</span>
            <v-chip v-if="item.isHighRisk" size="x-small" color="error" variant="flat">HIGH RISK</v-chip>
          </div>
        </template>

        <template #item.frontSync="{ item }">
          <v-chip v-if="item.frontSync" size="x-small" color="info" variant="tonal">{{ item.frontCode || 'SYNC' }}</v-chip>
          <span v-else class="text-caption text-medium-emphasis">—</span>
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
      :title="editingItem ? `Master Value — ${editingItem.categoryCode} / ${editingItem.code}` : 'New Master Value'"
      subtitle="Unique per (CategoryCode, Code) across active records"
      icon="mdi-format-list-bulleted-type"
      max-width="760"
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
          <v-combobox
            v-model="form.categoryCode"
            :items="categories"
            label="Category *"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.code" label="Value Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.subType" label="Sub Type" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.descOne" label="Description 1 *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.descTwo" label="Description 2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.descThree" label="Description 3" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.parentCode" label="Parent Code" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model.number="form.priority" type="number" label="Priority" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model.number="form.score" type="number" step="0.01" label="KYC Risk Score" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.frontCode" label="Front-End / S-INVEST Code" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4" class="d-flex align-center ga-4">
          <v-switch v-model="form.isHighRisk" color="error" label="High Risk" hide-details :disabled="isReadOnly" />
          <v-switch v-model="form.frontSync" color="info" label="Front Sync" hide-details :disabled="isReadOnly" />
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected master value(s)` : `${promptTarget?.documentNumber} (${promptTarget?.categoryCode}/${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
