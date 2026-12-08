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
import type {
  AmlScreeningRunSummary, MiAmlScreeningLog, MiBlackListName, MiClientComplianceLookups,
  MiHighRiskAlertPic, MiHighRiskValue,
} from '@/types/miClientCompliance'

type AmlTab = 'blacklist' | 'high-risk-values' | 'alert-pics' | 'screening-logs'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<AmlTab>('blacklist')
const lookups = ref<MiClientComplianceLookups | null>(null)
const loading = ref(false)
const saving = ref(false)

const blackListItems = ref<MiBlackListName[]>([])
const blackListTotal = ref(0)
const blackListCounts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })

const highRiskItems = ref<MiHighRiskValue[]>([])
const highRiskTotal = ref(0)
const highRiskCounts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })

const picItems = ref<MiHighRiskAlertPic[]>([])
const picTotal = ref(0)
const picCounts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })

const screeningLogs = ref<MiAmlScreeningLog[]>([])

const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const currentCounts = computed(() =>
  activeTab.value === 'blacklist' ? blackListCounts.value
    : activeTab.value === 'high-risk-values' ? highRiskCounts.value
      : activeTab.value === 'alert-pics' ? picCounts.value
        : blackListCounts.value)

// Typed modals
const blDialog = ref(false)
const editingBl = ref<MiBlackListName | null>(null)
const blForm = ref({
  refDocNo: '', watchlistTypeCode: 'DTTOT', name: '', nameAlias: '', identityTypeCode: 'KTP',
  identityNumber: '', passportNumber: '', npwpNo: '', birthPlace: '', birthDate: null as string | null,
  nationalityCode: 'ID', genderCode: 'M', occupation: '', address: '', bankName: '', bankAccountNo: '',
  sourceData: 'PPATK / UN', listedDate: new Date().toISOString().slice(0, 10) as string | null,
  expiredDate: null as string | null, description: '',
})

const hrDialog = ref(false)
const editingHr = ref<MiHighRiskValue | null>(null)
const hrForm = ref({ parameterCategory: 'Occupation', code: '', label: '', isHighRisk: true, kycScore: 9, riskCddLevel: 'HIGH', remarks: '' })

const picDialog = ref(false)
const editingPic = ref<MiHighRiskAlertPic | null>(null)
const picForm = ref({ fundId: null as string | null, userId: null as string | null, alertCategory: 'ALL', remarks: '' })

// Screening Engine & Excel Import dialogs
const screenDialog = ref(false)
const screeningRunning = ref(false)
const screenForm = ref({ targetScope: 'ALL', thresholdPercent: 70, watchlistTypeCode: null as string | null })
const lastScreeningResult = ref<AmlScreeningRunSummary | null>(null)

const importDialog = ref(false)
const importFile = ref<File | File[] | null>(null)
const importSubmit = ref(false)
const importing = ref(false)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTargetId = ref<string | null>(null)
const promptTargetLabel = ref('')
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []
const endpointBase = () => `/mi/compliance/aml/${activeTab.value === 'screening-logs' ? 'blacklist' : activeTab.value}`

const blHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '135px' },
  { title: 'Type', key: 'watchlistTypeCode', width: '115px' },
  { title: 'Listed Name & Alias', key: 'name', width: '250px' },
  { title: 'ID / Nationality', key: 'identityNumber', width: '165px' },
  { title: 'Source / Listed', key: 'sourceData', width: '155px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]
const hrHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '135px' },
  { title: 'Category', key: 'parameterCategory', width: '140px' },
  { title: 'Code & Label', key: 'code', width: '230px' },
  { title: 'AML Score / Level', key: 'kycScore', width: '165px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]
const picHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '135px' },
  { title: 'Fund', key: 'fundCode', width: '230px' },
  { title: 'Compliance PIC User', key: 'username', width: '220px' },
  { title: 'Alert Category', key: 'alertCategory', width: '140px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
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

    if (activeTab.value === 'blacklist') {
      const { data } = await api.get<ApiResponse<MiListResult<MiBlackListName>>>('/mi/compliance/aml/blacklist', { params })
      blackListItems.value = data.data.page.items; blackListTotal.value = data.data.page.totalCount
      blackListCounts.value = data.data.counts; stepCount.value = data.data.approvalStepCount || 1
    } else if (activeTab.value === 'high-risk-values') {
      const { data } = await api.get<ApiResponse<MiListResult<MiHighRiskValue>>>('/mi/compliance/aml/high-risk-values', { params })
      highRiskItems.value = data.data.page.items; highRiskTotal.value = data.data.page.totalCount
      highRiskCounts.value = data.data.counts; stepCount.value = data.data.approvalStepCount || 1
    } else if (activeTab.value === 'alert-pics') {
      const { data } = await api.get<ApiResponse<MiListResult<MiHighRiskAlertPic>>>('/mi/compliance/aml/alert-pics', { params })
      picItems.value = data.data.page.items; picTotal.value = data.data.page.totalCount
      picCounts.value = data.data.counts; stepCount.value = data.data.approvalStepCount || 1
    } else {
      const { data } = await api.get<ApiResponse<MiAmlScreeningLog[]>>('/mi/compliance/aml/blacklist/screening-logs', { params: { top: 150 } })
      screeningLogs.value = data.data
    }
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load AML data', 'error')
  } finally { loading.value = false }
}

const openCreate = () => {
  if (activeTab.value === 'high-risk-values') {
    editingHr.value = null
    hrForm.value = { parameterCategory: 'Occupation', code: '', label: '', isHighRisk: true, kycScore: 9, riskCddLevel: 'HIGH', remarks: '' }
    hrDialog.value = true
  } else if (activeTab.value === 'alert-pics') {
    editingPic.value = null
    picForm.value = { fundId: null, userId: null, alertCategory: 'ALL', remarks: '' }
    picDialog.value = true
  } else {
    editingBl.value = null
    blForm.value = {
      refDocNo: '', watchlistTypeCode: 'DTTOT', name: '', nameAlias: '', identityTypeCode: 'KTP',
      identityNumber: '', passportNumber: '', npwpNo: '', birthPlace: '', birthDate: null,
      nationalityCode: 'ID', genderCode: 'M', occupation: '', address: '', bankName: '', bankAccountNo: '',
      sourceData: 'PPATK / UN', listedDate: new Date().toISOString().slice(0, 10), expiredDate: null, description: '',
    }
    blDialog.value = true
  }
}

const openEditBl = (item: MiBlackListName) => {
  editingBl.value = item
  blForm.value = {
    refDocNo: item.refDocNo ?? '', watchlistTypeCode: item.watchlistTypeCode, name: item.name,
    nameAlias: item.nameAlias ?? '', identityTypeCode: item.identityTypeCode ?? 'KTP',
    identityNumber: item.identityNumber ?? '', passportNumber: item.passportNumber ?? '',
    npwpNo: item.npwpNo ?? '', birthPlace: item.birthPlace ?? '', birthDate: item.birthDate ?? null,
    nationalityCode: item.nationalityCode ?? 'ID', genderCode: item.genderCode ?? 'M',
    occupation: item.occupation ?? '', address: item.address ?? '', bankName: item.bankName ?? '',
    bankAccountNo: item.bankAccountNo ?? '', sourceData: item.sourceData ?? '',
    listedDate: item.listedDate ?? null, expiredDate: item.expiredDate ?? null, description: item.description ?? '',
  }
  blDialog.value = true
}
const openEditHr = (item: MiHighRiskValue) => {
  editingHr.value = item
  hrForm.value = { parameterCategory: item.parameterCategory, code: item.code, label: item.label, isHighRisk: item.isHighRisk, kycScore: item.kycScore, riskCddLevel: item.riskCddLevel, remarks: item.remarks ?? '' }
  hrDialog.value = true
}
const openEditPic = (item: MiHighRiskAlertPic) => {
  editingPic.value = item
  picForm.value = { fundId: item.fundId, userId: item.userId, alertCategory: item.alertCategory, remarks: item.remarks ?? '' }
  picDialog.value = true
}

const saveBl = async (submitImmediately: boolean) => {
  if (!blForm.value.name.trim()) return
  saving.value = true
  try {
    const payload = { ...blForm.value, birthDate: blForm.value.birthDate || null, listedDate: blForm.value.listedDate || null, expiredDate: blForm.value.expiredDate || null, submitImmediately }
    if (editingBl.value) {
      await api.put(`/mi/compliance/aml/blacklist/${editingBl.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/aml/blacklist/${editingBl.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/compliance/aml/blacklist', payload)
    snackbar.notify('Watchlist entry saved.')
    blDialog.value = false
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
  finally { saving.value = false }
}

const saveHr = async (submitImmediately: boolean) => {
  if (!hrForm.value.code.trim() || !hrForm.value.label.trim()) return
  saving.value = true
  try {
    const payload = { ...hrForm.value, submitImmediately }
    if (editingHr.value) {
      await api.put(`/mi/compliance/aml/high-risk-values/${editingHr.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/aml/high-risk-values/${editingHr.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/compliance/aml/high-risk-values', payload)
    snackbar.notify('High-Risk Parameter saved.')
    hrDialog.value = false
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
  finally { saving.value = false }
}

const savePic = async (submitImmediately: boolean) => {
  if (!picForm.value.fundId || !picForm.value.userId) return
  saving.value = true
  try {
    const payload = { ...picForm.value, submitImmediately }
    if (editingPic.value) {
      await api.put(`/mi/compliance/aml/alert-pics/${editingPic.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/aml/alert-pics/${editingPic.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/compliance/aml/alert-pics', payload)
    snackbar.notify('Compliance Alert PIC saved.')
    picDialog.value = false
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
  finally { saving.value = false }
}

const downloadTemplate = async () => {
  try {
    const resp = await api.get('/mi/compliance/aml/blacklist/template', { responseType: 'blob' })
    const url = URL.createObjectURL(resp.data)
    const a = document.createElement('a'); a.href = url; a.download = 'AML_Watchlist_Template.xlsx'; a.click()
    URL.revokeObjectURL(url)
  } catch { snackbar.notify('Failed to download template', 'error') }
}

const runImportExcel = async () => {
  const file = Array.isArray(importFile.value) ? importFile.value[0] : importFile.value
  if (!file) return
  importing.value = true
  try {
    const fd = new FormData(); fd.append('file', file)
    const { data } = await api.post<ApiResponse<{ importedCount: number; skippedCount: number }>>(
      `/mi/compliance/aml/blacklist/import?submitImmediately=${importSubmit.value}`,
      fd, { headers: { 'Content-Type': 'multipart/form-data' } },
    )
    snackbar.notify(`Imported ${data.data.importedCount} watchlist rows (${data.data.skippedCount} skipped).`)
    importDialog.value = false; importFile.value = null
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Import failed', 'error') }
  finally { importing.value = false }
}

const executeScreening = async () => {
  screeningRunning.value = true
  try {
    const { data } = await api.post<ApiResponse<AmlScreeningRunSummary>>('/mi/compliance/aml/blacklist/run-screening', screenForm.value)
    lastScreeningResult.value = data.data
    snackbar.notify(`Screening ${data.data.batchCode}: ${data.data.totalClientsEvaluated} evaluated, ${data.data.watchlistHitCount} watchlist hit(s), ${data.data.highRiskFlaggedCount} high-risk.`)
    if (activeTab.value === 'screening-logs') await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Screening run failed', 'error')
  } finally { screeningRunning.value = false }
}

const deleteRow = async (id: string, label: string) => {
  if (!confirm(`Delete draft ${label}?`)) return
  try {
    await api.delete(`${endpointBase()}/${id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error') }
}

const openWorkflowPrompt = (id: string, label: string, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTargetId.value = id; promptTargetLabel.value = label; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTargetId.value = null; promptTargetLabel.value = `${selectedIds.value.length} selected row(s)`; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>(`${endpointBase()}/bulk`, {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTargetId.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`${endpointBase()}/${promptTargetId.value}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Workflow ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error') }
  finally { promptLoading.value = false }
}

watch([activeTab, activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="AML Watchlist & High-Risk Compliance"
      subtitle="DTTOT / PPATK / UN Sanctions watchlist, Excel import, Levenshtein Fuzzy Screening Engine, AML CDD High-Risk Parameters & Compliance Alert PIC"
      icon="mdi-shield-alert-outline"
      :counts="currentCounts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.ClientCompliance.Create') && activeTab !== 'screening-logs'"
      :can-submit="auth.hasPermission('MI.ClientCompliance.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.ClientCompliance.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #extra-actions>
        <v-btn variant="tonal" color="secondary" size="small" prepend-icon="mdi-file-excel-outline" @click="importDialog = true">Import Excel</v-btn>
        <v-btn v-if="auth.hasPermission('MI.ClientCompliance.Manage')" variant="flat" color="error" size="small" prepend-icon="mdi-radar" @click="screenDialog = true">
          Run AML Screening
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" density="compact" class="border-b">
        <v-tab value="blacklist" prepend-icon="mdi-account-cancel-outline">Watchlist (DTTOT/PEP/OFAC)</v-tab>
        <v-tab value="high-risk-values" prepend-icon="mdi-alert-octagram-outline">High-Risk Parameters</v-tab>
        <v-tab value="alert-pics" prepend-icon="mdi-bell-ring-outline">Compliance Alert PIC</v-tab>
        <v-tab value="screening-logs" prepend-icon="mdi-history">Screening Logs</v-tab>
      </v-tabs>

      <!-- Tab 1: Watchlist -->
      <v-data-table-server
        v-if="activeTab === 'blacklist'"
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="blHeaders" :items="blackListItems" :items-length="blackListTotal" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.watchlistTypeCode="{ item }"><v-chip size="x-small" color="error" variant="tonal">{{ item.watchlistTypeCode }}</v-chip></template>
        <template #item.name="{ item }">
          <div class="font-weight-semibold">{{ item.name }}</div>
          <div v-if="item.nameAlias" class="text-caption text-medium-emphasis">Alias: {{ item.nameAlias }}</div>
        </template>
        <template #item.identityNumber="{ item }"><span class="mi-mono text-caption">{{ item.identityNumber || item.passportNumber || '—' }} ({{ item.nationalityCode || '—' }})</span></template>
        <template #item.sourceData="{ item }"><div class="text-caption">{{ item.sourceData || '—' }}<div class="mi-mono text-medium-emphasis">{{ item.listedDate || '' }}</div></div></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEditBl(item)" @delete="deleteRow(item.id, item.name)" @workflow="openWorkflowPrompt(item.id, item.name, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>

      <!-- Tab 2: High-Risk Values -->
      <v-data-table-server
        v-else-if="activeTab === 'high-risk-values'"
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="hrHeaders" :items="highRiskItems" :items-length="highRiskTotal" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.parameterCategory="{ item }"><v-chip size="x-small" color="info" variant="tonal">{{ item.parameterCategory }}</v-chip></template>
        <template #item.code="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.code }}</span> — <span class="text-caption">{{ item.label }}</span></template>
        <template #item.kycScore="{ item }">
          <span class="mi-mono font-weight-bold mr-2">{{ item.kycScore }}</span>
          <v-chip size="x-small" :color="item.isHighRisk ? 'error' : 'success'" variant="flat">{{ item.riskCddLevel }}</v-chip>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEditHr(item)" @delete="deleteRow(item.id, item.code)" @workflow="openWorkflowPrompt(item.id, item.code, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>

      <!-- Tab 3: Alert PIC -->
      <v-data-table-server
        v-else-if="activeTab === 'alert-pics'"
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="picHeaders" :items="picItems" :items-length="picTotal" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.fundCode="{ item }"><strong class="mi-mono text-primary">{{ item.fundCode }}</strong><div class="text-caption">{{ item.fundName }}</div></template>
        <template #item.username="{ item }"><strong>{{ item.fullName }}</strong><div class="mi-mono text-caption text-medium-emphasis">@{{ item.username }}</div></template>
        <template #item.alertCategory="{ item }"><v-chip size="x-small" color="warning" variant="tonal">{{ item.alertCategory }}</v-chip></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEditPic(item)" @delete="deleteRow(item.id, item.username)" @workflow="openWorkflowPrompt(item.id, item.username, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>

      <!-- Tab 4: Screening Audit Logs -->
      <div v-else class="pa-3">
        <v-table density="compact">
          <thead>
            <tr>
              <th>Batch</th>
              <th>Scope</th>
              <th>Investor</th>
              <th>Watchlist Match</th>
              <th class="text-end">Match %</th>
              <th class="text-end">AML Score</th>
              <th>CDD Level</th>
              <th>Reasons</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="log in screeningLogs" :key="log.id">
              <td class="mi-mono text-caption">{{ log.batchCode }}</td>
              <td><v-chip size="x-small" variant="outlined">{{ log.targetScope }}</v-chip></td>
              <td><strong class="mi-mono">{{ log.clientCode }}</strong> — <span class="text-caption">{{ log.clientName }}</span></td>
              <td class="text-caption">
                <span v-if="log.matchedWatchlistName" class="text-error font-weight-semibold">{{ log.matchedWatchlistName }} ({{ log.matchedWatchlistType }})</span>
                <span v-else class="text-medium-emphasis">—</span>
              </td>
              <td class="text-end mi-mono font-weight-bold" :class="log.similarityPercent >= log.thresholdUsed ? 'text-error' : ''">{{ log.similarityPercent }}%</td>
              <td class="text-end mi-mono">{{ log.calculatedAmlScore }}</td>
              <td><v-chip size="x-small" :color="log.calculatedRiskLevel === 'HIGH' ? 'error' : log.calculatedRiskLevel === 'MEDIUM' ? 'warning' : 'success'" variant="flat">{{ log.calculatedRiskLevel || '—' }}</v-chip></td>
              <td class="text-caption">{{ log.highRiskReasons || '—' }}</td>
            </tr>
            <tr v-if="screeningLogs.length === 0">
              <td colspan="8" class="text-center text-caption text-medium-emphasis py-6">No AML screening runs recorded yet. Click "Run AML Screening" above to evaluate investors.</td>
            </tr>
          </tbody>
        </v-table>
      </div>
    </v-card>

    <!-- Modal 1: Watchlist -->
    <MiModalShell v-model="blDialog" :title="editingBl ? `Watchlist — ${editingBl.name}` : 'New Watchlist Entry'" icon="mdi-account-cancel-outline" max-width="860" :document-number="editingBl?.documentNumber" :status="editingBl?.approvalStatus" :loading="saving" :read-only="!!editingBl && editingBl.approvalStatus !== 'Draft'">
      <v-row dense>
        <v-col cols="12" sm="4"><v-select v-model="blForm.watchlistTypeCode" :items="mv('BlackListType')" item-title="label" item-value="code" label="Watchlist Type *" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.refDocNo" label="Ref Decree / Doc No" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.sourceData" label="Source (PPATK / UN / OFAC)" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="blForm.name" label="Full Listed Name *" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="blForm.nameAlias" label="Known Aliases" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.identityNumber" label="Identity / KTP No" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.passportNumber" label="Passport No" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.nationalityCode" label="Nationality Code" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.listedDate" type="date" label="Listed Date" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="8"><v-text-field v-model="blForm.description" label="Description / Sanction Details" variant="outlined" density="compact" :disabled="!!editingBl && editingBl.approvalStatus !== 'Draft'" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" @click="blDialog = false">Close</v-btn>
        <v-btn v-if="!editingBl || editingBl.approvalStatus === 'Draft'" variant="tonal" color="primary" :loading="saving" @click="saveBl(false)">Save Draft</v-btn>
        <v-btn v-if="(!editingBl || editingBl.approvalStatus === 'Draft') && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" :loading="saving" @click="saveBl(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Modal 2: High-Risk Value -->
    <MiModalShell v-model="hrDialog" :title="editingHr ? `High-Risk Parameter — ${editingHr.code}` : 'New High-Risk Parameter'" icon="mdi-alert-octagram-outline" max-width="680" :document-number="editingHr?.documentNumber" :status="editingHr?.approvalStatus" :loading="saving" :read-only="!!editingHr && editingHr.approvalStatus !== 'Draft'">
      <v-row dense>
        <v-col cols="12" sm="5"><v-select v-model="hrForm.parameterCategory" :items="['Occupation', 'HRBusiness', 'Province', 'Country', 'Product', 'Channel']" label="Parameter Category *" variant="outlined" density="compact" :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="hrForm.code" label="Code *" variant="outlined" density="compact" :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="4"><v-switch v-model="hrForm.isHighRisk" label="Flag High-Risk" color="error" density="compact" hide-details :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="hrForm.label" label="Label *" variant="outlined" density="compact" :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="6" sm="3"><v-text-field v-model.number="hrForm.kycScore" type="number" step="0.5" label="AML Score (0-9)" variant="outlined" density="compact" :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="6" sm="3"><v-select v-model="hrForm.riskCddLevel" :items="['LOW', 'MEDIUM', 'HIGH']" label="CDD Level" variant="outlined" density="compact" :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12"><v-text-field v-model="hrForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="!!editingHr && editingHr.approvalStatus !== 'Draft'" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" @click="hrDialog = false">Close</v-btn>
        <v-btn v-if="!editingHr || editingHr.approvalStatus === 'Draft'" variant="tonal" color="primary" :loading="saving" @click="saveHr(false)">Save Draft</v-btn>
        <v-btn v-if="(!editingHr || editingHr.approvalStatus === 'Draft') && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" :loading="saving" @click="saveHr(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Modal 3: Alert PIC -->
    <MiModalShell v-model="picDialog" :title="editingPic ? `Alert PIC — ${editingPic.username}` : 'New Compliance Alert PIC'" icon="mdi-bell-ring-outline" max-width="640" :document-number="editingPic?.documentNumber" :status="editingPic?.approvalStatus" :loading="saving" :read-only="!!editingPic && editingPic.approvalStatus !== 'Draft'">
      <v-row dense>
        <v-col cols="12"><v-autocomplete v-model="picForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="!!editingPic && editingPic.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12"><v-autocomplete v-model="picForm.userId" :items="lookups?.users ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Compliance PIC User *" variant="outlined" density="compact" :disabled="!!editingPic && editingPic.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="5"><v-select v-model="picForm.alertCategory" :items="['ALL', 'WATCHLIST', 'HIGH_RISK_KYC', 'PEP']" label="Alert Category" variant="outlined" density="compact" :disabled="!!editingPic && editingPic.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="7"><v-text-field v-model="picForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="!!editingPic && editingPic.approvalStatus !== 'Draft'" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" @click="picDialog = false">Close</v-btn>
        <v-btn v-if="!editingPic || editingPic.approvalStatus === 'Draft'" variant="tonal" color="primary" :loading="saving" @click="savePic(false)">Save Draft</v-btn>
        <v-btn v-if="(!editingPic || editingPic.approvalStatus === 'Draft') && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" :loading="saving" @click="savePic(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Dialog: Run AML Fuzzy Screening Engine -->
    <v-dialog v-model="screenDialog" max-width="820">
      <v-card class="materio-card">
        <v-card-title class="d-flex align-center ga-2 pa-4">
          <v-icon color="error">mdi-radar</v-icon>
          <span>Run AML Fuzzy Watchlist Screening & CDD Risk Engine</span>
        </v-card-title>
        <v-divider />
        <v-card-text class="pa-4">
          <v-row dense class="mb-2">
            <v-col cols="12" sm="4"><v-select v-model="screenForm.targetScope" :items="['ALL', 'DIRECT', 'APERD']" label="Target Investors" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="screenForm.thresholdPercent" type="number" min="40" max="100" label="Fuzzy Threshold (%)" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" sm="4"><v-select v-model="screenForm.watchlistTypeCode" :items="mv('BlackListType')" item-title="label" item-value="code" label="Watchlist Filter (Optional)" clearable variant="outlined" density="compact" /></v-col>
          </v-row>
          <v-btn color="error" variant="flat" prepend-icon="mdi-play" :loading="screeningRunning" @click="executeScreening">Execute Screening Batch</v-btn>

          <div v-if="lastScreeningResult" class="mt-4">
            <v-alert :type="lastScreeningResult.watchlistHitCount > 0 ? 'error' : 'success'" variant="tonal" density="compact" class="mb-3">
              Batch <strong>{{ lastScreeningResult.batchCode }}</strong>:
              Evaluated <strong>{{ lastScreeningResult.totalClientsEvaluated }}</strong> investor(s) —
              Watchlist Hits: <strong>{{ lastScreeningResult.watchlistHitCount }}</strong> |
              High-Risk Flagged: <strong>{{ lastScreeningResult.highRiskFlaggedCount }}</strong>
            </v-alert>
            <v-table v-if="lastScreeningResult.findings.length > 0" density="compact">
              <thead><tr><th>Investor</th><th>Matched Watchlist</th><th class="text-end">Sim %</th><th class="text-end">AML Score</th><th>CDD</th></tr></thead>
              <tbody>
                <tr v-for="f in lastScreeningResult.findings" :key="f.id">
                  <td><strong class="mi-mono">{{ f.clientCode }}</strong> — {{ f.clientName }}</td>
                  <td class="text-caption">{{ f.matchedWatchlistName || 'High-Risk Attribute Only' }}</td>
                  <td class="text-end mi-mono font-weight-bold">{{ f.similarityPercent }}%</td>
                  <td class="text-end mi-mono">{{ f.calculatedAmlScore }}</td>
                  <td><v-chip size="x-small" :color="f.calculatedRiskLevel === 'HIGH' ? 'error' : 'warning'" variant="flat">{{ f.calculatedRiskLevel }}</v-chip></td>
                </tr>
              </tbody>
            </v-table>
          </div>
        </v-card-text>
        <v-card-actions class="justify-end pa-3">
          <v-btn variant="tonal" @click="screenDialog = false">Close</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dialog: Excel Import -->
    <v-dialog v-model="importDialog" max-width="560">
      <v-card class="materio-card">
        <v-card-title class="pa-4">Import AML Watchlist (.xlsx)</v-card-title>
        <v-divider />
        <v-card-text class="pa-4">
          <v-btn variant="tonal" color="primary" size="small" prepend-icon="mdi-download" class="mb-3" @click="downloadTemplate">Download Excel Template</v-btn>
          <v-file-input v-model="importFile" accept=".xlsx" label="Select Watchlist .xlsx File" variant="outlined" density="compact" prepend-icon="" prepend-inner-icon="mdi-file-excel" show-size />
          <v-switch v-model="importSubmit" label="Submit imported rows for approval immediately" color="primary" density="compact" hide-details />
        </v-card-text>
        <v-card-actions class="justify-end pa-3">
          <v-btn variant="tonal" @click="importDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" :loading="importing" :disabled="!importFile" @click="runImportExcel">Import</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1" :target-label="promptTargetLabel" :loading="promptLoading" @confirm="executeWorkflow" />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
