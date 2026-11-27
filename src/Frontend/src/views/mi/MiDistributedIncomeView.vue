<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiDistributedIncome, DistributedIncomePreviewCalc, MiRegularInstructionProject, MiRegularInstruction,
  GenerateRegularInstructionPreviewRow, GenerateRegularInstructionResult,
  MiFund, MiFundCashAccount, MiFundClientListItem, MiBank, MiTextExportFile
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('income')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const incomes = ref<MiDistributedIncome[]>([])
const regProjects = ref<MiRegularInstructionProject[]>([])
const regInstructions = ref<MiRegularInstruction[]>([])
const funds = ref<MiFund[]>([])
const cashAccounts = ref<MiFundCashAccount[]>([])
const clients = ref<MiFundClientListItem[]>([])
const banks = ref<MiBank[]>([])

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

// Allocations Modal (with Direct vs APERD Agent-Grouped Toggle)
const allocDialog = ref(false)
const allocViewMode = ref<'ALL' | 'DIRECT' | 'APERD_GROUPED'>('ALL')
const selectedIncome = ref<MiDistributedIncome | null>(null)

const filteredAllocations = computed(() => {
  const list = selectedIncome.value?.allocations ?? []
  if (allocViewMode.value === 'DIRECT') return list.filter(a => a.salesChannel === 'Direct')
  return list
})

const groupedAperdAllocations = computed(() => {
  const list = (selectedIncome.value?.allocations ?? []).filter(a => a.salesChannel === 'APERD')
  const map = new Map<string, { agentCode: string; agentName: string; clientCount: number; totalUnits: number; totalNetIncome: number; totalReinvestUnits: number }>()
  for (const a of list) {
    const key = a.agentCode || 'APERD'
    const cur = map.get(key) || { agentCode: key, agentName: a.agentName || 'APERD Selling Agent', clientCount: 0, totalUnits: 0, totalNetIncome: 0, totalReinvestUnits: 0 }
    cur.clientCount += 1
    cur.totalUnits += Number(a.eligibleUnits || 0)
    cur.totalNetIncome += Number(a.netIncomeAmount || 0)
    cur.totalReinvestUnits += Number(a.reinvestedUnits || 0)
    map.set(key, cur)
  }
  return Array.from(map.values())
})

// Distributed Income Create / Edit Dialog
const diDialog = ref(false)
const diEditingId = ref<string | null>(null)
const diPreviewLoading = ref(false)
const diPreview = ref<DistributedIncomePreviewCalc | null>(null)
const diForm = ref({
  fundId: '', cumDate: today, exDate: today, paymentDate: today,
  distributionPolicyType: 'Cash', distributionMode: 'Confirmed', calculationBasis: 'PerUnit',
  navDate: today, navPerUnit: 1280.75, incomePerUnit: 10.0, totalCashAmountInput: null as number | null,
  cashThresholdAmount: null as number | null, notes: '', submitImmediately: false
})

// Regular Instruction Create / Edit Dialog
const regDialog = ref(false)
const regEditingId = ref<string | null>(null)
const regForm = ref({
  fundClientId: '', fundId: '', fundCashAccountId: null as string | null, projectId: null as string | null,
  transactionType: 'Subscription', startDate: today, expirationDate: today, debitDayOfMonth: 25,
  grossAmount: 2500000, feeType: 'Percent', feeValue: 1.0, isActive: true, notes: '', submitImmediately: false
})

const regFundCashAccounts = computed(() => cashAccounts.value.filter(c => c.fundId === regForm.value.fundId))
const computedRegNetAmount = computed(() => {
  const gross = Number(regForm.value.grossAmount || 0)
  const feeVal = Number(regForm.value.feeValue || 0)
  const fee = regForm.value.feeType === 'Percent' ? gross * (feeVal / 100) : feeVal
  return Math.max(0, gross - fee)
})

// Regular Instruction Project Create / Edit Dialog
const projDialog = ref(false)
const projEditingId = ref<string | null>(null)
const projForm = ref({
  projectCode: '', name: '', bankId: null as string | null, description: '', submitImmediately: false
})

// Generate Regular Instruction Dialog (Recal Preview + Send Transaction)
const genRegDialog = ref(false)
const genRegForm = ref({
  executionDate: today, projectId: null as string | null, fundId: null as string | null, submitImmediately: true
})
const genRegLoading = ref(false)
const genRegPreview = ref<GenerateRegularInstructionPreviewRow[]>([])
const genRegSending = ref(false)

const loadAll = async () => {
  loading.value = true
  try {
    const [di, rp, ri, f, fc, c, b] = await Promise.all([
      api.get<ApiResponse<MiDistributedIncome[]>>('/mi/distributed-income'),
      api.get<ApiResponse<MiRegularInstructionProject[]>>('/mi/distributed-income/regular-projects'),
      api.get<ApiResponse<MiRegularInstruction[]>>('/mi/distributed-income/regular-instructions'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
      api.get<ApiResponse<MiFundCashAccount[]>>('/mi/funds/cash-accounts'),
      api.get<ApiResponse<MiFundClientListItem[]>>('/mi/clients'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
    ])
    incomes.value = di.data.data
    regProjects.value = rp.data.data
    regInstructions.value = ri.data.data
    funds.value = f.data.data
    cashAccounts.value = fc.data.data
    clients.value = c.data.data
    banks.value = b.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load distributed income & regular instructions', 'error')
  } finally {
    loading.value = false
  }
}

const openCreateIncome = () => {
  diEditingId.value = null
  diPreview.value = null
  diForm.value = {
    fundId: funds.value[0]?.id ?? '', cumDate: today, exDate: today, paymentDate: today,
    distributionPolicyType: 'Cash', distributionMode: 'Confirmed', calculationBasis: 'PerUnit',
    navDate: today, navPerUnit: 1000, incomePerUnit: 10.0, totalCashAmountInput: null,
    cashThresholdAmount: null, notes: '', submitImmediately: false
  }
  diDialog.value = true
}

const openEditIncome = (d: MiDistributedIncome) => {
  diEditingId.value = d.id
  diPreview.value = null
  diForm.value = {
    fundId: d.fundId, cumDate: d.cumDate, exDate: d.exDate, paymentDate: d.paymentDate,
    distributionPolicyType: d.distributionPolicyType, distributionMode: d.distributionMode || 'Confirmed',
    calculationBasis: d.calculationBasis || 'PerUnit', navDate: d.navDate, navPerUnit: d.navPerUnit,
    incomePerUnit: d.incomePerUnit, totalCashAmountInput: d.totalCashAmount || null,
    cashThresholdAmount: d.cashThresholdAmount ?? null, notes: d.notes ?? '', submitImmediately: false
  }
  diDialog.value = true
}

const recalculateDiPreview = async () => {
  if (!diForm.value.fundId) return
  diPreviewLoading.value = true
  try {
    const params: Record<string, any> = {
      fundId: diForm.value.fundId,
      cumDate: diForm.value.cumDate,
      navDate: diForm.value.navDate,
      calculationBasis: diForm.value.calculationBasis
    }
    if (diForm.value.calculationBasis === 'TotalCash' && diForm.value.totalCashAmountInput)
      params.totalCashAmount = diForm.value.totalCashAmountInput
    else if (diForm.value.incomePerUnit)
      params.incomePerUnit = diForm.value.incomePerUnit

    const { data } = await api.get<ApiResponse<DistributedIncomePreviewCalc>>('/mi/distributed-income/preview-calc', { params })
    diPreview.value = data.data
    diForm.value.navPerUnit = data.data.resolvedNavPerUnit
    if (diForm.value.calculationBasis === 'TotalCash') {
      diForm.value.incomePerUnit = data.data.computedIncomePerUnit
    } else {
      diForm.value.totalCashAmountInput = data.data.computedTotalCashAmount
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Preview calculation failed', 'error')
  } finally {
    diPreviewLoading.value = false
  }
}

const saveIncome = async () => {
  try {
    if (diEditingId.value) {
      await api.put(`/mi/distributed-income/${diEditingId.value}`, diForm.value)
      snackbar.notify('Distributed income draft updated.')
    } else {
      await api.post('/mi/distributed-income', diForm.value)
      snackbar.notify('Distributed income schedule created.')
    }
    diDialog.value = false
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const postOrRevise = async (id: string, isRevise: boolean) => {
  try {
    await api.post(`/mi/distributed-income/${id}/${isRevise ? 'revise' : 'post'}`)
    snackbar.notify(isRevise ? 'Allocations revised & unposted Dividend transactions regenerated cleanly.' : 'Distributed income posted to allocations & linked Dividend Unit Transactions created.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Posting failed', 'error') }
}

const exportDi = async (id: string, mode: 'SINVEST' | 'BANK_REDM') => {
  try {
    const { data } = await api.get<ApiResponse<MiTextExportFile>>(`/mi/distributed-income/${id}/export`, { params: { mode } })
    const file = data.data
    const blob = new Blob([file.content], { type: file.contentType || 'text/plain;charset=utf-8' })
    const url = URL.createObjectURL(blob)
    const a = document.createElement('a')
    a.href = url
    a.download = file.fileName
    document.body.appendChild(a)
    a.click()
    document.body.removeChild(a)
    URL.revokeObjectURL(url)
    snackbar.notify(`Exported ${file.rowCount} row(s) (${file.fileName}).`)
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Export failed', 'error') }
}

// Regular Instructions CRUD
const openCreateReg = () => {
  regEditingId.value = null
  regForm.value = {
    fundClientId: clients.value[0]?.id ?? '', fundId: funds.value[0]?.id ?? '', fundCashAccountId: null,
    projectId: regProjects.value[0]?.id ?? null, transactionType: 'Subscription',
    startDate: today, expirationDate: today, debitDayOfMonth: Math.min(28, new Date().getDate()),
    grossAmount: 2500000, feeType: 'Percent', feeValue: 1.0, isActive: true, notes: '', submitImmediately: false
  }
  regDialog.value = true
}

const openEditReg = (r: MiRegularInstruction) => {
  regEditingId.value = r.id
  regForm.value = {
    fundClientId: r.fundClientId, fundId: r.fundId, fundCashAccountId: r.fundCashAccountId ?? null,
    projectId: r.projectId ?? null, transactionType: r.transactionType,
    startDate: r.startDate, expirationDate: r.expirationDate, debitDayOfMonth: r.debitDayOfMonth,
    grossAmount: r.grossAmount, feeType: r.feeType, feeValue: r.feeValue, isActive: r.isActive,
    notes: r.notes ?? '', submitImmediately: false
  }
  regDialog.value = true
}

const saveRegularInstruction = async () => {
  try {
    if (regEditingId.value) {
      await api.put(`/mi/distributed-income/regular-instructions/${regEditingId.value}`, regForm.value)
      snackbar.notify('Regular instruction draft updated.')
    } else {
      await api.post('/mi/distributed-income/regular-instructions', regForm.value)
      snackbar.notify('Regular instruction created.')
    }
    regDialog.value = false
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

// Regular Projects CRUD
const openCreateProject = () => {
  projEditingId.value = null
  projForm.value = { projectCode: '', name: '', bankId: banks.value[0]?.id ?? null, description: '', submitImmediately: false }
  projDialog.value = true
}

const openEditProject = (p: MiRegularInstructionProject) => {
  projEditingId.value = p.id
  projForm.value = { projectCode: p.projectCode, name: p.name, bankId: p.bankId ?? null, description: p.description ?? '', submitImmediately: false }
  projDialog.value = true
}

const saveProject = async () => {
  try {
    if (projEditingId.value) {
      await api.put(`/mi/distributed-income/regular-projects/${projEditingId.value}`, projForm.value)
      snackbar.notify('Regular instruction project updated.')
    } else {
      await api.post('/mi/distributed-income/regular-projects', projForm.value)
      snackbar.notify('Regular instruction project created.')
    }
    projDialog.value = false
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save project failed', 'error') }
}

// Generate Regular Instruction (Recal Preview + Send Transaction)
const openGenerateRegDialog = async () => {
  genRegPreview.value = []
  genRegDialog.value = true
  await runRecalPreview()
}

const runRecalPreview = async () => {
  genRegLoading.value = true
  try {
    const params: Record<string, string> = { executionDate: genRegForm.value.executionDate }
    if (genRegForm.value.projectId) params.projectId = genRegForm.value.projectId
    if (genRegForm.value.fundId) params.fundId = genRegForm.value.fundId
    const { data } = await api.get<ApiResponse<GenerateRegularInstructionPreviewRow[]>>('/mi/distributed-income/regular-instructions/generate-preview', { params })
    genRegPreview.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Recalculate preview failed', 'error')
  } finally {
    genRegLoading.value = false
  }
}

const sendRegularTransactions = async () => {
  genRegSending.value = true
  try {
    const { data } = await api.post<ApiResponse<GenerateRegularInstructionResult>>('/mi/distributed-income/regular-instructions/generate', genRegForm.value)
    const r = data.data
    snackbar.notify(`Generated ${r.generatedCount} transaction(s) (Skipped: ${r.skippedCount}): ${r.createdDocumentNumbers.join(', ')}`)
    genRegDialog.value = false
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Send Regular Transactions failed', 'error')
  } finally {
    genRegSending.value = false
  }
}

const openAllocations = (di: MiDistributedIncome) => { selectedIncome.value = di; allocViewMode.value = 'ALL'; allocDialog.value = true }
const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Distributed Income &amp; Regular Instructions</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Dividend Distribution (Confirmed/Projection, Get NAV &amp; Recalc, Auto Dividend Sub-Trx, Safe Revise, S-INVEST Export) &amp; Recurring Autodebit Engine.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card class="materio-card overflow-hidden">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="income" prepend-icon="mdi-cash-multiple">Distributed Income ({{ incomes.length }})</v-tab>
        <v-tab value="regular" prepend-icon="mdi-calendar-sync">Regular Instructions ({{ regInstructions.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <!-- Distributed Income Tab -->
        <v-window-item value="income">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreateIncome">New Distributed Income</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr>
                <th>Doc No / Fund</th><th>Cum / Ex / Pay</th><th>Policy &amp; Mode</th>
                <th class="text-right">Eligible Units &amp; DI/Unit</th><th class="text-right">Total Cash &amp; Allocs</th>
                <th>Posting</th><th>Approval</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="d in incomes" :key="d.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ d.fundCode }}</div>
                  <div class="text-caption text-medium-emphasis">{{ d.workflow.documentNumber }}</div>
                </td>
                <td class="text-caption">{{ d.cumDate }} / {{ d.exDate }} / {{ d.paymentDate }}</td>
                <td>
                  <div class="d-flex flex-wrap ga-1">
                    <v-chip size="x-small" color="info" variant="tonal">{{ d.distributionPolicyType }}</v-chip>
                    <v-chip size="x-small" :color="d.distributionMode === 'Projection' ? 'warning' : 'success'" variant="outlined">{{ d.distributionMode }}</v-chip>
                  </div>
                  <div class="text-caption text-medium-emphasis mt-1">Basis: {{ d.calculationBasis }}</div>
                </td>
                <td class="text-right text-caption">
                  <div>Units: <strong>{{ Number(d.eligibleUnitPosition).toLocaleString(undefined, { maximumFractionDigits: 4 }) }}</strong></div>
                  <div>DI/Unit: <strong>{{ Number(d.incomePerUnit).toFixed(4) }}</strong> &middot; NAV: {{ Number(d.navPerUnit).toFixed(4) }}</div>
                </td>
                <td class="text-right">
                  <div class="font-weight-bold">{{ Number(d.totalCashAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div>
                  <v-btn size="x-small" variant="text" color="primary" @click="openAllocations(d)">{{ d.allocationCount }} investor(s)</v-btn>
                </td>
                <td><v-chip size="x-small" :color="d.postingStatus === 'Posted' || d.postingStatus === 'Revised' ? 'success' : 'secondary'" variant="tonal">{{ d.postingStatus }}</v-chip></td>
                <td><ApprovalStatusChip :status="d.workflow.approvalStatus" :current-step="d.workflow.currentStepOrder" :total-steps="d.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1 flex-wrap">
                    <v-tooltip v-if="d.workflow.isEditable" text="Edit Draft">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditIncome(d)" /></template>
                    </v-tooltip>
                    <v-tooltip v-if="d.workflow.approvalStatus === 'Approved' && d.postingStatus === 'Draft'" text="Post Allocations & Create Dividend Transactions">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-publish" size="x-small" color="success" variant="tonal" @click="postOrRevise(d.id, false)" /></template>
                    </v-tooltip>
                    <v-tooltip v-if="d.workflow.approvalStatus === 'Approved' && (d.postingStatus === 'Posted' || d.postingStatus === 'Revised')" text="Revise Allocations">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-refresh-auto" size="x-small" color="warning" variant="tonal" @click="postOrRevise(d.id, true)" /></template>
                    </v-tooltip>
                    <v-tooltip v-if="d.allocationCount > 0" text="Export S-INVEST (.txt)">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-file-export-outline" size="x-small" color="secondary" variant="text" @click="exportDi(d.id, 'SINVEST')" /></template>
                    </v-tooltip>
                    <v-tooltip v-if="d.allocationCount > 0" text="Export Client Bank Cash Payout (.csv)">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-bank-transfer-out" size="x-small" color="info" variant="text" @click="exportDi(d.id, 'BANK_REDM')" /></template>
                    </v-tooltip>
                    <MiWorkflowActions :workflow="d.workflow" :endpoint-base="`/mi/distributed-income/${d.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
              <tr v-if="!incomes.length"><td colspan="8" class="text-center py-6 text-medium-emphasis">No distributed income schedules found.</td></tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Regular Instructions & Projects Tab -->
        <v-window-item value="regular">
          <div class="d-flex flex-wrap justify-space-between align-center ga-2 mb-3">
            <div class="text-subtitle-1 font-weight-bold">Regular Instructions</div>
            <div class="d-flex ga-2">
              <v-btn size="small" color="success" variant="tonal" prepend-icon="mdi-play-circle-outline" @click="openGenerateRegDialog">Generate Regular Instruction</v-btn>
              <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateReg">New Regular Instruction</v-btn>
            </div>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg mb-6">
            <thead>
              <tr>
                <th>Doc No</th><th>Client (IFUA)</th><th>Fund &amp; Project</th><th>Schedule</th>
                <th class="text-right">Gross / Fee / Nett</th><th>Runs</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="r in regInstructions" :key="r.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ r.workflow.documentNumber }}</div>
                  <v-chip size="x-small" :color="r.isActive ? 'success' : 'secondary'" variant="outlined">{{ r.isActive ? 'Active' : 'Inactive' }}</v-chip>
                </td>
                <td class="text-caption">
                  <div class="font-weight-semibold text-body-2">{{ r.clientName }}</div>
                  <div class="text-medium-emphasis">{{ r.clientCode }} &middot; IFUA: {{ r.clientIfua || '-' }}</div>
                </td>
                <td class="text-caption">
                  <div class="font-weight-bold text-body-2">{{ r.fundCode }} ({{ r.transactionType }})</div>
                  <div class="text-medium-emphasis">{{ r.projectName || '-' }}</div>
                </td>
                <td class="text-caption">{{ r.startDate }} to {{ r.expirationDate }}<br />Debit Day: <strong>{{ r.debitDayOfMonth }}</strong></td>
                <td class="text-right text-caption">
                  <div>Gross: <strong>{{ Number(r.grossAmount).toLocaleString() }}</strong></div>
                  <div>Fee: {{ r.feeValue }} {{ r.feeType }}</div>
                  <div class="text-primary font-weight-bold">Nett: {{ Number(r.netAmount).toLocaleString() }}</div>
                </td>
                <td class="text-caption">
                  <div>{{ r.generatedCount }} run(s)</div>
                  <div class="text-medium-emphasis">{{ r.lastGeneratedDate || 'Never' }}</div>
                </td>
                <td><ApprovalStatusChip :status="r.workflow.approvalStatus" :current-step="r.workflow.currentStepOrder" :total-steps="r.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-tooltip v-if="r.workflow.isEditable" text="Edit Draft">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditReg(r)" /></template>
                    </v-tooltip>
                    <MiWorkflowActions :workflow="r.workflow" :endpoint-base="`/mi/distributed-income/regular-instructions/${r.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
              <tr v-if="!regInstructions.length"><td colspan="8" class="text-center py-6 text-medium-emphasis">No regular instructions configured yet.</td></tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-2">
            <div class="text-subtitle-1 font-weight-bold">Regular Instruction Projects ({{ regProjects.length }})</div>
            <v-btn size="small" variant="tonal" color="primary" prepend-icon="mdi-plus" @click="openCreateProject">New Project</v-btn>
          </div>
          <v-table density="compact" class="mi-data-table border rounded-lg">
            <thead><tr><th>Project Code</th><th>Name</th><th>Autodebit Bank</th><th>Description</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="p in regProjects" :key="p.id">
                <td class="font-weight-bold text-primary">{{ p.projectCode }}</td>
                <td class="font-weight-medium">{{ p.name }}</td>
                <td class="text-caption">{{ p.bankName || '-' }}</td>
                <td class="text-caption">{{ p.description || '-' }}</td>
                <td><ApprovalStatusChip :status="p.workflow.approvalStatus" :current-step="p.workflow.currentStepOrder" :total-steps="p.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-tooltip v-if="p.workflow.isEditable" text="Edit Draft Project">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditProject(p)" /></template>
                    </v-tooltip>
                    <MiWorkflowActions :workflow="p.workflow" :endpoint-base="`/mi/distributed-income/regular-projects/${p.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
              <tr v-if="!regProjects.length"><td colspan="6" class="text-center py-4 text-medium-emphasis">No projects found.</td></tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Allocations Modal (with Direct vs APERD Agent-Grouped Toggle) -->
    <v-dialog v-model="allocDialog" max-width="920" scrollable>
      <v-card v-if="selectedIncome" class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Investor Allocations &mdash; {{ selectedIncome.fundCode }} ({{ selectedIncome.workflow.documentNumber }})</div>
            <div class="text-caption text-medium-emphasis">Cum: {{ selectedIncome.cumDate }} &middot; Ex: {{ selectedIncome.exDate }} &middot; Pay: {{ selectedIncome.paymentDate }}</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="allocDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <div class="d-flex flex-wrap justify-space-between align-center ga-2 mb-3">
            <v-btn-toggle v-model="allocViewMode" color="primary" density="compact" variant="outlined" mandatory>
              <v-btn value="ALL" size="small">All Clients ({{ selectedIncome.allocations.length }})</v-btn>
              <v-btn value="DIRECT" size="small">Direct Only</v-btn>
              <v-btn value="APERD_GROUPED" size="small">APERD Grouped by Agent</v-btn>
            </v-btn-toggle>
            <div class="d-flex ga-2">
              <v-btn size="x-small" variant="outlined" prepend-icon="mdi-file-export-outline" @click="exportDi(selectedIncome.id, 'SINVEST')">Export S-INVEST</v-btn>
              <v-btn size="x-small" variant="outlined" color="info" prepend-icon="mdi-bank-transfer-out" @click="exportDi(selectedIncome.id, 'BANK_REDM')">Export Bank REDM</v-btn>
            </div>
          </div>

          <v-table v-if="allocViewMode !== 'APERD_GROUPED'" density="compact" class="mi-data-table border rounded-lg">
            <thead><tr><th>Client (SID / IFUA)</th><th>Channel / Agent</th><th class="text-right">Eligible Units</th><th class="text-right">Net Income</th><th>Mode</th><th class="text-right">Reinvest Units</th></tr></thead>
            <tbody>
              <tr v-for="a in filteredAllocations" :key="a.id">
                <td class="text-caption">
                  <div class="font-weight-semibold text-body-2">{{ a.clientName }} ({{ a.clientCode }})</div>
                  <div class="text-medium-emphasis">SID: {{ a.clientSid || '-' }} &middot; IFUA: {{ a.clientIfua || '-' }}</div>
                </td>
                <td class="text-caption">
                  <v-chip size="x-small" :color="a.salesChannel === 'APERD' ? 'warning' : 'success'" variant="tonal">{{ a.salesChannel }}</v-chip>
                  <div v-if="a.agentCode" class="text-medium-emphasis">{{ a.agentCode }} - {{ a.agentName }}</div>
                </td>
                <td class="text-right">{{ Number(a.eligibleUnits).toFixed(6) }}</td>
                <td class="text-right font-weight-bold">{{ Number(a.netIncomeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ a.payoutMode }}</v-chip></td>
                <td class="text-right">{{ Number(a.reinvestedUnits).toFixed(6) }}</td>
              </tr>
              <tr v-if="!filteredAllocations.length"><td colspan="6" class="text-center py-4 text-caption">No allocations yet &mdash; click Post after Approval.</td></tr>
            </tbody>
          </v-table>

          <v-table v-else density="compact" class="mi-data-table border rounded-lg">
            <thead><tr><th>Selling Agent (APERD)</th><th class="text-right">Clients</th><th class="text-right">Total Eligible Units</th><th class="text-right">Total Net Income</th><th class="text-right">Total Reinvest Units</th></tr></thead>
            <tbody>
              <tr v-for="g in groupedAperdAllocations" :key="g.agentCode">
                <td class="font-weight-bold">{{ g.agentCode }} &mdash; {{ g.agentName }}</td>
                <td class="text-right">{{ g.clientCount }}</td>
                <td class="text-right">{{ g.totalUnits.toFixed(6) }}</td>
                <td class="text-right font-weight-bold text-primary">{{ g.totalNetIncome.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right text-success">{{ g.totalReinvestUnits.toFixed(6) }}</td>
              </tr>
              <tr v-if="!groupedAperdAllocations.length"><td colspan="5" class="text-center py-4 text-caption">No APERD allocations in this distribution.</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer justify-end"><v-btn variant="tonal" @click="allocDialog = false">Close</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Create / Edit Distributed Income Dialog -->
    <v-dialog v-model="diDialog" max-width="680">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">{{ diEditingId ? 'Edit Draft Distributed Income' : 'New Distributed Income Schedule' }}</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="diDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row dense>
            <v-col cols="12" sm="4"><v-select v-model="diForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="compact" /></v-col>
            <v-col cols="6" sm="4"><v-select v-model="diForm.distributionMode" :items="['Confirmed','Projection']" label="Mode *" variant="outlined" density="compact" /></v-col>
            <v-col cols="6" sm="4"><v-select v-model="diForm.distributionPolicyType" :items="['Cash','ReinvestUnit','ThresholdCash']" label="Policy Type *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.cumDate" type="date" label="Cum Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.exDate" type="date" label="Ex Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.paymentDate" type="date" label="Payment Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.navDate" type="date" label="NAV Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-select v-model="diForm.calculationBasis" :items="[{ title: 'DI Per Unit', value: 'PerUnit' }, { title: 'Total Cash Pool', value: 'TotalCash' }]" label="Calc Basis *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4" class="d-flex align-center">
              <v-btn block color="info" variant="tonal" prepend-icon="mdi-calculator-variant" :loading="diPreviewLoading" @click="recalculateDiPreview">Get NAV &amp; Recalc</v-btn>
            </v-col>
            <v-col cols="4"><v-text-field v-model.number="diForm.navPerUnit" type="number" step="0.0001" label="NAV / Unit *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="diForm.incomePerUnit" :disabled="diForm.calculationBasis === 'TotalCash'" type="number" step="0.0001" label="DI / Unit" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="diForm.totalCashAmountInput" :disabled="diForm.calculationBasis !== 'TotalCash'" type="number" step="0.01" label="Total Cash Pool" variant="outlined" density="compact" /></v-col>
            <v-col v-if="diForm.distributionPolicyType === 'ThresholdCash'" cols="12"><v-text-field v-model.number="diForm.cashThresholdAmount" type="number" label="If >= Threshold Then Cash (Optional)" variant="outlined" density="compact" /></v-col>
            <v-col cols="12"><v-text-field v-model="diForm.notes" label="Notes" variant="outlined" density="compact" /></v-col>
          </v-row>
          <v-alert v-if="diPreview" type="info" variant="tonal" density="compact" class="mb-3">
            <strong>FCP CumDate Eligible:</strong> {{ Number(diPreview.eligibleUnitPosition).toLocaleString(undefined, { maximumFractionDigits: 4 }) }} units
            ({{ diPreview.eligibleDirectClients }} Direct, {{ diPreview.eligibleAperdClients }} APERD) &middot;
            NAV: {{ diPreview.resolvedNavPerUnit.toFixed(4) }} ({{ diPreview.navSource }}) &middot;
            Total Cash: <strong>{{ Number(diPreview.computedTotalCashAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong>
          </v-alert>
          <v-switch v-model="diForm.submitImmediately" label="Submit immediately for approval" color="primary" density="compact" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="diDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveIncome">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Create / Edit Regular Instruction Dialog -->
    <v-dialog v-model="regDialog" max-width="640">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">{{ regEditingId ? 'Edit Draft Regular Instruction' : 'New Regular Instruction' }}</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="regDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row dense>
            <v-col cols="12" sm="6"><v-select v-model="regForm.fundClientId" :items="clients" :item-title="(c: any) => (c && c.clientCode ? `${c.clientCode} - ${c.displayName}` : '')" item-value="id" label="Fund Client *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="regForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="regForm.fundCashAccountId" :items="regFundCashAccounts" :item-title="(c: any) => (c && c.accountNumber ? `${c.bankName} - ${c.accountNumber}` : '')" item-value="id" label="Fund Cash Account" clearable variant="outlined" density="compact" /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="regForm.projectId" :items="regProjects" item-title="name" item-value="id" label="Project" clearable variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-select v-model="regForm.transactionType" :items="['Subscription','Redemption']" label="Trx Type" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model="regForm.startDate" type="date" label="Start Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="4"><v-text-field v-model="regForm.expirationDate" type="date" label="Expiration Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="regForm.debitDayOfMonth" type="number" min="1" max="28" label="Debit Day" variant="outlined" density="compact" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="regForm.grossAmount" type="number" label="Gross Amt *" variant="outlined" density="compact" /></v-col>
            <v-col cols="3"><v-select v-model="regForm.feeType" :items="['Percent','Amount']" label="Fee Type" variant="outlined" density="compact" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="regForm.feeValue" type="number" step="0.01" :label="regForm.feeType === 'Percent' ? 'Fee (%)' : 'Fee Amt'" variant="outlined" density="compact" /></v-col>
            <v-col cols="12">
              <v-alert type="info" variant="tonal" density="compact" class="mb-2">
                Live Computed Nett Amount: <strong>{{ computedRegNetAmount.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong>
              </v-alert>
            </v-col>
            <v-col cols="12"><v-text-field v-model="regForm.notes" label="Notes" variant="outlined" density="compact" /></v-col>
          </v-row>
          <div class="d-flex ga-6">
            <v-switch v-model="regForm.isActive" label="Active Schedule" color="success" density="compact" hide-details />
            <v-switch v-model="regForm.submitImmediately" label="Submit immediately" color="primary" density="compact" hide-details />
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="regDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveRegularInstruction">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Create / Edit Regular Instruction Project Dialog -->
    <v-dialog v-model="projDialog" max-width="500">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">{{ projEditingId ? 'Edit Draft Project' : 'New Regular Instruction Project' }}</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="projForm.projectCode" label="Project Code *" variant="outlined" density="compact" />
          <v-text-field v-model="projForm.name" label="Project Name *" variant="outlined" density="compact" />
          <v-select v-model="projForm.bankId" :items="banks" item-title="name" item-value="id" label="Autodebit Partner Bank" clearable variant="outlined" density="compact" />
          <v-text-field v-model="projForm.description" label="Description" variant="outlined" density="compact" />
          <v-switch v-model="projForm.submitImmediately" label="Submit immediately" color="primary" density="compact" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="projDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveProject">Save Project</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Generate Regular Instruction Modal (Recal + Send Transaction) -->
    <v-dialog v-model="genRegDialog" max-width="960" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Generate Regular Instruction Transactions</div>
            <div class="text-caption text-medium-emphasis">Recalculate eligible Approved &amp; Active autodebit schedules for the selected date, then Send to Unit Transactions</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="genRegDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row dense align="center" class="mb-3">
            <v-col cols="12" sm="3"><v-text-field v-model="genRegForm.executionDate" type="date" label="Execution Date *" variant="outlined" density="compact" hide-details /></v-col>
            <v-col cols="12" sm="3"><v-select v-model="genRegForm.projectId" :items="regProjects" item-title="name" item-value="id" label="Project (All)" clearable variant="outlined" density="compact" hide-details /></v-col>
            <v-col cols="12" sm="3"><v-select v-model="genRegForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (All)" clearable variant="outlined" density="compact" hide-details /></v-col>
            <v-col cols="12" sm="3"><v-btn block color="info" variant="tonal" prepend-icon="mdi-calculator-variant" :loading="genRegLoading" @click="runRecalPreview">Recal Preview</v-btn></v-col>
          </v-row>
          <v-table density="compact" class="mi-data-table border rounded-lg mb-3">
            <thead>
              <tr><th>Doc No / Project</th><th>Client (IFUA)</th><th>Fund</th><th>Client Bank</th><th class="text-right">Gross / Fee / Nett</th><th>Status</th></tr>
            </thead>
            <tbody>
              <tr v-for="row in genRegPreview" :key="row.regularInstructionId">
                <td class="text-caption"><div class="font-weight-bold">{{ row.documentNumber }}</div><div class="text-medium-emphasis">{{ row.projectName || '-' }}</div></td>
                <td class="text-caption"><div class="font-weight-semibold">{{ row.clientName }}</div><div class="text-medium-emphasis">IFUA: {{ row.clientIfua || '-' }}</div></td>
                <td class="font-weight-bold">{{ row.fundCode }} ({{ row.currencyCode }})</td>
                <td class="text-caption">{{ row.bankName || '-' }} {{ row.accountNumber || '' }}</td>
                <td class="text-right text-caption">
                  <div>{{ Number(row.grossAmount).toLocaleString() }} - {{ Number(row.feeAmount).toLocaleString() }}</div>
                  <div class="font-weight-bold text-primary">{{ Number(row.netAmount).toLocaleString() }}</div>
                </td>
                <td><v-chip size="x-small" :color="row.alreadyGenerated ? 'secondary' : 'success'" variant="tonal">{{ row.alreadyGenerated ? 'Already Generated' : 'Ready' }}</v-chip></td>
              </tr>
              <tr v-if="!genRegPreview.length"><td colspan="6" class="text-center py-5 text-medium-emphasis">No eligible Approved &amp; Active Regular Instructions match the execution date's debit day.</td></tr>
            </tbody>
          </v-table>
          <v-switch v-model="genRegForm.submitImmediately" label="Auto-submit generated Unit Transactions to Approval Workflow" color="primary" density="compact" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer />
          <v-btn variant="text" @click="genRegDialog = false">Close</v-btn>
          <v-btn color="success" variant="flat" prepend-icon="mdi-send-check-outline" :loading="genRegSending" :disabled="!genRegPreview.some(r => !r.alreadyGenerated)" @click="sendRegularTransactions">
            Send Transaction ({{ genRegPreview.filter(r => !r.alreadyGenerated).length }})
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
