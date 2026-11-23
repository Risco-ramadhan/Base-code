import type { ApprovalStatus } from './api'
import type { WorkflowStatusCounts } from './hrisPayroll'

export interface RecruitmentStage {
  id: string
  code: string
  name: string
  sortOrder: number
  color: string
  isFinalHired: boolean
  isFinalRejected: boolean
}

export interface JobVacancyItem {
  id: string
  documentNumber: string
  companyId: string
  companyName: string
  departmentId: string
  departmentName: string
  positionId: string
  positionName: string
  title: string
  headcountNeeded: number
  hiredCount: number
  applicantCount: number
  salaryRangeMin?: number | null
  salaryRangeMax?: number | null
  employmentType: string
  targetHireDate: string
  description?: string | null
  vacancyStatus: string
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface ApplicantItem {
  id: string
  jobVacancyId: string
  vacancyTitle: string
  companyName: string
  currentStageId: string
  stageCode: string
  stageName: string
  stageColor: string
  isFinalHired: boolean
  applicantNo: string
  fullName: string
  email: string
  phoneNumber?: string | null
  source: string
  expectedSalary?: number | null
  offeredSalary?: number | null
  ratingScore?: number | null
  notes?: string | null
  appliedAt: string
  convertedEmployeeId?: string | null
}

export interface RecruitmentOverview {
  stages: RecruitmentStage[]
  vacancies: JobVacancyItem[]
  applicants: ApplicantItem[]
  vacancyCounts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface AppraisalCycle {
  id: string
  companyId: string
  companyName: string
  code: string
  name: string
  year: number
  startDate: string
  endDate: string
  isActive: boolean
}

export interface KpiTemplate {
  id: string
  code: string
  name: string
  category: string
  defaultWeightPercent: number
  measurementUnit: string
  description?: string | null
}

export interface PerformanceKpiResult {
  id: string
  kpiName: string
  category: string
  weightPercent: number
  targetValue: string
  actualValue: string
  score: number
  weightedScore: number
  notes?: string | null
}

export interface PerformanceAppraisalItem {
  id: string
  documentNumber: string
  companyId: string
  companyName: string
  appraisalCycleId: string
  cycleCode: string
  cycleName: string
  employeeId: string
  employeeNo: string
  employeeName: string
  reviewerName: string
  totalScore: number
  finalRating: string
  employeeSelfComment?: string | null
  managerSummary?: string | null
  kpiResults: PerformanceKpiResult[]
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface PerformanceOverview {
  cycles: AppraisalCycle[]
  kpiTemplates: KpiTemplate[]
  appraisals: PerformanceAppraisalItem[]
  appraisalCounts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface TrainingCourse {
  id: string
  code: string
  title: string
  category: string
  provider: string
  durationHours: number
  costPerParticipant: number
  isMandatory: boolean
  description?: string | null
}

export interface TrainingSession {
  id: string
  companyId: string
  companyName: string
  courseId: string
  courseCode: string
  courseTitle: string
  sessionCode: string
  trainerName: string
  locationOrUrl: string
  startDate: string
  endDate: string
  maxParticipants: number
  enrolledCount: number
  costPerParticipant: number
  status: string
}

export interface TrainingEnrollmentItem {
  id: string
  documentNumber: string
  companyId: string
  companyName: string
  trainingSessionId: string
  sessionCode: string
  courseTitle: string
  sessionStartDate: string
  employeeId: string
  employeeNo: string
  employeeName: string
  estimatedCost: number
  attendanceStatus: string
  assessmentScore?: number | null
  certificateNo?: string | null
  notes?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface TrainingOverview {
  courses: TrainingCourse[]
  sessions: TrainingSession[]
  enrollments: TrainingEnrollmentItem[]
  enrollmentCounts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface DocumentType {
  id: string
  code: string
  name: string
  category: string
  requiresExpiry: boolean
}

export interface EmployeeDocumentItem {
  id: string
  companyId: string
  companyName: string
  employeeId: string
  employeeNo: string
  employeeName: string
  documentTypeId: string
  documentTypeCode: string
  documentTypeName: string
  category: string
  documentNo: string
  title: string
  fileName: string
  fileUrl?: string | null
  issueDate: string
  expiryDate?: string | null
  daysUntilExpiry?: number | null
  expiryStatus: 'Valid' | 'ExpiringSoon' | 'Expired' | 'NoExpiry'
  isVerified: boolean
  notes?: string | null
}

export interface DocumentsOverview {
  documentTypes: DocumentType[]
  documents: EmployeeDocumentItem[]
  totalCount: number
  verifiedCount: number
  expiringSoonCount: number
  expiredCount: number
}
