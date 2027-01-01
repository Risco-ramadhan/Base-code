<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import type {
  ApiResponse,
  FormulaPreviewResult,
  PayrollPeriodItem,
  Pph21SimulationResult,
  SalaryComponentItem,
  StatutoryRuleVersionItem,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()
const canManageComp = computed(() => authStore.hasPermission('Hris.Payroll.ManageComponents'))
const canManageStat = computed(() => authStore.hasPermission('Hris.Payroll.ManageStatutory'))
const canProcess = computed(() => authStore.hasPermission('Hris.Payroll.ProcessRun'))

const activeTab = ref<'simulator' | 'components' | 'rules' | 'periods'>('simulator')
const loading = ref(false)
const saving = ref(false)

const components = ref<SalaryComponentItem[]>([])
const rules = ref<StatutoryRuleVersionItem[]>([])
const periods = ref<PayrollPeriodItem[]>([])

// Interactive PPh 21 & BPJS Simulator
const simForm = ref({
  fixedWage: 15_000_000,
  variableTaxableEarnings: 2_000_000,
  ptkpStatus: 'K/1',
  taxCalculationMethod: 'Gross',
  jkkRiskGroup: 1,
  isFinalTaxPeriod: false,
  monthsWorkedInYear: 12,
  ytdGrossBefore: 0,
  ytdJhtJpEmployeeBefore: 0,
  ytdPph21PaidBefore: 0,
})
const simResult = ref<Pph21SimulationResult | null>(null)

// Safe Formula Tester
const formulaExpr = ref('ROUND(FIXED_WAGE / 173 * OT_INDEX_UNITS, 0)')
const formulaResult = ref<FormulaPreviewResult | null>(null)

// Period Dialog
const periodDialog = ref(false)
const periodForm = ref({
  code: '2027-02',
  name: 'February 2027',
  year: 2027,
  month: 2,
  attendanceStartDate: '2027-02-01',
  attendanceEndDate: '2027-02-28',
  payDate: '2027-02-25',
})

// Salary Component CRUD Dialog
const compDialog = ref(false)
const compForm = ref({
  id: '' as string,
  code: '',
  name: '',
  componentType: 'Earning',
  calculationType: 'FixedAmount',
  formulaExpression: '',
  isFixedWage: false,
  isTaxablePph21: true,
  taxIncomeCategory: 'Regular',
  isBpjsBase: false,
  isProrated: true,
  glAccountDebit: '6100',
  glAccountCredit: '2110',
  sortOrder: 80,
  isActive: true,
})

// Statutory Rule Version CRUD Dialog
const ruleDialog = ref(false)
const ruleForm = ref({
  id: '' as string,
  countryCode: 'ID',
  ruleCategory: 'BPJS_RATES',
  versionCode: '',
  effectiveFrom: new Date().toISOString().slice(0, 10),
  effectiveTo: '' as string,
  configJson: '{}',
  description: '',
  isActive: true,
})

const openNewComponent = () => {
  compForm.value = {
    id: '', code: '', name: '', componentType: 'Earning', calculationType: 'FixedAmount',
    formulaExpression: '', isFixedWage: false, isTaxablePph21: true, taxIncomeCategory: 'Regular',
    isBpjsBase: false, isProrated: true, glAccountDebit: '6100', glAccountCredit: '2110', sortOrder: 80, isActive: true,
  }
  compDialog.value = true
}

const openEditComponent = (c: SalaryComponentItem) => {
  compForm.value = {
    id: c.id, code: c.code, name: c.name, componentType: c.componentType, calculationType: c.calculationType,
    formulaExpression: c.formulaExpression || '', isFixedWage: c.isFixedWage, isTaxablePph21: c.isTaxablePph21,
    taxIncomeCategory: c.taxIncomeCategory, isBpjsBase: c.isBpjsBase, isProrated: c.isProrated,
    glAccountDebit: c.glAccountDebit || '', glAccountCredit: c.glAccountCredit || '', sortOrder: c.sortOrder, isActive: c.isActive,
  }
  compDialog.value = true
}

const saveComponent = async () => {
  saving.value = true
  try {
    await api.post('/hris/payroll/components', {
      id: compForm.value.id || null,
      code: compForm.value.code,
      name: compForm.value.name,
      componentType: compForm.value.componentType,
      calculationType: compForm.value.calculationType,
      formulaExpression: compForm.value.formulaExpression.trim() || null,
      isFixedWage: compForm.value.isFixedWage,
      isTaxablePph21: compForm.value.isTaxablePph21,
      taxIncomeCategory: compForm.value.taxIncomeCategory,
      isBpjsBase: compForm.value.isBpjsBase,
      isProrated: compForm.value.isProrated,
      glAccountDebit: compForm.value.glAccountDebit.trim() || null,
      glAccountCredit: compForm.value.glAccountCredit.trim() || null,
      sortOrder: Number(compForm.value.sortOrder) || 80,
      isActive: compForm.value.isActive,
    })
    snackbar.notify('Salary component saved.')
    compDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save component'), 'error')
  } finally {
    saving.value = false
  }
}

const deleteComponent = async (c: SalaryComponentItem) => {
  if (!confirm(`Delete salary component "${c.name}"?`)) return
  try {
    await api.delete(`/hris/payroll/components/${c.id}`)
    snackbar.notify('Component deleted.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to delete component'), 'error')
  }
}

const openNewRule = () => {
  ruleForm.value = {
    id: '', countryCode: 'ID', ruleCategory: 'BPJS_RATES', versionCode: '',
    effectiveFrom: new Date().toISOString().slice(0, 10), effectiveTo: '', configJson: '{}', description: '', isActive: true,
  }
  ruleDialog.value = true
}

const openEditRule = (r: StatutoryRuleVersionItem) => {
  ruleForm.value = {
    id: r.id, countryCode: r.countryCode, ruleCategory: r.ruleCategory, versionCode: r.versionCode,
    effectiveFrom: r.effectiveFrom, effectiveTo: r.effectiveTo || '', configJson: r.configJson,
    description: r.description || '', isActive: r.isActive,
  }
  ruleDialog.value = true
}

const saveRule = async () => {
  saving.value = true
  try {
    await api.post('/hris/payroll/statutory-rules', {
      id: ruleForm.value.id || null,
      countryCode: ruleForm.value.countryCode,
      ruleCategory: ruleForm.value.ruleCategory,
      versionCode: ruleForm.value.versionCode,
      effectiveFrom: ruleForm.value.effectiveFrom,
      effectiveTo: ruleForm.value.effectiveTo || null,
      configJson: ruleForm.value.configJson,
      description: ruleForm.value.description.trim() || null,
      isActive: ruleForm.value.isActive,
    })
    snackbar.notify('Statutory rule version saved.')
    ruleDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save statutory rule'), 'error')
  } finally {
    saving.value = false
  }
}

const fmtMoney = (v: number) => `Rp ${Math.round(v || 0).toLocaleString('id-ID')}`

const fetchAll = async () => {
  loading.value = true
  try {
    const [cRes, rRes, pRes] = await Promise.all([
      api.get<ApiResponse<SalaryComponentItem[]>>('/hris/payroll/components'),
      api.get<ApiResponse<StatutoryRuleVersionItem[]>>('/hris/payroll/statutory-rules'),
      api.get<ApiResponse<PayrollPeriodItem[]>>('/hris/payroll/periods'),
    ])
    components.value = cRes.data.data
    rules.value = rRes.data.data
    periods.value = pRes.data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load payroll setup'), 'error')
  } finally {
    loading.value = false
  }
}

const runSimulation = async () => {
  saving.value = true
  try {
    const { data } = await api.post<ApiResponse<Pph21SimulationResult>>('/hris/payroll/statutory-rules/simulate-pph21', simForm.value)
    simResult.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Simulation failed'), 'error')
  } finally {
    saving.value = false
  }
}

const testFormula = async () => {
  try {
    const { data } = await api.post<ApiResponse<FormulaPreviewResult>>('/hris/payroll/components/preview-formula', {
      formulaExpression: formulaExpr.value,
    })
    formulaResult.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Formula preview failed'), 'error')
  }
}

const savePeriod = async () => {
  saving.value = true
  try {
    await api.post('/hris/payroll/periods', periodForm.value)
    snackbar.notify('Payroll period saved.')
    periodDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save period'), 'error')
  } finally {
    saving.value = false
  }
}

onMounted(async () => {
  await fetchAll()
  await runSimulation()
})
</script>

<template>
  <div>
    <PageHeader
      title="Payroll Setup"
      subtitle="Interactive PPh 21 TER / Pasal 17 simulator, salary components with safe formula evaluator, statutory rules, and payroll periods."
    >
      <template #actions>
        <v-btn v-if="canManageComp && activeTab === 'components'" color="primary" size="small" prepend-icon="mdi-plus" @click="openNewComponent">
          New Component
        </v-btn>
        <v-btn v-if="canManageStat && activeTab === 'rules'" color="primary" size="small" prepend-icon="mdi-plus" @click="openNewRule">
          New Rule Version
        </v-btn>
        <v-btn v-if="canProcess && activeTab === 'periods'" color="primary" size="small" prepend-icon="mdi-plus" @click="periodDialog = true">
          New Period
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface">
      <div class="pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="simulator">PPh 21 &amp; BPJS Simulator</v-tab>
          <v-tab value="components">Components ({{ components.length }})</v-tab>
          <v-tab value="rules">Statutory Rules ({{ rules.length }})</v-tab>
          <v-tab value="periods">Periods ({{ periods.length }})</v-tab>
        </v-tabs>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <!-- Interactive Simulator -->
      <div v-if="activeTab === 'simulator'" class="pa-5">
        <v-row>
          <v-col cols="12" md="6">
            <div class="text-subtitle-2 font-weight-semibold mb-3">Simulation Input</div>
            <v-row dense>
              <v-col cols="6"><v-text-field v-model.number="simForm.fixedWage" type="number" label="Fixed Wage (IDR)" /></v-col>
              <v-col cols="6"><v-text-field v-model.number="simForm.variableTaxableEarnings" type="number" label="Variable Earnings" /></v-col>
              <v-col cols="6"><v-select v-model="simForm.ptkpStatus" :items="['TK/0', 'TK/1', 'TK/2', 'TK/3', 'K/0', 'K/1', 'K/2', 'K/3']" label="PTKP Status" /></v-col>
              <v-col cols="6"><v-select v-model="simForm.taxCalculationMethod" :items="['Gross', 'GrossUp', 'Net']" label="Tax Method" /></v-col>
              <v-col cols="6"><v-select v-model="simForm.jkkRiskGroup" :items="[1, 2, 3, 4, 5]" label="JKK Risk Group" /></v-col>
              <v-col cols="6" class="d-flex align-center"><v-switch v-model="simForm.isFinalTaxPeriod" label="Dec / Final Pasal 17" color="primary" hide-details /></v-col>
            </v-row>
            <v-btn color="primary" size="small" :loading="saving" class="mt-3" @click="runSimulation">Calculate Simulation</v-btn>
          </v-col>

          <v-col cols="12" md="6">
            <div v-if="simResult" class="eb-surface pa-4 rounded">
              <div class="text-subtitle-2 font-weight-semibold mb-1">Result ({{ simResult.terCategory }} · {{ simResult.terRatePercent }}%)</div>
              <div class="eb-mono text-caption text-medium-emphasis mb-3">{{ simResult.calculationSummary }}</div>
              <div class="d-flex justify-space-between text-caption mb-1"><span>Taxable Gross</span><span class="eb-mono eb-tabular">{{ fmtMoney(simResult.taxableGross) }}</span></div>
              <div class="d-flex justify-space-between text-caption mb-1"><span>Gross-Up Allowance</span><span class="eb-mono eb-tabular">{{ fmtMoney(simResult.taxAllowanceGrossUp) }}</span></div>
              <div class="d-flex justify-space-between text-caption mb-1"><span>BPJS Employee (Kes/JHT/JP)</span><span class="eb-mono eb-tabular">{{ fmtMoney(simResult.bpjsKesEmployee + simResult.bpjsJhtEmployee + simResult.bpjsJpEmployee) }}</span></div>
              <div class="d-flex justify-space-between text-caption mb-1"><span>BPJS Employer (Total)</span><span class="eb-mono eb-tabular">{{ fmtMoney(simResult.bpjsKesEmployer + simResult.bpjsJkkEmployer + simResult.bpjsJkmEmployer + simResult.bpjsJhtEmployer + simResult.bpjsJpEmployer) }}</span></div>
              <div class="d-flex justify-space-between text-caption mb-2 font-weight-semibold"><span>PPh 21 Withheld</span><span class="eb-mono eb-tabular" style="color: #B45309">{{ fmtMoney(simResult.pph21Amount) }}</span></div>
              <div class="d-flex justify-space-between pt-2 border-t font-weight-semibold">
                <span>Estimated Take Home Pay</span>
                <span class="eb-mono eb-tabular" style="color: rgb(var(--v-theme-primary))">{{ fmtMoney(simResult.estimatedNetPay) }}</span>
              </div>
            </div>
          </v-col>
        </v-row>
      </div>

      <!-- Components & Formula Tester -->
      <div v-else-if="activeTab === 'components'" class="pa-4">
        <div v-if="canManageComp" class="eb-surface pa-4 rounded mb-4">
          <div class="text-caption font-weight-semibold mb-2">Safe Formula Evaluator Sandbox (Sample Fixed Wage Rp 12.000.000, OT Index 7.5)</div>
          <div class="d-flex ga-2 align-center">
            <v-text-field v-model="formulaExpr" density="compact" hide-details class="eb-mono" />
            <v-btn color="primary" size="small" @click="testFormula">Test</v-btn>
          </div>
          <div v-if="formulaResult" class="text-caption mt-2 eb-mono">
            <span v-if="formulaResult.isValid" style="color: #15803D">Result: {{ fmtMoney(formulaResult.result) }}</span>
            <span v-else style="color: #DC2626">Error: {{ formulaResult.errorMessage }}</span>
          </div>
        </div>

        <v-table density="compact">
          <thead><tr><th>Component</th><th>Type</th><th>Mode</th><th>Flags</th><th>GL (DR / CR)</th><th v-if="canManageComp" class="text-end">Actions</th></tr></thead>
          <tbody>
            <tr v-for="c in components" :key="c.id">
              <td class="py-2"><div class="text-body-2 font-weight-medium">{{ c.name }}</div><div class="eb-mono text-caption text-medium-emphasis">{{ c.code }}</div></td>
              <td><span class="eb-status-badge eb-status-badge--sm">{{ c.componentType }}</span></td>
              <td class="text-caption">{{ c.calculationType }}</td>
              <td class="text-caption text-medium-emphasis">
                <span v-if="c.isFixedWage">Fixed · </span>
                <span v-if="c.isTaxablePph21">Taxable · </span>
                <span v-if="c.isBpjsBase">BPJS</span>
              </td>
              <td class="eb-mono text-caption">{{ c.glAccountDebit || '—' }} / {{ c.glAccountCredit || '—' }}</td>
              <td v-if="canManageComp" class="text-end text-no-wrap">
                <v-btn icon size="x-small" variant="text" @click="openEditComponent(c)"><v-icon size="16">mdi-pencil-outline</v-icon></v-btn>
                <v-btn v-if="!c.isSystemComponent" icon size="x-small" variant="text" color="error" @click="deleteComponent(c)"><v-icon size="16">mdi-delete-outline</v-icon></v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </div>

      <!-- Statutory Rules -->
      <v-table v-else-if="activeTab === 'rules'">
        <thead><tr><th>Version Code</th><th>Category</th><th>Effective From</th><th>Description</th><th>Status</th><th v-if="canManageStat" class="text-end">Edit</th></tr></thead>
        <tbody>
          <tr v-for="r in rules" :key="r.id">
            <td class="eb-mono text-caption font-weight-medium">{{ r.versionCode }}</td>
            <td><span class="eb-status-badge eb-status-badge--sm">{{ r.ruleCategory }}</span></td>
            <td class="eb-mono text-caption">{{ r.effectiveFrom }}</td>
            <td class="text-caption text-medium-emphasis">{{ r.description }}</td>
            <td><span class="eb-status-badge eb-status-badge--sm"><span class="eb-status-dot" style="background-color: #15803D" /><span>{{ r.isActive ? 'Active' : 'Inactive' }}</span></span></td>
            <td v-if="canManageStat" class="text-end">
              <v-btn icon size="x-small" variant="text" @click="openEditRule(r)"><v-icon size="16">mdi-pencil-outline</v-icon></v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>

      <!-- Payroll Periods -->
      <v-table v-else>
        <thead><tr><th>Period</th><th>Attendance Cut-Off</th><th>Pay Date</th><th>Status</th></tr></thead>
        <tbody>
          <tr v-for="p in periods" :key="p.id">
            <td class="py-3"><div class="text-body-2 font-weight-medium">{{ p.name }}</div><div class="eb-mono text-caption text-medium-emphasis">{{ p.code }}</div></td>
            <td class="eb-mono text-caption">{{ p.attendanceStartDate }} → {{ p.attendanceEndDate }}</td>
            <td class="eb-mono text-caption">{{ p.payDate }}</td>
            <td><span class="eb-status-badge eb-status-badge--sm">{{ p.isClosed ? 'Closed' : 'Open' }}</span></td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <v-dialog v-model="periodDialog" max-width="460" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">New Payroll Period</div>
        <v-form @submit.prevent="savePeriod">
          <v-row dense>
            <v-col cols="5"><v-text-field v-model="periodForm.code" label="Code" required /></v-col>
            <v-col cols="7"><v-text-field v-model="periodForm.name" label="Name" required /></v-col>
            <v-col cols="6"><v-text-field v-model.number="periodForm.year" type="number" label="Year" required /></v-col>
            <v-col cols="6"><v-text-field v-model.number="periodForm.month" type="number" label="Month" required /></v-col>
            <v-col cols="6"><v-text-field v-model="periodForm.attendanceStartDate" type="date" label="Cut-Off Start" required /></v-col>
            <v-col cols="6"><v-text-field v-model="periodForm.attendanceEndDate" type="date" label="Cut-Off End" required /></v-col>
            <v-col cols="12"><v-text-field v-model="periodForm.payDate" type="date" label="Pay Date" required /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="periodDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Period</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Salary Component CRUD Dialog -->
    <v-dialog v-model="compDialog" max-width="560" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ compForm.id ? 'Edit Salary Component' : 'New Salary Component' }}</div>
        <v-form @submit.prevent="saveComponent">
          <v-row dense>
            <v-col cols="5"><v-text-field v-model="compForm.code" label="Code" required :disabled="Boolean(compForm.id)" /></v-col>
            <v-col cols="7"><v-text-field v-model="compForm.name" label="Name" required /></v-col>
            <v-col cols="6"><v-select v-model="compForm.componentType" :items="['Earning', 'Deduction', 'EmployerContribution', 'BenefitInKind']" label="Type" /></v-col>
            <v-col cols="6"><v-select v-model="compForm.calculationType" :items="['FixedAmount', 'PercentageOfBase', 'Formula', 'SystemAuto']" label="Calculation Mode" /></v-col>
            <v-col v-if="compForm.calculationType === 'Formula'" cols="12">
              <v-text-field v-model="compForm.formulaExpression" label="Safe Formula Expression" placeholder="IF(ABSENT_DAYS == 0, 500000, 0)" class="eb-mono" />
            </v-col>
            <v-col cols="4"><v-text-field v-model="compForm.glAccountDebit" label="GL Debit COA" class="eb-mono" /></v-col>
            <v-col cols="4"><v-text-field v-model="compForm.glAccountCredit" label="GL Credit COA" class="eb-mono" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="compForm.sortOrder" type="number" label="Sort Order" /></v-col>
            <v-col cols="6"><v-switch v-model="compForm.isFixedWage" label="Fixed Wage (Upah Tetap)" density="compact" color="primary" hide-details /></v-col>
            <v-col cols="6"><v-switch v-model="compForm.isTaxablePph21" label="Taxable PPh 21" density="compact" color="primary" hide-details /></v-col>
            <v-col cols="6"><v-switch v-model="compForm.isBpjsBase" label="BPJS Wage Base" density="compact" color="primary" hide-details /></v-col>
            <v-col cols="6"><v-switch v-model="compForm.isProrated" label="Prorated Join/Resign" density="compact" color="primary" hide-details /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="compDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Component</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Statutory Rule Version CRUD Dialog -->
    <v-dialog v-model="ruleDialog" max-width="620" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ ruleForm.id ? 'Edit Statutory Rule' : 'New Statutory Rule Version' }}</div>
        <v-form @submit.prevent="saveRule">
          <v-row dense>
            <v-col cols="5"><v-text-field v-model="ruleForm.versionCode" label="Version Code" placeholder="ID-BPJS-2027-V1" required :disabled="Boolean(ruleForm.id)" /></v-col>
            <v-col cols="7"><v-select v-model="ruleForm.ruleCategory" :items="['PPH21_TER', 'PPH21_PASAL17', 'PTKP_TABLE', 'BPJS_RATES']" label="Rule Category" :disabled="Boolean(ruleForm.id)" /></v-col>
            <v-col cols="6"><v-text-field v-model="ruleForm.effectiveFrom" type="date" label="Effective From" required /></v-col>
            <v-col cols="6"><v-text-field v-model="ruleForm.effectiveTo" type="date" label="Effective To (optional)" /></v-col>
            <v-col cols="12"><v-text-field v-model="ruleForm.description" label="Regulation Reference / Description" /></v-col>
            <v-col cols="12"><v-textarea v-model="ruleForm.configJson" label="Config JSON" rows="7" class="eb-mono" required /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="ruleDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Rule</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
