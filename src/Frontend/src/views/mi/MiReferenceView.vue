<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiCurrency, MiCurrencyRate, MiMarketHoliday, MiCompany, MiDepartment,
  MiBank, MiBankBranch, MiCounterpart, MiCounterpartCommission, MiFund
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

// Dialogs
const curDialog = ref(false)
const curForm = ref({ code: '', name: '', symbol: '', decimalPrecision: 2, isBaseCurrency: false, submitImmediately: true })

const fxDialog = ref(false)
const fxForm = ref({ rateDate: new Date().toISOString().slice(0, 10), fromCurrencyId: '', toCurrencyId: '', rateType: 'BI', rate: 15850, sourceTemplate: 'BI_JISDOR', submitImmediately: true })

const bankDialog = ref(false)
const bankForm = ref({ code: '', name: '', swiftCode: '', biCode: '', interestDaysBasis: 'Actual365', interestPaymentType: 'Maturity', specificPaymentDay: null as number | null, isCustodian: false, isTimeDepositEligible: true, submitImmediately: true })

const branchDialog = ref(false)
const branchForm = ref({ bankId: '', branchCode: '', name: '', city: '', address: '', submitImmediately: true })

const cpDialog = ref(false)
const cpForm = ref({ code: '', name: '', counterpartType: 'Broker', npwp: '', bicCode: '', email: '', phone: '', address: '', submitImmediately: true })

const commDialog = ref(false)
const commForm = ref({ effectiveDate: new Date().toISOString().slice(0, 10), counterpartId: '', fundId: null as string | null, currencyId: '', boardType: 'RG', brokerageFeePct: 0.15, commissionPct: 0.1, levyPct: 0.043, kpeiPct: 0.01, vatPct: 11, whtPct: 2, submitImmediately: true })

const holDialog = ref(false)
const holForm = ref({ holidayDate: new Date().toISOString().slice(0, 10), marketCode: 'IDX', description: '', isSettlementHoliday: true, isTradingHoliday: true, submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const [c, r, b, br, cp, cm, h, co, dp, f] = await Promise.all([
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
    await api.post('/mi/reference/banks', bankForm.value)
    bankDialog.value = false
    snackbar.notify('Bank saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveBranch = async () => {
  try {
    await api.post('/mi/reference/bank-branches', branchForm.value)
    branchDialog.value = false
    snackbar.notify('Bank Branch saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveCounterpart = async () => {
  try {
    await api.post('/mi/reference/counterparts', cpForm.value)
    cpDialog.value = false
    snackbar.notify('Counterpart saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveCommission = async () => {
  try {
    await api.post('/mi/reference/counterpart-commissions', commForm.value)
    commDialog.value = false
    snackbar.notify('Commission saved.')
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
          ProductMI Cluster A — Currencies, 10-decimal FX Rates, Banks &amp; Branches, Counterpart Commissions, and Market Holidays.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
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
          <v-table density="comfortable" class="mb-6 border rounded">
            <thead>
              <tr>
                <th>Doc No</th><th>Code</th><th>Name</th><th>Symbol</th><th>Precision</th><th>Base</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="c in currencies" :key="c.id">
                <td class="text-caption font-weight-medium">{{ c.workflow.documentNumber }}</td>
                <td class="font-weight-bold">{{ c.code }}</td>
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
          <v-table density="comfortable" class="border rounded">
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
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="bankDialog = true">Add Bank</v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded">
            <thead>
              <tr>
                <th>Code</th><th>Name</th><th>SWIFT / BI</th><th>Days Basis</th><th>Int. Payment</th><th>Custodian</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="b in banks" :key="b.id">
                <td class="font-weight-bold">{{ b.code }}</td>
                <td>{{ b.name }}</td>
                <td class="text-caption">{{ b.swiftCode || '-' }} / {{ b.biCode || '-' }}</td>
                <td>{{ b.interestDaysBasis }}</td>
                <td>{{ b.interestPaymentType }}<span v-if="b.specificPaymentDay"> (Day {{ b.specificPaymentDay }})</span></td>
                <td><v-chip size="x-small" :color="b.isCustodian ? 'success' : 'secondary'" variant="tonal">{{ b.isCustodian ? 'Custodian' : 'Regular' }}</v-chip></td>
                <td><ApprovalStatusChip :status="b.workflow.approvalStatus" :current-step="b.workflow.currentStepOrder" :total-steps="b.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="b.workflow" :endpoint-base="`/mi/reference/banks/${b.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Bank Branches ({{ branches.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="branchDialog = true">Add Branch</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Bank</th><th>Branch Code</th><th>Name</th><th>City</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="br in branches" :key="br.id">
                <td class="font-weight-bold">{{ br.bankCode }}</td>
                <td>{{ br.branchCode }}</td>
                <td>{{ br.name }}</td>
                <td>{{ br.city || '-' }}</td>
                <td><ApprovalStatusChip :status="br.workflow.approvalStatus" :current-step="br.workflow.currentStepOrder" :total-steps="br.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="br.workflow" :endpoint-base="`/mi/reference/bank-branches/${br.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Counterparts & Commissions -->
        <v-window-item value="counterparts">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Brokers, Custodians &amp; Counterparts ({{ counterparts.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="cpDialog = true">Add Counterpart</v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded">
            <thead>
              <tr><th>Code</th><th>Name</th><th>Type</th><th>BIC</th><th>NPWP</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="cp in counterparts" :key="cp.id">
                <td class="font-weight-bold">{{ cp.code }}</td>
                <td>{{ cp.name }}</td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ cp.counterpartType }}</v-chip></td>
                <td>{{ cp.bicCode || '-' }}</td>
                <td>{{ cp.npwp || '-' }}</td>
                <td><ApprovalStatusChip :status="cp.workflow.approvalStatus" :current-step="cp.workflow.currentStepOrder" :total-steps="cp.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="cp.workflow" :endpoint-base="`/mi/reference/counterparts/${cp.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Counterpart Commissions ({{ commissions.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="commDialog = true">Add Commission Rule</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Effective</th><th>Counterpart</th><th>Fund</th><th>Ccy / Board</th><th>Brokerage %</th><th>Levy %</th><th>VAT / WHT %</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="cm in commissions" :key="cm.id">
                <td>{{ cm.effectiveDate }}</td>
                <td class="font-weight-medium">{{ cm.counterpartLabel }}</td>
                <td>{{ cm.fundCode || 'ALL' }}</td>
                <td>{{ cm.currencyCode }} / {{ cm.boardType }}</td>
                <td>{{ cm.brokerageFeePct }}%</td>
                <td>{{ cm.levyPct }}%</td>
                <td>{{ cm.vatPct }}% / {{ cm.whtPct }}%</td>
                <td><ApprovalStatusChip :status="cm.workflow.approvalStatus" :current-step="cm.workflow.currentStepOrder" :total-steps="cm.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="cm.workflow" :endpoint-base="`/mi/reference/counterpart-commissions/${cm.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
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
          <v-table density="comfortable" class="mb-6 border rounded">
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
              <v-table density="comfortable" class="border rounded">
                <thead><tr><th>Code</th><th>Name</th><th>NPWP</th></tr></thead>
                <tbody><tr v-for="co in companies" :key="co.id"><td class="font-weight-bold">{{ co.code }}</td><td>{{ co.name }}</td><td>{{ co.npwp || '-' }}</td></tr></tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Departments ({{ departments.length }})</div>
              <v-table density="comfortable" class="border rounded">
                <thead><tr><th>Code</th><th>Name</th><th>Description</th></tr></thead>
                <tbody><tr v-for="dp in departments" :key="dp.id"><td class="font-weight-bold">{{ dp.code }}</td><td>{{ dp.name }}</td><td class="text-caption">{{ dp.description || '-' }}</td></tr></tbody>
              </v-table>
            </v-col>
          </v-row>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Dialogs -->
    <v-dialog v-model="curDialog" max-width="460">
      <v-card title="New Currency">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="curForm.code" label="Currency Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model="curForm.name" label="Currency Name *" variant="outlined" density="comfortable" />
          <v-text-field v-model="curForm.symbol" label="Symbol" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="curForm.decimalPrecision" type="number" label="Decimal Precision" variant="outlined" density="comfortable" />
          <v-switch v-model="curForm.isBaseCurrency" label="Base Reporting Currency" color="primary" hide-details />
          <v-switch v-model="curForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="curDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCurrency">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="fxDialog" max-width="480">
      <v-card title="New Daily FX Rate">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="fxForm.rateDate" type="date" label="Rate Date *" variant="outlined" density="comfortable" />
          <v-select v-model="fxForm.fromCurrencyId" :items="currencies" item-title="code" item-value="id" label="From Currency *" variant="outlined" density="comfortable" />
          <v-select v-model="fxForm.toCurrencyId" :items="currencies" item-title="code" item-value="id" label="To Currency *" variant="outlined" density="comfortable" />
          <v-select v-model="fxForm.rateType" :items="['Mid', 'BI', 'Tax', 'Custodian']" label="Rate Type *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="fxForm.rate" type="number" step="0.000001" label="Exchange Rate *" variant="outlined" density="comfortable" />
          <v-text-field v-model="fxForm.sourceTemplate" label="Source Template" variant="outlined" density="comfortable" />
          <v-switch v-model="fxForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="fxDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveFx">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="bankDialog" max-width="520">
      <v-card title="New Master Bank">
        <v-card-text class="d-flex flex-column ga-3">
          <v-row dense>
            <v-col cols="4"><v-text-field v-model="bankForm.code" label="Bank Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="8"><v-text-field v-model="bankForm.name" label="Bank Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="bankForm.swiftCode" label="SWIFT Code" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="bankForm.biCode" label="BI Code" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="bankForm.interestDaysBasis" :items="['Actual360','Actual365','ActualActual','Thirty360']" label="Interest Days Basis *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="bankForm.interestPaymentType" :items="['Maturity','Monthly','Quarterly','SemiAnnual','SpecificDate']" label="Interest Payment *" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-text-field v-if="bankForm.interestPaymentType === 'SpecificDate'" v-model.number="bankForm.specificPaymentDay" type="number" label="Specific Payment Day (1-31) *" variant="outlined" density="comfortable" />
          <div class="d-flex ga-4">
            <v-switch v-model="bankForm.isCustodian" label="Custodian Bank" color="primary" hide-details />
            <v-switch v-model="bankForm.isTimeDepositEligible" label="TD Eligible" color="primary" hide-details />
          </div>
          <v-switch v-model="bankForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="bankDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveBank">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="branchDialog" max-width="480">
      <v-card title="New Bank Branch">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="branchForm.bankId" :items="banks" item-title="name" item-value="id" label="Bank *" variant="outlined" density="comfortable" />
          <v-text-field v-model="branchForm.branchCode" label="Branch Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model="branchForm.name" label="Branch Name *" variant="outlined" density="comfortable" />
          <v-text-field v-model="branchForm.city" label="City" variant="outlined" density="comfortable" />
          <v-text-field v-model="branchForm.address" label="Address" variant="outlined" density="comfortable" />
          <v-switch v-model="branchForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="branchDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveBranch">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="cpDialog" max-width="480">
      <v-card title="New Counterpart">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="cpForm.code" label="Counterpart Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model="cpForm.name" label="Counterpart Name *" variant="outlined" density="comfortable" />
          <v-select v-model="cpForm.counterpartType" :items="['Broker','Custodian','SellingAgent','IssuerCounterpart']" label="Type *" variant="outlined" density="comfortable" />
          <v-text-field v-model="cpForm.bicCode" label="BIC Code" variant="outlined" density="comfortable" />
          <v-text-field v-model="cpForm.npwp" label="NPWP" variant="outlined" density="comfortable" />
          <v-switch v-model="cpForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="cpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCounterpart">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="commDialog" max-width="560">
      <v-card title="New Counterpart Commission">
        <v-card-text class="d-flex flex-column ga-3">
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="commForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="commForm.boardType" :items="['RG','NG','TN']" label="Board Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="commForm.counterpartId" :items="counterparts" item-title="name" item-value="id" label="Counterpart *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="commForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12"><v-select v-model="commForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="commForm.brokerageFeePct" type="number" step="0.001" label="Brokerage %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="commForm.commissionPct" type="number" step="0.001" label="Commission %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="commForm.levyPct" type="number" step="0.001" label="Levy %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="commForm.kpeiPct" type="number" step="0.001" label="KPEI %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="commForm.vatPct" type="number" step="0.01" label="VAT %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="commForm.whtPct" type="number" step="0.01" label="WHT %" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="commForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="commDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCommission">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="holDialog" max-width="460">
      <v-card title="New Market Holiday">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="holForm.holidayDate" type="date" label="Holiday Date *" variant="outlined" density="comfortable" />
          <v-text-field v-model="holForm.marketCode" label="Market Code (IDX/BI/USD) *" variant="outlined" density="comfortable" />
          <v-text-field v-model="holForm.description" label="Description *" variant="outlined" density="comfortable" />
          <div class="d-flex ga-4">
            <v-switch v-model="holForm.isSettlementHoliday" label="Settlement Holiday" color="primary" hide-details />
            <v-switch v-model="holForm.isTradingHoliday" label="Trading Holiday" color="primary" hide-details />
          </div>
          <v-switch v-model="holForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="holDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveHoliday">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
