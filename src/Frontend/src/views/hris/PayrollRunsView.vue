<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus } from '@/types/api'
import type { OrganizationOverview } from '@/types/hris'
import type {
  PayrollPeriod,
  PayrollRunDetail,
  PayrollRunListResult,
  PayrollRunSummary,
  PayrollSetup,
  PayrollSlip,
} from '@/types/hrisPayroll'

const router = useRouter()
const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const runs = ref<PayrollRunSummary[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const statusFilter = ref<ApprovalStatus | null>(null)
const companyFilter = ref<string | null>(null)
const counts = ref({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 })
const menuRequiresApproval = ref(true)
const menuApprovalStepsCount = ref(2)

const org = ref<OrganizationOverview | null>(null)
const allPeriods = ref<PayrollPeriod[]>([])

// Generate modal
const generateDialog = ref(false)
const genForm = ref({
  companyId: '',
  payrollPeriodId: '',
  notes: '',
})

const filteredPeriods = computed(() =>
  allPeriods.value.filter((p) => !genForm.value.companyId || p.companyId === genForm.value.companyId),
)

// Detail / Payslip Breakdown modal
const detailDialog = ref(false)
const detailLoading = ref(false)
const activeRunDetail = ref<PayrollRunDetail | null>(null)
const selectedSlip = ref<PayrollSlip | null>(null)

const detailOrder: Record<string, number> = {
  Earning: 1,
  Reimbursement: 2,
  Deduction: 3,
  Tax: 4,
  EmployerContribution: 5,
}
const sortedSelectedDetails = computed(() =>
  [...(selectedSlip.value?.details ?? [])].sort(
    (a, b) => (detailOrder[a.componentType] ?? 99) - (detailOrder[b.componentType] ?? 99),
  ),
)

// Workflow Action modal
const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<PayrollRunSummary | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)

// Timeline dialog
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const formatIdr = (val: number) =>
  new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val || 0)

const headers = [
  { title: 'Batch & Period', key: 'documentNumber', sortable: false },
  { title: 'Employees & Gross', key: 'totalGrossSalary', sortable: false },
  { title: 'PPh 21 TER & BPJS', key: 'totalPph21Tax', sortable: false },
  { title: 'Net Take-Home Pay', key: 'totalNetTakeHomePay', sortable: false },
  { title: 'Status', key: 'approvalStatus', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchRuns = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PayrollRunListResult>>('/hris/payroll-runs', {
      params: {
        companyId: companyFilter.value || undefined,
        status: statusFilter.value || undefined,
        page: page.value,
        pageSize: pageSize.value,
      },
    })
    runs.value = data.data.pageData.items
    totalCount.value = data.data.pageData.totalCount
    counts.value = data.data.counts
    menuRequiresApproval.value = data.data.menuRequiresApproval
    menuApprovalStepsCount.value = data.data.menuApprovalStepsCount
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load payroll runs', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, setupRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<PayrollSetup>>('/hris/payroll-setup'),
    ])
    org.value = orgRes.data.data
    allPeriods.value = setupRes.data.data.periods
    if (org.value.companies.length) {
      genForm.value.companyId = org.value.companies[0].id
      const firstPeriod = allPeriods.value.find((p) => p.companyId === genForm.value.companyId)
      if (firstPeriod) genForm.value.payrollPeriodId = firstPeriod.id
    }
  } catch {
    // ignore
  }
}

const openGenerate = () => {
  if (!genForm.value.companyId && org.value?.companies.length) {
    genForm.value.companyId = org.value.companies[0].id
  }
  const match = filteredPeriods.value[0]
  genForm.value.payrollPeriodId = match?.id ?? ''
  genForm.value.notes = ''
  generateDialog.value = true
}

watch(
  () => genForm.value.companyId,
  () => {
    const match = filteredPeriods.value[0]
    genForm.value.payrollPeriodId = match?.id ?? ''
  },
)

const generateRun = async (submitImmediately: boolean) => {
  if (!genForm.value.companyId || !genForm.value.payrollPeriodId) {
    snackbar.notify('Please select a Company and Payroll Period.', 'warning')
    return
  }
  saving.value = true
  try {
    const { data } = await api.post<ApiResponse<PayrollRunDetail>>('/hris/payroll-runs/generate', {
      companyId: genForm.value.companyId,
      payrollPeriodId: genForm.value.payrollPeriodId,
      notes: genForm.value.notes.trim() || null,
      submitImmediately,
    })
    snackbar.notify(data.message || 'Payroll batch generated.')
    generateDialog.value = false
    await fetchRuns()
    activeRunDetail.value = data.data
    selectedSlip.value = data.data.slips[0] ?? null
    detailDialog.value = true
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to generate payroll run', 'error')
  } finally {
    saving.value = false
  }
}

const openDetail = async (run: PayrollRunSummary) => {
  detailDialog.value = true
  detailLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<PayrollRunDetail>>(`/hris/payroll-runs/${run.id}`)
    activeRunDetail.value = data.data
    selectedSlip.value = data.data.slips[0] ?? null
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load payroll slips', 'error')
    detailDialog.value = false
  } finally {
    detailLoading.value = false
  }
}

const openAction = (item: PayrollRunSummary, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = item
  actionType.value = type
  actionRemarks.value = ''
  actionDialog.value = true
}

const confirmAction = async () => {
  if (!actionTarget.value) return
  if ((actionType.value === 'reject' || actionType.value === 'void') && !actionRemarks.value.trim()) {
    snackbar.notify('Reason is required.', 'warning')
    return
  }
  actionLoading.value = true
  try {
    const { data } = await api.post(`/hris/payroll-runs/${actionTarget.value.id}/${actionType.value}`, {
      remarks: actionRemarks.value.trim() || null,
    })
    snackbar.notify(data.message || 'Payroll run status updated.')
    actionDialog.value = false
    await fetchRuns()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const deleteDraft = async (item: PayrollRunSummary) => {
  try {
    await api.delete(`/hris/payroll-runs/${item.id}`)
    snackbar.notify('Draft payroll run deleted.')
    await fetchRuns()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to delete draft', 'error')
  }
}

const exportBankCsv = async (runId: string, docNo: string) => {
  try {
    const res = await api.get(`/hris/payroll-runs/${runId}/export-bank-csv`, { responseType: 'blob' })
    const blob = new Blob([res.data], { type: 'text/csv;charset=utf-8;' })
    const url = window.URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.setAttribute('download', `BankTransfer_${docNo}.csv`)
    document.body.appendChild(link)
    link.click()
    document.body.removeChild(link)
    window.URL.revokeObjectURL(url)
    snackbar.notify(`Exported BankTransfer_${docNo}.csv`, 'success')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to export Bank CSV', 'error')
  }
}

const printPayslipPdf = () => {
  if (!activeRunDetail.value || !selectedSlip.value) return
  const run = activeRunDetail.value.summary
  const slip = selectedSlip.value
  const lines = sortedSelectedDetails.value

  const rowsHtml = lines
    .map(
      (l) => `
      <tr>
        <td>${l.componentName}</td>
        <td>${l.componentType}</td>
        <td style="color:#666;font-size:11px">${l.calculationNote || '-'}</td>
        <td style="text-align:right;font-weight:600;color:${l.componentType === 'Deduction' || l.componentType === 'Tax' ? '#c62828' : l.componentType === 'EmployerContribution' ? '#1565c0' : '#2e7d32'}">
          ${l.componentType === 'Deduction' || l.componentType === 'Tax' ? '-' : ''}${formatIdr(l.amount)}
        </td>
      </tr>`,
    )
    .join('')

  const html = `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8" />
  <title>Slip Gaji - ${slip.payslipNo}</title>
  <style>
    body { font-family: 'Segoe UI', Arial, sans-serif; color: #222; margin: 28px; }
    .header { display: flex; justify-content: space-between; border-bottom: 2px solid #5e35b1; padding-bottom: 12px; margin-bottom: 18px; }
    .title { font-size: 20px; font-weight: 700; color: #5e35b1; }
    .meta { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin-bottom: 18px; font-size: 13px; background: #f8f7fc; padding: 12px; border-radius: 6px; }
    table { width: 100%; border-collapse: collapse; font-size: 13px; margin-bottom: 18px; }
    th, td { border-bottom: 1px solid #e0e0e0; padding: 8px 10px; text-align: left; }
    th { background: #f1eefb; font-weight: 700; }
    .thp-box { display: flex; justify-content: space-between; align-items: center; background: #ede7f6; border: 1px solid #b39ddb; padding: 14px 18px; border-radius: 8px; font-size: 16px; font-weight: 700; color: #4527a0; }
    .sig { display: flex; justify-content: space-between; margin-top: 42px; font-size: 12px; text-align: center; }
    .sig div { width: 200px; border-top: 1px solid #555; padding-top: 6px; }
  </style>
</head>
<body>
  <div class="header">
    <div>
      <div class="title">${run.companyName}</div>
      <div style="font-size:12px;color:#555">SLIP GAJI KARYAWAN (CONFIDENTIAL PAYSLIP)</div>
    </div>
    <div style="text-align:right;font-size:12px">
      <div><strong>No. Slip:</strong> ${slip.payslipNo}</div>
      <div><strong>Periode:</strong> ${run.periodName}</div>
      <div><strong>Tanggal Bayar:</strong> ${run.payDate.slice(0, 10)}</div>
    </div>
  </div>
  <div class="meta">
    <div><strong>Nama Karyawan:</strong> ${slip.employeeName}</div>
    <div><strong>NIK Karyawan:</strong> ${slip.employeeNo}</div>
    <div><strong>Status PTKP / TER:</strong> ${slip.taxStatus} • TER Cat ${slip.terCategory} (${slip.terRatePercent}%)</div>
    <div><strong>Bruto Pajak (PPh 21):</strong> ${formatIdr(slip.taxableGross)}</div>
    <div><strong>Bank Transfer:</strong> ${slip.bankName || '-'} ${slip.bankAccountNo || ''}</div>
    <div><strong>Batch Payroll:</strong> ${run.documentNumber} (${run.approvalStatus})</div>
  </div>
  <table>
    <thead><tr><th>Komponen</th><th>Kategori</th><th>Formula / Catatan</th><th style="text-align:right">Nominal (IDR)</th></tr></thead>
    <tbody>${rowsHtml}</tbody>
    <tfoot>
      <tr><td colspan="3" style="text-align:right;font-weight:700">Total Penghasilan (incl. Reimbursements)</td><td style="text-align:right;font-weight:700;color:#2e7d32">${formatIdr(slip.totalEarnings)}</td></tr>
      <tr><td colspan="3" style="text-align:right;font-weight:700">Total Potongan (BPJS Emp + PPh 21 TER + Pinjaman)</td><td style="text-align:right;font-weight:700;color:#c62828">-${formatIdr(slip.totalDeductions)}</td></tr>
    </tfoot>
  </table>
  <div class="thp-box">
    <span>NET TAKE-HOME PAY (DITERIMA BERSIH)</span>
    <span style="font-size:20px">${formatIdr(slip.netTakeHomePay)}</span>
  </div>
  <div class="sig">
    <div>Disetujui Oleh (HR &amp; Finance)</div>
    <div>Diterima Oleh (${slip.employeeName})</div>
  </div>
</body>
</html>`

  const win = window.open('', '_blank', 'width=900,height=720')
  if (!win) {
    snackbar.notify('Please allow pop-ups to print/save Payslip PDF.', 'warning')
    return
  }
  win.document.open()
  win.document.write(html)
  win.document.close()
  win.focus()
  setTimeout(() => win.print(), 250)
}

const openTimeline = (instanceId?: string | null) => {
  if (!instanceId) return
  selectedInstanceId.value = instanceId
  timelineOpen.value = true
}

const filterByStatus = (st: ApprovalStatus | null) => {
  statusFilter.value = statusFilter.value === st ? null : st
  page.value = 1
}

watch([companyFilter, statusFilter, page], fetchRuns)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchRuns()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Payroll Runs &amp; Itemized Payslips</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Generate monthly Indonesia payroll batches with PPh 21 TER, BPJS, Overtime PP 35/2021, Expense Reimbursements &amp; Loan Installments.
        </p>
      </div>
      <div class="d-flex align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          style="min-width: 220px"
        />
        <v-btn
          v-if="authStore.hasPermission('Hris.PayrollRuns.Generate')"
          color="primary"
          prepend-icon="mdi-calculator-variant-outline"
          @click="openGenerate"
        >
          Generate Payroll Batch
        </v-btn>
      </div>
    </div>

    <!-- Active Approval Policy Banner -->
    <v-alert
      :type="menuRequiresApproval ? 'info' : 'warning'"
      variant="tonal"
      border="start"
      class="mb-5"
    >
      <div class="d-flex flex-wrap align-center justify-space-between ga-2">
        <div>
          <span class="font-weight-bold">Payroll Approval Policy (`HR_PAYROLL_RUNS`):</span>
          <span v-if="menuRequiresApproval">
            Requires <strong>{{ menuApprovalStepsCount }}-Level Approval</strong> before locking Attendance, marking Reimbursements paid, and deducting Loan Balances.
          </span>
          <span v-else>Auto-Approve enabled (no approval steps configured).</span>
        </div>
        <v-btn size="small" variant="text" prepend-icon="mdi-cog-outline" @click="router.push('/menus')">
          Configure Policy
        </v-btn>
      </div>
    </v-alert>

    <!-- 5 Status KPI Filter Cards -->
    <v-row class="mb-5">
      <v-col
        v-for="kpi in [
          { key: 'Draft' as ApprovalStatus, label: 'Draft', count: counts.draft, color: 'secondary', icon: 'mdi-file-edit-outline' },
          { key: 'Pending' as ApprovalStatus, label: 'Pending Approval', count: counts.pending, color: 'warning', icon: 'mdi-clock-outline' },
          { key: 'Approved' as ApprovalStatus, label: 'Approved (Finalized)', count: counts.approved, color: 'success', icon: 'mdi-check-decagram-outline' },
          { key: 'Rejected' as ApprovalStatus, label: 'Rejected (Final)', count: counts.rejected, color: 'error', icon: 'mdi-close-octagon-outline' },
          { key: 'Void' as ApprovalStatus, label: 'Void (Final)', count: counts.void, color: 'grey', icon: 'mdi-cancel' },
        ]"
        :key="kpi.key"
        cols="6"
        sm="4"
        md
      >
        <v-card
          :variant="statusFilter === kpi.key ? 'tonal' : 'elevated'"
          :color="statusFilter === kpi.key ? kpi.color : undefined"
          class="cursor-pointer"
          @click="filterByStatus(kpi.key)"
        >
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">{{ kpi.label }}</div>
              <div class="text-h5 font-weight-bold mt-1">{{ kpi.count }}</div>
            </div>
            <v-avatar :color="kpi.color" variant="tonal" rounded size="40">
              <v-icon :icon="kpi.icon" />
            </v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- Runs Data Table -->
    <v-card>
      <v-data-table-server
        v-model:page="page"
        :headers="headers"
        :items="runs"
        :items-length="totalCount"
        :items-per-page="pageSize"
        :loading="loading"
        hover
      >
        <template #item.documentNumber="{ item }">
          <div class="py-2">
            <div class="d-flex align-center ga-2">
              <span class="font-weight-bold text-primary cursor-pointer" @click="openDetail(item)">
                {{ item.documentNumber }}
              </span>
              <v-chip v-if="item.isFinalizedToLedgers" size="x-small" color="success" variant="flat">
                LOCKED
              </v-chip>
            </div>
            <div class="text-caption text-medium-emphasis">
              {{ item.companyName }} • {{ item.periodName }} (Pay: {{ item.payDate.slice(0, 10) }})
            </div>
          </div>
        </template>

        <template #item.totalGrossSalary="{ item }">
          <div>
            <span class="font-weight-medium">{{ item.employeeCount }} Employees</span>
          </div>
          <div class="text-caption text-medium-emphasis">
            Gross {{ formatIdr(item.totalGrossSalary) }}
            <span v-if="item.totalOvertimePay > 0"> • OT {{ formatIdr(item.totalOvertimePay) }}</span>
            <span v-if="item.totalReimbursements > 0"> • Reimb {{ formatIdr(item.totalReimbursements) }}</span>
          </div>
        </template>

        <template #item.totalPph21Tax="{ item }">
          <div class="text-body-2 font-weight-medium text-error">
            PPh 21: {{ formatIdr(item.totalPph21Tax) }}
          </div>
          <div class="text-caption text-medium-emphasis">
            BPJS Emp {{ formatIdr(item.totalBpjsEmployee) }}
            <span v-if="item.totalLoanDeductions > 0"> • Loan {{ formatIdr(item.totalLoanDeductions) }}</span>
          </div>
        </template>

        <template #item.totalNetTakeHomePay="{ item }">
          <div class="text-subtitle-1 font-weight-bold text-success">
            {{ formatIdr(item.totalNetTakeHomePay) }}
          </div>
          <div class="text-caption text-medium-emphasis">
            BPJS Employer: {{ formatIdr(item.totalBpjsEmployer) }}
          </div>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip
            :status="item.approvalStatus"
            :current-step="item.currentStepOrder"
            :total-steps="item.totalSteps"
          />
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end ga-1">
            <v-btn
              size="small"
              variant="tonal"
              color="primary"
              prepend-icon="mdi-file-eye-outline"
              @click="openDetail(item)"
            >
              Slips
            </v-btn>
            <v-btn
              size="small"
              variant="tonal"
              color="success"
              prepend-icon="mdi-file-delimited-outline"
              title="Download Bank Transfer CSV"
              @click="exportBankCsv(item.id, item.documentNumber)"
            >
              CSV
            </v-btn>
            <v-btn
              v-if="item.approvalStatus === 'Draft' && authStore.hasPermission('Hris.PayrollRuns.Submit')"
              icon="mdi-send-outline"
              size="small"
              variant="text"
              color="primary"
              title="Submit for Approval"
              @click="openAction(item, 'submit')"
            />
            <v-btn
              v-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove && authStore.hasPermission('Workflow.Approvals.Act')"
              icon="mdi-check-circle-outline"
              size="small"
              variant="text"
              color="success"
              title="Approve Step"
              @click="openAction(item, 'approve')"
            />
            <v-btn
              v-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove && authStore.hasPermission('Workflow.Approvals.Act')"
              icon="mdi-close-circle-outline"
              size="small"
              variant="text"
              color="error"
              title="Reject (Final)"
              @click="openAction(item, 'reject')"
            />
            <v-btn
              v-if="item.approvalStatus === 'Approved' && authStore.hasPermission('Hris.PayrollRuns.Void')"
              icon="mdi-cancel"
              size="small"
              variant="text"
              color="warning"
              title="Void & Revert Ledgers"
              @click="openAction(item, 'void')"
            />
            <v-btn
              v-if="item.approvalInstanceId"
              icon="mdi-timeline-clock-outline"
              size="small"
              variant="text"
              title="Approval Timeline"
              @click="openTimeline(item.approvalInstanceId)"
            />
            <v-btn
              v-if="item.approvalStatus === 'Draft' && authStore.hasPermission('Hris.PayrollRuns.Generate')"
              icon="mdi-delete-outline"
              size="small"
              variant="text"
              color="error"
              title="Delete Draft"
              @click="deleteDraft(item)"
            />
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Generate Payroll Batch Dialog -->
    <v-dialog v-model="generateDialog" max-width="520">
      <v-card>
        <v-card-title class="pa-5 pb-2">Generate Monthly Payroll Batch</v-card-title>
        <v-card-text class="pt-3">
          <v-select
            v-model="genForm.companyId"
            :items="org?.companies ?? []"
            item-title="name"
            item-value="id"
            label="Company"
            class="mb-3"
          />
          <v-select
            v-model="genForm.payrollPeriodId"
            :items="filteredPeriods"
            item-title="periodName"
            item-value="id"
            label="Payroll Period"
            class="mb-3"
          />
          <v-textarea
            v-model="genForm.notes"
            label="Batch Notes (Optional)"
            rows="2"
            placeholder="e.g., Monthly payroll including approved overtime, expense claims & loan installments"
          />
          <v-alert type="info" variant="tonal" density="compact" class="mt-2">
            Automatically pulls employee salaries, PTKP TER category, BPJS caps, unlocked Overtime, Approved Expense Claims, and Active Loan Installments.
          </v-alert>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="generateDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="generateRun(false)">
            Save Draft
          </v-btn>
          <v-btn color="primary" :loading="saving" @click="generateRun(true)">
            Generate &amp; Submit
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Itemized Payslip Breakdown Modal -->
    <v-dialog v-model="detailDialog" max-width="1120" scrollable>
      <v-card>
        <v-card-title class="d-flex align-center justify-space-between pa-5 border-b">
          <div>
            <div class="d-flex align-center ga-2">
              <span class="text-h6 font-weight-bold">{{ activeRunDetail?.summary.documentNumber }}</span>
              <ApprovalStatusChip
                v-if="activeRunDetail"
                :status="activeRunDetail.summary.approvalStatus"
                :current-step="activeRunDetail.summary.currentStepOrder"
                :total-steps="activeRunDetail.summary.totalSteps"
              />
            </div>
            <div class="text-caption text-medium-emphasis">
              {{ activeRunDetail?.summary.companyName }} • {{ activeRunDetail?.summary.periodName }} • Pay Date {{ activeRunDetail?.summary.payDate.slice(0, 10) }}
            </div>
          </div>
          <div class="d-flex align-center ga-2">
            <v-btn
              v-if="activeRunDetail"
              size="small"
              variant="tonal"
              color="success"
              prepend-icon="mdi-file-delimited-outline"
              @click="exportBankCsv(activeRunDetail.summary.id, activeRunDetail.summary.documentNumber)"
            >
              Bank CSV
            </v-btn>
            <v-btn
              v-if="selectedSlip"
              size="small"
              variant="flat"
              color="primary"
              prepend-icon="mdi-printer-outline"
              @click="printPayslipPdf"
            >
              Print / PDF Slip
            </v-btn>
            <v-btn icon="mdi-close" variant="text" @click="detailDialog = false" />
          </div>
        </v-card-title>

        <v-progress-linear v-if="detailLoading" indeterminate color="primary" />

        <v-card-text v-if="activeRunDetail" class="pa-5">
          <!-- Batch Totals Row -->
          <v-row class="mb-4">
            <v-col cols="6" md="3">
              <v-sheet border rounded class="pa-3">
                <div class="text-caption text-medium-emphasis">Gross + OT + Reimb</div>
                <div class="text-h6 font-weight-bold">
                  {{ formatIdr(activeRunDetail.summary.totalGrossSalary + activeRunDetail.summary.totalOvertimePay + activeRunDetail.summary.totalReimbursements) }}
                </div>
              </v-sheet>
            </v-col>
            <v-col cols="6" md="3">
              <v-sheet border rounded class="pa-3">
                <div class="text-caption text-medium-emphasis">Total PPh 21 TER</div>
                <div class="text-h6 font-weight-bold text-error">
                  {{ formatIdr(activeRunDetail.summary.totalPph21Tax) }}
                </div>
              </v-sheet>
            </v-col>
            <v-col cols="6" md="3">
              <v-sheet border rounded class="pa-3">
                <div class="text-caption text-medium-emphasis">BPJS Emp / Employer</div>
                <div class="text-subtitle-1 font-weight-bold">
                  {{ formatIdr(activeRunDetail.summary.totalBpjsEmployee) }}
                  <span class="text-caption text-medium-emphasis">/ {{ formatIdr(activeRunDetail.summary.totalBpjsEmployer) }}</span>
                </div>
              </v-sheet>
            </v-col>
            <v-col cols="6" md="3">
              <v-sheet border rounded class="pa-3 bg-success-subtle">
                <div class="text-caption text-medium-emphasis">Total Net Take-Home Pay</div>
                <div class="text-h6 font-weight-bold text-success">
                  {{ formatIdr(activeRunDetail.summary.totalNetTakeHomePay) }}
                </div>
              </v-sheet>
            </v-col>
          </v-row>

          <!-- Split Pane: Employees List (Left) + Selected Payslip Breakdown (Right) -->
          <v-row>
            <v-col cols="12" md="4">
              <v-card variant="outlined">
                <v-card-subtitle class="pa-3 font-weight-bold border-b">
                  Employee Payslips ({{ activeRunDetail.slips.length }})
                </v-card-subtitle>
                <v-list density="compact" nav>
                  <v-list-item
                    v-for="slip in activeRunDetail.slips"
                    :key="slip.id"
                    :active="selectedSlip?.id === slip.id"
                    color="primary"
                    rounded
                    @click="selectedSlip = slip"
                  >
                    <v-list-item-title class="font-weight-bold">{{ slip.employeeName }}</v-list-item-title>
                    <v-list-item-subtitle>
                      {{ slip.employeeNo }} • PTKP {{ slip.taxStatus }} (TER {{ slip.terCategory }} {{ slip.terRatePercent }}%)
                    </v-list-item-subtitle>
                    <template #append>
                      <span class="text-caption font-weight-bold text-success">{{ formatIdr(slip.netTakeHomePay) }}</span>
                    </template>
                  </v-list-item>
                </v-list>
              </v-card>
            </v-col>

            <v-col cols="12" md="8">
              <v-card v-if="selectedSlip" variant="outlined">
                <v-card-item class="border-b">
                  <v-card-title class="d-flex align-center justify-space-between">
                    <span>{{ selectedSlip.employeeName }} — {{ selectedSlip.payslipNo }}</span>
                    <v-chip color="primary" size="small" variant="tonal">
                      PTKP {{ selectedSlip.taxStatus }} • TER {{ selectedSlip.terCategory }} ({{ selectedSlip.terRatePercent }}%)
                    </v-chip>
                  </v-card-title>
                  <v-card-subtitle>
                    Bank Transfer: {{ selectedSlip.bankName || 'N/A' }} {{ selectedSlip.bankAccountNo || '' }} • Taxable Gross: {{ formatIdr(selectedSlip.taxableGross) }}
                  </v-card-subtitle>
                </v-card-item>

                <v-table density="compact">
                  <thead>
                    <tr>
                      <th>Component</th>
                      <th>Category</th>
                      <th>Calculation Formula / Note</th>
                      <th class="text-right">Amount (IDR)</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="(line, idx) in sortedSelectedDetails" :key="idx">
                      <td class="font-weight-medium">{{ line.componentName }}</td>
                      <td>
                        <v-chip
                          size="x-small"
                          variant="tonal"
                          :color="
                            line.componentType === 'Earning' || line.componentType === 'Reimbursement'
                              ? 'success'
                              : line.componentType === 'Tax'
                                ? 'error'
                                : line.componentType === 'EmployerContribution'
                                  ? 'info'
                                  : 'warning'
                          "
                        >
                          {{ line.componentType }}
                        </v-chip>
                      </td>
                      <td class="text-caption text-medium-emphasis">{{ line.calculationNote || '—' }}</td>
                      <td
                        class="text-right font-weight-medium"
                        :class="
                          line.componentType === 'Deduction' || line.componentType === 'Tax'
                            ? 'text-error'
                            : line.componentType === 'EmployerContribution'
                              ? 'text-info'
                              : 'text-success'
                        "
                      >
                        {{ line.componentType === 'Deduction' || line.componentType === 'Tax' ? '-' : '' }}{{ formatIdr(line.amount) }}
                      </td>
                    </tr>
                  </tbody>
                  <tfoot>
                    <tr class="border-t">
                      <td colspan="3" class="font-weight-bold text-right">Total Earnings (incl. Reimbursements)</td>
                      <td class="text-right font-weight-bold text-success">{{ formatIdr(selectedSlip.totalEarnings) }}</td>
                    </tr>
                    <tr>
                      <td colspan="3" class="font-weight-bold text-right">Total Deductions (BPJS Emp + PPh 21 TER + Loan)</td>
                      <td class="text-right font-weight-bold text-error">-{{ formatIdr(selectedSlip.totalDeductions) }}</td>
                    </tr>
                    <tr class="bg-primary-subtle">
                      <td colspan="3" class="text-subtitle-1 font-weight-bold text-right">NET TAKE-HOME PAY (THP)</td>
                      <td class="text-right text-h6 font-weight-bold text-primary">{{ formatIdr(selectedSlip.netTakeHomePay) }}</td>
                    </tr>
                  </tfoot>
                </v-table>
              </v-card>
            </v-col>
          </v-row>
        </v-card-text>
      </v-card>
    </v-dialog>

    <!-- Action Confirmation Dialog -->
    <v-dialog v-model="actionDialog" max-width="460">
      <v-card>
        <v-card-title class="pa-5 pb-2 text-capitalize">{{ actionType }} Payroll Run</v-card-title>
        <v-card-text>
          <p class="text-body-2 mb-3">
            Batch: <strong>{{ actionTarget?.documentNumber }}</strong> ({{ actionTarget?.companyName }})
          </p>
          <v-alert v-if="actionType === 'reject' || actionType === 'void'" type="warning" variant="tonal" density="compact" class="mb-3">
            <strong>Final Status:</strong>
            {{ actionType === 'void' ? 'Voiding will unlock Attendance, unmark paid Expense Claims, and refund Loan Installments.' : 'Rejected payroll runs cannot be edited or resubmitted.' }}
          </v-alert>
          <v-textarea
            v-model="actionRemarks"
            :label="actionType === 'reject' || actionType === 'void' ? 'Reason (Required)' : 'Comments (Optional)'"
            rows="3"
          />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="actionDialog = false">Cancel</v-btn>
          <v-btn
            :color="actionType === 'reject' ? 'error' : actionType === 'void' ? 'warning' : 'primary'"
            :loading="actionLoading"
            @click="confirmAction"
          >
            Confirm {{ actionType }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" />
  </div>
</template>
