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

// Complex Mutual Fund Create / Edit Dialog
const fundDialog = ref(false)
const fundDialogTab = ref('core')
const editingFundId = ref<string | null>(null)
const fundFormRef = ref<any>(null)
const fundFormError = ref('')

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

const cashDialog = ref(false)
const cashForm = ref({ fundId: '', bankId: '', bankBranchId: null as string | null, currencyId: '', accountNumber: '', accountName: '', purpose: 'Subscription', isPublic: true, isDefaultInvestment: false, submitImmediately: true })

const msDialog = ref(false)
const msForm = ref({ effectiveDate: new Date().toISOString().slice(0, 10), parentFundId: '', childFundId: '', shareClassCode: 'CLASS-B', allocationRatioPct: 50, submitImmediately: true })

const agentDialog = ref(false)
const agentForm = ref({ agentCode: '', name: '', agentType: 'APERD', email: '', phone: '', fax: '', address: '', npwp: '', bankId: null as string | null, bankAccountNo: '', isActive: true, submitImmediately: true })

const feeDialog = ref(false)
const feeForm = ref({ agentId: '', fundId: null as string | null, effectiveFrom: new Date().toISOString().slice(0, 10), sharingFeeType: 'ManagementFee', sharePct: 40, isDirect: false, submitImmediately: true })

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
  try { await api.post('/mi/funds/cash-accounts', cashForm.value); cashDialog.value = false; snackbar.notify('Fund cash account saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveMultiShare = async () => {
  try { await api.post('/mi/funds/multi-share-classes', msForm.value); msDialog.value = false; snackbar.notify('Multi-share mapping saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveAgent = async () => {
  try { await api.post('/mi/funds/agents', agentForm.value); agentDialog.value = false; snackbar.notify('Agent saved.'); await loadAll() }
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
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Funds, Cash Accounts &amp; Selling Agents</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Full Mutual Fund setup (Regulatory IDs, Rounding, T+N Settlement, Transaction Thresholds &amp; Flags), Fund Cash Ref, Multi-Share Class, and Agents.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="funds" prepend-icon="mdi-briefcase-variant-outline">Mutual Funds ({{ funds.length }})</v-tab>
        <v-tab value="cash" prepend-icon="mdi-bank-transfer">Fund Cash Ref ({{ cashAccounts.length }})</v-tab>
        <v-tab value="multishare" prepend-icon="mdi-sitemap-outline">Multi-Share Class ({{ multiShares.length }})</v-tab>
        <v-tab value="agents" prepend-icon="mdi-account-tie-voice-outline">Agents &amp; Fee Rules ({{ agents.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="funds">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreateFund">New Mutual Fund</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>Fund Code / ISIN</th>
                <th>Fund Name &amp; Category</th>
                <th>Type / Settlement</th>
                <th>Custodian / S-INVEST</th>
                <th>Fees &amp; Limits</th>
                <th>Flags</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="f in funds" :key="f.id">
                <td>
                  <div class="font-weight-bold text-primary cursor-pointer" @click="openFundDetail(f)">{{ f.fundCode }}</div>
                  <div class="text-caption text-medium-emphasis">{{ f.isinCode || f.fundSid || '-' }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ f.fundName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ f.currencyCode }} &middot; {{ f.fundCategory || 'OpenEnd' }} &middot; Launch {{ f.launchDate }}</div>
                </td>
                <td class="text-caption">
                  <v-chip size="x-small" color="info" variant="tonal" class="mb-1">{{ f.fundType }}</v-chip>
                  <div>Redemp: <strong>T+{{ f.defaultRedemptionPaymentDays }}</strong> &middot; NAV {{ f.navDecimalPrecision }}d / Unit {{ f.unitDecimalPlaces }}d</div>
                </td>
                <td class="text-caption">
                  <div>{{ f.custodianBankName || '-' }}</div>
                  <div class="text-medium-emphasis">{{ f.sinvestCode || '-' }}</div>
                </td>
                <td class="text-caption">
                  <div>Mgmt {{ f.managementFeePct }}% / Cust {{ f.custodyFeePct }}%</div>
                  <div class="text-medium-emphasis">Min Subs: {{ Number(f.minInitialSubscription).toLocaleString() }}</div>
                </td>
                <td>
                  <v-chip v-if="f.isMultishareParent" size="x-small" color="primary" variant="tonal" class="me-1 mb-1">Multishare</v-chip>
                  <v-chip v-if="f.isSyariah" size="x-small" color="success" variant="tonal" class="me-1 mb-1">Syariah</v-chip>
                  <v-chip v-if="f.allowSwitching" size="x-small" color="info" variant="outlined" class="me-1 mb-1">Switch OK</v-chip>
                  <v-chip v-if="f.isHighRiskInvestment" size="x-small" color="warning" variant="flat" class="me-1 mb-1">High Risk</v-chip>
                  <v-chip v-if="f.isDormant" size="x-small" color="error" variant="tonal" class="mb-1">Dormant</v-chip>
                </td>
                <td><ApprovalStatusChip :status="f.workflow.approvalStatus" :current-step="f.workflow.currentStepOrder" :total-steps="f.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn icon="mdi-eye-outline" size="x-small" variant="text" @click="openFundDetail(f)" />
                    <v-btn v-if="f.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditFund(f)" />
                    <MiWorkflowActions :workflow="f.workflow" :endpoint-base="`/mi/funds/${f.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="cash">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="cashDialog = true">Add Fund Cash Account</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Fund</th><th>Bank</th><th>Account Number</th><th>Account Name</th><th>Purpose</th><th>Flags</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="c in cashAccounts" :key="c.id">
                <td class="font-weight-bold">{{ c.fundCode }}</td>
                <td>{{ c.bankName }}</td>
                <td class="font-weight-medium">{{ c.accountNumber }}</td>
                <td>{{ c.accountName }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ c.purpose }}</v-chip></td>
                <td>
                  <v-chip v-if="c.isPublic" size="x-small" color="info" variant="tonal" class="me-1">Public</v-chip>
                  <v-chip v-if="c.isDefaultInvestment" size="x-small" color="success" variant="tonal">Default Inv</v-chip>
                </td>
                <td><ApprovalStatusChip :status="c.workflow.approvalStatus" :current-step="c.workflow.currentStepOrder" :total-steps="c.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="c.workflow" :endpoint-base="`/mi/funds/cash-accounts/${c.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="multishare">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="msDialog = true">Add Share Class Mapping</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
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
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="agentDialog = true">Add Agent</v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded">
            <thead><tr><th>Code</th><th>Name</th><th>Type</th><th>Contact</th><th>Bank Account</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="a in agents" :key="a.id">
                <td class="font-weight-bold">{{ a.agentCode }}</td>
                <td>{{ a.name }}</td>
                <td><v-chip size="x-small" :color="a.agentType === 'APERD' ? 'warning' : 'success'" variant="tonal">{{ a.agentType }}</v-chip></td>
                <td class="text-caption">{{ a.email || '-' }} / {{ a.phone || '-' }}</td>
                <td class="text-caption">{{ a.bankName || '-' }} {{ a.bankAccountNo || '' }}</td>
                <td><ApprovalStatusChip :status="a.workflow.approvalStatus" :current-step="a.workflow.currentStepOrder" :total-steps="a.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="a.workflow" :endpoint-base="`/mi/funds/agents/${a.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Agent Sharing Fee Rules ({{ agentFees.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="feeDialog = true">Add Agent Fee Rule</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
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

    <!-- Complex 4-Tab Mutual Fund Create / Edit Dialog -->
    <v-dialog v-model="fundDialog" max-width="980" scrollable persistent>
      <v-card>
        <v-card-title class="d-flex justify-space-between align-center pt-4 px-5">
          <span class="text-h6 font-weight-bold">{{ editingFundId ? 'Edit Draft Mutual Fund' : 'New Mutual Fund (Full Specification)' }}</span>
          <v-btn icon="mdi-close" size="small" variant="text" @click="fundDialog = false" />
        </v-card-title>
        <v-tabs v-model="fundDialogTab" color="primary" class="px-5 border-b">
          <v-tab value="core" prepend-icon="mdi-card-text-outline">1. Core &amp; Regulatory</v-tab>
          <v-tab value="fees" prepend-icon="mdi-percent-outline">2. Fees, Rounding &amp; T+N</v-tab>
          <v-tab value="limits" prepend-icon="mdi-shield-alert-outline">3. Transaction Limits</v-tab>
          <v-tab value="flags" prepend-icon="mdi-toggle-switch-outline">4. Flags &amp; Remarks</v-tab>
        </v-tabs>

        <v-card-text class="px-5 pt-4">
          <v-alert v-if="fundFormError" type="error" variant="tonal" density="compact" class="mb-4" closable @click:close="fundFormError = ''">
            {{ fundFormError }}
          </v-alert>

          <v-form ref="fundFormRef">
            <v-window v-model="fundDialogTab">
              <!-- TAB 1: Core & Regulatory -->
              <v-window-item value="core">
                <v-row dense>
                  <v-col cols="12" md="3">
                    <v-text-field v-model="fundForm.fundCode" label="Fund Code *" :rules="[reqRule('Fund Code')]" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="6">
                    <v-text-field v-model="fundForm.fundName" label="Fund Name *" :rules="[reqRule('Fund Name')]" variant="outlined" density="compact" />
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
                    <v-text-field v-model="fundForm.isinCode" label="ISIN Code (12-char)" :rules="[isinRule]" variant="outlined" density="compact" />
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
                    <v-text-field v-model.number="fundForm.maxUnits" type="number" label="Max Units Limit" :rules="[nonNegRule]" variant="outlined" density="compact" />
                  </v-col>

                  <v-col cols="12" md="12">
                    <v-text-field v-model="fundForm.nkpdName" label="NKPD / Prospectus Official Name" variant="outlined" density="compact" />
                  </v-col>

                  <v-col cols="12" md="3">
                    <v-text-field v-model="fundForm.issueDate" type="date" label="Issue Date" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="3">
                    <v-text-field v-model="fundForm.effectiveDate" type="date" label="OJK Effective Date" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="3">
                    <v-text-field v-model="fundForm.launchDate" type="date" label="Launch Date *" :rules="[reqRule('Launch Date')]" variant="outlined" density="compact" />
                  </v-col>
                  <v-col cols="12" md="3">
                    <v-text-field v-model="fundForm.maturityDate" type="date" :label="fundForm.fundType === 'Protected' ? 'Maturity Date *' : 'Maturity Date'" :rules="[maturityRule]" variant="outlined" density="compact" />
                  </v-col>
                </v-row>
              </v-window-item>

              <!-- TAB 2: Fees, Rounding & T+N -->
              <v-window-item value="fees">
                <div class="text-subtitle-2 font-weight-bold text-primary mb-2">Annual Fund Fees &amp; Calculation Method</div>
                <v-row dense>
                  <v-col cols="12" md="3"><v-text-field v-model.number="fundForm.managementFeePct" type="number" step="0.01" label="Mgmt Fee % p.a *" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="3"><v-text-field v-model.number="fundForm.custodyFeePct" type="number" step="0.01" label="Custody Fee % p.a *" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="3"><v-select v-model="fundForm.managementFeeMethod" :items="['DailyNav','AverageNav','Tiered']" label="Mgmt Fee Method" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="3"><v-select v-model="fundForm.sharingFeeCalculation" :items="['DailyAum','MonthlyAum','NetFee']" label="Sharing Fee Calc" variant="outlined" density="compact" /></v-col>
                </v-row>

                <div class="text-subtitle-2 font-weight-bold text-primary mt-3 mb-2">Investor Transaction Fee Caps vs Defaults</div>
                <v-row dense>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxSubscriptionFeePct" type="number" step="0.01" label="Max Subscription Fee %" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxRedemptionFeePct" type="number" step="0.01" label="Max Redemption Fee %" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxSwitchingFeePct" type="number" step="0.01" label="Max Switching Fee %" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>

                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultSubscriptionFeePct" type="number" step="0.01" label="Default Subscription Fee %" :rules="[pctRule, (v:any) => !fundForm.maxSubscriptionFeePct || Number(v) <= fundForm.maxSubscriptionFeePct || 'Exceeds Max Subs Fee']" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultRedemptionFeePct" type="number" step="0.01" label="Default Redemption Fee %" :rules="[pctRule, (v:any) => !fundForm.maxRedemptionFeePct || Number(v) <= fundForm.maxRedemptionFeePct || 'Exceeds Max Redemp Fee']" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultSwitchingFeePct" type="number" step="0.01" label="Default Switching Fee %" :rules="[pctRule, (v:any) => !fundForm.maxSwitchingFeePct || Number(v) <= fundForm.maxSwitchingFeePct || 'Exceeds Max Switch Fee']" variant="outlined" density="compact" /></v-col>
                </v-row>

                <div class="text-subtitle-2 font-weight-bold text-primary mt-3 mb-2">Settlement (T+N) &amp; Rounding Precision</div>
                <v-row dense>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.defaultRedemptionPaymentDays" type="number" label="Redemption Payment Days (T+N) *" :rules="[tPlusRule]" variant="outlined" density="compact" hint="Skips weekends & MST_MarketHoliday" persistent-hint /></v-col>
                  <v-col cols="12" md="2"><v-select v-model="fundForm.navRoundingMode" :items="['HalfUp','RoundDown','RoundUp']" label="NAV Rounding" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="2"><v-text-field v-model.number="fundForm.navDecimalPrecision" type="number" label="NAV Decimals" :rules="[precisionRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="2"><v-select v-model="fundForm.unitRoundingMode" :items="['HalfUp','RoundDown','RoundUp']" label="Unit Rounding" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="2"><v-text-field v-model.number="fundForm.unitDecimalPlaces" type="number" label="Unit Decimals" :rules="[precisionRule]" variant="outlined" density="compact" /></v-col>
                </v-row>
              </v-window-item>

              <!-- TAB 3: Transaction Limits -->
              <v-window-item value="limits">
                <v-alert type="info" variant="tonal" density="compact" class="mb-3">
                  Transactions breaching these limits automatically raise a <strong>High-Risk / Threshold Breach</strong> flag on Unit Registry transactions for Compliance review.
                </v-alert>
                <v-row dense>
                  <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.minInitialSubscription" type="number" label="Min Initial Subscription (MinSubs)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.minSubsequentSubscription" type="number" label="Min Subsequent Top-Up (SubsequentAmount)" :rules="[nonNegRule, subsequentRule]" variant="outlined" density="compact" /></v-col>

                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minRedemptionAmount" type="number" label="Min Redemption Amount" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minRemainingBalanceUnits" type="number" step="0.0001" label="Min Remaining Balance (Units)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.minRemainingBalanceAmount" type="number" label="Min Remaining Balance (Amount)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>

                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxRedemptionPerDayPct" type="number" step="0.1" label="Max Redemp / Day (% AUM)" :rules="[pctRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxRedemptionPerDayAmount" type="number" label="Max Redemp / Day (Amount)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="fundForm.maxSwitchingPerDayAmount" type="number" label="Max Switching / Day (Amount)" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>

                  <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.minSwitchOutAmount" type="number" label="Min Switch Out Amount" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="6"><v-text-field v-model.number="fundForm.minSwitchInAmount" type="number" label="Min Switch In Amount" :rules="[nonNegRule]" variant="outlined" density="compact" /></v-col>
                </v-row>
              </v-window-item>

              <!-- TAB 4: Operational Flags -->
              <v-window-item value="flags">
                <v-row dense>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.allowSwitching" label="Allow Switching (BitAllowSwitching)" color="primary" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.needRecon" label="Require Custodian Recon (BitNeedRecon)" color="primary" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.isMultishareParent" label="Multishare Parent Fund" color="primary" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.isSyariah" label="Syariah Compliant Fund" color="success" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.useSinvestFee" label="Use S-INVEST Fee (BitSinvestFee)" color="info" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.useInternalClosePrice" label="Use Internal Close Price" color="info" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.isHighRiskInvestment" label="High-Risk Investment (Flag)" color="warning" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.isNonWht" label="Non-WHT Tax Exempt" color="secondary" hide-details /></v-col>
                  <v-col cols="12" sm="6" md="4"><v-switch v-model="fundForm.isDormant" label="Dormant (Blocks Transactions)" color="error" hide-details /></v-col>
                </v-row>
                <v-textarea v-model="fundForm.description" label="Fund Description / Prospectus Remarks" rows="3" variant="outlined" density="compact" class="mt-4" />
                <v-switch v-model="fundForm.submitImmediately" label="Submit immediately to Approval Workflow" color="primary" hide-details />
              </v-window-item>
            </v-window>
          </v-form>
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer />
          <v-btn variant="text" @click="fundDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" :loading="saving" @click="saveFund">{{ editingFundId ? 'Update Draft Fund' : 'Save Mutual Fund' }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Fund Detail Dialog -->
    <v-dialog v-model="detailDialog" max-width="820" scrollable>
      <v-card v-if="selectedFund">
        <v-card-title class="d-flex justify-space-between align-center pt-4 px-5">
          <div>
            <span class="font-weight-bold text-primary">{{ selectedFund.fundCode }}</span> &mdash; {{ selectedFund.fundName }}
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="detailDialog = false" />
        </v-card-title>
        <v-card-text class="px-5">
          <v-row dense class="text-body-2">
            <v-col cols="6" md="4"><strong>Category / Type:</strong> {{ selectedFund.fundCategory || '-' }} / {{ selectedFund.fundType }}</v-col>
            <v-col cols="6" md="4"><strong>S-INVEST / ISIN:</strong> {{ selectedFund.sinvestCode || '-' }} / {{ selectedFund.isinCode || '-' }}</v-col>
            <v-col cols="6" md="4"><strong>NPWP / OJK Letter:</strong> {{ selectedFund.npwp || '-' }} / {{ selectedFund.ojkLetterNo || '-' }}</v-col>
            <v-col cols="6" md="4"><strong>Launch / Maturity:</strong> {{ selectedFund.launchDate }} / {{ selectedFund.maturityDate || 'Open-End' }}</v-col>
            <v-col cols="6" md="4"><strong>Settlement / Rounding:</strong> T+{{ selectedFund.defaultRedemptionPaymentDays }} ({{ selectedFund.navRoundingMode }} {{ selectedFund.navDecimalPrecision }}d / {{ selectedFund.unitRoundingMode }} {{ selectedFund.unitDecimalPlaces }}d)</v-col>
            <v-col cols="6" md="4"><strong>Max Units:</strong> {{ selectedFund.maxUnits ? Number(selectedFund.maxUnits).toLocaleString() : 'Unlimited' }}</v-col>
            <v-col cols="12"><v-divider class="my-2" /></v-col>
            <v-col cols="6" md="4"><strong>Min Initial Subs:</strong> {{ Number(selectedFund.minInitialSubscription).toLocaleString() }}</v-col>
            <v-col cols="6" md="4"><strong>Min Subsequent:</strong> {{ Number(selectedFund.minSubsequentSubscription).toLocaleString() }}</v-col>
            <v-col cols="6" md="4"><strong>Min Redemp Amt:</strong> {{ Number(selectedFund.minRedemptionAmount).toLocaleString() }}</v-col>
            <v-col cols="6" md="4"><strong>Min Rem Balance:</strong> {{ selectedFund.minRemainingBalanceUnits }} units / {{ Number(selectedFund.minRemainingBalanceAmount).toLocaleString() }}</v-col>
            <v-col cols="6" md="4"><strong>Min Switch Out / In:</strong> {{ Number(selectedFund.minSwitchOutAmount).toLocaleString() }} / {{ Number(selectedFund.minSwitchInAmount).toLocaleString() }}</v-col>
            <v-col cols="6" md="4"><strong>Max Redemp/Day:</strong> {{ selectedFund.maxRedemptionPerDayPct ?? '-' }}% / {{ selectedFund.maxRedemptionPerDayAmount ? Number(selectedFund.maxRedemptionPerDayAmount).toLocaleString() : '-' }}</v-col>
          </v-row>
        </v-card-text>
      </v-card>
    </v-dialog>

    <v-dialog v-model="cashDialog" max-width="520">
      <v-card title="New Fund Cash Reference">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="cashForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" />
          <v-select v-model="cashForm.bankId" :items="banks" item-title="name" item-value="id" label="Bank *" variant="outlined" density="comfortable" />
          <v-select v-model="cashForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="comfortable" />
          <v-text-field v-model="cashForm.accountNumber" label="Account Number *" variant="outlined" density="comfortable" />
          <v-text-field v-model="cashForm.accountName" label="Account Name *" variant="outlined" density="comfortable" />
          <v-select v-model="cashForm.purpose" :items="['Subscription','Redemption','Investment','Operational']" label="Purpose *" variant="outlined" density="comfortable" />
          <div class="d-flex ga-4">
            <v-switch v-model="cashForm.isPublic" label="Is Public" color="primary" hide-details />
            <v-switch v-model="cashForm.isDefaultInvestment" label="Default Investment" color="primary" hide-details />
          </div>
          <v-switch v-model="cashForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="cashDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCash">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="msDialog" max-width="480">
      <v-card title="New Multi-Share Class Mapping">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="msForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="comfortable" />
          <v-select v-model="msForm.parentFundId" :items="funds" item-title="fundCode" item-value="id" label="Parent Fund *" variant="outlined" density="comfortable" />
          <v-select v-model="msForm.childFundId" :items="funds" item-title="fundCode" item-value="id" label="Child Fund *" variant="outlined" density="comfortable" />
          <v-text-field v-model="msForm.shareClassCode" label="Share Class Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="msForm.allocationRatioPct" type="number" label="Allocation Ratio %" variant="outlined" density="comfortable" />
          <v-switch v-model="msForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="msDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveMultiShare">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="agentDialog" max-width="520">
      <v-card title="New Agent / APERD">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="agentForm.agentCode" label="Agent Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.name" label="Agent Name *" variant="outlined" density="comfortable" />
          <v-select v-model="agentForm.agentType" :items="['DirectSales','APERD','InstitutionalDesk']" label="Agent Type *" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.email" label="Email" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.phone" label="Phone" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.npwp" label="NPWP" variant="outlined" density="comfortable" />
          <v-select v-model="agentForm.bankId" :items="banks" item-title="name" item-value="id" label="Bank" clearable variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.bankAccountNo" label="Bank Account No" variant="outlined" density="comfortable" />
          <v-switch v-model="agentForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="agentDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveAgent">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="feeDialog" max-width="480">
      <v-card title="New Agent Sharing Fee Rule">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="feeForm.agentId" :items="agents" item-title="name" item-value="id" label="Agent *" variant="outlined" density="comfortable" />
          <v-select v-model="feeForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="comfortable" />
          <v-text-field v-model="feeForm.effectiveFrom" type="date" label="Effective From *" variant="outlined" density="comfortable" />
          <v-select v-model="feeForm.sharingFeeType" :items="['Subscription','Redemption','ManagementFee']" label="Fee Type *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="feeForm.sharePct" type="number" step="0.01" label="Share %" variant="outlined" density="comfortable" />
          <v-switch v-model="feeForm.isDirect" label="Direct Fee" color="primary" hide-details />
          <v-switch v-model="feeForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="feeDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveAgentFee">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" />
  </div>
</template>
