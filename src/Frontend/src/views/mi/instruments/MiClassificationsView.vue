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
import type { MiIndustry, MiInstrumentMarketLookups, MiSector, MiSubIndustry, MiSubSector } from '@/types/miInstrumentMarket'

type TabKey = 'sectors' | 'sub-sectors' | 'industries' | 'sub-industries'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<TabKey>('sectors')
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

const items = ref<(MiSector | MiSubSector | MiIndustry | MiSubIndustry)[]>([])
const lookups = ref<MiInstrumentMarketLookups | null>(null)

const dialogOpen = ref(false)
const editingItem = ref<any>(null)
const form = ref({ parentId: '' as string, code: '', name: '', description: '' })

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<any>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const tabMeta = computed(() => {
  switch (activeTab.value) {
    case 'sectors': return { label: 'Sector', parentLabel: '', parentField: '' }
    case 'sub-sectors': return { label: 'Sub Sector', parentLabel: 'Parent Sector *', parentField: 'sectorId' }
    case 'industries': return { label: 'Industry', parentLabel: 'Parent Sub Sector *', parentField: 'subSectorId' }
    case 'sub-industries': return { label: 'Sub Industry', parentLabel: 'Parent Industry *', parentField: 'industryId' }
  }
})

const parentOptions = computed(() => {
  if (!lookups.value) return []
  if (activeTab.value === 'sub-sectors') return lookups.value.sectors
  if (activeTab.value === 'industries') return lookups.value.subSectors
  if (activeTab.value === 'sub-industries') return lookups.value.industries
  return []
})

const headers = computed(() => {
  const cols: any[] = [
    { title: 'Doc No', key: 'documentNumber', width: '150px' },
    { title: 'Code', key: 'code', width: '140px' },
    { title: `${tabMeta.value.label} Name`, key: 'name' },
  ]
  if (activeTab.value !== 'sectors') {
    cols.push({ title: 'Parent Hierarchy', key: 'parentInfo', width: '210px' })
  }
  cols.push(
    { title: 'Status', key: 'approvalStatus', width: '145px' },
    { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
  )
  return cols
})

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => {
  const base = !!form.value.code.trim() && !!form.value.name.trim()
  return activeTab.value === 'sectors' ? base : base && !!form.value.parentId
})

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
    const { data } = await api.get<ApiResponse<MiListResult<any>>>(`/mi/instruments/classifications/${activeTab.value}`, { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load classification records', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = { parentId: '', code: '', name: '', description: '' }
  dialogOpen.value = true
}

const openEdit = (item: any) => {
  editingItem.value = item
  form.value = {
    parentId: tabMeta.value.parentField ? (item[tabMeta.value.parentField] ?? '') : '',
    code: item.code,
    name: item.name,
    description: item.description ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload: Record<string, unknown> = {
      code: form.value.code,
      name: form.value.name,
      description: form.value.description || null,
      submitImmediately,
    }
    if (tabMeta.value.parentField) payload[tabMeta.value.parentField] = form.value.parentId

    const base = `/mi/instruments/classifications/${activeTab.value}`
    if (editingItem.value) {
      await api.put(`${base}/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`${base}/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? `${tabMeta.value.label} updated & submitted!` : `Draft ${tabMeta.value.label} updated.`)
    } else {
      await api.post(base, payload)
      snackbar.notify(submitImmediately ? `${tabMeta.value.label} created & submitted!` : `${tabMeta.value.label} saved as Draft.`)
    }
    dialogOpen.value = false
    await Promise.all([fetchList(), loadLookups()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: any) => {
  if (!confirm(`Delete draft ${tabMeta.value.label} ${item.code}?`)) return
  try {
    await api.delete(`/mi/instruments/classifications/${activeTab.value}/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: any, action: WorkflowPromptAction) => {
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
  const base = `/mi/instruments/classifications/${activeTab.value}`
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>(`${base}/bulk`, {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`${base}/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
      snackbar.notify(`${tabMeta.value.label} ${promptAction.value.toLowerCase()} completed.`)
    }
    promptOpen.value = false
    await Promise.all([fetchList(), loadLookups()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeTab, activeStatus, search], () => {
  page.value = 1
  fetchList()
})

onMounted(() => {
  loadLookups()
  fetchList()
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Classification Setup"
      subtitle="4-level IDX-IC instrument taxonomy: Sector → Sub Sector → Industry → Sub Industry"
      icon="mdi-sitemap-outline"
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
        <v-tab value="sectors" prepend-icon="mdi-domain">Sector</v-tab>
        <v-tab value="sub-sectors" prepend-icon="mdi-file-tree-outline">Sub Sector</v-tab>
        <v-tab value="industries" prepend-icon="mdi-factory">Industry</v-tab>
        <v-tab value="sub-industries" prepend-icon="mdi-tag-multiple-outline">Sub Industry</v-tab>
      </v-tabs>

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
        <template #item.parentInfo="{ item }">
          <v-chip v-if="activeTab === 'sub-sectors'" size="x-small" color="primary" variant="tonal" class="mi-mono">
            {{ (item as MiSubSector).sectorCode }} — {{ (item as MiSubSector).sectorName }}
          </v-chip>
          <v-chip v-else-if="activeTab === 'industries'" size="x-small" color="info" variant="tonal" class="mi-mono">
            {{ (item as MiIndustry).sectorCode }} / {{ (item as MiIndustry).subSectorCode }}
          </v-chip>
          <v-chip v-else-if="activeTab === 'sub-industries'" size="x-small" color="secondary" variant="tonal" class="mi-mono">
            {{ (item as MiSubIndustry).subSectorCode }} / {{ (item as MiSubIndustry).industryCode }}
          </v-chip>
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
      :title="editingItem ? `${tabMeta.label} — ${editingItem.code}` : `New ${tabMeta.label}`"
      subtitle="Instrument classification hierarchy node"
      icon="mdi-sitemap-outline"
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
        <v-col v-if="activeTab !== 'sectors'" cols="12">
          <v-autocomplete
            v-model="form.parentId"
            :items="parentOptions"
            item-value="id"
            :item-title="(x: any) => `${x.code} — ${x.name}`"
            :label="tabMeta.parentLabel"
            variant="outlined"
            density="comfortable"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.code" label="Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="form.name" label="Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-textarea v-model="form.description" label="Description" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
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
