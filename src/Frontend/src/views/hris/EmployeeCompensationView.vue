<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  EmployeeCompensationDetail,
  EmployeeCompensationSummary,
  RecurringAdjustmentItem,
  SalaryComponentItem,
} from '@/types/api'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const search = ref('')

const summaries = ref<EmployeeCompensationSummary[]>([])
const components = ref<SalaryComponentItem[]>([])
const recurring = ref<RecurringAdjustmentItem[]>([])
const activeTab = ref<'structures' | 'recurring'>('structures')

// Slide-Over History & Revision Drawer
const drawerOpen = ref(false)
const selectedEmp = ref<EmployeeCompensationSummary | null>(null)
const history = ref<EmployeeCompensationDetail[]>([])

const revForm = ref({
  effectiveFrom: new Date().toISOString().slice(0, 10),
  changeReason: 'AnnualReview',
  taxCalculationMethod: 'Gross',
  jkkRiskGroup: 1,
  participatesBpjsKesehatan: true,
  participatesBpjsJht: true,
  participatesBpjsJp: true,
  notes: '',
  lines: [] as { salaryComponentId: string; code: string; name: string; amount: number }[],
})

// Recurring Adjustment Dialog
const recDialog = ref(false)
const recForm = ref({
  employeeId: '',
  salaryComponentId: '',
  amount: 0,
  startYearMonth: new Date().toISOString().slice(0, 7),
  endYearMonth: '',
  notes: '',
})

const fmtMoney = (v: number) => `Rp ${Math.round(v || 0).toLocaleString('id-ID')}`

const fetchAll = async () => {
  loading.value = true
  try {
    const [sumRes, compRes, recRes] = await Promise.all([
      api.get<ApiResponse<EmployeeCompensationSummary[]>>('/hris/payroll/compensations', { params: { search: search.value || undefined } }),
      api.get<ApiResponse<SalaryComponentItem[]>>('/hris/payroll/components'),
      api.get<ApiResponse<RecurringAdjustmentItem[]>>('/hris/payroll/recurring-adjustments'),
    ])
    summaries.value = sumRes.data.data
    components.value = compRes.data.data.filter((c) => !c.isSystemComponent || c.code === 'BASIC')
    recurring.value = recRes.data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load compensation data'), 'error')
  } finally {
    loading.value = false
  }
}

const openEmployee = async (emp: EmployeeCompensationSummary) => {
  selectedEmp.value = emp
  drawerOpen.value = true
  try {
    const { data } = await api.get<ApiResponse<EmployeeCompensationDetail[]>>(`/hris/payroll/compensations/${emp.employeeId}`)
    history.value = data.data
    const current = data.data.find((h) => h.isCurrent) ?? data.data[0]
    const earningDefs = components.value.filter((c) => c.componentType === 'Earning' && c.calculationType === 'FixedAmount')
    revForm.value = {
      effectiveFrom: new Date().toISOString().slice(0, 10),
      changeReason: current ? 'AnnualReview' : 'Initial',
      taxCalculationMethod: current?.taxCalculationMethod ?? 'Gross',
      jkkRiskGroup: current?.jkkRiskGroup ?? 1,
      participatesBpjsKesehatan: current?.participatesBpjsKesehatan ?? true,
      participatesBpjsJht: current?.participatesBpjsJht ?? true,
      participatesBpjsJp: current?.participatesBpjsJp ?? true,
      notes: '',
      lines: earningDefs.map((d) => ({
        salaryComponentId: d.id,
        code: d.code,
        name: d.name,
        amount: current?.lines.find((l) => l.salaryComponentId === d.id)?.amount ?? 0,
      })),
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load salary history'), 'error')
  }
}

const saveRevision = async () => {
  if (!selectedEmp.value) return
  saving.value = true
  try {
    await api.post(`/hris/payroll/compensations/${selectedEmp.value.employeeId}`, {
      effectiveFrom: revForm.value.effectiveFrom,
      changeReason: revForm.value.changeReason,
      taxCalculationMethod: revForm.value.taxCalculationMethod,
      isNpwpRegistered: true,
      jkkRiskGroup: Number(revForm.value.jkkRiskGroup) || 1,
      participatesBpjsKesehatan: revForm.value.participatesBpjsKesehatan,
      participatesBpjsJht: revForm.value.participatesBpjsJht,
      participatesBpjsJp: revForm.value.participatesBpjsJp,
      currency: 'IDR',
      notes: revForm.value.notes.trim() || null,
      lines: revForm.value.lines.filter((l) => Number(l.amount) > 0).map((l) => ({
        salaryComponentId: l.salaryComponentId,
        amount: Number(l.amount),
      })),
    })
    snackbar.notify('Effective-dated compensation updated.')
    await openEmployee(selectedEmp.value)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save compensation'), 'error')
  } finally {
    saving.value = false
  }
}

const createRecurring = async () => {
  saving.value = true
  try {
    await api.post('/hris/payroll/recurring-adjustments', {
      employeeId: recForm.value.employeeId,
      salaryComponentId: recForm.value.salaryComponentId,
      amount: Number(recForm.value.amount) || 0,
      startYearMonth: recForm.value.startYearMonth,
      endYearMonth: recForm.value.endYearMonth || null,
      remainingInstallments: null,
      notes: recForm.value.notes.trim() || null,
    })
    snackbar.notify('Recurring adjustment created.')
    recDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to create recurring adjustment'), 'error')
  } finally {
    saving.value = false
  }
}

const removeRecurring = async (id: string) => {
  if (!confirm('Remove recurring adjustment?')) return
  try {
    await api.delete(`/hris/payroll/recurring-adjustments/${id}`)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to remove adjustment'), 'error')
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Compensation"
      subtitle="Effective-dated salary structures (SCD Type-2), tax calculation mode, BPJS participation, and recurring loan deductions."
    >
      <template #actions>
        <v-btn variant="outlined" color="secondary" size="small" prepend-icon="mdi-plus" @click="recDialog = true">
          Recurring Adjustment
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface">
      <div class="d-flex flex-wrap align-center justify-space-between ga-3 pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="structures">Employee Salaries ({{ summaries.length }})</v-tab>
          <v-tab value="recurring">Recurring Adjustments ({{ recurring.length }})</v-tab>
        </v-tabs>
        <v-text-field
          v-if="activeTab === 'structures'" v-model="search" placeholder="Search employee..." density="compact"
          prepend-inner-icon="mdi-magnify" hide-details style="max-width: 240px" @keyup.enter="fetchAll"
        />
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <template v-if="activeTab === 'structures'">
        <v-table v-if="summaries.length > 0">
          <thead>
            <tr>
              <th>Employee</th>
              <th>Tax &amp; PTKP</th>
              <th>JKK</th>
              <th class="text-end">Basic Salary</th>
              <th class="text-end">Fixed Allowances</th>
              <th class="text-end">Total Fixed Wage</th>
              <th class="text-end">History</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in summaries" :key="s.employeeId" style="cursor: pointer" @click="openEmployee(s)">
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ s.employeeName }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ s.employeeNumber }} · {{ s.orgUnitName || '—' }}</div>
              </td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">{{ s.taxCalculationMethod }} · {{ s.ptkpStatus || 'TK/0' }}</span>
              </td>
              <td class="eb-mono text-caption">G{{ s.jkkRiskGroup }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(s.basicSalary) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(s.fixedAllowances) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">{{ fmtMoney(s.totalFixedWage) }}</td>
              <td class="text-end"><v-btn icon size="small" variant="text"><v-icon size="17">mdi-history</v-icon></v-btn></td>
            </tr>
          </tbody>
        </v-table>
      </template>

      <template v-else>
        <v-table v-if="recurring.length > 0">
          <thead><tr><th>Employee</th><th>Component</th><th>Window</th><th class="text-end">Amount</th><th>Notes</th><th /></tr></thead>
          <tbody>
            <tr v-for="r in recurring" :key="r.id">
              <td class="text-caption">{{ r.employeeName }} ({{ r.employeeNumber }})</td>
              <td class="text-caption">{{ r.componentName }}</td>
              <td class="eb-mono text-caption">{{ r.startYearMonth }} → {{ r.endYearMonth || 'Ongoing' }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(r.amount) }}</td>
              <td class="text-caption text-medium-emphasis">{{ r.notes || '—' }}</td>
              <td class="text-end"><v-btn icon size="x-small" variant="text" color="error" @click="removeRecurring(r.id)"><v-icon size="16">mdi-delete-outline</v-icon></v-btn></td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState v-else-if="!loading" icon="mdi-repeat" title="No recurring adjustments" description="Add monthly loan installments or fixed project allowances." action-label="Add Adjustment" @action="recDialog = true" />
      </template>
    </v-card>

    <!-- Effective-Dated Revision Drawer -->
    <v-navigation-drawer v-model="drawerOpen" location="right" temporary width="520">
      <div v-if="selectedEmp" class="pa-5">
        <div class="d-flex justify-space-between align-start mb-4 pb-3 border-b">
          <div>
            <div class="text-subtitle-1 font-weight-semibold">{{ selectedEmp.employeeName }}</div>
            <div class="eb-mono text-caption text-medium-emphasis">{{ selectedEmp.employeeNumber }}</div>
          </div>
          <v-btn icon variant="text" size="x-small" @click="drawerOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>

        <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">New Effective-Dated Package</div>
        <v-form @submit.prevent="saveRevision" class="mb-5">
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="revForm.effectiveFrom" type="date" label="Effective From" required /></v-col>
            <v-col cols="6"><v-select v-model="revForm.changeReason" :items="['Initial', 'AnnualReview', 'Promotion', 'Adjustment']" label="Reason" /></v-col>
            <v-col cols="6"><v-select v-model="revForm.taxCalculationMethod" :items="['Gross', 'GrossUp', 'Net']" label="Tax Method" /></v-col>
            <v-col cols="6"><v-select v-model="revForm.jkkRiskGroup" :items="[1, 2, 3, 4, 5]" label="JKK Risk Group" /></v-col>
            <v-col v-for="line in revForm.lines" :key="line.salaryComponentId" cols="12">
              <v-text-field v-model.number="line.amount" type="number" :label="`${line.name} (${line.code})`" />
            </v-col>
          </v-row>
          <div class="d-flex ga-4 my-2">
            <v-switch v-model="revForm.participatesBpjsKesehatan" label="BPJS Kes" density="compact" color="primary" hide-details />
            <v-switch v-model="revForm.participatesBpjsJht" label="JHT" density="compact" color="primary" hide-details />
            <v-switch v-model="revForm.participatesBpjsJp" label="JP" density="compact" color="primary" hide-details />
          </div>
          <v-btn type="submit" color="primary" size="small" block :loading="saving" class="mt-2">Save Effective-Dated Revision</v-btn>
        </v-form>

        <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">Compensation History ({{ history.length }})</div>
        <div class="d-flex flex-column ga-2">
          <div v-for="h in history" :key="h.id" class="eb-surface pa-3 rounded">
            <div class="d-flex justify-space-between">
              <span class="eb-mono text-caption font-weight-semibold">{{ h.effectiveFrom }} → {{ h.effectiveTo || 'Present' }}</span>
              <span class="eb-status-badge eb-status-badge--sm">{{ h.changeReason }}</span>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">{{ h.taxCalculationMethod }} · JKK G{{ h.jkkRiskGroup }}</div>
            <div v-for="l in h.lines" :key="l.salaryComponentId" class="d-flex justify-space-between text-caption mt-1">
              <span>{{ l.componentName }}</span>
              <span class="eb-mono eb-tabular">{{ fmtMoney(l.amount) }}</span>
            </div>
          </div>
        </div>
      </div>
    </v-navigation-drawer>

    <!-- Recurring Adjustment Dialog -->
    <v-dialog v-model="recDialog" max-width="460" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">Add Recurring Adjustment</div>
        <v-form @submit.prevent="createRecurring">
          <v-select v-model="recForm.employeeId" :items="summaries" item-title="employeeName" item-value="employeeId" label="Employee" required class="mb-2" />
          <v-select v-model="recForm.salaryComponentId" :items="components" item-title="name" item-value="id" label="Component" required class="mb-2" />
          <v-text-field v-model.number="recForm.amount" type="number" label="Monthly Amount (IDR)" required class="mb-2" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="recForm.startYearMonth" label="Start (YYYY-MM)" required /></v-col>
            <v-col cols="6"><v-text-field v-model="recForm.endYearMonth" label="End (optional)" /></v-col>
          </v-row>
          <v-text-field v-model="recForm.notes" label="Notes" class="mt-2 mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="recDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
