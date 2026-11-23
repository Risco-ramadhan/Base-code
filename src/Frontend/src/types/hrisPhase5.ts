import type { ApprovalStatus } from './api'
import type { WorkflowStatusCounts } from './hrisPayroll'

export interface BenefitCoverage {
  id: string
  benefitPlanId: string
  planCode: string
  planName: string
  benefitType: string
  provider: string
  code: string
  name: string
  annualLimitAmount: number
  monthlyEmployerCost: number
  monthlyEmployeeShare: number
}

export interface BenefitPlan {
  id: string
  code: string
  name: string
  benefitType: string
  provider: string
  description?: string | null
  isActive: boolean
  coverages: BenefitCoverage[]
}

export interface BenefitEnrollmentItem {
  id: string
  documentNumber: string
  companyId: string
  companyName: string
  employeeId: string
  employeeNo: string
  employeeName: string
  benefitCoverageId: string
  planName: string
  benefitType: string
  provider: string
  coverageName: string
  annualLimitAmount: number
  effectiveFrom: string
  effectiveTo?: string | null
  dependentCount: number
  monthlyEmployerCost: number
  monthlyEmployeeShare: number
  policyNumber?: string | null
  notes?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface BenefitsOverview {
  plans: BenefitPlan[]
  coverages: BenefitCoverage[]
  enrollments: BenefitEnrollmentItem[]
  enrollmentCounts: WorkflowStatusCounts
  totalMonthlyEmployerCost: number
  totalMonthlyEmployeeShare: number
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface CompanyHeadcountMetric {
  companyId: string
  companyCode: string
  companyName: string
  activeEmployees: number
  monthlyFixedPayroll: number
}

export interface BreakdownBucket {
  label: string
  count: number
  percentage: number
}

export interface HrisAnalytics {
  totalCompanies: number
  totalActiveEmployees: number
  totalMonthlyFixedPayroll: number
  latestPayrollNetThp: number
  latestPayrollPph21: number
  latestPayrollBpjsTotal: number
  activeLoanPortfolio: number
  pendingExpenseClaimsAmount: number
  monthlyBenefitsEmployerCost: number
  activeBenefitEnrollments: number
  totalAttendanceRecords: number
  lateAttendanceCount: number
  totalOvertimeHours: number
  pendingLeaveRequests: number
  openJobVacancies: number
  activeCandidatesInPipeline: number
  averageAppraisalScore: number
  completedTrainingsCount: number
  activeTrainingEnrollments: number
  expiringSoonDocumentsCount: number
  expiredDocumentsCount: number
  totalPendingApprovals: number
  companyMetrics: CompanyHeadcountMetric[]
  departmentBreakdown: BreakdownBucket[]
  recruitmentFunnel: BreakdownBucket[]
  ratingDistribution: BreakdownBucket[]
}
