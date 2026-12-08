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
  MiClientComplianceLookups, MiFundRiskProfile, MiKycRiskProfileScore, MiRiskProfileScore,
} from '@/types/miClientCompliance'

type RiskTab = 'appetite' | 'kyc-cdd' | 'fund-profiles'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<RiskTab>('appetite')
const lookups = ref<MiClientComplianceLookups | null>(null)
const loading = ref(false)
const saving = ref(false)

// Tab 1: Risk Appetite Scores
const appetiteItems = ref<MiRiskProfileScore[]>([])
const appetiteTotal = ref(0)
const appetiteCounts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })

// Tab 2: AML CDD Risk Scores
const cddItems = ref<MiKycRiskProfileScore[]>([])
const cddTotal = ref(0)
const cddCounts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })

// Tab 3: Fund Risk Profiles
const fundRiskItems = ref<MiFundRiskProfile[]>([])
const fundRiskTotal = ref(0)
const fundRiskCounts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })

const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const currentCounts = computed(() =>
  activeTab.value === 'appetite' ? appetiteCounts.value : activeTab.value === 'kyc-cdd' ? cddCounts.value : fundRiskCounts.value)

// Typed dialog states per tab
const appetiteDialog = ref(false)
const editingAppetite = ref<MiRiskProfileScore | null>(null)
const appetiteForm = ref({ investorType: 1, fromValue: 0, toValue: 10, riskProfileCode: 'CONSERVATIVE', riskProfileLabel: 'Conservative', remarks: '' })

const cddDialog = ref(false)
const editingCdd = ref<MiKycRiskProfileScore | null>(null)
const cddForm = ref({ fromValue: 0, toValue: 3.5, kycRiskLevelCode: 'LOW', kycRiskLevelLabel: 'Low Risk (SDD)', remarks: '' })

const fundRiskDialog = ref(false)
const editingFundRisk = ref<MiFundRiskProfile | null>(null)
const fundRiskForm = ref({ fundId: null as string | null, riskProfileCode: 'MODERATE', riskProfileLabel: 'Moderate', remarks: '' })

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTargetId = ref<string | null>(null)
const promptTargetLabel = ref('')
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []
const endpointBase = () => `/mi/compliance/risk-scores/${activeTab.value}`

const appetiteHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Investor Type', key: 'investorType', width: '130px' },
  { title: 'Score Range', key: 'fromValue', width: '150px' },
  { title: 'Risk Profile', key: 'riskProfileCode', width: '210px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]
const cddHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'AML Score Range', key: 'fromValue', width: '160px' },
  { title: 'AML CDD Level', key: 'kycRiskLevelCode', width: '240px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]
const fundRiskHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Fund', key: 'fundCode', width: '250px' },
  { title: 'Assigned Risk Level', key: 'riskProfileCode', width: '200px' },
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
    if (activeTab.value === 'appetite') {
      const { data } = await api.get<ApiResponse<MiListResult<MiRiskProfileScore>>>('/mi/compliance/risk-scores/appetite', { params })
      appetiteItems.value = data.data.page.items; appetiteTotal.value = data.data.page.totalCount
      appetiteCounts.value = data.data.counts; stepCount.value = data.data.approvalStepCount || 1
    } else if (activeTab.value === 'kyc-cdd') {
      const { data } = await api.get<ApiResponse<MiListResult<MiKycRiskProfileScore>>>('/mi/compliance/risk-scores/kyc-cdd', { params })
      cddItems.value = data.data.page.items; cddTotal.value = data.data.page.totalCount
      cddCounts.value = data.data.counts; stepCount.value = data.data.approvalStepCount || 1
    } else {
      const { data } = await api.get<ApiResponse<MiListResult<MiFundRiskProfile>>>('/mi/compliance/risk-scores/fund-profiles', { params })
      fundRiskItems.value = data.data.page.items; fundRiskTotal.value = data.data.page.totalCount
      fundRiskCounts.value = data.data.counts; stepCount.value = data.data.approvalStepCount || 1
    }
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Risk Setup', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  if (activeTab.value === 'appetite') {
    editingAppetite.value = null
    appetiteForm.value = { investorType: 1, fromValue: 0, toValue: 10, riskProfileCode: 'CONSERVATIVE', riskProfileLabel: 'Conservative', remarks: '' }
    appetiteDialog.value = true
  } else if (activeTab.value === 'kyc-cdd') {
    editingCdd.value = null
    cddForm.value = { fromValue: 0, toValue: 3.5, kycRiskLevelCode: 'LOW', kycRiskLevelLabel: 'Low Risk (SDD)', remarks: '' }
    cddDialog.value = true
  } else {
    editingFundRisk.value = null
    fundRiskForm.value = { fundId: null, riskProfileCode: 'MODERATE', riskProfileLabel: 'Moderate', remarks: '' }
    fundRiskDialog.value = true
  }
}

const openEditAppetite = (item: MiRiskProfileScore) => {
  editingAppetite.value = item
  appetiteForm.value = { investorType: item.investorType, fromValue: item.fromValue, toValue: item.toValue, riskProfileCode: item.riskProfileCode, riskProfileLabel: item.riskProfileLabel, remarks: item.remarks ?? '' }
  appetiteDialog.value = true
}
const openEditCdd = (item: MiKycRiskProfileScore) => {
  editingCdd.value = item
  cddForm.value = { fromValue: item.fromValue, toValue: item.toValue, kycRiskLevelCode: item.kycRiskLevelCode, kycRiskLevelLabel: item.kycRiskLevelLabel, remarks: item.remarks ?? '' }
  cddDialog.value = true
}
const openEditFundRisk = (item: MiFundRiskProfile) => {
  editingFundRisk.value = item
  fundRiskForm.value = { fundId: item.fundId, riskProfileCode: item.riskProfileCode, riskProfileLabel: item.riskProfileLabel, remarks: item.remarks ?? '' }
  fundRiskDialog.value = true
}

const saveAppetite = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    const payload = { ...appetiteForm.value, submitImmediately }
    if (editingAppetite.value) {
      await api.put(`/mi/compliance/risk-scores/appetite/${editingAppetite.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/risk-scores/appetite/${editingAppetite.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/compliance/risk-scores/appetite', payload)
    snackbar.notify('Risk Appetite band saved.')
    appetiteDialog.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally { saving.value = false }
}

const saveCdd = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    const payload = { ...cddForm.value, submitImmediately }
    if (editingCdd.value) {
      await api.put(`/mi/compliance/risk-scores/kyc-cdd/${editingCdd.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/risk-scores/kyc-cdd/${editingCdd.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/compliance/risk-scores/kyc-cdd', payload)
    snackbar.notify('AML CDD band saved.')
    cddDialog.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally { saving.value = false }
}

const saveFundRisk = async (submitImmediately: boolean) => {
  if (!fundRiskForm.value.fundId) return
  saving.value = true
  try {
    const payload = { ...fundRiskForm.value, submitImmediately }
    if (editingFundRisk.value) {
      await api.put(`/mi/compliance/risk-scores/fund-profiles/${editingFundRisk.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/risk-scores/fund-profiles/${editingFundRisk.value.id}/submit`, { remarks: null })
    } else await api.post('/mi/compliance/risk-scores/fund-profiles', payload)
    snackbar.notify('Fund Risk Profile saved.')
    fundRiskDialog.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally { saving.value = false }
}

const deleteRow = async (id: string, label: string) => {
  if (!confirm(`Delete draft ${label}?`)) return
  try {
    await api.delete(`${endpointBase()}/${id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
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
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally { promptLoading.value = false }
}

watch([activeTab, activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Risk Profile & Scoring"
      subtitle="Investor Risk Appetite bands, AML CDD Risk Rating thresholds & Fund Risk Profile mappings"
      icon="mdi-speedometer"
      :counts="currentCounts"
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
      <v-tabs v-model="activeTab" color="primary" density="compact" class="border-b">
        <v-tab value="appetite" prepend-icon="mdi-gauge">Risk Appetite Score</v-tab>
        <v-tab value="kyc-cdd" prepend-icon="mdi-shield-account-outline">AML CDD Risk Score</v-tab>
        <v-tab value="fund-profiles" prepend-icon="mdi-chart-box-outline">Fund Risk Profile</v-tab>
      </v-tabs>

      <v-data-table-server
        v-if="activeTab === 'appetite'"
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="appetiteHeaders" :items="appetiteItems" :items-length="appetiteTotal" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.investorType="{ item }"><v-chip size="x-small" :color="item.investorType === 1 ? 'info' : 'secondary'" variant="tonal">{{ item.investorType === 1 ? 'Individual' : 'Institution' }}</v-chip></template>
        <template #item.fromValue="{ item }"><span class="mi-mono font-weight-semibold">{{ item.fromValue }} – {{ item.toValue }}</span></template>
        <template #item.riskProfileCode="{ item }"><v-chip size="x-small" color="primary" variant="tonal" class="mr-1">{{ item.riskProfileCode }}</v-chip><span class="text-caption">{{ item.riskProfileLabel }}</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEditAppetite(item)" @delete="deleteRow(item.id, item.riskProfileLabel)" @workflow="openWorkflowPrompt(item.id, item.riskProfileLabel, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>

      <v-data-table-server
        v-else-if="activeTab === 'kyc-cdd'"
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="cddHeaders" :items="cddItems" :items-length="cddTotal" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.fromValue="{ item }"><span class="mi-mono font-weight-semibold">{{ item.fromValue }} – {{ item.toValue }}</span></template>
        <template #item.kycRiskLevelCode="{ item }">
          <v-chip size="x-small" :color="item.kycRiskLevelCode === 'HIGH' ? 'error' : item.kycRiskLevelCode === 'MEDIUM' ? 'warning' : 'success'" variant="flat" class="mr-1">{{ item.kycRiskLevelCode }}</v-chip>
          <span class="text-caption">{{ item.kycRiskLevelLabel }}</span>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEditCdd(item)" @delete="deleteRow(item.id, item.kycRiskLevelLabel)" @workflow="openWorkflowPrompt(item.id, item.kycRiskLevelLabel, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>

      <v-data-table-server
        v-else
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="fundRiskHeaders" :items="fundRiskItems" :items-length="fundRiskTotal" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.fundCode="{ item }">
          <div><span class="mi-mono font-weight-bold text-primary">{{ item.fundCode }}</span><div class="text-caption">{{ item.fundName }}</div></div>
        </template>
        <template #item.riskProfileCode="{ item }"><v-chip size="x-small" color="primary" variant="tonal" class="mr-1">{{ item.riskProfileCode }}</v-chip><span class="text-caption">{{ item.riskProfileLabel }}</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEditFundRisk(item)" @delete="deleteRow(item.id, item.fundCode)" @workflow="openWorkflowPrompt(item.id, item.fundCode, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Dialog 1: Appetite -->
    <MiModalShell v-model="appetiteDialog" :title="editingAppetite ? `Risk Appetite — ${editingAppetite.riskProfileLabel}` : 'New Risk Appetite Band'" icon="mdi-gauge" max-width="640" :document-number="editingAppetite?.documentNumber" :status="editingAppetite?.approvalStatus" :loading="saving" :read-only="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'">
      <v-row dense>
        <v-col cols="12" sm="4"><v-select v-model="appetiteForm.investorType" :items="[{ title: 'Individual', value: 1 }, { title: 'Institution', value: 2 }]" label="Investor Type *" variant="outlined" density="compact" :disabled="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="6" sm="4"><v-text-field v-model.number="appetiteForm.fromValue" type="number" step="0.01" label="From Score *" variant="outlined" density="compact" :disabled="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="6" sm="4"><v-text-field v-model.number="appetiteForm.toValue" type="number" step="0.01" label="To Score *" variant="outlined" density="compact" :disabled="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-select v-model="appetiteForm.riskProfileCode" :items="mv('InvestorRiskProfile')" item-title="label" item-value="code" label="Profile Code *" variant="outlined" density="compact" :disabled="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="appetiteForm.riskProfileLabel" label="Display Label *" variant="outlined" density="compact" :disabled="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12"><v-text-field v-model="appetiteForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="!!editingAppetite && editingAppetite.approvalStatus !== 'Draft'" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" @click="appetiteDialog = false">Close</v-btn>
        <v-btn v-if="!editingAppetite || editingAppetite.approvalStatus === 'Draft'" variant="tonal" color="primary" :loading="saving" @click="saveAppetite(false)">Save Draft</v-btn>
        <v-btn v-if="(!editingAppetite || editingAppetite.approvalStatus === 'Draft') && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" :loading="saving" @click="saveAppetite(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Dialog 2: AML CDD -->
    <MiModalShell v-model="cddDialog" :title="editingCdd ? `AML CDD Band — ${editingCdd.kycRiskLevelLabel}` : 'New AML CDD Score Band'" icon="mdi-shield-account-outline" max-width="640" :document-number="editingCdd?.documentNumber" :status="editingCdd?.approvalStatus" :loading="saving" :read-only="!!editingCdd && editingCdd.approvalStatus !== 'Draft'">
      <v-row dense>
        <v-col cols="6"><v-text-field v-model.number="cddForm.fromValue" type="number" step="0.01" label="From AML Score *" variant="outlined" density="compact" :disabled="!!editingCdd && editingCdd.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="6"><v-text-field v-model.number="cddForm.toValue" type="number" step="0.01" label="To AML Score *" variant="outlined" density="compact" :disabled="!!editingCdd && editingCdd.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-select v-model="cddForm.kycRiskLevelCode" :items="mv('KYCRiskProfile')" item-title="label" item-value="code" label="CDD Level Code *" variant="outlined" density="compact" :disabled="!!editingCdd && editingCdd.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="cddForm.kycRiskLevelLabel" label="Display Label *" variant="outlined" density="compact" :disabled="!!editingCdd && editingCdd.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12"><v-text-field v-model="cddForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="!!editingCdd && editingCdd.approvalStatus !== 'Draft'" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" @click="cddDialog = false">Close</v-btn>
        <v-btn v-if="!editingCdd || editingCdd.approvalStatus === 'Draft'" variant="tonal" color="primary" :loading="saving" @click="saveCdd(false)">Save Draft</v-btn>
        <v-btn v-if="(!editingCdd || editingCdd.approvalStatus === 'Draft') && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" :loading="saving" @click="saveCdd(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <!-- Dialog 3: Fund Risk Profile -->
    <MiModalShell v-model="fundRiskDialog" :title="editingFundRisk ? `Fund Risk — ${editingFundRisk.fundCode}` : 'New Fund Risk Profile'" icon="mdi-chart-box-outline" max-width="640" :document-number="editingFundRisk?.documentNumber" :status="editingFundRisk?.approvalStatus" :loading="saving" :read-only="!!editingFundRisk && editingFundRisk.approvalStatus !== 'Draft'">
      <v-row dense>
        <v-col cols="12"><v-autocomplete v-model="fundRiskForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="!!editingFundRisk && editingFundRisk.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-select v-model="fundRiskForm.riskProfileCode" :items="mv('InvestorRiskProfile')" item-title="label" item-value="code" label="Fund Risk Level *" variant="outlined" density="compact" :disabled="!!editingFundRisk && editingFundRisk.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="fundRiskForm.riskProfileLabel" label="Display Label *" variant="outlined" density="compact" :disabled="!!editingFundRisk && editingFundRisk.approvalStatus !== 'Draft'" /></v-col>
        <v-col cols="12"><v-text-field v-model="fundRiskForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="!!editingFundRisk && editingFundRisk.approvalStatus !== 'Draft'" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" @click="fundRiskDialog = false">Close</v-btn>
        <v-btn v-if="!editingFundRisk || editingFundRisk.approvalStatus === 'Draft'" variant="tonal" color="primary" :loading="saving" @click="saveFundRisk(false)">Save Draft</v-btn>
        <v-btn v-if="(!editingFundRisk || editingFundRisk.approvalStatus === 'Draft') && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" :loading="saving" @click="saveFundRisk(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1" :target-label="promptTargetLabel" :loading="promptLoading" @confirm="executeWorkflow" />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
