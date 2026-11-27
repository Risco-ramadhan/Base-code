<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiFund, MiFundCashAccount, MiFundMultiShareClass, MiAgent, MiAgentFeeRule, MiCurrency, MiBank, MiBankBranch
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('funds')
const loading = ref(false)
const saving = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const funds = ref<MiFund[]>([])
const cashAccounts = ref<MiFundCashAccount[]>([])
const multiShares = ref<MiFundMultiShareClass[]>([])
const agents = ref<MiAgent[]>([])
const agentFees = ref<MiAgentFeeRule[]>([])
const currencies = ref<MiCurrency[]>([])
const banks = ref<MiBank[]>([])
const bankBranches = ref<MiBankBranch[]>([])

// KPI Summaries
const approvedFundCount = computed(() => funds.value.filter(f => f.workflow.approvalStatus === 'Approved' && !f.isDormant).length)
const syariahOrMultiCount = computed(() => funds.value.filter(f => f.isSyariah || f.isMultishareParent).length)

// Complex Mutual Fund Create / Edit Dialog
const fundDialog = ref(false)
const fundDialogTab = ref('core')
const fundTabOrder = ['core', 'fees', 'limits', 'flags'] as const
const fundTabIndex = computed(() => fundTabOrder.indexOf(fundDialogTab.value as any))
const editingFundId = ref<string | null>(null)
const fundFormRef = ref<any>(null)
const fundFormError = ref('')

const prevFundTab = () => { if (fundTabIndex.value > 0) fundDialogTab.value = fundTabOrder[fundTabIndex.value - 1] }
const nextFundTab = () => { if (fundTabIndex.value < fundTabOrder.length - 1) fundDialogTab.value = fundTabOrder[fundTabIndex.value + 1] }

const createDefaultFundForm = () => ({
  fundCode: '',
  fundName: '',
  fundType: 'Equity',
  fundCategory: 'OpenEnd',
  fundTypeInternal: 'Retail',
  currencyId: currencies.value[0]?.id ?? '',
  custodianBankId: null as string | null,
  custodianBankBranchId: null as string | null,
  safekeepingAccountNo: '',
  sinvestCode: '',
  fundSid: '',
  internalCode: '',
  bloombergCode: '',
  isinCode: '',
  nkpdName: '',
  npwp: '',
  ojkLetterNo: '',
  maxUnits: null as number | null,
  issueDate: null as string | null,
  effectiveDate: null as string | null,
  launchDate: new Date().toISOString().slice(0, 10),
  maturityDate: null as string | null,
  isDormant: false,
  isMultishareParent: false,
  isSyariah: false,
  needRecon: true,
  useSinvestFee: false,
  useInternalClosePrice: false,
  isHighRiskInvestment: false,
  isNonWht: false,
  allowSwitching: true,
  managementFeePct: 1.5,
  custodyFeePct: 0.2,
  maxSubscriptionFeePct: 2.0,
  maxRedemptionFeePct: 1.0,
  maxSwitchingFeePct: 1.0,
  defaultSubscriptionFeePct: 1.0,
  defaultRedemptionFeePct: 0.5,
  defaultSwitchingFeePct: 0.5,
  managementFeeMethod: 'DailyNav',
  sharingFeeCalculation: 'DailyAum',
  defaultRedemptionPaymentDays: 2,
  navRoundingMode: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp',
  navDecimalPrecision: 4,
  unitRoundingMode: 'RoundDown' as 'HalfUp' | 'RoundDown' | 'RoundUp',
  unitDecimalPlaces: 4,
  minInitialSubscription: 100000,
  minSubsequentSubscription: 100000,
  minRedemptionAmount: 100000,
  minRemainingBalanceUnits: 0,
  minRemainingBalanceAmount: 100000,
  maxRedemptionPerDayPct: 20 as number | null,
  maxRedemptionPerDayAmount: null as number | null,
  maxSwitchingPerDayAmount: null as number | null,
  minSwitchOutAmount: 100000,
  minSwitchInAmount: 100000,
  description: '',
  submitImmediately: false
})

const fundForm = ref(createDefaultFundForm())

const filteredCustodianBranches = computed(() =>
  fundForm.value.custodianBankId
    ? bankBranches.value.filter(b => b.bankId === fundForm.value.custodianBankId)
    : bankBranches.value
)

// Detail Preview Dialog
const detailDialog = ref(false)
const selectedFund = ref<MiFund | null>(null)
const openFundDetail = (f: MiFund) => { selectedFund.value = f; detailDialog.value = true }

// Validation Rules
const reqRule = (label: string) => (v: any) => (v !== null && v !== undefined && String(v).trim() !== '') || `${label} is required`
const pctRule = (v: any) => (v === null || v === '' || (Number(v) >= 0 && Number(v) <= 100)) || 'Must be 0% - 100%'
const nonNegRule = (v: any) => (v === null || v === '' || Number(v) >= 0) || 'Cannot be negative'
const precisionRule = (v: any) => (Number(v) >= 2 && Number(v) <= 10) || 'Must be 2 - 10'
const tPlusRule = (v: any) => (Number(v) >= 0 && Number(v) <= 14) || 'Must be 0 - 14 business days'
const npwpRule = (v: string) => {
  if (!v || !v.trim()) return true
  const digits = v.replace(/\D/g, '')
  return digits.length === 15 || digits.length === 16 || 'NPWP must be 15 or 16 digits'
}
const isinRule = (v: string) => {
  if (!v || !v.trim()) return true
  return /^[A-Z]{2}[A-Z0-9]{9}[0-9]$/i.test(v.trim()) || 'Invalid ISIN (12 chars, e.g. IDN000123401)'
}
const maturityRule = (v: string | null) => {
  if (fundForm.value.fundType === 'Protected' && !v) return 'Maturity Date is mandatory for Protected Fund'
  if (v && fundForm.value.launchDate && v <= fundForm.value.launchDate) return 'Maturity Date must be after Launch Date'
  return true
}
const subsequentRule = (v: any) => {
  if (fundForm.value.minInitialSubscription > 0 && Number(v) > Number(fundForm.value.minInitialSubscription))
    return 'Cannot exceed Min Initial Subscription'
  return true
}

const custodianBanks = computed(() => banks.value.filter(b => b.isCustodian))
const approvedAgents = computed(() => agents.value.filter(a => a.workflow.approvalStatus === 'Approved'))

const cashDialog = ref(false)
const editingCashId = ref<string | null>(null)
const defaultCashForm = () => ({
  fundId: null as string | null,
  bankId: null as string | null,
  bankBranchId: null as string | null,
  currencyId: currencies.value[0]?.id ?? null as string | null,
  agentId: null as string | null,
  accountNumber: '',
  accountName: '',
  purpose: 'Subscription',
  isPublic: true,
  isDefaultInvestment: false,
  submitImmediately: true
})
const cashForm = ref(defaultCashForm())
const filteredCashCustodianBranches = computed(() =>
  cashForm.value.bankId
    ? bankBranches.value.filter(b => b.bankId === cashForm.value.bankId && b.bankIsCustodian)
    : bankBranches.value.filter(b => b.bankIsCustodian)
)
const openCreateCash = () => { editingCashId.value = null; cashForm.value = defaultCashForm(); cashDialog.value = true }
const openEditCash = (c: MiFundCashAccount) => {
  editingCashId.value = c.id
  cashForm.value = {
    fundId: c.fundId, bankId: c.bankId, bankBranchId: c.bankBranchId ?? null,
    currencyId: c.currencyId, agentId: c.agentId ?? null,
    accountNumber: c.accountNumber, accountName: c.accountName, purpose: c.purpose,
    isPublic: c.isPublic, isDefaultInvestment: c.isDefaultInvestment, submitImmediately: false
  }
  cashDialog.value = true
}

const msDialog = ref(false)
const msForm = ref({ effectiveDate: new Date().toISOString().slice(0, 10), parentFundId: null as string | null, childFundId: null as string | null, shareClassCode: 'CLASS-B', allocationRatioPct: 50, submitImmediately: true })

const agentDialog = ref(false)
const editingAgentId = ref<string | null>(null)
const defaultAgentForm = () => ({
  agentCode: '', name: '', agentType: 'APERD', email: '', phone: '', fax: '', address: '', npwp: '',
  bankId: null as string | null, bankAccountNo: '', isActive: true,
  managementFeeCalculation: 'DailyNav', sharingFeeCalculation: 'DailyAum',
  usePph23: true, usePph21: false, usePpn: true,
  activeDate: new Date().toISOString().slice(0, 10) as string | null,
  agentLevel: 'Branch', agentGroup: 'BankAPERD',
  parentAgentId: null as string | null, parentEffectiveDate: null as string | null,
  depth: 0, allowedFifo: true, description: '',
  submitImmediately: true
})
const agentForm = ref(defaultAgentForm())
const parentAgentCandidates = computed(() =>
  editingAgentId.value ? agents.value.filter(a => a.id !== editingAgentId.value) : agents.value
)
const openCreateAgent = () => { editingAgentId.value = null; agentForm.value = defaultAgentForm(); agentDialog.value = true }
const openEditAgent = (a: MiAgent) => {
  editingAgentId.value = a.id
  agentForm.value = {
    agentCode: a.agentCode, name: a.name, agentType: a.agentType,
    email: a.email ?? '', phone: a.phone ?? '', fax: a.fax ?? '', address: a.address ?? '', npwp: a.npwp ?? '',
    bankId: a.bankId ?? null, bankAccountNo: a.bankAccountNo ?? '', isActive: a.isActive,
    managementFeeCalculation: a.managementFeeCalculation ?? 'DailyNav',
    sharingFeeCalculation: a.sharingFeeCalculation ?? 'DailyAum',
    usePph23: a.usePph23, usePph21: a.usePph21, usePpn: a.usePpn,
    activeDate: a.activeDate ?? null, agentLevel: a.agentLevel ?? '', agentGroup: a.agentGroup ?? '',
    parentAgentId: a.parentAgentId ?? null, parentEffectiveDate: a.parentEffectiveDate ?? null,
    depth: a.depth ?? 0, allowedFifo: a.allowedFifo, description: a.description ?? '',
    submitImmediately: false
  }
  agentDialog.value = true
}

const feeDialog = ref(false)
const feeForm = ref({ agentId: null as string | null, fundId: null as string | null, effectiveFrom: new Date().toISOString().slice(0, 10), sharingFeeType: 'ManagementFee', sharePct: 40, isDirect: false, submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const [f, c, m, a, af, cur, b, bb] = await Promise.all([
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: true } }),
      api.get<ApiResponse<MiFundCashAccount[]>>('/mi/funds/cash-accounts'),
      api.get<ApiResponse<MiFundMultiShareClass[]>>('/mi/funds/multi-share-classes'),
      api.get<ApiResponse<MiAgent[]>>('/mi/funds/agents'),
      api.get<ApiResponse<MiAgentFeeRule[]>>('/mi/funds/agent-fee-rules'),
      api.get<ApiResponse<MiCurrency[]>>('/mi/reference/currencies'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
      api.get<ApiResponse<MiBankBranch[]>>('/mi/reference/bank-branches'),
    ])
    funds.value = f.data.data
    cashAccounts.value = c.data.data
    multiShares.value = m.data.data
    agents.value = a.data.data
    agentFees.value = af.data.data
    currencies.value = cur.data.data
    banks.value = b.data.data
    bankBranches.value = bb.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load funds & agents', 'error')
  } finally {
    loading.value = false
  }
}

const openCreateFund = () => {
  editingFundId.value = null
  fundFormError.value = ''
  fundDialogTab.value = 'core'
  fundForm.value = createDefaultFundForm()
  fundDialog.value = true
}

const openEditFund = (f: MiFund) => {
  editingFundId.value = f.id
  fundFormError.value = ''
  fundDialogTab.value = 'core'
  fundForm.value = {
    fundCode: f.fundCode,
    fundName: f.fundName,
    fundType: f.fundType,
    fundCategory: f.fundCategory ?? 'OpenEnd',
    fundTypeInternal: f.fundTypeInternal ?? 'Retail',
    currencyId: f.currencyId,
    custodianBankId: f.custodianBankId ?? null,
    custodianBankBranchId: f.custodianBankBranchId ?? null,
    safekeepingAccountNo: f.safekeepingAccountNo ?? '',
    sinvestCode: f.sinvestCode ?? '',
    fundSid: f.fundSid ?? '',
    internalCode: f.internalCode ?? '',
    bloombergCode: f.bloombergCode ?? '',
    isinCode: f.isinCode ?? '',
    nkpdName: f.nkpdName ?? '',
    npwp: f.npwp ?? '',
    ojkLetterNo: f.ojkLetterNo ?? '',
    maxUnits: f.maxUnits ?? null,
    issueDate: f.issueDate ?? null,
    effectiveDate: f.effectiveDate ?? null,
    launchDate: f.launchDate,
    maturityDate: f.maturityDate ?? null,
    isDormant: f.isDormant,
    isMultishareParent: f.isMultishareParent,
    isSyariah: f.isSyariah,
    needRecon: f.needRecon,
    useSinvestFee: f.useSinvestFee,
    useInternalClosePrice: f.useInternalClosePrice,
    isHighRiskInvestment: f.isHighRiskInvestment,
    isNonWht: f.isNonWht,
    allowSwitching: f.allowSwitching,
    managementFeePct: f.managementFeePct,
    custodyFeePct: f.custodyFeePct,
    maxSubscriptionFeePct: f.maxSubscriptionFeePct,
    maxRedemptionFeePct: f.maxRedemptionFeePct,
    maxSwitchingFeePct: f.maxSwitchingFeePct,
    defaultSubscriptionFeePct: f.defaultSubscriptionFeePct,
    defaultRedemptionFeePct: f.defaultRedemptionFeePct,
    defaultSwitchingFeePct: f.defaultSwitchingFeePct,
    managementFeeMethod: f.managementFeeMethod ?? 'DailyNav',
    sharingFeeCalculation: f.sharingFeeCalculation ?? 'DailyAum',
    defaultRedemptionPaymentDays: f.defaultRedemptionPaymentDays,
    navRoundingMode: f.navRoundingMode,
    navDecimalPrecision: f.navDecimalPrecision,
    unitRoundingMode: f.unitRoundingMode,
    unitDecimalPlaces: f.unitDecimalPlaces,
    minInitialSubscription: f.minInitialSubscription,
    minSubsequentSubscription: f.minSubsequentSubscription,
    minRedemptionAmount: f.minRedemptionAmount,
    minRemainingBalanceUnits: f.minRemainingBalanceUnits,
    minRemainingBalanceAmount: f.minRemainingBalanceAmount,
    maxRedemptionPerDayPct: f.maxRedemptionPerDayPct ?? null,
    maxRedemptionPerDayAmount: f.maxRedemptionPerDayAmount ?? null,
    maxSwitchingPerDayAmount: f.maxSwitchingPerDayAmount ?? null,
    minSwitchOutAmount: f.minSwitchOutAmount,
    minSwitchInAmount: f.minSwitchInAmount,
    description: f.description ?? '',
    submitImmediately: false
  }
  fundDialog.value = true
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

const saveFund = async () => {
  fundFormError.value = ''
  if (fundFormRef.value) {
    const { valid } = await fundFormRef.value.validate()
    if (!valid) {
      fundFormError.value = 'Please review highlighted validation errors across tabs before saving.'
      return
    }
  }

  saving.value = true
  try {
    const payload = {
      ...fundForm.value,
      maxUnits: fundForm.value.maxUnits || null,
      maxRedemptionPerDayPct: fundForm.value.maxRedemptionPerDayPct || null,
      maxRedemptionPerDayAmount: fundForm.value.maxRedemptionPerDayAmount || null,
      maxSwitchingPerDayAmount: fundForm.value.maxSwitchingPerDayAmount || null,
      issueDate: fundForm.value.issueDate || null,
      effectiveDate: fundForm.value.effectiveDate || null,
      maturityDate: fundForm.value.maturityDate || null
    }
    if (editingFundId.value) {
      await api.put(`/mi/funds/${editingFundId.value}`, payload)
    } else {
      await api.post('/mi/funds', payload)
    }
    fundDialog.value = false
    snackbar.notify(editingFundId.value ? 'Mutual Fund updated.' : 'Mutual Fund created.')
    await loadAll()
  } catch (err: any) {
    fundFormError.value = err?.response?.data?.message || 'Save failed'
    snackbar.notify(fundFormError.value, 'error')
  } finally {
    saving.value = false
  }
}

const saveCash = async () => {
  try {
    if (editingCashId.value) await api.put(`/mi/funds/cash-accounts/${editingCashId.value}`, cashForm.value)
    else await api.post('/mi/funds/cash-accounts', cashForm.value)
    cashDialog.value = false
    snackbar.notify(editingCashId.value ? 'Fund cash account updated.' : 'Fund cash account saved.')
    await loadAll()
  }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveMultiShare = async () => {
  try { await api.post('/mi/funds/multi-share-classes', msForm.value); msDialog.value = false; snackbar.notify('Multi-share mapping saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveAgent = async () => {
  try {
    const payload = {
      ...agentForm.value,
      activeDate: agentForm.value.activeDate || null,
      parentEffectiveDate: agentForm.value.parentAgentId ? (agentForm.value.parentEffectiveDate || null) : null
    }
    if (editingAgentId.value) await api.put(`/mi/funds/agents/${editingAgentId.value}`, payload)
    else await api.post('/mi/funds/agents', payload)
    agentDialog.value = false
    snackbar.notify(editingAgentId.value ? 'Agent updated.' : 'Agent saved.')
    await loadAll()
  }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveAgentFee = async () => {
  try { await api.post('/mi/funds/agent-fee-rules', feeForm.value); feeDialog.value = false; snackbar.notify('Agent fee rule saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <!-- Page Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Funds, Cash Accounts &amp; Selling Agents</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Mutual Fund master setup (Regulatory Identifiers, Fee &amp; Rounding Rules, T+N Settlement, Threshold Controls) &amp; APERD Agents.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreateFund">New Mutual Fund</v-btn>
      </div>
    </div>

    <!-- KPI Summary Row -->
    <v-row dense class="mb-5">
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Total Funds</div>
              <div class="text-h5 font-weight-bold mt-1">{{ funds.length }}</div>
            </div>
            <v-avatar color="primary" variant="tonal" rounded="lg" size="42"><v-icon>mdi-briefcase-variant-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Active Approved</div>
              <div class="text-h5 font-weight-bold text-success mt-1">{{ approvedFundCount }}</div>
            </div>
            <v-avatar color="success" variant="tonal" rounded="lg" size="42"><v-icon>mdi-check-decagram-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Syariah / Multishare</div>
              <div class="text-h5 font-weight-bold text-info mt-1">{{ syariahOrMultiCount }}</div>
            </div>
            <v-avatar color="info" variant="tonal" rounded="lg" size="42"><v-icon>mdi-sitemap-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Cash Refs &amp; Agents</div>
              <div class="text-h5 font-weight-bold mt-1">{{ cashAccounts.length }} / {{ agents.length }}</div>
            </div>
            <v-avatar color="warning" variant="tonal" rounded="lg" size="42"><v-icon>mdi-bank-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Main Tabbed Workspace Card -->
    <v-card class="materio-card overflow-hidden">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="funds" prepend-icon="mdi-briefcase-variant-outline">Funds ({{ funds.length }})</v-tab>
        <v-tab value="cash" prepend-icon="mdi-bank-transfer">Cash Ref ({{ cashAccounts.length }})</v-tab>
        <v-tab value="multishare" prepend-icon="mdi-sitemap-outline">Share Class ({{ multiShares.length }})</v-tab>
        <v-tab value="agents" prepend-icon="mdi-account-tie-voice-outline">Agents &amp; Fees ({{ agents.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="funds">
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr>
                <th>Fund Code</th>
                <th>Fund Name &amp; Custodian</th>
                <th>Type / T+N</th>
                <th>Fees &amp; Min Subs</th>
                <th>Flags</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="f in funds" :key="f.id">
                <td>
                  <div class="font-weight-bold text-primary cursor-pointer" @click="openFundDetail(f)">{{ f.fundCode }}</div>
                  <div class="text-caption text-medium-emphasis">{{ f.isinCode || f.sinvestCode || '-' }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ f.fundName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ f.currencyCode }} &middot; {{ f.custodianBankName || 'No Custodian' }} &middot; {{ f.launchDate }}</div>
                </td>
                <td class="text-caption">
                  <v-chip size="x-small" color="info" variant="tonal" class="mb-1 font-weight-semibold">{{ f.fundType }}</v-chip>
                  <div><strong>T+{{ f.defaultRedemptionPaymentDays }}</strong> &middot; {{ f.navDecimalPrecision }}d/{{ f.unitDecimalPlaces }}d</div>
                </td>
                <td class="text-caption">
                  <div>Mgmt <strong>{{ f.managementFeePct }}%</strong> / Cust {{ f.custodyFeePct }}%</div>
                  <div class="text-medium-emphasis">Min: {{ Number(f.minInitialSubscription).toLocaleString() }}</div>
                </td>
                <td>
                  <div class="d-flex flex-wrap ga-1">
                    <v-chip v-if="f.isMultishareParent" size="x-small" color="primary" variant="tonal">Multi</v-chip>
                    <v-chip v-if="f.isSyariah" size="x-small" color="success" variant="tonal">Syariah</v-chip>
                    <v-chip v-if="f.allowSwitching" size="x-small" color="info" variant="outlined">Switch</v-chip>
                    <v-chip v-if="f.isHighRiskInvestment" size="x-small" color="warning" variant="flat">HighRisk</v-chip>
                    <v-chip v-if="f.isDormant" size="x-small" color="error" variant="tonal">Dormant</v-chip>
                  </div>
                </td>
                <td><ApprovalStatusChip :status="f.workflow.approvalStatus" :current-step="f.workflow.currentStepOrder" :total-steps="f.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-tooltip text="View Full Specification">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-eye-outline" size="x-small" variant="text" @click="openFundDetail(f)" /></template>
                    </v-tooltip>
                    <v-tooltip v-if="f.workflow.isEditable" text="Edit Draft Fund">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditFund(f)" /></template>
                    </v-tooltip>
                    <MiWorkflowActions :workflow="f.workflow" :endpoint-base="`/mi/funds/${f.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="cash">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreateCash">Add Fund Cash Account</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead><tr><th>Fund</th><th>Custodian Bank &amp; Branch</th><th>Account Number / Name</th><th>Selling Agent</th><th>Purpose</th><th>Flags</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="c in cashAccounts" :key="c.id">
                <td class="font-weight-bold text-primary">{{ c.fundCode }}</td>
                <td>
                  <div class="font-weight-medium">{{ c.bankName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ c.bankBranchName || 'Head Office' }} &middot; {{ c.currencyCode }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ c.accountNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ c.accountName }}</div>
                </td>
                <td class="text-caption">{{ c.agentCode ? `${c.agentCode} — ${c.agentName}` : 'All Channels' }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ c.purpose }}</v-chip></td>
                <td>
                  <v-chip v-if="c.isPublic" size="x-small" color="info" variant="tonal" class="me-1">Public</v-chip>
                  <v-chip v-if="c.isDefaultInvestment" size="x-small" color="success" variant="tonal">Default Inv</v-chip>
                </td>
                <td><ApprovalStatusChip :status="c.workflow.approvalStatus" :current-step="c.workflow.currentStepOrder" :total-steps="c.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="c.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditCash(c)" />
                    <MiWorkflowActions :workflow="c.workflow" :endpoint-base="`/mi/funds/cash-accounts/${c.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="multishare">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="msDialog = true">Add Share Class Mapping</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead><tr><th>Effective Date</th><th>Parent Fund</th><th>Child Share Class Fund</th><th>Class Code</th><th>Ratio %</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="m in multiShares" :key="m.id">
                <td>{{ m.effectiveDate }}</td>
                <td class="font-weight-bold text-primary">{{ m.parentFundCode }}</td>
                <td class="font-weight-bold">{{ m.childFundCode }}</td>
                <td><v-chip size="x-small" color="primary" variant="tonal">{{ m.shareClassCode }}</v-chip></td>
                <td>{{ m.allocationRatioPct ?? '-' }}%</td>
                <td><ApprovalStatusChip :status="m.workflow.approvalStatus" :current-step="m.workflow.currentStepOrder" :total-steps="m.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="m.workflow" :endpoint-base="`/mi/funds/multi-share-classes/${m.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="agents">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Selling Agents &amp; Direct Sales ({{ agents.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateAgent">Add Agent</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table mb-6 border rounded-lg">
            <thead><tr><th>Code</th><th>Name &amp; Level/Group</th><th>Type</th><th>Parent / Hierarchy</th><th>Tax &amp; FIFO Flags</th><th>Bank Account</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="a in agents" :key="a.id">
                <td class="font-weight-bold text-primary">{{ a.agentCode }}</td>
                <td>
                  <div class="font-weight-medium">{{ a.name }}</div>
                  <div class="text-caption text-medium-emphasis">{{ a.agentLevel || '-' }} &middot; {{ a.agentGroup || '-' }}</div>
                </td>
                <td><v-chip size="x-small" :color="a.agentType === 'APERD' ? 'warning' : 'success'" variant="tonal">{{ a.agentType }}</v-chip></td>
                <td class="text-caption">
                  <div>{{ a.parentAgentCode ? `${a.parentAgentCode} (${a.parentAgentName})` : 'Root' }}</div>
                  <div class="text-medium-emphasis">Depth: {{ a.depth }} &middot; {{ a.activeDate || '-' }}</div>
                </td>
                <td>
                  <div class="d-flex flex-wrap ga-1">
                    <v-chip v-if="a.usePph23" size="x-small" color="info" variant="tonal">PPh23</v-chip>
                    <v-chip v-if="a.usePph21" size="x-small" color="info" variant="tonal">PPh21</v-chip>
                    <v-chip v-if="a.usePpn" size="x-small" color="primary" variant="tonal">PPN</v-chip>
                    <v-chip v-if="a.allowedFifo" size="x-small" color="success" variant="outlined">FIFO</v-chip>
                  </div>
                </td>
                <td class="text-caption">{{ a.bankName || '-' }} {{ a.bankAccountNo || '' }}</td>
                <td><ApprovalStatusChip :status="a.workflow.approvalStatus" :current-step="a.workflow.currentStepOrder" :total-steps="a.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="a.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditAgent(a)" />
                    <MiWorkflowActions :workflow="a.workflow" :endpoint-base="`/mi/funds/agents/${a.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Agent Sharing Fee Rules ({{ agentFees.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="feeDialog = true">Add Agent Fee Rule</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead><tr><th>Effective</th><th>Agent</th><th>Fund</th><th>Fee Type</th><th>Share %</th><th>Channel</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="af in agentFees" :key="af.id">
                <td>{{ af.effectiveFrom }}</td>
                <td>{{ af.agentCode }} - {{ af.agentName }}</td>
                <td>{{ af.fundCode || 'ALL' }}</td>
                <td>{{ af.sharingFeeType }}</td>
                <td class="font-weight-bold">{{ af.sharePct }}%</td>
                <td>{{ af.isDirect ? 'Direct' : 'Indirect' }}</td>
                <td><ApprovalStatusChip :status="af.workflow.approvalStatus" :current-step="af.workflow.currentStepOrder" :total-steps="af.workflow.totalSteps" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Professional 4-Tab Mutual Fund Create / Edit Dialog -->
    <v-dialog v-model="fundDialog" max-width="1060" scrollable persistent>
      <v-card class="rounded-lg overflow-hidden">
        <!-- Sticky Header -->
        <div class="mi-dialog-header d-flex align-center justify-space-between">
          <div class="d-flex align-center ga-3">
            <v-avatar color="primary" variant="tonal" rounded="lg" size="40">
              <v-icon>mdi-briefcase-variant-outline</v-icon>
            </v-avatar>
            <div>
              <div class="text-h6 font-weight-bold" style="line-height: 1.2">
                {{ editingFundId ? 'Edit Draft Mutual Fund' : 'Create Mutual Fund Master' }}
              </div>
              <div class="text-caption text-medium-emphasis">
                Step {{ fundTabIndex + 1 }} of 4 &mdash; Structured regulatory, fee, rounding, threshold &amp; operational parameters
              </div>
            </div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="fundDialog = false" />
        </div>

        <!-- Tab Navigation -->
        <v-tabs v-model="fundDialogTab" color="primary" class="mi-dialog-tabs" show-arrows>
          <v-tab value="core" prepend-icon="mdi-card-text-outline">1. Core &amp; Legal</v-tab>
          <v-tab value="fees" prepend-icon="mdi-percent-outline">2. Fees &amp; T+N</v-tab>
          <v-tab value="limits" prepend-icon="mdi-shield-alert-outline">3. Limits</v-tab>
          <v-tab value="flags" prepend-icon="mdi-toggle-switch-outline">4. Flags &amp; Notes</v-tab>
        </v-tabs>

        <!-- Scrollable Body Canvas -->
        <v-card-text class="mi-dialog-body" style="max-height: 68vh">
          <v-alert v-if="fundFormError" type="error" variant="tonal" density="comfortable" class="mb-4" closable @click:close="fundFormError = ''">
            {{ fundFormError }}
          </v-alert>

          <v-form ref="fundFormRef">
            <v-window v-model="fundDialogTab">
              <!-- TAB 1: Core & Regulatory -->
              <v-window-item value="core">
                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-tag-outline</v-icon></span>
                      <span>Basic Identity &amp; Classification</span>
                    </div>
                    <span class="text-caption text-medium-emphasis">Fields marked * are mandatory</span>
                  </div>
                  <v-row>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.fundCode" label="Fund Code *" :rules="[reqRule('Fund Code')]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="6">
                      <v-text-field v-model="fundForm.fundName" label="Fund Official Name *" :rules="[reqRule('Fund Name')]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-select v-model="fundForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" :rules="[reqRule('Currency')]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="4">
                      <v-select v-model="fundForm.fundType" :items="['Equity','FixedIncome','MoneyMarket','Balanced','Protected','Syariah','ETF','KPD']" label="Fund Type *" :rules="[reqRule('Fund Type')]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="4">
                      <v-select v-model="fundForm.fundCategory" :items="['OpenEnd','CloseEnd','RDPT','ETF','KPD','DINFRA']" label="Fund Category" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="4">
                      <v-select v-model="fundForm.fundTypeInternal" :items="['Retail','Institutional','Private','MultiShare']" label="Internal Classification" variant="outlined" density="compact" />
                    </v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-bank-outline</v-icon></span>
                      <span>Custodian, Safekeeping &amp; Regulatory Identifiers</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" md="4">
                      <v-select v-model="fundForm.custodianBankId" :items="banks" item-title="name" item-value="id" label="Custodian Bank" clearable variant="outlined" density="compact" @update:model-value="fundForm.custodianBankBranchId = null" />
                    </v-col>
                    <v-col cols="12" md="4">
                      <v-select v-model="fundForm.custodianBankBranchId" :items="filteredCustodianBranches" item-title="name" item-value="id" label="Custodian Branch" clearable variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="4">
                      <v-text-field v-model="fundForm.safekeepingAccountNo" label="Safekeeping Account No" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.sinvestCode" label="S-INVEST Code" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.fundSid" label="Fund SID (KSEI)" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.isinCode" label="ISIN Code (ISO 6166)" :rules="[isinRule]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.bloombergCode" label="Bloomberg Ticker" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.internalCode" label="Internal Code" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.npwp" label="Fund NPWP (15/16 digits)" :rules="[npwpRule]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model="fundForm.ojkLetterNo" label="OJK Effective Letter No" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12" md="3">
                      <v-text-field v-model.number="fundForm.maxUnits" type="number" label="Max Unit Penyertaan" :rules="[nonNegRule]" variant="outlined" density="compact" />
                    </v-col>
                    <v-col cols="12">
                      <v-text-field v-model="fundForm.nkpdName" label="NKPD / Prospectus Official Name" variant="outlined" density="compact" hide-details="auto" />
                    </v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-calendar-range</v-icon></span>
                      <span>Lifecycle &amp; Regulatory Dates</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="fundForm.issueDate" type="date" label="Issue Date" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="fundForm.effectiveDate" type="date" label="OJK Effective Date" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="fundForm.launchDate" type="date" label="Launch Date *" :rules="[reqRule('Launch Date')]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="fundForm.maturityDate" type="date" :label="fundForm.fundType === 'Protected' ? 'Maturity Date *' : 'Maturity Date'" :rules="[maturityRule]" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>
              </v-window-item>

              <!-- TAB 2: Fees, Rounding & T+N -->
              <v-window-item value="fees">
                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-cash-multiple</v-icon></span>
                      <span>Annual Fund Fees &amp; Calculation Basis</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model.number="fundForm.managementFeePct" type="number" step="0.01" suffix="%" label="Management Fee p.a *" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model.number="fundForm.custodyFeePct" type="number" step="0.01" suffix="%" label="Custody Fee p.a *" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="fundForm.managementFeeMethod" :items="['DailyNav','AverageNav','Tiered']" label="Mgmt Fee Method" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="fundForm.sharingFeeCalculation" :items="['DailyAum','MonthlyAum','NetFee']" label="Sharing Fee Calc" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-percent-outline</v-icon></span>
                      <span>Investor Transaction Fee Caps vs Defaults</span>
                    </div>
                    <span class="text-caption text-medium-emphasis">Default fee cannot exceed maximum cap</span>
                  </div>
                  <v-row>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxSubscriptionFeePct" type="number" step="0.01" suffix="%" label="Max Subscription Fee" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxRedemptionFeePct" type="number" step="0.01" suffix="%" label="Max Redemption Fee" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxSwitchingFeePct" type="number" step="0.01" suffix="%" label="Max Switching Fee" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>

                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultSubscriptionFeePct" type="number" step="0.01" suffix="%" label="Default Subscription Fee" :rules="[pctRule, (v:any) => !fundForm.maxSubscriptionFeePct || Number(v) <= fundForm.maxSubscriptionFeePct || 'Exceeds Max Subs Fee']" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultRedemptionFeePct" type="number" step="0.01" suffix="%" label="Default Redemption Fee" :rules="[pctRule, (v:any) => !fundForm.maxRedemptionFeePct || Number(v) <= fundForm.maxRedemptionFeePct || 'Exceeds Max Redemp Fee']" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultSwitchingFeePct" type="number" step="0.01" suffix="%" label="Default Switching Fee" :rules="[pctRule, (v:any) => !fundForm.maxSwitchingFeePct || Number(v) <= fundForm.maxSwitchingFeePct || 'Exceeds Max Switch Fee']" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-calculator-variant-outline</v-icon></span>
                      <span>Settlement Cycle (T+N) &amp; Precision Rounding</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultRedemptionPaymentDays" type="number" prefix="T +" label="Redemption Settlement Days *" :rules="[tPlusRule]" variant="outlined" density="compact" hint="Auto-skips weekends & MST_MarketHoliday" persistent-hint /></v-col>
                    <v-col cols="6" md="4"><v-select v-model="fundForm.navRoundingMode" :items="['HalfUp','RoundDown','RoundUp']" label="NAV Rounding Mode" variant="outlined" density="compact" /></v-col>
                    <v-col cols="6" md="4"><v-select v-model="fundForm.unitRoundingMode" :items="['HalfUp','RoundDown','RoundUp']" label="Unit Rounding Mode" variant="outlined" density="compact" /></v-col>
                    <v-col cols="6" md="6"><v-text-field v-model.number="fundForm.navDecimalPrecision" type="number" label="NAV Decimal Precision (2-10)" :rules="[precisionRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="6" md="6"><v-text-field v-model.number="fundForm.unitDecimalPlaces" type="number" label="Unit Decimal Places (2-10)" :rules="[precisionRule]" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>
              </v-window-item>

              <!-- TAB 3: Transaction Limits -->
              <v-window-item value="limits">
                <v-alert type="info" variant="tonal" density="compact" class="mb-4 rounded-lg">
                  Breaching these thresholds automatically flags Unit Registry transactions as <strong>High-Risk / Threshold Breach</strong> for Compliance review without losing draft entries.
                </v-alert>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-arrow-down-bold-circle-outline</v-icon></span>
                      <span>Subscription Minimums</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.minInitialSubscription" type="number" label="Min Initial Subscription (MinSubs)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.minSubsequentSubscription" type="number" label="Min Subsequent Top-Up (SubsequentAmount)" :rules="[nonNegRule, subsequentRule]" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-arrow-up-bold-circle-outline</v-icon></span>
                      <span>Redemption Thresholds &amp; Daily Liquidity Caps</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minRedemptionAmount" type="number" label="Min Redemption Amount" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minRemainingBalanceUnits" type="number" step="0.0001" label="Min Remaining Balance (Units)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minRemainingBalanceAmount" type="number" label="Min Remaining Balance (Amount)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.maxRedemptionPerDayPct" type="number" step="0.1" suffix="%" label="Max Redemption / Day (% AUM)" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.maxRedemptionPerDayAmount" type="number" label="Max Redemption / Day (Nominal)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-swap-horizontal-circle-outline</v-icon></span>
                      <span>Switching Limits</span>
                    </div>
                  </div>
                  <v-row>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minSwitchOutAmount" type="number" label="Min Switch Out Amount" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minSwitchInAmount" type="number" label="Min Switch In Amount" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxSwitchingPerDayAmount" type="number" label="Max Switching / Day (Nominal)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>
              </v-window-item>

              <!-- TAB 4: Operational Flags -->
              <v-window-item value="flags">
                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-toggle-switch-outline</v-icon></span>
                      <span>Operational &amp; Compliance Behavior Flags</span>
                    </div>
                  </div>
                  <v-row dense>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Allow Switching</div><div class="text-caption text-medium-emphasis">Permits Switch Out/In</div></div>
                        <v-switch v-model="fundForm.allowSwitching" color="primary" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Custodian Recon</div><div class="text-caption text-medium-emphasis">Mandatory EOD TB Recon</div></div>
                        <v-switch v-model="fundForm.needRecon" color="primary" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Multishare Parent</div><div class="text-caption text-medium-emphasis">Parent share-class fund</div></div>
                        <v-switch v-model="fundForm.isMultishareParent" color="primary" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Syariah Compliant</div><div class="text-caption text-medium-emphasis">Enforces DES Syariah list</div></div>
                        <v-switch v-model="fundForm.isSyariah" color="success" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Use S-INVEST Fee</div><div class="text-caption text-medium-emphasis">Fee sourced from S-INVEST</div></div>
                        <v-switch v-model="fundForm.useSinvestFee" color="info" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Internal Close Price</div><div class="text-caption text-medium-emphasis">Override market pricing</div></div>
                        <v-switch v-model="fundForm.useInternalClosePrice" color="info" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">High-Risk Investment</div><div class="text-caption text-medium-emphasis">Flags compliance alert</div></div>
                        <v-switch v-model="fundForm.isHighRiskInvestment" color="warning" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold">Non-WHT Exempt</div><div class="text-caption text-medium-emphasis">Withholding tax exempt</div></div>
                        <v-switch v-model="fundForm.isNonWht" color="secondary" density="compact" hide-details />
                      </div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile">
                        <div><div class="text-body-2 font-weight-semibold text-error">Dormant Fund</div><div class="text-caption text-medium-emphasis">Blocks all new transactions</div></div>
                        <v-switch v-model="fundForm.isDormant" color="error" density="compact" hide-details />
                      </div>
                    </v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-note-text-outline</v-icon></span>
                      <span>Prospectus Remarks &amp; Workflow Submission</span>
                    </div>
                  </div>
                  <v-textarea v-model="fundForm.description" label="Fund Description / Prospectus Summary" rows="3" variant="outlined" density="compact" />
                  <v-switch v-model="fundForm.submitImmediately" label="Submit immediately into Approval Workflow upon save" color="primary" hide-details />
                </div>
              </v-window-item>
            </v-window>
          </v-form>
        </v-card-text>

        <!-- Sticky Footer with Step Navigation -->
        <v-card-actions class="mi-dialog-footer d-flex justify-space-between align-center">
          <div class="d-flex ga-2">
            <v-btn variant="outlined" prepend-icon="mdi-chevron-left" :disabled="fundTabIndex === 0" @click="prevFundTab">Previous</v-btn>
            <v-btn v-if="fundTabIndex < fundTabOrder.length - 1" variant="tonal" color="primary" append-icon="mdi-chevron-right" @click="nextFundTab">Next Section</v-btn>
          </div>
          <div class="d-flex ga-2">
            <v-btn variant="text" @click="fundDialog = false">Cancel</v-btn>
            <v-btn color="primary" variant="flat" prepend-icon="mdi-content-save-outline" :loading="saving" @click="saveFund">
              {{ editingFundId ? 'Update Draft Fund' : 'Save Mutual Fund' }}
            </v-btn>
          </div>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Polished Fund Detail Dialog -->
    <v-dialog v-model="detailDialog" max-width="860" scrollable>
      <v-card v-if="selectedFund" class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="d-flex align-center ga-2">
              <span class="text-h6 font-weight-bold text-primary">{{ selectedFund.fundCode }}</span>
              <v-chip size="x-small" color="info" variant="tonal">{{ selectedFund.fundType }}</v-chip>
              <ApprovalStatusChip :status="selectedFund.workflow.approvalStatus" :current-step="selectedFund.workflow.currentStepOrder" :total-steps="selectedFund.workflow.totalSteps" />
            </div>
            <div class="text-body-2 text-medium-emphasis mt-1">{{ selectedFund.fundName }}</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="detailDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-file-certificate-outline</v-icon></span><span>Regulatory &amp; Custodian</span></div></div>
            <v-row>
              <v-col cols="6" md="4"><div class="mi-kv-label">Category / Internal</div><div class="mi-kv-value">{{ selectedFund.fundCategory || '-' }} / {{ selectedFund.fundTypeInternal || '-' }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">S-INVEST / ISIN</div><div class="mi-kv-value">{{ selectedFund.sinvestCode || '-' }} / {{ selectedFund.isinCode || '-' }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">NPWP / OJK Letter</div><div class="mi-kv-value">{{ selectedFund.npwp || '-' }} / {{ selectedFund.ojkLetterNo || '-' }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Custodian Bank</div><div class="mi-kv-value">{{ selectedFund.custodianBankName || '-' }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Launch / Maturity</div><div class="mi-kv-value">{{ selectedFund.launchDate }} / {{ selectedFund.maturityDate || 'Open-End' }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Settlement &amp; Rounding</div><div class="mi-kv-value">T+{{ selectedFund.defaultRedemptionPaymentDays }} ({{ selectedFund.navDecimalPrecision }}d / {{ selectedFund.unitDecimalPlaces }}d)</div></v-col>
            </v-row>
          </div>
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-shield-alert-outline</v-icon></span><span>Fees &amp; Transaction Thresholds</span></div></div>
            <v-row>
              <v-col cols="6" md="4"><div class="mi-kv-label">Mgmt / Custody Fee</div><div class="mi-kv-value">{{ selectedFund.managementFeePct }}% / {{ selectedFund.custodyFeePct }}%</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Min Initial / Subsequent</div><div class="mi-kv-value">{{ Number(selectedFund.minInitialSubscription).toLocaleString() }} / {{ Number(selectedFund.minSubsequentSubscription).toLocaleString() }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Min Redemption</div><div class="mi-kv-value">{{ Number(selectedFund.minRedemptionAmount).toLocaleString() }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Min Remaining Balance</div><div class="mi-kv-value">{{ selectedFund.minRemainingBalanceUnits }} u / {{ Number(selectedFund.minRemainingBalanceAmount).toLocaleString() }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Min Switch Out / In</div><div class="mi-kv-value">{{ Number(selectedFund.minSwitchOutAmount).toLocaleString() }} / {{ Number(selectedFund.minSwitchInAmount).toLocaleString() }}</div></v-col>
              <v-col cols="6" md="4"><div class="mi-kv-label">Max Redemp / Day</div><div class="mi-kv-value">{{ selectedFund.maxRedemptionPerDayPct ?? '-' }}% / {{ selectedFund.maxRedemptionPerDayAmount ? Number(selectedFund.maxRedemptionPerDayAmount).toLocaleString() : '-' }}</div></v-col>
            </v-row>
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer justify-end">
          <v-btn variant="tonal" @click="detailDialog = false">Close</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Fund Cash Reference Dialog (Custodian-Only Bank/Branch + Selling Agent #66229935) -->
    <v-dialog v-model="cashDialog" max-width="640">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">{{ editingCashId ? 'Edit Draft Fund Cash Reference' : 'New Fund Cash Reference' }}</div>
            <div class="text-caption text-medium-emphasis">Bank &amp; Branch restricted to Custodian Banks; optional Selling Agent binding (#66229935)</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="cashDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row>
            <v-col cols="12" md="6"><v-select v-model="cashForm.fundId" :items="funds" :item-title="(f: any) => (f && f.fundCode ? `${f.fundCode} — ${f.fundName}` : '')" item-value="id" label="Fund *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="cashForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="cashForm.bankId" :items="custodianBanks" :item-title="(b: any) => (b && b.code ? `${b.code} — ${b.name}` : '')" item-value="id" label="Custodian Bank *" variant="outlined" density="compact" @update:model-value="cashForm.bankBranchId = null" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="cashForm.bankBranchId" :items="filteredCashCustodianBranches" :item-title="(br: any) => (br && br.branchCode ? `${br.branchCode} — ${br.name}` : '')" item-value="id" label="Custodian Bank Branch" clearable variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="6"><v-text-field v-model="cashForm.accountNumber" label="Account Number *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="6"><v-text-field v-model="cashForm.accountName" label="Account Name *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="cashForm.purpose" :items="['Subscription','Redemption','Investment','Operational']" label="Purpose *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="cashForm.agentId" :items="approvedAgents" :item-title="(a: any) => (a && a.agentCode ? `${a.agentCode} — ${a.name}` : '')" item-value="id" label="Selling Agent (Approved, Optional)" clearable variant="outlined" density="compact" /></v-col>
          </v-row>
          <div class="d-flex flex-wrap ga-4 mt-2">
            <v-switch v-model="cashForm.isPublic" label="Is Public" color="primary" hide-details />
            <v-switch v-model="cashForm.isDefaultInvestment" label="Default Investment" color="primary" hide-details />
            <v-switch v-model="cashForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="cashDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCash">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="msDialog" max-width="500">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">New Multi-Share Class Mapping</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="msForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" />
          <v-select v-model="msForm.parentFundId" :items="funds" item-title="fundCode" item-value="id" label="Parent Fund *" variant="outlined" density="compact" />
          <v-select v-model="msForm.childFundId" :items="funds" item-title="fundCode" item-value="id" label="Child Fund *" variant="outlined" density="compact" />
          <v-text-field v-model="msForm.shareClassCode" label="Share Class Code *" variant="outlined" density="compact" />
          <v-text-field v-model.number="msForm.allocationRatioPct" type="number" label="Allocation Ratio %" variant="outlined" density="compact" />
          <v-switch v-model="msForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="msDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveMultiShare">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Full Agent / APERD Dialog (Freedcamp #62886981: Fee Calc, Tax Flags & Hierarchy) -->
    <v-dialog v-model="agentDialog" max-width="860" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">{{ editingAgentId ? 'Edit Draft Agent / APERD' : 'New Selling Agent / APERD' }}</div>
            <div class="text-caption text-medium-emphasis">Identity, Bank Settlement, Tax Flags (PPh 23/21/PPN), Fee Calculation &amp; Parent Agent Hierarchy (#62886981)</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="agentDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body" style="max-height: 70vh">
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-tie-outline</v-icon></span><span>Agent Identity, Contact &amp; Bank</span></div></div>
            <v-row>
              <v-col cols="12" md="3"><v-text-field v-model="agentForm.agentCode" label="Agent Code *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="5"><v-text-field v-model="agentForm.name" label="Agent Name *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="agentForm.agentType" :items="['DirectSales','APERD','InstitutionalDesk']" label="Agent Type *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.email" label="Email" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.phone" label="Phone" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.fax" label="Fax" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.npwp" label="NPWP (15/16 digits)" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="agentForm.bankId" :items="banks" item-title="name" item-value="id" label="Settlement Bank" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.bankAccountNo" label="Bank Account No" variant="outlined" density="compact" /></v-col>
              <v-col cols="12"><v-text-field v-model="agentForm.address" label="Address" variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-sitemap-outline</v-icon></span><span>Hierarchy, Fee Basis &amp; Tax Configuration</span></div></div>
            <v-row>
              <v-col cols="12" md="4"><v-select v-model="agentForm.agentLevel" :items="['HQ','Region','Branch','Team','Individual']" label="Agent Level" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="agentForm.agentGroup" :items="['Internal','BankAPERD','FintechAPERD','SecuritiesAPERD']" label="Agent Group" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.activeDate" type="date" label="Active Date" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="5"><v-select v-model="agentForm.parentAgentId" :items="parentAgentCandidates" :item-title="(a: any) => (a && a.agentCode ? `${a.agentCode} — ${a.name}` : '')" item-value="id" label="Parent Agent (Hierarchy)" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="agentForm.parentEffectiveDate" :disabled="!agentForm.parentAgentId" type="date" label="Parent Effective Date" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model.number="agentForm.depth" type="number" min="0" label="Hierarchy Depth" hint="Auto-calculated if 0 with Parent" persistent-hint variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="agentForm.managementFeeCalculation" :items="['DailyNav','AverageNav','NetNav']" label="Management Fee Calculation" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="agentForm.sharingFeeCalculation" :items="['DailyAum','MonthlyAum','NetFee']" label="Sharing Fee Calculation" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12"><v-text-field v-model="agentForm.description" label="Description / Remarks" variant="outlined" density="compact" /></v-col>
            </v-row>
            <div class="d-flex flex-wrap ga-4 mt-2">
              <v-switch v-model="agentForm.usePph23" label="Use PPh 23" color="info" hide-details />
              <v-switch v-model="agentForm.usePph21" label="Use PPh 21" color="info" hide-details />
              <v-switch v-model="agentForm.usePpn" label="Use PPN (VAT)" color="primary" hide-details />
              <v-switch v-model="agentForm.allowedFifo" label="Allowed FIFO" color="success" hide-details />
              <v-switch v-model="agentForm.isActive" label="Active" color="success" hide-details />
              <v-switch v-model="agentForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
            </div>
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="agentDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveAgent">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="feeDialog" max-width="500">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">New Agent Sharing Fee Rule</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-select v-model="feeForm.agentId" :items="agents" item-title="name" item-value="id" label="Agent *" variant="outlined" density="compact" />
          <v-select v-model="feeForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="compact" />
          <v-text-field v-model="feeForm.effectiveFrom" type="date" label="Effective From *" variant="outlined" density="compact" />
          <v-select v-model="feeForm.sharingFeeType" :items="['Subscription','Redemption','ManagementFee']" label="Fee Type *" variant="outlined" density="compact" />
          <v-text-field v-model.number="feeForm.sharePct" type="number" step="0.01" label="Share %" variant="outlined" density="compact" />
          <v-switch v-model="feeForm.isDirect" label="Direct Fee" color="primary" hide-details />
          <v-switch v-model="feeForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="feeDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveAgentFee">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" />
  </div>
</template>
