<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiCurrency, MiCurrencyRate, MiMarketHoliday, MiCompany, MiDepartment,
  MiBank, MiBankBranch, MiCounterpart, MiCounterpartCommission, MiFund, MiMasterValue
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('currencies')
const loading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const currencies = ref<MiCurrency[]>([])
const fxRates = ref<MiCurrencyRate[]>([])
const banks = ref<MiBank[]>([])
const branches = ref<MiBankBranch[]>([])
const counterparts = ref<MiCounterpart[]>([])
const commissions = ref<MiCounterpartCommission[]>([])
const holidays = ref<MiMarketHoliday[]>([])
const companies = ref<MiCompany[]>([])
const departments = ref<MiDepartment[]>([])
const funds = ref<MiFund[]>([])
const countries = ref<MiMasterValue[]>([])

const roundingOptions = ['HalfUp', 'RoundDown', 'RoundUp']

// Currency & FX Dialogs
const curDialog = ref(false)
const curForm = ref({ code: '', name: '', symbol: '', decimalPrecision: 2, isBaseCurrency: false, submitImmediately: true })

const fxDialog = ref(false)
const fxForm = ref({ rateDate: new Date().toISOString().slice(0, 10), fromCurrencyId: null as string | null, toCurrencyId: null as string | null, rateType: 'BI', rate: 15850, sourceTemplate: 'BI_JISDOR', submitImmediately: true })

// Bank Dialog (with CountryCode + SapCustId #73172331 + conditional SpecificPaymentDay #62676746)
const bankDialog = ref(false)
const editingBankId = ref<string | null>(null)
const defaultBankForm = () => ({
  code: '', name: '', swiftCode: '', biCode: '', countryCode: 'ID', sapCustId: '',
  interestDaysBasis: 'Actual365', interestPaymentType: 'Maturity', specificPaymentDay: null as number | null,
  isCustodian: false, isTimeDepositEligible: true, submitImmediately: true
})
const bankForm = ref(defaultBankForm())

const openCreateBank = () => { editingBankId.value = null; bankForm.value = defaultBankForm(); bankDialog.value = true }
const openEditBank = (b: MiBank) => {
  editingBankId.value = b.id
  bankForm.value = {
    code: b.code, name: b.name, swiftCode: b.swiftCode ?? '', biCode: b.biCode ?? '',
    countryCode: b.countryCode || 'ID', sapCustId: b.sapCustId ?? '',
    interestDaysBasis: b.interestDaysBasis, interestPaymentType: b.interestPaymentType,
    specificPaymentDay: b.specificPaymentDay ?? null,
    isCustodian: b.isCustodian, isTimeDepositEligible: b.isTimeDepositEligible, submitImmediately: false
  }
  bankDialog.value = true
}

// Bank Branch Dialog (hides IsDefaultBankBranch when Bank.IsCustodian == true #67349816)
const branchDialog = ref(false)
const editingBranchId = ref<string | null>(null)
const defaultBranchForm = () => ({
  bankId: null as string | null, branchCode: '', name: '', city: '', address: '',
  isDefaultBankBranch: false, submitImmediately: true
})
const branchForm = ref(defaultBranchForm())
const selectedBranchBank = computed(() => banks.value.find(b => b.id === branchForm.value.bankId) ?? null)
const canSetDefaultBranch = computed(() => !!selectedBranchBank.value && !selectedBranchBank.value.isCustodian)
watch(() => branchForm.value.bankId, () => {
  if (!canSetDefaultBranch.value) branchForm.value.isDefaultBankBranch = false
})

const openCreateBranch = () => { editingBranchId.value = null; branchForm.value = defaultBranchForm(); branchDialog.value = true }
const openEditBranch = (br: MiBankBranch) => {
  editingBranchId.value = br.id
  branchForm.value = {
    bankId: br.bankId, branchCode: br.branchCode, name: br.name, city: br.city ?? '',
    address: br.address ?? '', isDefaultBankBranch: br.isDefaultBankBranch, submitImmediately: false
  }
  branchDialog.value = true
}

// Counterpart Dialog (full Freedcamp #64268991 & #69034463 fields)
const cpDialog = ref(false)
const editingCpId = ref<string | null>(null)
const defaultCpForm = () => ({
  code: '', name: '', counterpartType: 'Broker',
  offshoreName: '', sinvestCode: '', marketCode: 'IDX',
  decimalPlaces: 2, roundingMode: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp',
  stampDutyFee: null as number | null, limitTransactionStampDuty: null as number | null,
  countryCode: 'ID', currencyId: null as string | null,
  safekeepingAccountNo: '', placeOfSettlement: '',
  npwp: '', bicCode: '', contactPerson: '', email: '', phone: '', fax: '', address: '', description: '',
  submitImmediately: true
})
const cpForm = ref(defaultCpForm())

const openCreateCp = () => { editingCpId.value = null; cpForm.value = defaultCpForm(); cpDialog.value = true }
const openEditCp = (cp: MiCounterpart) => {
  editingCpId.value = cp.id
  cpForm.value = {
    code: cp.code, name: cp.name, counterpartType: cp.counterpartType,
    offshoreName: cp.offshoreName ?? '', sinvestCode: cp.sinvestCode ?? '', marketCode: cp.marketCode ?? '',
    decimalPlaces: cp.decimalPlaces ?? 2, roundingMode: cp.roundingMode || 'HalfUp',
    stampDutyFee: cp.stampDutyFee ?? null, limitTransactionStampDuty: cp.limitTransactionStampDuty ?? null,
    countryCode: cp.countryCode || 'ID', currencyId: cp.currencyId ?? null,
    safekeepingAccountNo: cp.safekeepingAccountNo ?? '', placeOfSettlement: cp.placeOfSettlement ?? '',
    npwp: cp.npwp ?? '', bicCode: cp.bicCode ?? '', contactPerson: cp.contactPerson ?? '',
    email: cp.email ?? '', phone: cp.phone ?? '', fax: cp.fax ?? '',
    address: cp.address ?? '', description: cp.description ?? '', submitImmediately: false
  }
  cpDialog.value = true
}

// Counterpart Commission Dialog (Freedcamp #64271636 DefaultTax auto-calc, OTC & per-component rounding)
const commDialog = ref(false)
const editingCommId = ref<string | null>(null)
const defaultCommForm = () => ({
  commissionCode: '',
  effectiveDate: new Date().toISOString().slice(0, 10),
  counterpartId: null as string | null,
  fundId: null as string | null,
  currencyId: null as string | null,
  boardType: 'RG',
  defaultTax: true,
  brokerageFeePct: 0.15,
  commissionPct: 0.107,
  levyPct: 0.03,
  kpeiPct: 0.013,
  vatPct: 11,
  whtPct: 2,
  incomeTaxSellPct: 0.1,
  otcType: null as string | null,
  otcValue: null as number | null,
  roundingCommission: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp', decimalCommission: 2,
  roundingLevy: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp', decimalLevy: 2,
  roundingKpei: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp', decimalKpei: 2,
  roundingVat: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp', decimalVat: 2,
  roundingWht: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp', decimalWht: 2,
  roundingIncomeTaxSell: 'HalfUp' as 'HalfUp' | 'RoundDown' | 'RoundUp', decimalIncomeTaxSell: 2,
  submitImmediately: true
})
const commForm = ref(defaultCommForm())

const syncCommissionCalculation = () => {
  if (commForm.value.defaultTax) {
    commForm.value.levyPct = 0.03
    commForm.value.kpeiPct = 0.013
    commForm.value.commissionPct = Number(Math.max(0, Number(commForm.value.brokerageFeePct || 0) - 0.043).toFixed(4))
    commForm.value.vatPct = 11
    commForm.value.whtPct = 2
    commForm.value.incomeTaxSellPct = 0.1
  } else {
    commForm.value.brokerageFeePct = Number(
      (Number(commForm.value.commissionPct || 0) + Number(commForm.value.levyPct || 0) + Number(commForm.value.kpeiPct || 0)).toFixed(4)
    )
  }
}

watch(
  () => [commForm.value.defaultTax, commForm.value.brokerageFeePct, commForm.value.commissionPct, commForm.value.levyPct, commForm.value.kpeiPct],
  () => syncCommissionCalculation()
)

const openCreateComm = () => { editingCommId.value = null; commForm.value = defaultCommForm(); syncCommissionCalculation(); commDialog.value = true }
const openEditComm = (cm: MiCounterpartCommission) => {
  editingCommId.value = cm.id
  commForm.value = {
    commissionCode: cm.commissionCode ?? '',
    effectiveDate: cm.effectiveDate,
    counterpartId: cm.counterpartId,
    fundId: cm.fundId ?? null,
    currencyId: cm.currencyId,
    boardType: cm.boardType,
    defaultTax: cm.defaultTax,
    brokerageFeePct: cm.brokerageFeePct,
    commissionPct: cm.commissionPct,
    levyPct: cm.levyPct,
    kpeiPct: cm.kpeiPct,
    vatPct: cm.vatPct,
    whtPct: cm.whtPct,
    incomeTaxSellPct: cm.incomeTaxSellPct,
    otcType: cm.otcType ?? null,
    otcValue: cm.otcValue ?? null,
    roundingCommission: cm.roundingCommission || 'HalfUp', decimalCommission: cm.decimalCommission ?? 2,
    roundingLevy: cm.roundingLevy || 'HalfUp', decimalLevy: cm.decimalLevy ?? 2,
    roundingKpei: cm.roundingKpei || 'HalfUp', decimalKpei: cm.decimalKpei ?? 2,
    roundingVat: cm.roundingVat || 'HalfUp', decimalVat: cm.decimalVat ?? 2,
    roundingWht: cm.roundingWht || 'HalfUp', decimalWht: cm.decimalWht ?? 2,
    roundingIncomeTaxSell: cm.roundingIncomeTaxSell || 'HalfUp', decimalIncomeTaxSell: cm.decimalIncomeTaxSell ?? 2,
    submitImmediately: false
  }
  commDialog.value = true
}

const holDialog = ref(false)
const holForm = ref({ holidayDate: new Date().toISOString().slice(0, 10), marketCode: 'IDX', description: '', isSettlementHoliday: true, isTradingHoliday: true, submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const [c, r, b, br, cp, cm, h, co, dp, f, mvCountry] = await Promise.all([
      api.get<ApiResponse<MiCurrency[]>>('/mi/reference/currencies'),
      api.get<ApiResponse<MiCurrencyRate[]>>('/mi/reference/currency-rates'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
      api.get<ApiResponse<MiBankBranch[]>>('/mi/reference/bank-branches'),
      api.get<ApiResponse<MiCounterpart[]>>('/mi/reference/counterparts'),
      api.get<ApiResponse<MiCounterpartCommission[]>>('/mi/reference/counterpart-commissions'),
      api.get<ApiResponse<MiMarketHoliday[]>>('/mi/reference/holidays'),
      api.get<ApiResponse<MiCompany[]>>('/mi/reference/companies'),
      api.get<ApiResponse<MiDepartment[]>>('/mi/reference/departments'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
      api.get<ApiResponse<MiMasterValue[]>>('/mi/reference/master-values', { params: { typeCode: 'COUNTRY', onlyActive: true } })
    ])
    currencies.value = c.data.data
    fxRates.value = r.data.data
    banks.value = b.data.data
    branches.value = br.data.data
    counterparts.value = cp.data.data
    commissions.value = cm.data.data
    holidays.value = h.data.data
    companies.value = co.data.data
    departments.value = dp.data.data
    funds.value = f.data.data
    countries.value = mvCountry.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load reference data', 'error')
  } finally {
    loading.value = false
  }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

const saveCurrency = async () => {
  try {
    await api.post('/mi/reference/currencies', curForm.value)
    curDialog.value = false
    snackbar.notify('Currency saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveFx = async () => {
  try {
    await api.post('/mi/reference/currency-rates', fxForm.value)
    fxDialog.value = false
    snackbar.notify('FX Rate saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveBank = async () => {
  try {
    if (editingBankId.value) await api.put(`/mi/reference/banks/${editingBankId.value}`, bankForm.value)
    else await api.post('/mi/reference/banks', bankForm.value)
    bankDialog.value = false
    snackbar.notify(editingBankId.value ? 'Bank updated.' : 'Bank saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveBranch = async () => {
  try {
    if (editingBranchId.value) await api.put(`/mi/reference/bank-branches/${editingBranchId.value}`, branchForm.value)
    else await api.post('/mi/reference/bank-branches', branchForm.value)
    branchDialog.value = false
    snackbar.notify(editingBranchId.value ? 'Bank Branch updated.' : 'Bank Branch saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveCounterpart = async () => {
  try {
    const payload = {
      ...cpForm.value,
      stampDutyFee: cpForm.value.stampDutyFee === ('' as any) ? null : cpForm.value.stampDutyFee,
      limitTransactionStampDuty: cpForm.value.limitTransactionStampDuty === ('' as any) ? null : cpForm.value.limitTransactionStampDuty
    }
    if (editingCpId.value) await api.put(`/mi/reference/counterparts/${editingCpId.value}`, payload)
    else await api.post('/mi/reference/counterparts', payload)
    cpDialog.value = false
    snackbar.notify(editingCpId.value ? 'Counterpart updated.' : 'Counterpart saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveCommission = async () => {
  try {
    const payload = {
      ...commForm.value,
      otcValue: commForm.value.otcType ? (commForm.value.otcValue === ('' as any) ? null : commForm.value.otcValue) : null
    }
    if (editingCommId.value) await api.put(`/mi/reference/counterpart-commissions/${editingCommId.value}`, payload)
    else await api.post('/mi/reference/counterpart-commissions', payload)
    commDialog.value = false
    snackbar.notify(editingCommId.value ? 'Commission updated.' : 'Commission saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveHoliday = async () => {
  try {
    await api.post('/mi/reference/holidays', holForm.value)
    holDialog.value = false
    snackbar.notify('Market holiday saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Reference, Banks &amp; Counterparts</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Currencies, 10-decimal FX Rates, Banks (SAP/Country), Branches, Offshore-ready Counterparts, DefaultTax/OTC Commissions &amp; Holidays.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card class="materio-card overflow-hidden">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="currencies" prepend-icon="mdi-currency-usd">Currencies &amp; FX Rates</v-tab>
        <v-tab value="banks" prepend-icon="mdi-bank-outline">Banks &amp; Branches</v-tab>
        <v-tab value="counterparts" prepend-icon="mdi-handshake-outline">Counterparts &amp; Commissions</v-tab>
        <v-tab value="org" prepend-icon="mdi-calendar-alert-outline">Holidays &amp; Organization</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <!-- Currencies & FX -->
        <v-window-item value="currencies">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Master Currencies ({{ currencies.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="curDialog = true">Add Currency</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table mb-6 border rounded-lg">
            <thead>
              <tr>
                <th>Doc No</th><th>Code</th><th>Name</th><th>Symbol</th><th>Precision</th><th>Base</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="c in currencies" :key="c.id">
                <td class="text-caption font-weight-medium">{{ c.workflow.documentNumber }}</td>
                <td class="font-weight-bold text-primary">{{ c.code }}</td>
                <td>{{ c.name }}</td>
                <td>{{ c.symbol || '-' }}</td>
                <td>{{ c.decimalPrecision }}</td>
                <td><v-chip v-if="c.isBaseCurrency" size="x-small" color="primary" variant="tonal">BASE</v-chip><span v-else>-</span></td>
                <td><ApprovalStatusChip :status="c.workflow.approvalStatus" :current-step="c.workflow.currentStepOrder" :total-steps="c.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="c.workflow" :endpoint-base="`/mi/reference/currencies/${c.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Daily FX Rates — 10-Decimal Precision ({{ fxRates.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="fxDialog = true">Add FX Rate</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr>
                <th>Date</th><th>Pair</th><th>Type</th><th>Rate (10 Dec)</th><th>Source</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="r in fxRates" :key="r.id">
                <td>{{ r.rateDate }}</td>
                <td class="font-weight-bold">{{ r.fromCurrencyCode }} / {{ r.toCurrencyCode }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ r.rateType }}</v-chip></td>
                <td class="font-weight-bold text-primary">{{ Number(r.rate).toFixed(6) }}</td>
                <td>{{ r.sourceTemplate || '-' }}</td>
                <td><ApprovalStatusChip :status="r.workflow.approvalStatus" :current-step="r.workflow.currentStepOrder" :total-steps="r.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="r.workflow" :endpoint-base="`/mi/reference/currency-rates/${r.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Banks & Branches -->
        <v-window-item value="banks">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Master Banks ({{ banks.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateBank">Add Bank</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table mb-6 border rounded-lg">
            <thead>
              <tr>
                <th>Code</th><th>Name &amp; Country</th><th>SWIFT / BI / SAP Cust ID</th><th>Days Basis &amp; Int. Payment</th><th>Role</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="b in banks" :key="b.id">
                <td class="font-weight-bold text-primary">{{ b.code }}</td>
                <td>
                  <div class="font-weight-medium">{{ b.name }}</div>
                  <div class="text-caption text-medium-emphasis">Country: {{ b.countryCode || 'ID' }}</div>
                </td>
                <td class="text-caption">
                  <div>{{ b.swiftCode || '-' }} / {{ b.biCode || '-' }}</div>
                  <div v-if="b.sapCustId" class="text-primary">SAP: {{ b.sapCustId }}</div>
                </td>
                <td class="text-caption">
                  <div>{{ b.interestDaysBasis }}</div>
                  <div>{{ b.interestPaymentType }}<span v-if="b.specificPaymentDay"> (Day {{ b.specificPaymentDay }})</span></div>
                </td>
                <td>
                  <v-chip size="x-small" :color="b.isCustodian ? 'success' : 'secondary'" variant="tonal" class="me-1">{{ b.isCustodian ? 'Custodian' : 'Regular' }}</v-chip>
                  <v-chip v-if="b.isTimeDepositEligible" size="x-small" color="info" variant="outlined">TD</v-chip>
                </td>
                <td><ApprovalStatusChip :status="b.workflow.approvalStatus" :current-step="b.workflow.currentStepOrder" :total-steps="b.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="b.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditBank(b)" />
                    <MiWorkflowActions :workflow="b.workflow" :endpoint-base="`/mi/reference/banks/${b.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Bank Branches ({{ branches.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateBranch">Add Branch</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr><th>Bank</th><th>Branch Code</th><th>Name</th><th>City</th><th>Default</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="br in branches" :key="br.id">
                <td class="font-weight-bold">{{ br.bankCode }} <span class="text-caption text-medium-emphasis">({{ br.bankIsCustodian ? 'Cust' : 'Reg' }})</span></td>
                <td>{{ br.branchCode }}</td>
                <td>{{ br.name }}</td>
                <td>{{ br.city || '-' }}</td>
                <td>
                  <v-chip v-if="br.isDefaultBankBranch" size="x-small" color="primary" variant="tonal">Default</v-chip>
                  <span v-else class="text-caption text-medium-emphasis">-</span>
                </td>
                <td><ApprovalStatusChip :status="br.workflow.approvalStatus" :current-step="br.workflow.currentStepOrder" :total-steps="br.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="br.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditBranch(br)" />
                    <MiWorkflowActions :workflow="br.workflow" :endpoint-base="`/mi/reference/bank-branches/${br.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Counterparts & Commissions -->
        <v-window-item value="counterparts">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Brokers, Custodians &amp; Counterparts ({{ counterparts.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateCp">Add Counterpart</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table mb-6 border rounded-lg">
            <thead>
              <tr><th>Code</th><th>Name / Offshore</th><th>Type</th><th>Country / Market / Ccy</th><th>Rounding &amp; Stamp Duty</th><th>BIC / S-INVEST</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="cp in counterparts" :key="cp.id">
                <td class="font-weight-bold text-primary">{{ cp.code }}</td>
                <td>
                  <div class="font-weight-medium">{{ cp.name }}</div>
                  <div v-if="cp.offshoreName" class="text-caption text-medium-emphasis">Offshore: {{ cp.offshoreName }}</div>
                </td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ cp.counterpartType }}</v-chip></td>
                <td class="text-caption">
                  <div>{{ cp.countryCode || 'ID' }} &middot; {{ cp.marketCode || '-' }}</div>
                  <div class="text-medium-emphasis">{{ cp.currencyCode || 'Any Ccy' }} &middot; {{ cp.placeOfSettlement || '-' }}</div>
                </td>
                <td class="text-caption">
                  <div>{{ cp.roundingMode }} ({{ cp.decimalPlaces }}d)</div>
                  <div v-if="cp.stampDutyFee" class="text-medium-emphasis">Stamp: {{ Number(cp.stampDutyFee).toLocaleString() }}</div>
                </td>
                <td class="text-caption">
                  <div>{{ cp.bicCode || '-' }}</div>
                  <div v-if="cp.sinvestCode" class="text-medium-emphasis">SINV: {{ cp.sinvestCode }}</div>
                </td>
                <td><ApprovalStatusChip :status="cp.workflow.approvalStatus" :current-step="cp.workflow.currentStepOrder" :total-steps="cp.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="cp.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditCp(cp)" />
                    <MiWorkflowActions :workflow="cp.workflow" :endpoint-base="`/mi/reference/counterparts/${cp.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Counterpart Commissions ({{ commissions.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateComm">Add Commission Rule</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr><th>Code / Effective</th><th>Counterpart</th><th>Fund / Ccy / Board</th><th>Mode</th><th>Brokerage / Comm</th><th>Levy / KPEI</th><th>VAT / WHT / Sell Tax</th><th>OTC</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="cm in commissions" :key="cm.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ cm.commissionCode || cm.workflow.documentNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ cm.effectiveDate }}</div>
                </td>
                <td class="font-weight-medium">{{ cm.counterpartLabel }}</td>
                <td class="text-caption">{{ cm.fundCode || 'ALL' }} &middot; {{ cm.currencyCode }} / {{ cm.boardType }}</td>
                <td><v-chip size="x-small" :color="cm.defaultTax ? 'primary' : 'warning'" variant="tonal">{{ cm.defaultTax ? 'DefaultTax' : 'Custom' }}</v-chip></td>
                <td class="text-caption"><strong>{{ cm.brokerageFeePct }}%</strong> / {{ cm.commissionPct }}%</td>
                <td class="text-caption">{{ cm.levyPct }}% / {{ cm.kpeiPct }}%</td>
                <td class="text-caption">{{ cm.vatPct }}% / {{ cm.whtPct }}% / {{ cm.incomeTaxSellPct }}%</td>
                <td class="text-caption">{{ cm.otcType ? `${cm.otcType}: ${cm.otcValue ?? 0}` : '-' }}</td>
                <td><ApprovalStatusChip :status="cm.workflow.approvalStatus" :current-step="cm.workflow.currentStepOrder" :total-steps="cm.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="cm.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditComm(cm)" />
                    <MiWorkflowActions :workflow="cm.workflow" :endpoint-base="`/mi/reference/counterpart-commissions/${cm.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Holidays & Org -->
        <v-window-item value="org">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Market Holidays ({{ holidays.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="holDialog = true">Add Holiday</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table mb-6 border rounded-lg">
            <thead>
              <tr><th>Date</th><th>Market</th><th>Description</th><th>Settlement</th><th>Trading</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="h in holidays" :key="h.id">
                <td class="font-weight-bold">{{ h.holidayDate }}</td>
                <td><v-chip size="x-small" color="primary" variant="tonal">{{ h.marketCode }}</v-chip></td>
                <td>{{ h.description }}</td>
                <td>{{ h.isSettlementHoliday ? 'Yes' : 'No' }}</td>
                <td>{{ h.isTradingHoliday ? 'Yes' : 'No' }}</td>
                <td><ApprovalStatusChip :status="h.workflow.approvalStatus" :current-step="h.workflow.currentStepOrder" :total-steps="h.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="h.workflow" :endpoint-base="`/mi/reference/holidays/${h.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <v-row>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Company Profile ({{ companies.length }})</div>
              <v-table density="comfortable" class="mi-data-table border rounded-lg">
                <thead><tr><th>Code</th><th>Name</th><th>NPWP</th></tr></thead>
                <tbody><tr v-for="co in companies" :key="co.id"><td class="font-weight-bold">{{ co.code }}</td><td>{{ co.name }}</td><td>{{ co.npwp || '-' }}</td></tr></tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Departments ({{ departments.length }})</div>
              <v-table density="comfortable" class="mi-data-table border rounded-lg">
                <thead><tr><th>Code</th><th>Name</th><th>Description</th></tr></thead>
                <tbody><tr v-for="dp in departments" :key="dp.id"><td class="font-weight-bold">{{ dp.code }}</td><td>{{ dp.name }}</td><td class="text-caption">{{ dp.description || '-' }}</td></tr></tbody>
              </v-table>
            </v-col>
          </v-row>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Currency Dialog -->
    <v-dialog v-model="curDialog" max-width="460">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">New Currency</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="curForm.code" label="Currency Code *" variant="outlined" density="compact" />
          <v-text-field v-model="curForm.name" label="Currency Name *" variant="outlined" density="compact" />
          <v-text-field v-model="curForm.symbol" label="Symbol" variant="outlined" density="compact" />
          <v-text-field v-model.number="curForm.decimalPrecision" type="number" label="Decimal Precision" variant="outlined" density="compact" />
          <v-switch v-model="curForm.isBaseCurrency" label="Base Reporting Currency" color="primary" hide-details />
          <v-switch v-model="curForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="curDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCurrency">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- FX Rate Dialog -->
    <v-dialog v-model="fxDialog" max-width="480">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">New Daily FX Rate</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="fxForm.rateDate" type="date" label="Rate Date *" variant="outlined" density="compact" />
          <v-select v-model="fxForm.fromCurrencyId" :items="currencies" item-title="code" item-value="id" label="From Currency *" variant="outlined" density="compact" />
          <v-select v-model="fxForm.toCurrencyId" :items="currencies" item-title="code" item-value="id" label="To Currency *" variant="outlined" density="compact" />
          <v-select v-model="fxForm.rateType" :items="['Mid', 'BI', 'Tax', 'Custodian']" label="Rate Type *" variant="outlined" density="compact" />
          <v-text-field v-model.number="fxForm.rate" type="number" step="0.000001" label="Exchange Rate *" variant="outlined" density="compact" />
          <v-text-field v-model="fxForm.sourceTemplate" label="Source Template" variant="outlined" density="compact" />
          <v-switch v-model="fxForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="fxDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveFx">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Bank Dialog (with CountryCode + SapCustId + Conditional SpecificPaymentDay) -->
    <v-dialog v-model="bankDialog" max-width="640">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">{{ editingBankId ? 'Edit Draft Bank' : 'New Master Bank' }}</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="bankDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-bank-outline</v-icon></span><span>Bank Identity &amp; Integration Codes</span></div></div>
            <v-row>
              <v-col cols="12" md="4"><v-text-field v-model="bankForm.code" label="Bank Code *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="8"><v-text-field v-model="bankForm.name" label="Bank Name *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="bankForm.swiftCode" label="SWIFT / BIC Code" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="bankForm.biCode" label="BI Clearing Code" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="bankForm.sapCustId" label="SAP Cust ID (#73172331)" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6">
                <v-select
                  v-model="bankForm.countryCode"
                  :items="countries"
                  :item-title="(x: any) => (x && x.code ? `${x.code} — ${x.descOne}` : '')"
                  item-value="code"
                  label="Country (Master Value) *"
                  variant="outlined"
                  density="compact"
                />
              </v-col>
              <v-col cols="12" md="6"><v-select v-model="bankForm.interestDaysBasis" :items="['Actual360','Actual365','ActualActual','Thirty360']" label="Interest Days Basis *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="bankForm.interestPaymentType" :items="['Maturity','Monthly','Quarterly','SemiAnnual','SpecificDate']" label="Interest Payment Type *" variant="outlined" density="compact" /></v-col>
              <v-col v-if="bankForm.interestPaymentType === 'SpecificDate'" cols="12" md="6">
                <v-text-field v-model.number="bankForm.specificPaymentDay" type="number" min="1" max="31" label="Specific Payment Day (1-31) *" variant="outlined" density="compact" />
              </v-col>
            </v-row>
            <div class="d-flex flex-wrap ga-4 mt-2">
              <v-switch v-model="bankForm.isCustodian" label="Custodian Bank" color="primary" hide-details />
              <v-switch v-model="bankForm.isTimeDepositEligible" label="TD Eligible" color="primary" hide-details />
              <v-switch v-model="bankForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
            </div>
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="bankDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveBank">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Bank Branch Dialog (Conditional IsDefaultBankBranch #67349816) -->
    <v-dialog v-model="branchDialog" max-width="520">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">{{ editingBranchId ? 'Edit Draft Bank Branch' : 'New Bank Branch' }}</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="branchDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-select v-model="branchForm.bankId" :items="banks" :item-title="(b: any) => (b && b.code ? `${b.code} — ${b.name}` : '')" item-value="id" label="Bank *" variant="outlined" density="compact" />
          <v-text-field v-model="branchForm.branchCode" label="Branch Code *" variant="outlined" density="compact" />
          <v-text-field v-model="branchForm.name" label="Branch Name *" variant="outlined" density="compact" />
          <v-text-field v-model="branchForm.city" label="City" variant="outlined" density="compact" />
          <v-text-field v-model="branchForm.address" label="Address" variant="outlined" density="compact" />
          <v-switch v-if="canSetDefaultBranch" v-model="branchForm.isDefaultBankBranch" label="Default Bank Branch (Non-Custodian Bank)" color="primary" hide-details />
          <v-alert v-else-if="selectedBranchBank?.isCustodian" type="info" variant="tonal" density="compact">
            Default Bank Branch flag is hidden for Custodian Banks (per Freedcamp #67349816).
          </v-alert>
          <v-switch v-model="branchForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="branchDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveBranch">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Counterpart Dialog (Full Freedcamp #64268991 / #69034463) -->
    <v-dialog v-model="cpDialog" max-width="860" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">{{ editingCpId ? 'Edit Draft Counterpart' : 'New Counterpart / Broker' }}</div>
            <div class="text-caption text-medium-emphasis">Domestic &amp; offshore broker/custodian profile, rounding, stamp duty &amp; settlement details</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="cpDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body" style="max-height: 70vh">
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-handshake-outline</v-icon></span><span>Identity, Offshore &amp; Market Codes</span></div></div>
            <v-row>
              <v-col cols="12" md="3"><v-text-field v-model="cpForm.code" label="Counterpart Code *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="5"><v-text-field v-model="cpForm.name" label="Counterpart Name *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="cpForm.counterpartType" :items="['Broker','Custodian','SellingAgent','IssuerCounterpart']" label="Type *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.offshoreName" label="Offshore Name" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.sinvestCode" label="S-INVEST Code" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.marketCode" label="Market Code (IDX / SGX / OTC)" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.bicCode" label="BIC / SWIFT Code" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.npwp" label="NPWP" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4">
                <v-select
                  v-model="cpForm.countryCode"
                  :items="countries"
                  :item-title="(x: any) => (x && x.code ? `${x.code} — ${x.descOne}` : '')"
                  item-value="code"
                  label="Country"
                  variant="outlined"
                  density="compact"
                />
              </v-col>
            </v-row>
          </div>

          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-calculator-variant-outline</v-icon></span><span>Settlement, Rounding &amp; Stamp Duty</span></div></div>
            <v-row>
              <v-col cols="12" md="4"><v-select v-model="cpForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Settlement Currency" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.safekeepingAccountNo" label="Safekeeping Account No" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="cpForm.placeOfSettlement" label="Place of Settlement (KSEI/Euroclear)" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-select v-model="cpForm.roundingMode" :items="roundingOptions" label="Rounding Mode" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.decimalPlaces" type="number" min="0" max="10" label="Decimal Places" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.stampDutyFee" type="number" label="Stamp Duty Fee" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.limitTransactionStampDuty" type="number" label="Stamp Duty Tx Limit" variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-card-account-phone-outline</v-icon></span><span>Contact &amp; Remarks</span></div></div>
            <v-row>
              <v-col cols="12" md="3"><v-text-field v-model="cpForm.contactPerson" label="Contact Person" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model="cpForm.email" label="Email" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model="cpForm.phone" label="Phone" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model="cpForm.fax" label="Fax" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="cpForm.address" label="Address" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="cpForm.description" label="Description / Remarks" variant="outlined" density="compact" /></v-col>
            </v-row>
            <v-switch v-model="cpForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="cpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCounterpart">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Counterpart Commission Dialog (DefaultTax + OTC + Per-Component Rounding #64271636) -->
    <v-dialog v-model="commDialog" max-width="880" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">{{ editingCommId ? 'Edit Draft Commission Rule' : 'New Counterpart Commission Rule' }}</div>
            <div class="text-caption text-medium-emphasis">Supports DefaultTax auto-breakdown, custom fee entry, OTC fee &amp; per-component rounding</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="commDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body" style="max-height: 70vh">
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-file-cog-outline</v-icon></span><span>Scope &amp; Effective Rule</span></div></div>
            <v-row>
              <v-col cols="12" md="4"><v-text-field v-model="commForm.commissionCode" label="Commission Code (auto if blank)" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="commForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="commForm.boardType" :items="['RG','NG','TN']" label="Board Type *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="commForm.counterpartId" :items="counterparts" :item-title="(x: any) => (x && x.code ? `${x.code} — ${x.name}` : '')" item-value="id" label="Counterpart *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="commForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="commForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <div class="mi-section-card">
            <div class="mi-section-title">
              <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-percent-outline</v-icon></span><span>Fee &amp; Tax Breakdown (DefaultTax Mode)</span></div>
              <v-switch v-model="commForm.defaultTax" label="Default Tax (Auto IDX Breakdown)" color="primary" density="compact" hide-details />
            </div>
            <v-alert type="info" variant="tonal" density="compact" class="mb-3">
              <span v-if="commForm.defaultTax"><strong>DefaultTax ON:</strong> Enter <em>Brokerage Fee %</em> — Commission, Levy (0.03%), KPEI (0.013%), VAT (11%), WHT (2%), and Sell Tax (0.10%) auto-calculate (read-only).</span>
              <span v-else><strong>DefaultTax OFF:</strong> Edit each component manually — <em>Brokerage Fee %</em> auto-sums (Commission + Levy + KPEI).</span>
            </v-alert>
            <v-row>
              <v-col cols="6" md="3"><v-text-field v-model.number="commForm.brokerageFeePct" type="number" step="0.001" suffix="%" label="Brokerage Fee %" :readonly="!commForm.defaultTax" :bg-color="!commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="commForm.commissionPct" type="number" step="0.001" suffix="%" label="Commission %" :readonly="commForm.defaultTax" :bg-color="commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="commForm.levyPct" type="number" step="0.001" suffix="%" label="Levy %" :readonly="commForm.defaultTax" :bg-color="commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="3"><v-text-field v-model.number="commForm.kpeiPct" type="number" step="0.001" suffix="%" label="KPEI %" :readonly="commForm.defaultTax" :bg-color="commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model.number="commForm.vatPct" type="number" step="0.01" suffix="%" label="VAT (PPN) %" :readonly="commForm.defaultTax" :bg-color="commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model.number="commForm.whtPct" type="number" step="0.01" suffix="%" label="WHT (PPh 23) %" :readonly="commForm.defaultTax" :bg-color="commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model.number="commForm.incomeTaxSellPct" type="number" step="0.01" suffix="%" label="Income Tax Sell (PPh Final) %" :readonly="commForm.defaultTax" :bg-color="commForm.defaultTax ? 'grey-lighten-4' : undefined" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="6"><v-select v-model="commForm.otcType" :items="['Percent','Amount']" label="OTC Fee Type (Optional)" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="6"><v-text-field v-model.number="commForm.otcValue" :disabled="!commForm.otcType" type="number" step="0.01" :label="commForm.otcType === 'Percent' ? 'OTC Value (%)' : 'OTC Value (Nominal)'" variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-decimal-increase</v-icon></span><span>Per-Component Rounding &amp; Decimal Precision</span></div></div>
            <v-row dense>
              <v-col cols="6" md="4"><v-select v-model="commForm.roundingCommission" :items="roundingOptions" label="Commission Rounding" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model.number="commForm.decimalCommission" type="number" min="0" max="10" label="Dec" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-select v-model="commForm.roundingLevy" :items="roundingOptions" label="Levy Rounding" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model.number="commForm.decimalLevy" type="number" min="0" max="10" label="Dec" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-select v-model="commForm.roundingKpei" :items="roundingOptions" label="KPEI Rounding" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model.number="commForm.decimalKpei" type="number" min="0" max="10" label="Dec" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-select v-model="commForm.roundingVat" :items="roundingOptions" label="VAT Rounding" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model.number="commForm.decimalVat" type="number" min="0" max="10" label="Dec" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-select v-model="commForm.roundingWht" :items="roundingOptions" label="WHT Rounding" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model.number="commForm.decimalWht" type="number" min="0" max="10" label="Dec" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-select v-model="commForm.roundingIncomeTaxSell" :items="roundingOptions" label="Sell Tax Rounding" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model.number="commForm.decimalIncomeTaxSell" type="number" min="0" max="10" label="Dec" variant="outlined" density="compact" /></v-col>
            </v-row>
            <v-switch v-model="commForm.submitImmediately" label="Submit immediately" color="primary" hide-details class="mt-2" />
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="commDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCommission">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Holiday Dialog -->
    <v-dialog v-model="holDialog" max-width="460">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">New Market Holiday</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="holForm.holidayDate" type="date" label="Holiday Date *" variant="outlined" density="compact" />
          <v-text-field v-model="holForm.marketCode" label="Market Code (IDX/BI/USD) *" variant="outlined" density="compact" />
          <v-text-field v-model="holForm.description" label="Description *" variant="outlined" density="compact" />
          <div class="d-flex ga-4">
            <v-switch v-model="holForm.isSettlementHoliday" label="Settlement Holiday" color="primary" hide-details />
            <v-switch v-model="holForm.isTradingHoliday" label="Trading Holiday" color="primary" hide-details />
          </div>
          <v-switch v-model="holForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="holDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveHoliday">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
