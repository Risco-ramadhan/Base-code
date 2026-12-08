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
import type { MiBackLoadSetup, MiFundAgentLookups, MiFundFee } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<'fees' | 'backloads'>('fees')
const loading = ref(false)
const saving = ref(false)
const lookups = ref<MiFundAgentLookups | null>(null)
const feeItems = ref<MiFundFee[]>([])
const backLoadItems = ref<MiBackLoadSetup[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalSection = ref<'header' | 'tiers' | 'other'>('header')
const editingFee = ref<MiFundFee | null>(null)
const editingBackLoad = ref<MiBackLoadSetup | null>(null)

const feeForm = ref({
  fundId: '', effectiveDate: new Date().toISOString().slice(0, 10), dateOfPayment: 15,
  managementFeePercent: 1.5, custodiFeePercent: 0.15, auditFeeAmount: 0, switchingFeePercent: 0.5, movementFeeAmount: 0,
  bitActDivDays: true, managementFeeDays: 365, custodiFeeDays: 365, sinvestFeeDays: 365,
  bitPendingSubscription: false, bitPendingRedemption: false, bitPendingSwitchIn: false,
  cbestEquityAmount: 0, cbestCorpBondAmount: 0, cbestGovBondAmount: 0,
  accruedInterestCalculation: 'ACTUAL_ACTUAL', taxInterestDeposit: true, memo: '',
})

const newTier = ref({
  feeType: 'Tiering', effectiveDate: new Date().toISOString().slice(0, 10), dateAmortize: null as string | null,
  rangeFrom: 0, rangeTo: 100000000000 as number | null, miFeePercent: 1.25, miFeeAmount: 0, remarks: '',
})
const newOtherFee = ref({
  custodiFeeType: 'CUSTODY', valueType: 'Tiering', feeType: 'Percent',
  effectiveDate: new Date().toISOString().slice(0, 10), aumFrom: 0, aumTo: 100000000000 as number | null,
  feePercent: 0.12, feeAmount: 0, feeDays: 365, bitActDivDays: true, remarks: '',
})

const blForm = ref({
  effectiveDate: new Date().toISOString().slice(0, 10), fundId: '', agentId: null as string | null,
  holdingPeriodDays: 30, minimumSubs: 100000, redempFeePercent: 1.0, remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTargetId = ref<string | null>(null)
const promptTargetLabel = ref('')
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const endpointBase = computed(() => (activeTab.value === 'fees' ? '/mi/fund/fees' : '/mi/fund/backloads'))
const isReadOnly = computed(() => {
  const cur = activeTab.value === 'fees' ? editingFee.value : editingBackLoad.value
  return !!cur && cur.approvalStatus !== 'Draft'
})

const feeHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Fund', key: 'fundCode', width: '210px' },
  { title: 'Effective / Pay Day', key: 'effectiveDate', width: '150px' },
  { title: 'Mgmt / Custody %', key: 'rates', width: '175px' },
  { title: 'Day Basis', key: 'days', width: '130px' },
  { title: 'Children', key: 'children', width: '135px', sortable: false },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const blHeaders = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Effective Date', key: 'effectiveDate', width: '130px' },
  { title: 'Fund', key: 'fundCode', width: '210px' },
  { title: 'Agent Scope', key: 'agentCode', width: '155px' },
  { title: 'Holding (Days)', key: 'holdingPeriodDays', align: 'end' as const, width: '130px' },
  { title: 'Redemp Fee %', key: 'redempFeePercent', align: 'end' as const, width: '130px' },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiFundAgentLookups>>('/mi/fund/lookups')
    lookups.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    if (activeTab.value === 'fees') {
      const { data } = await api.get<ApiResponse<MiListResult<MiFundFee>>>('/mi/fund/fees', { params })
      feeItems.value = data.data.page.items
      totalCount.value = data.data.page.totalCount
      counts.value = data.data.counts
      stepCount.value = data.data.approvalStepCount || 1
    } else {
      const { data } = await api.get<ApiResponse<MiListResult<MiBackLoadSetup>>>('/mi/fund/backloads', { params })
      backLoadItems.value = data.data.page.items
      totalCount.value = data.data.page.totalCount
      counts.value = data.data.counts
      stepCount.value = data.data.approvalStepCount || 1
    }
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load data', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingFee.value = null
  editingBackLoad.value = null
  modalSection.value = 'header'
  const firstFund = lookups.value?.funds?.[0]?.id ?? ''
  if (activeTab.value === 'fees') {
    feeForm.value = {
      fundId: firstFund, effectiveDate: new Date().toISOString().slice(0, 10), dateOfPayment: 15,
      managementFeePercent: 1.5, custodiFeePercent: 0.15, auditFeeAmount: 0, switchingFeePercent: 0.5, movementFeeAmount: 0,
      bitActDivDays: true, managementFeeDays: 365, custodiFeeDays: 365, sinvestFeeDays: 365,
      bitPendingSubscription: false, bitPendingRedemption: false, bitPendingSwitchIn: false,
      cbestEquityAmount: 0, cbestCorpBondAmount: 0, cbestGovBondAmount: 0,
      accruedInterestCalculation: 'ACTUAL_ACTUAL', taxInterestDeposit: true, memo: '',
    }
  } else {
    blForm.value = {
      effectiveDate: new Date().toISOString().slice(0, 10), fundId: firstFund, agentId: null,
      holdingPeriodDays: 30, minimumSubs: 100000, redempFeePercent: 1.0, remarks: '',
    }
  }
  dialogOpen.value = true
}

const openEditFee = (item: MiFundFee) => {
  editingFee.value = item
  editingBackLoad.value = null
  modalSection.value = 'header'
  feeForm.value = {
    fundId: item.fundId, effectiveDate: item.effectiveDate, dateOfPayment: item.dateOfPayment,
    managementFeePercent: item.managementFeePercent, custodiFeePercent: item.custodiFeePercent,
    auditFeeAmount: item.auditFeeAmount, switchingFeePercent: item.switchingFeePercent, movementFeeAmount: item.movementFeeAmount,
    bitActDivDays: item.bitActDivDays, managementFeeDays: item.managementFeeDays,
    custodiFeeDays: item.custodiFeeDays, sinvestFeeDays: item.sinvestFeeDays,
    bitPendingSubscription: item.bitPendingSubscription, bitPendingRedemption: item.bitPendingRedemption, bitPendingSwitchIn: item.bitPendingSwitchIn,
    cbestEquityAmount: item.cbestEquityAmount, cbestCorpBondAmount: item.cbestCorpBondAmount, cbestGovBondAmount: item.cbestGovBondAmount,
    accruedInterestCalculation: item.accruedInterestCalculation ?? 'ACTUAL_ACTUAL', taxInterestDeposit: item.taxInterestDeposit, memo: item.memo ?? '',
  }
  dialogOpen.value = true
}

const openEditBackLoad = (item: MiBackLoadSetup) => {
  editingBackLoad.value = item
  editingFee.value = null
  blForm.value = {
    effectiveDate: item.effectiveDate, fundId: item.fundId, agentId: item.agentId ?? null,
    holdingPeriodDays: item.holdingPeriodDays, minimumSubs: item.minimumSubs,
    redempFeePercent: item.redempFeePercent, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    if (activeTab.value === 'fees') {
      const payload = { ...feeForm.value, memo: feeForm.value.memo || null, submitImmediately }
      if (editingFee.value) {
        await api.put(`/mi/fund/fees/${editingFee.value.id}`, payload)
        if (submitImmediately) await api.post(`/mi/fund/fees/${editingFee.value.id}/submit`, { remarks: null })
      } else {
        await api.post('/mi/fund/fees', payload)
      }
    } else {
      const payload = { ...blForm.value, remarks: blForm.value.remarks || null, submitImmediately }
      if (editingBackLoad.value) {
        await api.put(`/mi/fund/backloads/${editingBackLoad.value.id}`, payload)
        if (submitImmediately) await api.post(`/mi/fund/backloads/${editingBackLoad.value.id}/submit`, { remarks: null })
      } else {
        await api.post('/mi/fund/backloads', payload)
      }
    }
    snackbar.notify(submitImmediately ? 'Saved and submitted for approval.' : 'Saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const addTier = async () => {
  if (!editingFee.value) return
  try {
    const { data } = await api.post(`/mi/fund/fees/${editingFee.value.id}/tiers`, {
      ...newTier.value, dateAmortize: newTier.value.dateAmortize || null, remarks: newTier.value.remarks || null,
    })
    editingFee.value.tiers.push(data.data)
    snackbar.notify('MI Fee tier added.')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add tier', 'error')
  }
}

const removeTier = async (tierId: string) => {
  if (!editingFee.value) return
  try {
    await api.delete(`/mi/fund/fees/${editingFee.value.id}/tiers/${tierId}`)
    editingFee.value.tiers = editingFee.value.tiers.filter(t => t.id !== tierId)
    snackbar.notify('MI Fee tier removed.')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to remove tier', 'error')
  }
}

const addOtherFee = async () => {
  if (!editingFee.value) return
  try {
    const { data } = await api.post(`/mi/fund/fees/${editingFee.value.id}/other-fees`, {
      ...newOtherFee.value, remarks: newOtherFee.value.remarks || null,
    })
    editingFee.value.otherFees.push(data.data)
    snackbar.notify('Custody/Other fee tier added.')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add custody fee', 'error')
  }
}

const removeOtherFee = async (otherId: string) => {
  if (!editingFee.value) return
  try {
    await api.delete(`/mi/fund/fees/${editingFee.value.id}/other-fees/${otherId}`)
    editingFee.value.otherFees = editingFee.value.otherFees.filter(o => o.id !== otherId)
    snackbar.notify('Custody/Other fee tier removed.')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to remove custody fee', 'error')
  }
}

const deleteDraft = async (id: string, docNo: string) => {
  if (!confirm(`Delete draft ${docNo}?`)) return
  try {
    await api.delete(`${endpointBase.value}/${id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflow = (id: string, label: string, action: WorkflowPromptAction) => {
  promptIsBulk.value = false
  promptTargetId.value = id
  promptTargetLabel.value = label
  promptAction.value = action
  promptOpen.value = true
}

const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true
  promptTargetId.value = null
  promptTargetLabel.value = `${selectedIds.value.length} selected item(s)`
  promptAction.value = action
  promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>(`${endpointBase.value}/bulk`, {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTargetId.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`${endpointBase.value}/${promptTargetId.value}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Action ${ep} completed.`)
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
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Fund Fee & BackLoad Setup"
      subtitle="Management, Custody & Audit Fee rules with MI Fee Tiering, Custody Fee Tiering, and Redemption BackLoad schedules"
      icon="mdi-cash-multiple"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.FundAgent.Create')"
      :can-submit="auth.hasPermission('MI.FundAgent.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.FundAgent.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    />

    <v-card class="materio-card mb-3">
      <v-tabs v-model="activeTab" color="primary">
        <v-tab value="fees" prepend-icon="mdi-percent-outline">Fund Fee & Tiers</v-tab>
        <v-tab value="backloads" prepend-icon="mdi-timer-sand">BackLoad (Deferred Redemption)</v-tab>
      </v-tabs>
    </v-card>

    <v-card v-if="activeTab === 'fees'" class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="feeHeaders" :items="feeItems" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.fundCode="{ item }">
          <div><span class="mi-mono font-weight-bold text-primary">{{ item.fundCode }}</span><div class="text-caption text-truncate" style="max-width: 190px">{{ item.fundName }}</div></div>
        </template>
        <template #item.effectiveDate="{ item }">
          <div class="mi-mono text-caption">{{ item.effectiveDate }} • Day {{ item.dateOfPayment }}</div>
        </template>
        <template #item.rates="{ item }">
          <div class="mi-mono text-caption">MI: <strong>{{ item.managementFeePercent }}%</strong> • Cust: <strong>{{ item.custodiFeePercent }}%</strong></div>
        </template>
        <template #item.days="{ item }">
          <v-chip size="x-small" variant="tonal" :color="item.bitActDivDays ? 'info' : 'secondary'" class="mi-mono">
            {{ item.managementFeeDays }}d {{ item.bitActDivDays ? '(Auto)' : '' }}
          </v-chip>
        </template>
        <template #item.children="{ item }">
          <div class="d-flex ga-1">
            <v-chip size="x-small" variant="outlined">{{ item.tiers.length }} MI Tiers</v-chip>
            <v-chip size="x-small" variant="outlined">{{ item.otherFees.length }} Cust</v-chip>
          </div>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEditFee(item)" @delete="deleteDraft(item.id, item.documentNumber)"
            @workflow="openWorkflow(item.id, `${item.documentNumber} (${item.fundCode})`, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <v-card v-else class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="blHeaders" :items="backLoadItems" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.effectiveDate="{ item }"><span class="mi-mono">{{ item.effectiveDate }}</span></template>
        <template #item.fundCode="{ item }"><span class="mi-mono font-weight-bold text-primary">{{ item.fundCode }}</span> <span class="text-caption">{{ item.fundName }}</span></template>
        <template #item.agentCode="{ item }"><v-chip size="x-small" variant="tonal" :color="item.agentId ? 'info' : 'secondary'">{{ item.agentCode || 'All Agents' }}</v-chip></template>
        <template #item.holdingPeriodDays="{ item }"><span class="mi-mono font-weight-bold">&le; {{ item.holdingPeriodDays }}d</span></template>
        <template #item.redempFeePercent="{ item }"><span class="mi-mono font-weight-bold text-warning">{{ item.redempFeePercent }}%</span></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.FundAgent"
            @edit="openEditBackLoad(item)" @delete="deleteDraft(item.id, item.documentNumber)"
            @workflow="openWorkflow(item.id, `${item.documentNumber} (${item.fundCode})`, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="activeTab === 'fees' ? (editingFee ? `Fund Fee — ${editingFee.fundCode}` : 'New Fund Fee Setup') : (editingBackLoad ? `BackLoad — ${editingBackLoad.fundCode}` : 'New BackLoad Setup')"
      :subtitle="activeTab === 'fees' ? 'Auto Year-Days (365/366) when Actual Divide Days is enabled; manage MI & Custody Tiers on Draft' : 'Deferred redemption fee schedule by holding period (days >= 1)'"
      icon="mdi-cash-multiple"
      max-width="920"
      :document-number="activeTab === 'fees' ? editingFee?.documentNumber : editingBackLoad?.documentNumber"
      :status="activeTab === 'fees' ? editingFee?.approvalStatus : editingBackLoad?.approvalStatus"
      :loading="saving"
      :read-only="isReadOnly"
    >
      <template v-if="activeTab === 'fees'">
        <v-tabs v-model="modalSection" color="primary" density="compact" class="mb-3">
          <v-tab value="header">Fee Header</v-tab>
          <v-tab value="tiers" :disabled="!editingFee">MI Fee Tiers ({{ editingFee?.tiers.length ?? 0 }})</v-tab>
          <v-tab value="other" :disabled="!editingFee">Custody / Other Tiers ({{ editingFee?.otherFees.length ?? 0 }})</v-tab>
        </v-tabs>

        <v-window v-model="modalSection">
          <v-window-item value="header">
            <v-row dense>
              <v-col cols="12" sm="6">
                <v-autocomplete v-model="feeForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" />
              </v-col>
              <v-col cols="12" sm="3"><v-text-field v-model="feeForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.dateOfPayment" type="number" min="1" max="31" label="Payment Day *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.managementFeePercent" type="number" step="0.01" label="Management Fee %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.custodiFeePercent" type="number" step="0.01" label="Custody Fee %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.switchingFeePercent" type="number" step="0.01" label="Switching Fee %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.auditFeeAmount" type="number" label="Audit Fee Amount" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-switch v-model="feeForm.bitActDivDays" label="Auto Year Days (365/366)" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.managementFeeDays" type="number" label="Mgmt Days" variant="outlined" density="compact" :disabled="isReadOnly || feeForm.bitActDivDays" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.custodiFeeDays" type="number" label="Custody Days" variant="outlined" density="compact" :disabled="isReadOnly || feeForm.bitActDivDays" /></v-col>
              <v-col cols="12" sm="3"><v-text-field v-model.number="feeForm.sinvestFeeDays" type="number" label="S-INVEST Days" variant="outlined" density="compact" :disabled="isReadOnly || feeForm.bitActDivDays" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model.number="feeForm.cbestEquityAmount" type="number" label="CBEST Equity Fee" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model.number="feeForm.cbestCorpBondAmount" type="number" label="CBEST Corp Bond Fee" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model.number="feeForm.cbestGovBondAmount" type="number" label="CBEST Gov Bond Fee" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="4"><v-switch v-model="feeForm.taxInterestDeposit" label="Tax Interest Deposit" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
              <v-col cols="12" sm="8"><v-text-field v-model="feeForm.memo" label="Memo / Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            </v-row>
          </v-window-item>

          <v-window-item value="tiers">
            <v-row v-if="!isReadOnly" dense class="mb-2">
              <v-col cols="12" sm="2"><v-select v-model="newTier.feeType" :items="['Tiering','Progressive','FlatPercent','FlatAmount','Amortization']" label="Type" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model="newTier.effectiveDate" type="date" label="Effective" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newTier.rangeFrom" type="number" label="AUM From" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newTier.rangeTo" type="number" label="AUM To" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newTier.miFeePercent" type="number" step="0.01" label="Fee %" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-btn color="primary" block variant="tonal" prepend-icon="mdi-plus" @click="addTier">Add</v-btn></v-col>
            </v-row>
            <v-table density="compact">
              <thead><tr><th>Type</th><th>Effective</th><th class="text-end">Range From</th><th class="text-end">Range To</th><th class="text-end">MI Fee %</th><th class="text-end">Action</th></tr></thead>
              <tbody>
                <tr v-for="t in editingFee?.tiers ?? []" :key="t.id">
                  <td>{{ t.feeType }}</td><td class="mi-mono">{{ t.effectiveDate }}</td>
                  <td class="text-end mi-mono">{{ t.rangeFrom.toLocaleString() }}</td><td class="text-end mi-mono">{{ t.rangeTo?.toLocaleString() ?? '∞' }}</td>
                  <td class="text-end mi-mono font-weight-bold">{{ t.miFeePercent }}%</td>
                  <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="removeTier(t.id)" /></td>
                </tr>
              </tbody>
            </v-table>
          </v-window-item>

          <v-window-item value="other">
            <v-row v-if="!isReadOnly" dense class="mb-2">
              <v-col cols="12" sm="2"><v-select v-model="newOtherFee.custodiFeeType" :items="['CUSTODY','SAFEKEEPING','ADMIN']" label="Custody Type" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newOtherFee.aumFrom" type="number" label="AUM From" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newOtherFee.aumTo" type="number" label="AUM To" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newOtherFee.feePercent" type="number" step="0.01" label="Fee %" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-text-field v-model.number="newOtherFee.feeDays" type="number" label="Days" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" sm="2"><v-btn color="primary" block variant="tonal" prepend-icon="mdi-plus" @click="addOtherFee">Add</v-btn></v-col>
            </v-row>
            <v-table density="compact">
              <thead><tr><th>Custody Type</th><th>Effective</th><th class="text-end">AUM From</th><th class="text-end">AUM To</th><th class="text-end">Fee %</th><th class="text-end">Days</th><th class="text-end">Action</th></tr></thead>
              <tbody>
                <tr v-for="o in editingFee?.otherFees ?? []" :key="o.id">
                  <td>{{ o.custodiFeeType }}</td><td class="mi-mono">{{ o.effectiveDate }}</td>
                  <td class="text-end mi-mono">{{ o.aumFrom.toLocaleString() }}</td><td class="text-end mi-mono">{{ o.aumTo?.toLocaleString() ?? '∞' }}</td>
                  <td class="text-end mi-mono font-weight-bold">{{ o.feePercent }}%</td><td class="text-end mi-mono">{{ o.feeDays }}</td>
                  <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="removeOtherFee(o.id)" /></td>
                </tr>
              </tbody>
            </v-table>
          </v-window-item>
        </v-window>
      </template>

      <v-row v-else dense>
        <v-col cols="12" sm="4"><v-text-field v-model="blForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="8"><v-autocomplete v-model="blForm.fundId" :items="lookups?.funds ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Fund *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="blForm.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Selling Agent (blank = All Agents)" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="blForm.holdingPeriodDays" type="number" min="1" label="Holding Days *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="blForm.minimumSubs" type="number" min="0" label="Min Subs" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="2"><v-text-field v-model.number="blForm.redempFeePercent" type="number" step="0.01" label="Redemp Fee %" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="blForm.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptTargetLabel" :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
