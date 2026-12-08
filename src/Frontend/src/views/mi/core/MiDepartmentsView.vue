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
import type {
  MiBulkActionResult,
  MiDepartment,
  MiListResult,
  MiLookupOption,
  MiStatusCounts,
  RestructureDepartmentResult,
} from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const restructuring = ref(false)
const items = ref<MiDepartment[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(25)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])
const parentOptions = ref<MiLookupOption[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiDepartment | null>(null)
const form = ref({
  code: '',
  name: '',
  isGroup: false,
  level: 1,
  parentId: null as string | null,
  showInFinance: false,
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiDepartment | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())

const filteredParentOptions = computed(() =>
  parentOptions.value.filter((p) => !editingItem.value || p.id !== editingItem.value.id),
)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Department Hierarchy', key: 'name' },
  { title: 'Path', key: 'hierarchyPath' },
  { title: 'Type / Depth', key: 'isGroup', width: '150px' },
  { title: 'Finance', key: 'showInFinance', width: '100px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadParents = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiLookupOption[]>>('/mi/core/departments/parent-options')
    parentOptions.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiDepartment>>>('/mi/core/departments', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load departments', 'error')
  } finally {
    loading.value = false
  }
}

const runRestructure = async () => {
  restructuring.value = true
  try {
    const { data } = await api.post<ApiResponse<RestructureDepartmentResult>>('/mi/core/departments/restructure')
    snackbar.notify(`Hierarchy restructured: ${data.data.updatedCount} node(s) updated (max depth ${data.data.maxDepth}).`)
    await Promise.all([fetchList(), loadParents()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Restructure failed', 'error')
  } finally {
    restructuring.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = { code: '', name: '', isGroup: false, level: 1, parentId: null, showInFinance: false }
  dialogOpen.value = true
}

const openEdit = (item: MiDepartment) => {
  editingItem.value = item
  form.value = {
    code: item.code,
    name: item.name,
    isGroup: item.isGroup,
    level: item.level,
    parentId: item.parentId ?? null,
    showInFinance: item.showInFinance,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, level: Number(form.value.level) || 1, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/core/departments/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/departments/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Department updated & submitted!' : 'Draft department updated.')
    } else {
      await api.post('/mi/core/departments', payload)
      snackbar.notify(submitImmediately ? 'Department created & submitted!' : 'Department saved as Draft.')
    }
    dialogOpen.value = false
    await Promise.all([fetchList(), loadParents()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiDepartment) => {
  if (!confirm(`Delete draft department ${item.code}?`)) return
  try {
    await api.delete(`/mi/core/departments/${item.id}`)
    snackbar.notify('Draft department deleted.')
    await Promise.all([fetchList(), loadParents()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiDepartment, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/departments/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/departments/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Department ${ep} completed.`)
    }
    promptOpen.value = false
    await Promise.all([fetchList(), loadParents()])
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

onMounted(() => {
  loadParents()
  fetchList()
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Department"
      subtitle="Organizational hierarchy tree with unlimited parent-child depth, finance flag, and Restructure utility"
      icon="mdi-sitemap-outline"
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
      <template #header-actions>
        <v-btn
          v-if="auth.hasPermission('MI.CoreMaster.Manage')"
          color="info"
          variant="tonal"
          prepend-icon="mdi-file-tree-outline"
          :loading="restructuring"
          @click="runRestructure"
        >
          Restructure Tree
        </v-btn>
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

        <template #item.name="{ item }">
          <div class="d-flex align-center ga-2 py-2" :style="{ paddingLeft: `${item.depth * 20}px` }">
            <v-icon size="18" :color="item.isGroup ? 'primary' : 'secondary'">
              {{ item.isGroup ? 'mdi-folder-outline' : 'mdi-account-tie-outline' }}
            </v-icon>
            <div>
              <div class="font-weight-semibold">{{ item.name }}</div>
              <div class="text-caption text-medium-emphasis">
                Code: <strong class="mi-mono">{{ item.code }}</strong>
                <span v-if="item.parentCode"> • Parent: {{ item.parentCode }}</span>
              </div>
            </div>
          </div>
        </template>

        <template #item.hierarchyPath="{ item }">
          <v-chip size="x-small" variant="outlined" class="mi-mono">{{ item.hierarchyPath }}</v-chip>
        </template>

        <template #item.isGroup="{ item }">
          <v-chip size="x-small" :color="item.isGroup ? 'primary' : 'secondary'" variant="tonal" class="me-1">
            {{ item.isGroup ? 'Group' : 'Leaf' }}
          </v-chip>
          <span class="text-caption text-medium-emphasis">L{{ item.level }} / D{{ item.depth }}</span>
        </template>

        <template #item.showInFinance="{ item }">
          <v-icon :color="item.showInFinance ? 'success' : 'secondary'" size="18">
            {{ item.showInFinance ? 'mdi-check-circle' : 'mdi-minus-circle-outline' }}
          </v-icon>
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
      :title="editingItem ? `Department — ${editingItem.code}` : 'New Department'"
      subtitle="Parent must be a Group department; Depth & HierarchyPath are computed automatically"
      icon="mdi-sitemap-outline"
      max-width="680"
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
          <v-text-field v-model="form.code" label="Department Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="form.name" label="Department Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-select
            v-model="form.parentId"
            :items="filteredParentOptions"
            :item-title="(p) => `${p.code} — ${p.name} (${p.extra || ''})`"
            item-value="id"
            label="Parent Group Department (blank = Root)"
            variant="outlined"
            density="comfortable"
            clearable
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model.number="form.level" type="number" min="1" label="Level" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-switch v-model="form.isGroup" color="primary" label="Is Group (can have child departments)" hide-details :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-switch v-model="form.showInFinance" color="success" label="Show in Finance Reports" hide-details :disabled="isReadOnly" />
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected department(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
