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
  BankExportTemplateItem,
  EmployeeListResult,
  PayrollEmployeePayslip,
  PayrollPeriodItem,
  PayrollRunDetail,
  PayrollRunItem,
  SalaryComponentItem,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const canProcess = computed(() => authStore.hasPermission('Hris.Payroll.ProcessRun'))
const canSubmit = computed(() => authStore.hasPermission('Hris.Payroll.SubmitRun'))
const canLock = computed(() => authStore.hasPermission('Hris.Payroll.LockRun'))
const canVoid = computed(() => authStore.hasPermission('Hris.Payroll.VoidRun'))
const canExport = computed(() => authStore.hasPermission('Hris.Payroll.ExportDisbursement'))
const canAct = computed(() => authStore.hasPermission('Workflow.Approvals.Act'))

const loading = ref(false)
const acting = ref(false)
const runs = ref<PayrollRunItem[]>([])
const periods = ref<PayrollPeriodItem[]>([])
const bankTemplates = ref<BankExportTemplateItem[]>([])
const components = ref<SalaryComponentItem[]>([])
const employees = ref<{ id: string; fullName: string; employeeNumber: string }[]>([])

// Create Run Dialog
const createOpen = ref(false)
const createForm = ref({
  payrollPeriodId: '',
  runType: 'Monthly',
  notes: '',
})

// Slide-Over Run Workspace Drawer
const drawerOpen = ref(false)
const drawerTab = ref<'payslips' | 'adhoc' | 'gl' | 'exports'>('payslips')
const activeDetail = ref<PayrollRunDetail | null>(null)
const selectedBankTemplate = ref('GENERIC_CSV')

// Ad-Hoc form inside drawer
const adHocForm = ref({ employeeId: '', salaryComponentId: '', amount: 0, notes: '' })

// Payslip Preview Dialog
const slipOpen = ref(false)
const activeSlip = ref<PayrollEmployeePayslip | null>(null)

// Approval decision dialog
const actDialog = ref(false)
const actDecision = ref<'Approve' | 'Reject'>('Approve')
const actComments = ref('')

const fmtMoney = (v: number) => `Rp ${Math.round(v || 0).toLocaleString('id-ID')}`

const statusDot = (s: string) => {
  switch (s) {
    case 'Locked': return '#15803D'
    case 'Approved': return '#0369A1'
    case 'PendingApproval': return '#B45309'
    case 'Calculated': return '#1E3A5F'
    case 'Void': return '#DC2626'
    default: return '#71717A'
  }
}

const totals = computed(() => {
  const latest = runs.value[0]
  return {
    count: runs.value.length,
    gross: latest?.totalGrossEarnings ?? 0,
    tax: latest?.totalPph21 ?? 0,
    net: latest?.totalNetPay ?? 0,
  }
})

const fetchAll = async () => {
  loading.value = true
  try {
    const [runRes, perRes, tplRes, compRes, empRes] = await Promise.all([
      api.get<ApiResponse<PayrollRunItem[]>>('/hris/payroll/runs'),
      api.get<ApiResponse<PayrollPeriodItem[]>>('/hris/payroll/periods'),
      api.get<ApiResponse<BankExportTemplateItem[]>>('/hris/payroll/bank-templates').catch(() => null),
      api.get<ApiResponse<SalaryComponentItem[]>>('/hris/payroll/components').catch(() => null),
      api.get<ApiResponse<EmployeeListResult>>('/hris/employees', { params: { page: 1, pageSize: 100 } }).catch(() => null),
    ])
    runs.value = runRes.data.data
    periods.value = perRes.data.data
    if (tplRes) bankTemplates.value = tplRes.data.data
    if (compRes) components.value = compRes.data.data.filter((c) => !c.isSystemComponent)
    if (empRes) {
      employees.value = empRes.data.data.pageData.items.map((e) => ({
        id: e.id, fullName: e.fullName, employeeNumber: e.employeeNumber,
      }))
    }
    if (!createForm.value.payrollPeriodId && periods.value.length > 0) {
      createForm.value.payrollPeriodId = periods.value[0].id
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load payroll runs'), 'error')
  } finally {
    loading.value = false
  }
}

const createRun = async () => {
  acting.value = true
  try {
    const { data } = await api.post<ApiResponse<PayrollRunItem>>('/hris/payroll/runs', {
      payrollPeriodId: createForm.value.payrollPeriodId,
      legalEntityId: null,
      runType: createForm.value.runType,
      notes: createForm.value.notes.trim() || null,
    })
    snackbar.notify(`Created ${data.data.documentNumber}`)
    createOpen.value = false
    createForm.value.notes = ''
    await fetchAll()
    await openRun(data.data.id)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to create payroll run'), 'error')
  } finally {
    acting.value = false
  }
}

const openRun = async (id: string) => {
  drawerOpen.value = true
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PayrollRunDetail>>(`/hris/payroll/runs/${id}`)
    activeDetail.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load payroll run detail'), 'error')
  } finally {
    loading.value = false
  }
}

const calculate = async () => {
  if (!activeDetail.value) return
  acting.value = true
  try {
    const { data } = await api.post<ApiResponse<PayrollRunDetail>>(`/hris/payroll/runs/${activeDetail.value.run.id}/calculate`)
    activeDetail.value = data.data
    snackbar.notify(data.message || 'Payroll calculated.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to calculate payroll'), 'error')
  } finally {
    acting.value = false
  }
}

const addAdHoc = async () => {
  if (!activeDetail.value || !adHocForm.value.employeeId || !adHocForm.value.salaryComponentId) return
  acting.value = true
  try {
    await api.post(`/hris/payroll/runs/${activeDetail.value.run.id}/ad-hoc`, {
      employeeId: adHocForm.value.employeeId,
      salaryComponentId: adHocForm.value.salaryComponentId,
      amount: Number(adHocForm.value.amount) || 0,
      notes: adHocForm.value.notes.trim() || null,
    })
    adHocForm.value.amount = 0
    adHocForm.value.notes = ''
    snackbar.notify('Ad-hoc adjustment added. Click Calculate to apply.')
    await openRun(activeDetail.value.run.id)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to add ad-hoc input'), 'error')
  } finally {
    acting.value = false
  }
}

const removeAdHoc = async (inputId: string) => {
  if (!activeDetail.value) return
  try {
    await api.delete(`/hris/payroll/runs/ad-hoc/${inputId}`)
    await openRun(activeDetail.value.run.id)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to remove ad-hoc input'), 'error')
  }
}

const submitRun = async () => {
  if (!activeDetail.value) return
  acting.value = true
  try {
    await api.post(`/hris/payroll/runs/${activeDetail.value.run.id}/submit`)
    snackbar.notify('Submitted for approval.')
    await openRun(activeDetail.value.run.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to submit payroll run'), 'error')
  } finally {
    acting.value = false
  }
}

const openDecision = (d: 'Approve' | 'Reject') => {
  actDecision.value = d
  actComments.value = ''
  actDialog.value = true
}

const submitDecision = async () => {
  if (!activeDetail.value) return
  acting.value = true
  try {
    await api.post(`/hris/payroll/runs/${activeDetail.value.run.id}/act`, {
      decision: actDecision.value,
      comments: actComments.value.trim() || null,
    })
    snackbar.notify(`Payroll run ${actDecision.value.toLowerCase()}d.`)
    actDialog.value = false
    await openRun(activeDetail.value.run.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to record approval decision'), 'error')
  } finally {
    acting.value = false
  }
}

const lockRun = async () => {
  if (!activeDetail.value) return
  if (!confirm(`Lock & mark ${activeDetail.value.run.documentNumber} as Paid? This creates immutable payslip snapshots and marks attendance deltas applied.`)) return
  acting.value = true
  try {
    await api.post(`/hris/payroll/runs/${activeDetail.value.run.id}/lock`)
    snackbar.notify('Payroll run locked and marked Paid.')
    await openRun(activeDetail.value.run.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to lock payroll run'), 'error')
  } finally {
    acting.value = false
  }
}

const voidRun = async () => {
  if (!activeDetail.value) return
  const reason = prompt(`Void ${activeDetail.value.run.documentNumber}? Enter reason:`)
  if (!reason) return
  acting.value = true
  try {
    await api.post(`/hris/payroll/runs/${activeDetail.value.run.id}/void`, { reason })
    snackbar.notify('Payroll run voided and deltas released.')
    await openRun(activeDetail.value.run.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to void payroll run'), 'error')
  } finally {
    acting.value = false
  }
}

const openPayslip = (slip: PayrollEmployeePayslip) => {
  activeSlip.value = slip
  slipOpen.value = true
}

const downloadBlob = async (url: string, fallbackName: string) => {
  try {
    const resp = await api.get(url, { responseType: 'blob' })
    const blobUrl = URL.createObjectURL(resp.data)
    const a = document.createElement('a')
    a.href = blobUrl
    a.download = fallbackName
    a.click()
    URL.revokeObjectURL(blobUrl)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Export failed'), 'error')
  }
}

const openPrintableHtml = async (runId: string, itemId: string) => {
  try {
    const resp = await api.get(`/hris/payroll/runs/${runId}/items/${itemId}/payslip-html`, { responseType: 'text' })
    const win = window.open('', '_blank')
    if (win) {
      win.document.write(resp.data)
      win.document.close()
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to open printable payslip'), 'error')
  }
}

const parsedTrace = (json?: string | null) => {
  if (!json) return ''
  try {
    return JSON.parse(json).TraceSummary || ''
  } catch {
    return ''
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Payroll Runs"
      subtitle="Calculate monthly salaries, THR, and PKWT compensation with PPh 21 TER/Pasal 17, BPJS, GL journal, and bank exports."
    >
      <template #actions>
        <v-btn v-if="canProcess" color="primary" size="small" prepend-icon="mdi-plus" @click="createOpen = true">
          New Payroll Run
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface mb-4">
      <div class="d-flex flex-wrap">
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Total Runs</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">{{ totals.count }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Latest Gross Earnings</div>
          <div class="text-h6 font-weight-semibold eb-mono eb-tabular mt-1">{{ fmtMoney(totals.gross) }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Latest PPh 21</div>
          <div class="text-h6 font-weight-semibold eb-mono eb-tabular mt-1">{{ fmtMoney(totals.tax) }}</div>
        </div>
        <div class="flex-grow-1 pa-4">
          <div class="text-caption text-medium-emphasis">Latest Net Pay</div>
          <div class="text-h6 font-weight-semibold eb-mono eb-tabular mt-1" style="color: rgb(var(--v-theme-primary))">{{ fmtMoney(totals.net) }}</div>
        </div>
      </div>
    </v-card>

    <v-card class="eb-surface">
      <v-progress-linear v-if="loading && !drawerOpen" indeterminate color="primary" height="2" />
      <v-table v-if="runs.length > 0">
        <thead>
          <tr>
            <th>Run</th>
            <th>Period &amp; Type</th>
            <th class="text-end">Employees</th>
            <th class="text-end">Gross</th>
            <th class="text-end">PPh 21</th>
            <th class="text-end">Net Pay</th>
            <th>Status</th>
            <th class="text-end">Open</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in runs" :key="r.id" style="cursor: pointer" @click="openRun(r.id)">
            <td class="py-3">
              <div class="eb-mono text-body-2 font-weight-medium">{{ r.documentNumber }}</div>
              <div class="text-caption text-medium-emphasis">{{ r.legalEntityName || 'All Legal Entities' }}</div>
            </td>
            <td>
              <div class="text-body-2">{{ r.periodName }}</div>
              <div class="eb-mono text-caption text-medium-emphasis">{{ r.runType }} · Pay {{ r.payDate }}</div>
            </td>
            <td class="text-end eb-tabular text-caption">{{ r.employeeCount }}</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(r.totalGrossEarnings) }}</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(r.totalPph21) }}</td>
            <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">{{ fmtMoney(r.totalNetPay) }}</td>
            <td>
              <span class="eb-status-badge eb-status-badge--sm">
                <span class="eb-status-dot" :style="{ backgroundColor: statusDot(r.runStatus) }" />
                <span>{{ r.runStatus }}</span>
              </span>
            </td>
            <td class="text-end">
              <v-btn icon size="small" variant="text"><v-icon size="17">mdi-chevron-right</v-icon></v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>
      <EmptyState
        v-else-if="!loading"
        icon="mdi-cash-multiple"
        title="No payroll runs yet"
        description="Create a monthly, THR, or PKWT compensation run to calculate payslips, taxes, and GL journals."
        action-label="New Payroll Run"
        @action="createOpen = true"
      />
    </v-card>

    <!-- Slide-Over Payroll Run Workspace -->
    <v-navigation-drawer v-model="drawerOpen" location="right" temporary width="820">
      <div v-if="activeDetail" class="pa-5">
        <div class="d-flex flex-wrap align-start justify-space-between ga-3 mb-4 pb-3 border-b">
          <div>
            <div class="d-flex align-center ga-2">
              <span class="eb-mono text-subtitle-1 font-weight-semibold">{{ activeDetail.run.documentNumber }}</span>
              <span class="eb-status-badge eb-status-badge--sm">
                <span class="eb-status-dot" :style="{ backgroundColor: statusDot(activeDetail.run.runStatus) }" />
                <span>{{ activeDetail.run.runStatus }}</span>
              </span>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">
              {{ activeDetail.run.periodName }} · {{ activeDetail.run.runType }} · Pay Date {{ activeDetail.run.payDate }}
            </div>
          </div>

          <div class="d-flex flex-wrap ga-2">
            <v-btn
              v-if="canProcess && !['Locked', 'Void'].includes(activeDetail.run.runStatus)"
              size="small" variant="outlined" color="secondary" prepend-icon="mdi-calculator" :loading="acting" @click="calculate"
            >
              Calculate
            </v-btn>
            <v-btn
              v-if="canSubmit && activeDetail.run.runStatus === 'Calculated'"
              size="small" color="primary" :loading="acting" @click="submitRun"
            >
              Submit Approval
            </v-btn>
            <template v-if="canAct && activeDetail.run.canCurrentUserApprove && activeDetail.run.runStatus === 'PendingApproval'">
              <v-btn size="small" color="primary" @click="openDecision('Approve')">Approve</v-btn>
              <v-btn size="small" variant="outlined" color="error" @click="openDecision('Reject')">Reject</v-btn>
            </template>
            <v-btn
              v-if="canLock && activeDetail.run.runStatus === 'Approved'"
              size="small" color="primary" prepend-icon="mdi-lock-outline" :loading="acting" @click="lockRun"
            >
              Lock &amp; Pay
            </v-btn>
            <v-btn
              v-if="canVoid && activeDetail.run.runStatus !== 'Void'"
              size="small" variant="text" color="error" @click="voidRun"
            >
              Void
            </v-btn>
            <v-btn icon variant="text" size="x-small" @click="drawerOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
          </div>
        </div>

        <v-tabs v-model="drawerTab" density="compact" color="primary" class="mb-3">
          <v-tab value="payslips">Employee Payslips ({{ activeDetail.items.length }})</v-tab>
          <v-tab value="adhoc">Ad-Hoc Inputs ({{ activeDetail.adHocInputs.length }})</v-tab>
          <v-tab value="gl">GL Journal</v-tab>
          <v-tab value="exports">Bank &amp; Tax Exports</v-tab>
        </v-tabs>

        <!-- Pre-Flight Diagnostics & Variance Strip -->
        <div class="d-flex flex-wrap ga-2 mb-4">
          <span
            v-if="(activeDetail.unlockedAttendanceCount ?? 0) > 0 && activeDetail.run.runStatus !== 'Locked'"
            class="eb-status-badge eb-status-badge--sm"
            style="color: #B45309"
          >
            <span class="eb-status-dot" style="background-color: #B45309" />
            <span>{{ activeDetail.unlockedAttendanceCount }} unlocked attendance day(s) in cut-off</span>
          </span>
          <span v-if="(activeDetail.unappliedRetroDeltaCount ?? 0) > 0" class="eb-status-badge eb-status-badge--sm">
            <span class="eb-status-dot" style="background-color: #0369A1" />
            <span>{{ activeDetail.unappliedRetroDeltaCount }} pending retro delta(s)</span>
          </span>
          <span
            v-if="activeDetail.previousRunNetPay != null && activeDetail.netPayVariancePercent != null"
            class="eb-status-badge eb-status-badge--sm eb-tabular"
          >
            <span>Variance vs prev run: {{ activeDetail.netPayVariancePercent >= 0 ? '+' : '' }}{{ activeDetail.netPayVariancePercent }}%</span>
          </span>
        </div>

        <!-- Payslips Tab -->
        <template v-if="drawerTab === 'payslips'">
          <v-table v-if="activeDetail.items.length > 0" density="compact">
            <thead>
              <tr>
                <th>Employee</th>
                <th>Tax</th>
                <th class="text-end">Gross</th>
                <th class="text-end">BPJS Emp</th>
                <th class="text-end">PPh 21</th>
                <th class="text-end">Net Pay</th>
                <th class="text-end">Slip</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="item in activeDetail.items" :key="item.id">
                <td class="py-2">
                  <div class="text-body-2 font-weight-medium">{{ item.employeeName }}</div>
                  <div class="eb-mono text-caption text-medium-emphasis">{{ item.employeeNumber }} · {{ item.ptkpStatus }}</div>
                </td>
                <td class="eb-mono text-caption">{{ item.terCategory }} ({{ item.taxCalculationMethod }})</td>
                <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(item.grossEarnings) }}</td>
                <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(item.bpjsKesEmployee + item.bpjsJhtEmployee + item.bpjsJpEmployee) }}</td>
                <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(item.pph21Amount) }}</td>
                <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">{{ fmtMoney(item.netPay) }}</td>
                <td class="text-end text-no-wrap">
                  <v-btn icon size="x-small" variant="text" title="View breakdown" @click="openPayslip(item)"><v-icon size="16">mdi-eye-outline</v-icon></v-btn>
                  <v-btn icon size="x-small" variant="text" title="Print / PDF" @click="openPrintableHtml(activeDetail.run.id, item.id)"><v-icon size="16">mdi-printer-outline</v-icon></v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
          <EmptyState v-else icon="mdi-calculator-outline" title="Not calculated yet" description="Click Calculate above to generate employee payslips and balanced GL entries." />
        </template>

        <!-- Ad-Hoc Adjustments Tab -->
        <template v-else-if="drawerTab === 'adhoc'">
          <div v-if="canProcess && !['Locked', 'Void'].includes(activeDetail.run.runStatus)" class="eb-surface pa-4 rounded mb-4">
            <div class="text-caption font-weight-semibold mb-2">Add One-Off Earning or Deduction</div>
            <v-row dense>
              <v-col cols="12" sm="4"><v-select v-model="adHocForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" density="compact" hide-details /></v-col>
              <v-col cols="12" sm="4"><v-select v-model="adHocForm.salaryComponentId" :items="components" item-title="name" item-value="id" label="Component" density="compact" hide-details /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model.number="adHocForm.amount" type="number" label="Amount (IDR)" density="compact" hide-details /></v-col>
              <v-col cols="12" sm="9"><v-text-field v-model="adHocForm.notes" label="Notes" density="compact" hide-details class="mt-2" /></v-col>
              <v-col cols="12" sm="3" class="d-flex align-end"><v-btn color="primary" size="small" block class="mt-2" :loading="acting" @click="addAdHoc">Add Input</v-btn></v-col>
            </v-row>
          </div>
          <v-table v-if="activeDetail.adHocInputs.length > 0" density="compact">
            <thead><tr><th>Employee</th><th>Component</th><th class="text-end">Amount</th><th>Notes</th><th /></tr></thead>
            <tbody>
              <tr v-for="a in activeDetail.adHocInputs" :key="a.id">
                <td class="text-caption">{{ a.employeeName }}</td>
                <td class="text-caption">{{ a.componentName }}</td>
                <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(a.amount) }}</td>
                <td class="text-caption text-medium-emphasis">{{ a.notes || '—' }}</td>
                <td class="text-end"><v-btn icon size="x-small" variant="text" color="error" @click="removeAdHoc(a.id)"><v-icon size="15">mdi-delete-outline</v-icon></v-btn></td>
              </tr>
            </tbody>
          </v-table>
        </template>

        <!-- GL Journal Tab -->
        <template v-else-if="drawerTab === 'gl'">
          <div class="d-flex align-center justify-space-between mb-3">
            <span class="eb-status-badge eb-status-badge--sm">
              <span class="eb-status-dot" :style="{ backgroundColor: activeDetail.isGlBalanced ? '#15803D' : '#DC2626' }" />
              <span>{{ activeDetail.isGlBalanced ? 'Journal Balanced' : 'Out of Balance' }}</span>
            </span>
            <v-btn
              v-if="canExport"
              size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-download"
              @click="downloadBlob(`/hris/payroll/runs/${activeDetail.run.id}/export/gl-csv`, `GL_${activeDetail.run.documentNumber}.csv`)"
            >
              Export GL CSV
            </v-btn>
          </div>
          <v-table v-if="activeDetail.glLines.length > 0" density="compact">
            <thead><tr><th>Cost Center</th><th>Account</th><th>Type</th><th class="text-end">Amount</th></tr></thead>
            <tbody>
              <tr v-for="g in activeDetail.glLines" :key="g.id">
                <td class="eb-mono text-caption">{{ g.costCenterCode || 'GENERAL' }}</td>
                <td class="text-caption"><span class="eb-mono">{{ g.accountCode }}</span> · {{ g.accountName }}</td>
                <td class="text-caption">{{ g.entryType }}</td>
                <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(g.amount) }}</td>
              </tr>
              <tr class="font-weight-semibold">
                <td colspan="2">Total</td>
                <td class="text-caption">DR / CR</td>
                <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(activeDetail.glTotalDebit) }} / {{ fmtMoney(activeDetail.glTotalCredit) }}</td>
              </tr>
            </tbody>
          </v-table>
        </template>

        <!-- Exports Tab -->
        <template v-else>
          <div class="eb-surface pa-4 rounded mb-3">
            <div class="text-body-2 font-weight-semibold mb-1">Bank Mass-Transfer Disbursement</div>
            <div class="text-caption text-medium-emphasis mb-3">Export net salary transfers formatted for corporate internet banking upload.</div>
            <div class="d-flex ga-2 align-center">
              <v-select v-model="selectedBankTemplate" :items="bankTemplates" item-title="bankName" item-value="code" density="compact" hide-details style="max-width: 280px" />
              <v-btn
                color="primary" size="small" prepend-icon="mdi-download" :disabled="!canExport"
                @click="downloadBlob(`/hris/payroll/runs/${activeDetail.run.id}/export/bank-csv?templateCode=${selectedBankTemplate}`, `Bank_${activeDetail.run.documentNumber}.csv`)"
              >
                Download Bank CSV
              </v-btn>
            </div>
          </div>
          <div class="eb-surface pa-4 rounded">
            <div class="text-body-2 font-weight-semibold mb-1">PPh 21 Coretax / e-Bupot Export</div>
            <div class="text-caption text-medium-emphasis mb-3">Export monthly withholding tax records (NPWP, PTKP, TER category, gross, and PPh 21).</div>
            <v-btn
              variant="outlined" color="secondary" size="small" prepend-icon="mdi-file-delimited-outline" :disabled="!canExport"
              @click="downloadBlob(`/hris/payroll/runs/${activeDetail.run.id}/export/coretax-csv`, `Coretax_${activeDetail.run.documentNumber}.csv`)"
            >
              Download Coretax CSV
            </v-btn>
          </div>
        </template>
      </div>
    </v-navigation-drawer>

    <!-- Payslip Detail Dialog -->
    <v-dialog v-model="slipOpen" max-width="640">
      <v-card v-if="activeSlip" class="eb-surface pa-6">
        <div class="d-flex justify-space-between align-start mb-4">
          <div>
            <div class="text-subtitle-1 font-weight-semibold">{{ activeSlip.employeeName }}</div>
            <div class="eb-mono text-caption text-medium-emphasis">
              {{ activeSlip.employeeNumber }} · {{ activeSlip.ptkpStatus }} · {{ activeSlip.taxCalculationMethod }} ({{ activeSlip.terCategory }})
            </div>
          </div>
          <v-btn icon variant="text" size="x-small" @click="slipOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>
        <div class="text-caption eb-mono text-medium-emphasis mb-3">{{ parsedTrace(activeSlip.calculationTraceJson) }}</div>
        <v-table density="compact">
          <thead><tr><th>Component</th><th>Type</th><th class="text-end">Amount</th></tr></thead>
          <tbody>
            <tr v-for="l in activeSlip.lines" :key="l.id">
              <td class="text-caption">{{ l.componentName }} <span v-if="l.formulaNote" class="text-medium-emphasis">({{ l.formulaNote }})</span></td>
              <td class="text-caption text-medium-emphasis">{{ l.componentType }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(l.amount) }}</td>
            </tr>
          </tbody>
        </v-table>
        <div class="d-flex justify-space-between align-center mt-4 pt-3 border-t">
          <span class="font-weight-semibold">Take Home Pay</span>
          <span class="eb-mono text-h6 font-weight-semibold" style="color: rgb(var(--v-theme-primary))">{{ fmtMoney(activeSlip.netPay) }}</span>
        </div>
      </v-card>
    </v-dialog>

    <!-- Create Run Dialog -->
    <v-dialog v-model="createOpen" max-width="460" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">Create Payroll Run</div>
        <v-form @submit.prevent="createRun">
          <v-select v-model="createForm.payrollPeriodId" :items="periods" item-title="name" item-value="id" label="Payroll Period" required class="mb-2" />
          <v-select v-model="createForm.runType" :items="['Monthly', 'THR', 'SeverancePkwt', 'OffCycle']" label="Run Type" class="mb-2" />
          <v-textarea v-model="createForm.notes" label="Notes (optional)" rows="2" class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="createOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="acting">Create Run</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Approval Decision Dialog -->
    <v-dialog v-model="actDialog" max-width="420" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-3">{{ actDecision }} Payroll Run</div>
        <v-textarea v-model="actComments" label="Comments (optional)" rows="2" class="mb-4" />
        <div class="d-flex justify-end ga-2">
          <v-btn variant="outlined" color="secondary" size="small" @click="actDialog = false">Cancel</v-btn>
          <v-btn :color="actDecision === 'Approve' ? 'primary' : 'error'" size="small" :loading="acting" @click="submitDecision">Confirm {{ actDecision }}</v-btn>
        </div>
      </v-card>
    </v-dialog>
  </div>
</template>
