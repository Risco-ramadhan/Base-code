import type { ApprovalStatus, PagedResponse } from './api'

export interface LookupItem {
  id: string
  code: string
  name: string
  parentId?: string | null
  extra?: string | null
}

export interface HrisLookups {
  countries: LookupItem[]
  provinces: LookupItem[]
  cities: LookupItem[]
  currencies: LookupItem[]
  religions: LookupItem[]
  maritalStatuses: LookupItem[]
  addressTypes: LookupItem[]
  employmentTypes: LookupItem[]
  employmentStatuses: LookupItem[]
  resignReasons: LookupItem[]
}

export interface CompanyDto {
  id: string
  code: string
  name: string
  taxId?: string | null
  industry?: string | null
  address?: string | null
  phone?: string | null
  email?: string | null
  isActive: boolean
  employeeCount: number
  legalEntityCount: number
}

export interface LegalEntityDto {
  id: string
  companyId: string
  companyName: string
  code: string
  name: string
  taxId?: string | null
  countryName?: string | null
  isActive: boolean
}

export interface OrgUnitDto {
  id: string
  parentId: string
  parentName: string
  companyId: string
  companyName: string
  code: string
  name: string
  isActive: boolean
}

export interface DepartmentDto {
  id: string
  divisionId: string
  divisionName: string
  companyId: string
  companyName: string
  costCenterId?: string | null
  costCenterCode?: string | null
  code: string
  name: string
  isActive: boolean
  headcount: number
}

export interface CostCenterDto {
  id: string
  companyId: string
  companyName: string
  code: string
  name: string
  isActive: boolean
}

export interface WorkLocationDto {
  id: string
  companyId: string
  companyName: string
  code: string
  name: string
  address?: string | null
  cityName?: string | null
  latitude?: number | null
  longitude?: number | null
  geofenceRadiusMeters: number
  isActive: boolean
}

export interface OrganizationOverview {
  companies: CompanyDto[]
  legalEntities: LegalEntityDto[]
  businessUnits: OrgUnitDto[]
  divisions: OrgUnitDto[]
  departments: DepartmentDto[]
  sections: OrgUnitDto[]
  costCenters: CostCenterDto[]
  workLocations: WorkLocationDto[]
}

export interface JobDto {
  id: string
  code: string
  title: string
  jobFamilyId?: string | null
  jobFamilyName?: string | null
  jobFunctionId?: string | null
  jobFunctionName?: string | null
  description?: string | null
  isActive: boolean
}

export interface GradeStepDto {
  id: string
  gradeId: string
  stepNo: number
  minSalary: number
  midSalary: number
  maxSalary: number
}

export interface GradeDto {
  id: string
  code: string
  name: string
  level: number
  band?: string | null
  isActive: boolean
  steps: GradeStepDto[]
}

export interface PositionDto {
  id: string
  companyId: string
  companyName: string
  departmentId?: string | null
  departmentName?: string | null
  code: string
  name: string
  jobId: string
  jobTitle: string
  gradeId: string
  gradeCode: string
  gradeName: string
  parentPositionId?: string | null
  parentPositionName?: string | null
  budgetHeadcount: number
  filledHeadcount: number
  isActive: boolean
}

export interface JobPositionOverview {
  jobFamilies: LookupItem[]
  jobFunctions: LookupItem[]
  jobs: JobDto[]
  grades: GradeDto[]
  positions: PositionDto[]
}

export interface PositionOccupant {
  employeeId: string
  employeeNo: string
  fullName: string
  employmentType?: string | null
  joinDate: string
}

export interface PositionHierarchyNode {
  id: string
  companyId: string
  companyName: string
  departmentId?: string | null
  departmentName?: string | null
  code: string
  name: string
  jobTitle: string
  gradeCode: string
  gradeName: string
  gradeLevel: number
  parentPositionId?: string | null
  budgetHeadcount: number
  filledHeadcount: number
  isActive: boolean
  occupants: PositionOccupant[]
  children: PositionHierarchyNode[]
}

export interface PositionHierarchyHistory {
  id: string
  positionCode: string
  positionName: string
  parentPositionCode: string
  parentPositionName: string
  startDate: string
  endDate?: string | null
  isActive: boolean
}

export interface PositionHierarchyOverview {
  roots: PositionHierarchyNode[]
  totalPositions: number
  totalBudgetHeadcount: number
  totalFilledHeadcount: number
  vacantSlots: number
  recentHistories: PositionHierarchyHistory[]
}

export interface EmployeeListItem {
  id: string
  companyId: string
  companyCode: string
  companyName: string
  employeeNo: string
  fullName: string
  gender: string
  emailCompany?: string | null
  mobileNo?: string | null
  departmentName?: string | null
  positionName?: string | null
  gradeCode?: string | null
  employmentTypeName?: string | null
  employmentStatusName?: string | null
  workLocationName?: string | null
  taxStatus: string
  hireDate: string
  hasEssAccount: boolean
  isActive: boolean
}

export interface PersonalDetailDto {
  ktpNumber?: string | null
  passportNo?: string | null
  passportExpiry?: string | null
  npwp?: string | null
  bpjsKesehatanNo?: string | null
  bpjsTkNo?: string | null
  drivingLicenseNo?: string | null
  visaNo?: string | null
  kitasNo?: string | null
  taxStatus: string
}

export interface EmployeeContactDto {
  id: string
  emailPersonal?: string | null
  emailCompany?: string | null
  mobileNo?: string | null
  emergencyContactName?: string | null
  emergencyRelation?: string | null
  emergencyPhone?: string | null
  isPrimary: boolean
}

export interface EmployeeAddressDto {
  id: string
  addressTypeName: string
  addressLine1: string
  addressLine2?: string | null
  cityName?: string | null
  provinceName?: string | null
  countryName?: string | null
  postalCode?: string | null
  isPrimary: boolean
}

export interface EmployeeDependentDto {
  id: string
  fullName: string
  relationship: string
  gender: string
  dateOfBirth?: string | null
  nationalIdNo?: string | null
  isTaxDependent: boolean
  isBpjsCovered: boolean
}

export interface EmployeeEducationDto {
  id: string
  degree: string
  institutionName: string
  major?: string | null
  startYear?: number | null
  graduationYear?: number | null
  gpa?: number | null
}

export interface EmployeeExperienceDto {
  id: string
  companyName: string
  jobTitle: string
  startDate: string
  endDate?: string | null
  summary?: string | null
}

export interface EmploymentSummaryDto {
  id: string
  companyId: string
  companyName: string
  employmentTypeId: string
  employmentTypeName: string
  employmentStatusId: string
  employmentStatusName: string
  departmentId: string
  departmentName: string
  positionId: string
  positionName: string
  gradeCode: string
  workLocationId?: string | null
  workLocationName?: string | null
  joinDate: string
  contractStartDate?: string | null
  contractEndDate?: string | null
  isPrimary: boolean
}

export interface EmployeeMovementItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNo: string
  employeeName: string
  movementType: string
  effectiveDate: string
  fromCompanyName?: string | null
  toCompanyId: string
  toCompanyName: string
  fromDepartmentName?: string | null
  toDepartmentId: string
  toDepartmentName: string
  fromPositionName?: string | null
  toPositionId: string
  toPositionName: string
  reason?: string | null
  isAppliedToEmployment: boolean
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  submittedBy?: string | null
  finalizedBy?: string | null
  statusRemarks?: string | null
  createdAt: string
  canCurrentUserApprove: boolean
}

export interface Employee360 {
  id: string
  companyId: string
  companyName: string
  userId?: string | null
  linkedUsername?: string | null
  employeeNo: string
  fullName: string
  nickName?: string | null
  gender: string
  dateOfBirth?: string | null
  placeOfBirth?: string | null
  nationalityId?: string | null
  nationalityName?: string | null
  religionId?: string | null
  religionName?: string | null
  maritalStatusId?: string | null
  maritalStatusName?: string | null
  bloodType?: string | null
  hireDate: string
  isActive: boolean
  personalDetail: PersonalDetailDto
  primaryContact?: EmployeeContactDto | null
  addresses: EmployeeAddressDto[]
  dependents: EmployeeDependentDto[]
  educations: EmployeeEducationDto[]
  experiences: EmployeeExperienceDto[]
  activeEmployment?: EmploymentSummaryDto | null
  movements: EmployeeMovementItem[]
}

export interface EmployeeMovementListResult {
  pageData: PagedResponse<EmployeeMovementItem>
  counts: { draft: number; pending: number; approved: number; rejected: number; void: number }
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}
