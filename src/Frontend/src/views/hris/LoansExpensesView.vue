<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useRoute } from 'vue-router'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type {
  EmployeeLoanItem,
  EmployeeLoanListResult,
  ExpenseCategory,
  ExpenseClaimItem,
  ExpenseClaimListResult,
  PayrollSetup,
} from '@/types/hrisPayroll'

const route = useRoute()
const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref((route.query.tab as string) === 'expenses' ? 'expenses' : 'loans')
const companyFilter = ref<string | null>(null)
const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const expenseCategories = ref<ExpenseCategory[]>([])

// Loans state
const loansLoading = ref(false)
const loans = ref<EmployeeLoanItem[]>([])
const loansTotal = ref(0)
const loansPage = ref(1)
const loansStatus = ref<ApprovalStatus | null>(null)
const loansCounts = ref({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 })

// Expenses state
const expensesLoading = ref(false)
const expenses = ref<ExpenseClaimItem[]>([])
const expensesTotal = ref(0)
const expensesPage = ref(1)
const expensesStatus = ref<ApprovalStatus | null>(null)
const expensesCounts = ref({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 })

// Create Loan modal
const loanDialog = ref(false)
const saving = ref(false)
const loanForm = ref({
  employeeId: '',
  loanType: 'CashAdvance',
  principalAmount: 6000000,
  tenorMonths: 6,
  startDeductionDate: new Date().toISOString().slice(0, 10),
  reason: '',
})
const previewInstallment = computed(() =>
  loanForm.value.tenorMonths > 0 ? Math.ceil((loanForm.value.principalAmount || 0) / loanForm.value.tenorMonths) : 0,
)

// Create Expense modal
const expenseDialog = ref(false)
const expenseForm = ref({
  employeeId: '',
  expenseCategoryId: '',
  expenseDate: new Date().toISOString().slice(0, 10),
  title: '',
  destination: '',
  amount: 500000,
  notes: '',
})

// Shared workflow action dialog
const actionDialog = ref(false)
const actionModule = ref<'loans' | 'expenses'>('loans')
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTargetId = ref('')
const actionTargetDoc = ref('')
const actionRemarks = ref('')
const actionLoading = ref(false)

// Timeline dialog
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const formatIdr = (val: number) =>
  new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val || 0)

const fetchRefs = async () => {
  try {
    const [orgRes, empRes, setupRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
      api.get<ApiResponse<PayrollSetup>>('/hris/payroll-setup'),
    ])
    org.value = orgRes.data.data
    employees.value = empRes.data.data.items
    expenseCategories.value = setupRes.data.data.expenseCategories
    if (employees.value.length) {
      loanForm.value.employeeId = employees.value[0].id
      expenseForm.value.employeeId = employees.value[0].id
    }
    if (expenseCategories.value.length) {
      expenseForm.value.expenseCategoryId = expenseCategories.value[0].id
    }
  } catch {
    // ignore
  }
}

const fetchLoans = async () => {
  loansLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<EmployeeLoanListResult>>('/hris/loans', {
      params: {
        companyId: companyFilter.value || undefined,
        status: loansStatus.value || undefined,
        page: loansPage.value,
        pageSize: 15,
      },
    })
    loans.value = data.data.pageData.items
    loansTotal.value = data.data.pageData.totalCount
    loansCounts.value = data.data.counts
  } finally {
    loansLoading.value = false
  }
}

const fetchExpenses = async () => {
  expensesLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<ExpenseClaimListResult>>('/hris/expenses', {
      params: {
        companyId: companyFilter.value || undefined,
        status: expensesStatus.value || undefined,
        page: expensesPage.value,
        pageSize: 15,
      },
    })
    expenses.value = data.data.pageData.items
    expensesTotal.value = data.data.pageData.totalCount
    expensesCounts.value = data.data.counts
  } finally {
    expensesLoading.value = false
  }
}

const saveLoan = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/loans', { ...loanForm.value, submitImmediately })
    snackbar.notify(submitImmediately ? 'Loan submitted for approval.' : 'Loan saved as Draft.')
    loanDialog.value = false
    loanForm.value.reason = ''
    await fetchLoans()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save loan', 'error')
  } finally {
    saving.value = false
  }
}

const saveExpense = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/expenses', { ...expenseForm.value, submitImmediately })
    snackbar.notify(submitImmediately ? 'Expense claim submitted for approval.' : 'Expense claim saved as Draft.')
    expenseDialog.value = false
    expenseForm.value.title = ''
    expenseForm.value.notes = ''
    await fetchExpenses()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save expense claim', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (
  module: 'loans' | 'expenses',
  id: string,
  docNo: string,
  type: 'submit' | 'approve' | 'reject' | 'void',
) => {
  actionModule.value = module
  actionTargetId.value = id
  actionTargetDoc.value = docNo
  actionType.value = type
  actionRemarks.value = ''
  actionDialog.value = true
}

const confirmAction = async () => {
  if ((actionType.value === 'reject' || actionType.value === 'void') && !actionRemarks.value.trim()) {
    snackbar.notify('Reason is required.', 'warning')
    return
  }
  actionLoading.value = true
  try {
    const { data } = await api.post(`/hris/${actionModule.value}/${actionTargetId.value}/${actionType.value}`, {
      remarks: actionRemarks.value.trim() || null,
    })
    snackbar.notify(data.message || 'Status updated.')
    actionDialog.value = false
    if (actionModule.value === 'loans') await fetchLoans()
    else await fetchExpenses()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const deleteItem = async (module: 'loans' | 'expenses', id: string) => {
  try {
    await api.delete(`/hris/${module}/${id}`)
    snackbar.notify('Draft deleted.')
    if (module === 'loans') await fetchLoans()
    else await fetchExpenses()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openTimeline = (instanceId?: string | null) => {
  if (!instanceId) return
  selectedInstanceId.value = instanceId
  timelineOpen.value = true
}

watch(companyFilter, () => {
  fetchLoans()
  fetchExpenses()
})
watch([loansStatus, loansPage], fetchLoans)
watch([expensesStatus, expensesPage], fetchExpenses)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchLoans(), fetchExpenses()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Employee Loans &amp; Expense Claims</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Approvable cash advances (auto-deducted in monthly payroll) and non-taxable travel/expense reimbursements.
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
          v-if="activeTab === 'loans' && authStore.hasPermission('Hris.Loans.Create')"
          color="primary"
          prepend-icon="mdi-hand-coin-outline"
          @click="loanDialog = true"
        >
          New Loan Request
        </v-btn>
        <v-btn
          v-if="activeTab === 'expenses' && authStore.hasPermission('Hris.Expenses.Create')"
          color="primary"
          prepend-icon="mdi-receipt-text-plus-outline"
          @click="expenseDialog = true"
        >
          New Expense Claim
        </v-btn>
      </div>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="loans" prepend-icon="mdi-hand-coin-outline">
          Employee Loans ({{ loansTotal }})
        </v-tab>
        <v-tab value="expenses" prepend-icon="mdi-airplane-takeoff">
          Travel &amp; Expense Claims ({{ expensesTotal }})
        </v-tab>
      </v-tabs>

      <v-window v-model="activeTab">
        <!-- TAB 1: EMPLOYEE LOANS -->
        <v-window-item value="loans">
          <div class="pa-4 pb-0 d-flex flex-wrap ga-2">
            <v-chip
              v-for="st in [
                { key: null, label: 'All', count: loansTotal },
                { key: 'Draft' as ApprovalStatus, label: 'Draft', count: loansCounts.draft },
                { key: 'Pending' as ApprovalStatus, label: 'Pending', count: loansCounts.pending },
                { key: 'Approved' as ApprovalStatus, label: 'Approved', count: loansCounts.approved },
                { key: 'Rejected' as ApprovalStatus, label: 'Rejected', count: loansCounts.rejected },
                { key: 'Void' as ApprovalStatus, label: 'Void', count: loansCounts.void },
              ]"
              :key="String(st.key)"
              :color="loansStatus === st.key ? 'primary' : undefined"
              :variant="loansStatus === st.key ? 'flat' : 'tonal'"
              @click="loansStatus = st.key"
            >
              {{ st.label }} ({{ st.count }})
            </v-chip>
          </div>

          <v-progress-linear v-if="loansLoading" indeterminate color="primary" class="mt-3" />
          <v-table hover class="mt-2">
            <thead>
              <tr>
                <th>Document &amp; Employee</th>
                <th>Type &amp; Reason</th>
                <th class="text-right">Principal / Tenor</th>
                <th class="text-right">Remaining Balance</th>
                <th>Status</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="l in loans" :key="l.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ l.documentNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ l.employeeName }} ({{ l.employeeNo }}) • {{ l.companyName }}</div>
                </td>
                <td>
                  <v-chip size="x-small" color="info" variant="tonal" class="mb-1">{{ l.loanType }}</v-chip>
                  <div class="text-caption text-medium-emphasis">{{ l.reason }}</div>
                </td>
                <td class="text-right">
                  <div class="font-weight-bold">{{ formatIdr(l.principalAmount) }}</div>
                  <div class="text-caption text-medium-emphasis">{{ l.tenorMonths }}x {{ formatIdr(l.monthlyInstallment) }}/mo</div>
                </td>
                <td class="text-right" style="min-width: 170px">
                  <div class="font-weight-bold text-primary">{{ formatIdr(l.remainingBalance) }}</div>
                  <v-progress-linear
                    :model-value="l.principalAmount > 0 ? ((l.principalAmount - l.remainingBalance) / l.principalAmount) * 100 : 0"
                    color="success"
                    height="5"
                    rounded
                    class="mt-1"
                  />
                </td>
                <td>
                  <ApprovalStatusChip :status="l.approvalStatus" :current-step="l.currentStepOrder" :total-steps="l.totalSteps" />
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn
                      v-if="l.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Loans.Submit')"
                      icon="mdi-send-outline" size="small" variant="text" color="primary"
                      @click="openAction('loans', l.id, l.documentNumber, 'submit')"
                    />
                    <v-btn
                      v-if="l.approvalStatus === 'Pending' && l.canCurrentUserApprove && authStore.hasPermission('Workflow.Approvals.Act')"
                      icon="mdi-check-circle-outline" size="small" variant="text" color="success"
                      @click="openAction('loans', l.id, l.documentNumber, 'approve')"
                    />
                    <v-btn
                      v-if="l.approvalStatus === 'Pending' && l.canCurrentUserApprove && authStore.hasPermission('Workflow.Approvals.Act')"
                      icon="mdi-close-circle-outline" size="small" variant="text" color="error"
                      @click="openAction('loans', l.id, l.documentNumber, 'reject')"
                    />
                    <v-btn
                      v-if="l.approvalStatus === 'Approved' && authStore.hasPermission('Hris.Loans.Void')"
                      icon="mdi-cancel" size="small" variant="text" color="warning"
                      @click="openAction('loans', l.id, l.documentNumber, 'void')"
                    />
                    <v-btn
                      v-if="l.approvalInstanceId"
                      icon="mdi-timeline-clock-outline" size="small" variant="text"
                      @click="openTimeline(l.approvalInstanceId)"
                    />
                    <v-btn
                      v-if="l.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Loans.Create')"
                      icon="mdi-delete-outline" size="small" variant="text" color="error"
                      @click="deleteItem('loans', l.id)"
                    />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- TAB 2: TRAVEL & EXPENSE CLAIMS -->
        <v-window-item value="expenses">
          <div class="pa-4 pb-0 d-flex flex-wrap ga-2">
            <v-chip
              v-for="st in [
                { key: null, label: 'All', count: expensesTotal },
                { key: 'Draft' as ApprovalStatus, label: 'Draft', count: expensesCounts.draft },
                { key: 'Pending' as ApprovalStatus, label: 'Pending', count: expensesCounts.pending },
                { key: 'Approved' as ApprovalStatus, label: 'Approved', count: expensesCounts.approved },
                { key: 'Rejected' as ApprovalStatus, label: 'Rejected', count: expensesCounts.rejected },
                { key: 'Void' as ApprovalStatus, label: 'Void', count: expensesCounts.void },
              ]"
              :key="String(st.key)"
              :color="expensesStatus === st.key ? 'primary' : undefined"
              :variant="expensesStatus === st.key ? 'flat' : 'tonal'"
              @click="expensesStatus = st.key"
            >
              {{ st.label }} ({{ st.count }})
            </v-chip>
          </div>

          <v-progress-linear v-if="expensesLoading" indeterminate color="primary" class="mt-3" />
          <v-table hover class="mt-2">
            <thead>
              <tr>
                <th>Document &amp; Employee</th>
                <th>Claim Details</th>
                <th class="text-right">Amount</th>
                <th>Payroll Disbursement</th>
                <th>Status</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="e in expenses" :key="e.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ e.documentNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ e.employeeName }} ({{ e.employeeNo }}) • {{ e.companyName }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ e.title }}</div>
                  <div class="text-caption text-medium-emphasis">
                    {{ e.expenseCategoryName }} • {{ e.expenseDate.slice(0, 10) }}
                    <span v-if="e.destination"> • {{ e.destination }}</span>
                  </div>
                </td>
                <td class="text-right font-weight-bold text-primary">{{ formatIdr(e.amount) }}</td>
                <td>
                  <v-chip :color="e.isPaidInPayroll ? 'success' : 'secondary'" size="x-small" variant="tonal">
                    {{ e.isPaidInPayroll ? 'Disbursed in Payroll' : 'Unpaid (Next Run)' }}
                  </v-chip>
                </td>
                <td>
                  <ApprovalStatusChip :status="e.approvalStatus" :current-step="e.currentStepOrder" :total-steps="e.totalSteps" />
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn
                      v-if="e.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Expenses.Submit')"
                      icon="mdi-send-outline" size="small" variant="text" color="primary"
                      @click="openAction('expenses', e.id, e.documentNumber, 'submit')"
                    />
                    <v-btn
                      v-if="e.approvalStatus === 'Pending' && e.canCurrentUserApprove && authStore.hasPermission('Workflow.Approvals.Act')"
                      icon="mdi-check-circle-outline" size="small" variant="text" color="success"
                      @click="openAction('expenses', e.id, e.documentNumber, 'approve')"
                    />
                    <v-btn
                      v-if="e.approvalStatus === 'Pending' && e.canCurrentUserApprove && authStore.hasPermission('Workflow.Approvals.Act')"
                      icon="mdi-close-circle-outline" size="small" variant="text" color="error"
                      @click="openAction('expenses', e.id, e.documentNumber, 'reject')"
                    />
                    <v-btn
                      v-if="e.approvalStatus === 'Approved' && !e.isPaidInPayroll && authStore.hasPermission('Hris.Expenses.Void')"
                      icon="mdi-cancel" size="small" variant="text" color="warning"
                      @click="openAction('expenses', e.id, e.documentNumber, 'void')"
                    />
                    <v-btn
                      v-if="e.approvalInstanceId"
                      icon="mdi-timeline-clock-outline" size="small" variant="text"
                      @click="openTimeline(e.approvalInstanceId)"
                    />
                    <v-btn
                      v-if="e.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Expenses.Create')"
                      icon="mdi-delete-outline" size="small" variant="text" color="error"
                      @click="deleteItem('expenses', e.id)"
                    />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Create Loan Dialog -->
    <v-dialog v-model="loanDialog" max-width="540">
      <v-card>
        <v-card-title class="pa-5 pb-2">New Employee Loan / Cash Advance</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="loanForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
          <v-row>
            <v-col cols="12" sm="6">
              <v-select
                v-model="loanForm.loanType"
                :items="['CashAdvance', 'Housing', 'Education', 'Medical', 'Emergency']"
                label="Loan Type"
              />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="loanForm.startDeductionDate" label="Start Deduction Date" type="date" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="loanForm.principalAmount" label="Principal Amount (IDR)" type="number" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="loanForm.tenorMonths" label="Tenor (Months)" type="number" min="1" max="60" />
            </v-col>
          </v-row>
          <v-alert type="info" variant="tonal" density="compact" class="mb-3">
            Estimated Monthly Payroll Deduction: <strong>{{ formatIdr(previewInstallment) }} / month</strong>
          </v-alert>
          <v-textarea v-model="loanForm.reason" label="Reason" rows="2" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="loanDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="saveLoan(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveLoan(true)">Submit Now</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Create Expense Dialog -->
    <v-dialog v-model="expenseDialog" max-width="540">
      <v-card>
        <v-card-title class="pa-5 pb-2">New Travel &amp; Expense Claim</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="expenseForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
          <v-select
            v-model="expenseForm.expenseCategoryId"
            :items="expenseCategories"
            item-title="name"
            item-value="id"
            label="Expense Category"
            class="mb-3"
          />
          <v-row>
            <v-col cols="12" sm="6">
              <v-text-field v-model="expenseForm.expenseDate" label="Expense Date" type="date" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="expenseForm.amount" label="Claim Amount (IDR)" type="number" />
            </v-col>
            <v-col cols="12">
              <v-text-field v-model="expenseForm.title" label="Claim Title" placeholder="e.g., Client Site Visit Transport" />
            </v-col>
            <v-col cols="12">
              <v-text-field v-model="expenseForm.destination" label="Destination (Optional)" />
            </v-col>
            <v-col cols="12">
              <v-textarea v-model="expenseForm.notes" label="Notes / Receipt Reference" rows="2" />
            </v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="expenseDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="saveExpense(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveExpense(true)">Submit Now</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Action Confirmation Dialog -->
    <v-dialog v-model="actionDialog" max-width="460">
      <v-card>
        <v-card-title class="pa-5 pb-2 text-capitalize">{{ actionType }} {{ actionTargetDoc }}</v-card-title>
        <v-card-text>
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
