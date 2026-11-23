import type { ApprovalStatus, PagedResponse } from './api'

export interface WorkflowStatusCounts {
  draft: number
  pending: number
  approved: number
  rejected: number
  void: number
}

export interface EmployeeCompensation {
  id: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyId: string
  companyName: string
  taxStatus: string
  basicSalary: number
  positionAllowance: number
  transportAllowance: number
  mealAllowance: number
  totalFixedCompensation: number
  bankName?: string | null
  bankAccountNo?: string | null
  effectiveDate: string
}

export interface BpjsConfig {
  id: string
  companyId: string
  companyName: string
  kesehatanEmployerRate: number
  kesehatanEmployeeRate: number
  kesehatanWageCap: number
  jkkEmployerRate: number
  jkmEmployerRate: number
  jhtEmployerRate: number
  jhtEmployeeRate: number
  jpEmployerRate: number
  jpEmployeeRate: number
  jpWageCap: number
}

export interface PayrollPeriod {
  id: string
  companyId: string
  companyName: string
  periodCode: string
  periodName: string
  year: number
  month: number
  startDate: string
  endDate: string
  payDate: string
  isClosed: boolean
}

export interface ExpenseCategory {
  id: string
  code: string
  name: string
  isReimbursable: boolean
  maxLimitPerClaim?: number | null
}

export interface PayrollSetup {
  compensations: EmployeeCompensation[]
  bpjsConfigs: BpjsConfig[]
  periods: PayrollPeriod[]
  expenseCategories: ExpenseCategory[]
}

export interface PayrollDetailLine {
  componentCode: string
  componentName: string
  componentType: string
  isTaxable: boolean
  amount: number
  calculationNote?: string | null
}

export interface PayrollSlip {
  id: string
  employeeId: string
  employeeNo: string
  employeeName: string
  payslipNo: string
  taxStatus: string
  terCategory: string
  terRatePercent: number
  basicSalary: number
  totalAllowances: number
  overtimePay: number
  reimbursements: number
  taxableGross: number
  bpjsKesehatanEmployee: number
  bpjsJhtEmployee: number
  bpjsJpEmployee: number
  bpjsEmployerTotal: number
  pph21Tax: number
  loanDeduction: number
  totalEarnings: number
  totalDeductions: number
  netTakeHomePay: number
  bankName?: string | null
  bankAccountNo?: string | null
  details: PayrollDetailLine[]
}

export interface PayrollRunSummary {
  id: string
  documentNumber: string
  companyId: string
  companyName: string
  payrollPeriodId: string
  periodCode: string
  periodName: string
  payDate: string
  employeeCount: number
  totalGrossSalary: number
  totalOvertimePay: number
  totalReimbursements: number
  totalBpjsEmployee: number
  totalBpjsEmployer: number
  totalPph21Tax: number
  totalLoanDeductions: number
  totalNetTakeHomePay: number
  isFinalizedToLedgers: boolean
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface PayrollRunDetail {
  summary: PayrollRunSummary
  slips: PayrollSlip[]
}

export interface PayrollRunListResult {
  pageData: PagedResponse<PayrollRunSummary>
  counts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface EmployeeLoanItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyName: string
  loanType: string
  principalAmount: number
  tenorMonths: number
  monthlyInstallment: number
  remainingBalance: number
  startDeductionDate: string
  reason: string
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface EmployeeLoanListResult {
  pageData: PagedResponse<EmployeeLoanItem>
  counts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface ExpenseClaimItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyName: string
  expenseCategoryId: string
  expenseCategoryName: string
  expenseDate: string
  title: string
  destination?: string | null
  amount: number
  currency: string
  notes?: string | null
  isPaidInPayroll: boolean
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface ExpenseClaimListResult {
  pageData: PagedResponse<ExpenseClaimItem>
  counts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}
