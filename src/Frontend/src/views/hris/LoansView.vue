<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  EmployeeLoanDetail,
  EmployeeLoanItem,
  LoanPolicyItem,
  LoanSimulationResult,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const canRequest = computed(() => authStore.hasPermission('Hris.Loans.Request'))
const canDisburse = computed(() => authStore.hasPermission('Hris.Loans.Disburse'))
const canAct = computed(() => authStore.hasPermission('Workflow.Approvals.Act'))

const activeTab = ref<'requests' | 'policies'>('requests')
const loading = ref(false)
const acting = ref(false)

const policies = ref<LoanPolicyItem[]>([])
const loans = ref<EmployeeLoanItem[]>([])

const nextMonthYm = (() => {
  const d = new Date()
  d.setMonth(d.getMonth() + 1)
  return d.toISOString().slice(0, 7)
})()

// Simulate & Apply Dialog
const applyDialog = ref(false)
const simForm = ref({
  loanPolicyId: '',
  principalAmount: 3_000_000,
  tenorMonths: 3,
  startDeductionYearMonth: nextMonthYm,
  reason: '',
})
const simResult = ref<LoanSimulationResult | null>(null)

// Slide-Over Amortization & Lifecycle Drawer
const drawerOpen = ref(false)
const activeDetail = ref<EmployeeLoanDetail | null>(null)

const fmtMoney = (v: number) => `Rp ${Math.round(v || 0).toLocaleString('id-ID')}`
const statusDot = (s: string) => ({
  Active: '#15803D', PaidOff: '#0369A1', Approved: '#1E3A5F',
  PendingApproval: '#B45309', Rejected: '#DC2626', Void: '#64748B',
}[s] ?? '#71717A')

const kpis = computed(() => ({
  activeCount: loans.value.filter((l) => l.loanStatus === 'Active').length,
  outstanding: loans.value.filter((l) => l.loanStatus === 'Active').reduce((s, l) => s + l.remainingBalance, 0),
  monthlyDed: loans.value.filter((l) => l.loanStatus === 'Active').reduce((s, l) => s + l.monthlyInstallmentAmount, 0),
}))

const fetchAll = async () => {
  loading.value = true
  try {
    const [pRes, lRes] = await Promise.all([
      api.get<ApiResponse<LoanPolicyItem[]>>('/hris/loans/policies'),
      api.get<ApiResponse<EmployeeLoanItem[]>>('/hris/loans/requests'),
    ])
    policies.value = pRes.data.data
    loans.value = lRes.data.data
    if (!simForm.value.loanPolicyId && policies.value.length > 0) {
      simForm.value.loanPolicyId = policies.value[0].id
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load loans'), 'error')
  } finally {
    loading.value = false
  }
}

const runSimulate = async () => {
  if (!simForm.value.loanPolicyId) return
  acting.value = true
  try {
    const { data } = await api.post<ApiResponse<LoanSimulationResult>>('/hris/loans/simulate', {
      employeeId: null,
      loanPolicyId: simForm.value.loanPolicyId,
      principalAmount: Number(simForm.value.principalAmount) || 0,
      tenorMonths: Number(simForm.value.tenorMonths) || 1,
      startDeductionYearMonth: simForm.value.startDeductionYearMonth,
    })
    simResult.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Simulation failed'), 'error')
  } finally {
    acting.value = false
  }
}

const submitLoan = async () => {
  if (!simForm.value.reason.trim()) {
    snackbar.notify('Loan reason is required.', 'warning')
    return
  }
  acting.value = true
  try {
    await api.post('/hris/loans/requests', {
      employeeId: null,
      loanPolicyId: simForm.value.loanPolicyId,
      principalAmount: Number(simForm.value.principalAmount) || 0,
      tenorMonths: Number(simForm.value.tenorMonths) || 1,
      startDeductionYearMonth: simForm.value.startDeductionYearMonth,
      reason: simForm.value.reason.trim(),
      submitImmediately: true,
    })
    snackbar.notify('Loan request submitted.')
    applyDialog.value = false
    simForm.value.reason = ''
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to submit loan'), 'error')
  } finally {
    acting.value = false
  }
}

const openDetail = async (id: string) => {
  drawerOpen.value = true
  try {
    const { data } = await api.get<ApiResponse<EmployeeLoanDetail>>(`/hris/loans/requests/${id}`)
    activeDetail.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load loan detail'), 'error')
  }
}

const actOnLoan = async (decision: 'Approve' | 'Reject') => {
  if (!activeDetail.value) return
  acting.value = true
  try {
    await api.post(`/hris/loans/requests/${activeDetail.value.loan.id}/act`, { decision, comments: null })
    snackbar.notify(`Loan ${decision.toLowerCase()}d.`)
    await openDetail(activeDetail.value.loan.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Action failed'), 'error')
  } finally {
    acting.value = false
  }
}

const disburse = async () => {
  if (!activeDetail.value) return
  if (!confirm('Disburse loan and automatically register monthly payroll deductions?')) return
  acting.value = true
  try {
    await api.post(`/hris/loans/requests/${activeDetail.value.loan.id}/disburse`)
    snackbar.notify('Loan disbursed and linked to payroll.')
    await openDetail(activeDetail.value.loan.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Disburse failed'), 'error')
  } finally {
    acting.value = false
  }
}

const skipMonth = async () => {
  if (!activeDetail.value) return
  const reason = prompt('Reason for deferring next installment by 1 month:')
  if (!reason) return
  acting.value = true
  try {
    await api.post(`/hris/loans/requests/${activeDetail.value.loan.id}/skip-installment`, { reason })
    snackbar.notify('Installment deferred by 1 month.')
    await openDetail(activeDetail.value.loan.id)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Skip failed'), 'error')
  } finally {
    acting.value = false
  }
}

const earlySettle = async () => {
  if (!activeDetail.value) return
  const refNo = prompt('Enter early settlement bank reference:')
  if (!refNo) return
  acting.value = true
  try {
    await api.post(`/hris/loans/requests/${activeDetail.value.loan.id}/early-settle`, { settlementReference: refNo })
    snackbar.notify('Loan early settled and marked PaidOff.')
    await openDetail(activeDetail.value.loan.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Early settlement failed'), 'error')
  } finally {
    acting.value = false
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Loans & Kasbon"
      subtitle="DSR-compliant employee loans with amortization schedules, auto-payroll deductions, installment deferrals, and early settlement."
    >
      <template #actions>
        <v-btn v-if="canRequest" color="primary" size="small" prepend-icon="mdi-plus" @click="applyDialog = true; runSimulate()">
          Simulate &amp; Apply Loan
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface mb-4">
      <div class="d-flex flex-wrap">
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Active Loans</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">{{ kpis.activeCount }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Total Outstanding Balance</div>
          <div class="text-h6 font-weight-semibold eb-mono eb-tabular mt-1">{{ fmtMoney(kpis.outstanding) }}</div>
        </div>
        <div class="flex-grow-1 pa-4">
          <div class="text-caption text-medium-emphasis">Monthly Payroll Deduction</div>
          <div class="text-h6 font-weight-semibold eb-mono eb-tabular mt-1">{{ fmtMoney(kpis.monthlyDed) }}</div>
        </div>
      </div>
    </v-card>

    <v-card class="eb-surface">
      <div class="pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="requests">Loan Requests ({{ loans.length }})</v-tab>
          <v-tab value="policies">Policies ({{ policies.length }})</v-tab>
        </v-tabs>
      </div>
      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <template v-if="activeTab === 'requests'">
        <v-table v-if="loans.length > 0">
          <thead>
            <tr>
              <th>Document</th>
              <th>Employee</th>
              <th>Policy</th>
              <th class="text-end">Principal</th>
              <th class="text-end">Installment/mo</th>
              <th class="text-end">Remaining</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="l in loans" :key="l.id" style="cursor: pointer" @click="openDetail(l.id)">
              <td class="eb-mono text-caption">{{ l.documentNumber }}</td>
              <td class="py-3"><div class="text-body-2 font-weight-medium">{{ l.employeeName }}</div><div class="eb-mono text-caption text-medium-emphasis">{{ l.employeeNumber }}</div></td>
              <td class="text-caption">{{ l.policyName }} ({{ l.tenorMonths }}m)</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(l.principalAmount) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(l.monthlyInstallmentAmount) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">{{ fmtMoney(l.remainingBalance) }}</td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">
                  <span class="eb-status-dot" :style="{ backgroundColor: statusDot(l.loanStatus) }" />
                  <span>{{ l.loanStatus }}</span>
                </span>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState v-else-if="!loading" icon="mdi-bank-transfer" title="No loan requests" description="Simulate an emergency kasbon or installment loan with automated payroll deduction." action-label="Simulate & Apply Loan" @action="applyDialog = true; runSimulate()" />
      </template>

      <v-table v-else>
        <thead><tr><th>Policy</th><th>Interest</th><th class="text-end">Max Amount</th><th class="text-end">Max Tenor</th><th class="text-end">Max DSR</th><th>Allowed Types</th></tr></thead>
        <tbody>
          <tr v-for="p in policies" :key="p.id">
            <td class="py-3"><div class="text-body-2 font-weight-medium">{{ p.name }}</div><div class="eb-mono text-caption text-medium-emphasis">{{ p.code }}</div></td>
            <td class="text-caption">{{ p.interestType }} ({{ p.annualInterestRatePercent }}%)</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(p.maxLoanAmount) }}</td>
            <td class="text-end eb-tabular text-caption">{{ p.maxTenorMonths }}m</td>
            <td class="text-end eb-tabular text-caption">{{ p.maxDsrPercent }}%</td>
            <td class="text-caption">{{ p.allowedEmploymentTypes }}</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Slide-Over Amortization & Lifecycle Drawer -->
    <v-navigation-drawer v-model="drawerOpen" location="right" temporary width="600">
      <div v-if="activeDetail" class="pa-5">
        <div class="d-flex justify-space-between align-start mb-4 pb-3 border-b">
          <div>
            <div class="d-flex align-center ga-2">
              <span class="eb-mono text-subtitle-1 font-weight-semibold">{{ activeDetail.loan.documentNumber }}</span>
              <span class="eb-status-badge eb-status-badge--sm">
                <span class="eb-status-dot" :style="{ backgroundColor: statusDot(activeDetail.loan.loanStatus) }" />
                <span>{{ activeDetail.loan.loanStatus }}</span>
              </span>
            </div>
            <div class="text-caption text-medium-emphasis">{{ activeDetail.loan.employeeName }} · Remaining {{ fmtMoney(activeDetail.loan.remainingBalance) }}</div>
          </div>
          <v-btn icon variant="text" size="x-small" @click="drawerOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>

        <div class="d-flex flex-wrap ga-2 mb-4">
          <template v-if="canAct && activeDetail.loan.canCurrentUserApprove && activeDetail.loan.loanStatus === 'PendingApproval'">
            <v-btn color="primary" size="small" :loading="acting" @click="actOnLoan('Approve')">Approve</v-btn>
            <v-btn variant="outlined" color="error" size="small" :loading="acting" @click="actOnLoan('Reject')">Reject</v-btn>
          </template>
          <v-btn v-if="canDisburse && activeDetail.loan.loanStatus === 'Approved'" color="primary" size="small" prepend-icon="mdi-cash-fast" :loading="acting" @click="disburse">
            Disburse to Payroll
          </v-btn>
          <template v-if="canDisburse && activeDetail.loan.loanStatus === 'Active'">
            <v-btn variant="outlined" color="secondary" size="small" :loading="acting" @click="skipMonth">Skip Next Month</v-btn>
            <v-btn variant="outlined" color="primary" size="small" :loading="acting" @click="earlySettle">Early Settlement</v-btn>
          </template>
        </div>

        <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">Amortization Schedule</div>
        <v-table density="compact">
          <thead><tr><th>#</th><th>Due</th><th class="text-end">Principal</th><th class="text-end">Interest</th><th class="text-end">Total</th><th>Status</th></tr></thead>
          <tbody>
            <tr v-for="i in activeDetail.installments" :key="i.id">
              <td class="eb-mono text-caption">{{ i.installmentNumber }}</td>
              <td class="eb-mono text-caption">{{ i.dueYearMonth }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(i.principalComponent) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(i.interestComponent) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">{{ fmtMoney(i.totalAmount) }}</td>
              <td><span class="eb-status-badge eb-status-badge--sm">{{ i.status }}</span></td>
            </tr>
          </tbody>
        </v-table>
      </div>
    </v-navigation-drawer>

    <!-- Simulate & Apply Dialog -->
    <v-dialog v-model="applyDialog" max-width="640" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex justify-space-between align-center mb-4">
          <div class="text-subtitle-1 font-weight-semibold">Simulate &amp; Apply Loan</div>
          <v-btn icon variant="text" size="x-small" @click="applyDialog = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>
        <v-row dense>
          <v-col cols="12"><v-select v-model="simForm.loanPolicyId" :items="policies" item-title="name" item-value="id" label="Loan Policy" @update:model-value="runSimulate" /></v-col>
          <v-col cols="4"><v-text-field v-model.number="simForm.principalAmount" type="number" label="Principal (IDR)" @change="runSimulate" /></v-col>
          <v-col cols="4"><v-text-field v-model.number="simForm.tenorMonths" type="number" label="Tenor (Months)" @change="runSimulate" /></v-col>
          <v-col cols="4"><v-text-field v-model="simForm.startDeductionYearMonth" label="Start Deduction (YYYY-MM)" @change="runSimulate" /></v-col>
        </v-row>
        <div v-if="simResult" class="eb-surface pa-3 rounded my-3">
          <div class="d-flex justify-space-between text-caption">
            <span>Monthly Installment: <strong class="eb-mono">{{ fmtMoney(simResult.monthlyInstallmentAmount) }}</strong></span>
            <span class="eb-mono" :style="{ color: simResult.isEligible ? '#15803D' : '#DC2626' }">
              DSR {{ simResult.dsrPercent }}% / Max {{ simResult.maxDsrPercent }}%
            </span>
          </div>
          <div v-if="!simResult.isEligible" class="text-caption mt-1" style="color: #DC2626">{{ simResult.ineligibilityReason }}</div>
        </div>
        <v-textarea v-model="simForm.reason" label="Loan Purpose / Reason" rows="2" required class="mb-4" />
        <div class="d-flex justify-end ga-2">
          <v-btn variant="outlined" color="secondary" size="small" @click="applyDialog = false">Cancel</v-btn>
          <v-btn color="primary" size="small" :disabled="simResult !== null && !simResult.isEligible" :loading="acting" @click="submitLoan">Submit Request</v-btn>
        </div>
      </v-card>
    </v-dialog>
  </div>
</template>
