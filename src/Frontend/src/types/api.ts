export interface ApiResponse<T> {
  success: boolean
  message: string
  data: T
  errorCode?: string | null
  errors?: Record<string, string[]> | null
  timestamp: string
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface ClientBranding {
  appName: string
  appTagline: string
  logoText: string
  logoUrl?: string | null
  primaryColor: string
  secondaryColor: string
  defaultTheme: 'light' | 'dark' | string
  skin: 'default' | 'bordered' | string
  footerCopyright: string
}

export interface PublicClientInfo {
  clientId: string
  clientCode: string
  clientName: string
  edition: string
  environmentLabel: string
  databaseProvider: string
  branding: ClientBranding
  modules: Record<string, boolean>
  featureFlags: Record<string, boolean>
  activeCustomizations: string[]
}

export interface NavigationMenuItem {
  id: string
  parentId?: string | null
  code: string
  title: string
  sectionTitle?: string | null
  icon?: string | null
  routePath?: string | null
  permissionCode?: string | null
  requiredModule?: string | null
  badgeText?: string | null
  badgeColor?: string | null
  sortOrder: number
  children: NavigationMenuItem[]
}

export interface CurrentUserSession {
  id: string
  username: string
  email: string
  fullName: string
  jobTitle?: string | null
  avatarUrl?: string | null
  roles: string[]
  permissions: string[]
  menus: NavigationMenuItem[]
}

export interface AuthResponse {
  accessToken: string
  refreshToken: string
  accessTokenExpiresAt: string
  user: CurrentUserSession
}

export interface UserRoleBadge {
  id: string
  code: string
  name: string
  accentColor?: string | null
}

export interface UserListItem {
  id: string
  username: string
  email: string
  fullName: string
  jobTitle?: string | null
  phoneNumber?: string | null
  avatarUrl?: string | null
  isActive: boolean
  isSystemUser: boolean
  lastLoginAt?: string | null
  createdAt: string
  roles: UserRoleBadge[]
}

export interface RoleSummary {
  id: string
  code: string
  name: string
  description?: string | null
  accentColor?: string | null
  isSystemRole: boolean
  isDefault: boolean
  dataScope?: string
  userCount: number
  permissionCount: number
  menuCount: number
  sampleUsers: string[]
}

export interface RoleDetail {
  id: string
  code: string
  name: string
  description?: string | null
  accentColor?: string | null
  isSystemRole: boolean
  isDefault: boolean
  dataScope?: string
  permissionIds: string[]
  menuIds: string[]
}

export interface PermissionItem {
  id: string
  code: string
  group: string
  name: string
  description?: string | null
  requiredModule?: string | null
  isModuleEnabled: boolean
}

export interface PermissionGroup {
  group: string
  permissions: PermissionItem[]
}

export interface MenuManageItem {
  id: string
  parentId?: string | null
  code: string
  title: string
  sectionTitle?: string | null
  icon?: string | null
  routePath?: string | null
  permissionCode?: string | null
  requiredModule?: string | null
  badgeText?: string | null
  badgeColor?: string | null
  sortOrder: number
  isVisible: boolean
  isSystemMenu: boolean
  isModuleEnabled: boolean
  requiresApproval: boolean
  approvalStepCount: number
  children: MenuManageItem[]
}

export type ApprovalStatus = 'Draft' | 'Pending' | 'Approved' | 'Rejected' | 'Void'

export interface MenuApprovalStep {
  id?: string
  stepOrder: number
  stepName: string
  approverType?: 'Role' | 'User' | 'DirectManager' | 'ManagerLevel' | 'OrgUnitHead' | string
  approverLevel?: number | null
  approverOrgUnitTypeCode?: string | null
  approverRoleId?: string | null
  approverRoleCode?: string | null
  approverRoleName?: string | null
  approverUserId?: string | null
  approverUserName?: string | null
  isMandatory: boolean
}

export interface MenuApprovalRule {
  menuId: string
  menuCode: string
  menuTitle: string
  requiresApproval: boolean
  steps: MenuApprovalStep[]
}

export interface ApprovalInboxItem {
  instanceId: string
  menuCode: string
  menuTitle: string
  entityName: string
  entityId: string
  documentNumber: string
  documentTitle: string
  documentSummary?: string | null
  routePath?: string | null
  status: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  currentStepName?: string | null
  currentApproverLabel?: string | null
  requestedByName: string
  requestedAt: string
  completedAt?: string | null
  finalRemarks?: string | null
  canCurrentUserAct: boolean
}

export interface ApprovalInstanceStep {
  id: string
  stepOrder: number
  stepName: string
  approverRoleName?: string | null
  approverUserName?: string | null
  stepStatus: ApprovalStatus
  actionByName?: string | null
  actionAt?: string | null
  comments?: string | null
}

export interface ApprovalActionLog {
  id: string
  stepOrder?: number | null
  actionType: string
  fromStatus: ApprovalStatus
  toStatus: ApprovalStatus
  actorName: string
  comments?: string | null
  createdAt: string
}

export interface ApprovalInstanceDetail {
  instanceId: string
  menuCode: string
  menuTitle: string
  entityName: string
  entityId: string
  documentNumber: string
  documentTitle: string
  documentSummary?: string | null
  status: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  requestedByName: string
  requestedAt: string
  completedAt?: string | null
  completedByName?: string | null
  finalRemarks?: string | null
  canCurrentUserAct: boolean
  steps: ApprovalInstanceStep[]
  logs: ApprovalActionLog[]
}

export interface PurchaseRequestItem {
  id: string
  documentNumber: string
  title: string
  department: string
  vendorName: string
  totalAmount: number
  currency: string
  notes?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  submittedAt?: string | null
  submittedBy?: string | null
  finalizedAt?: string | null
  finalizedBy?: string | null
  statusRemarks?: string | null
  createdAt: string
  createdBy?: string | null
  canCurrentUserApprove: boolean
}

export interface PurchaseRequestSummaryCounts {
  draft: number
  pending: number
  approved: number
  rejected: number
  void: number
}

export interface PurchaseRequestListResult {
  pageData: PagedResponse<PurchaseRequestItem>
  counts: PurchaseRequestSummaryCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface AuditLogItem {
  id: string
  clientCode: string
  userId?: string | null
  userName?: string | null
  action: string
  entityName: string
  entityId: string
  oldValues?: string | null
  newValues?: string | null
  affectedColumns?: string | null
  ipAddress?: string | null
  createdAt: string
}

export interface DashboardStats {
  totalUsers: number
  activeUsers: number
  totalRoles: number
  totalPermissions: number
  totalMenus: number
  enabledModulesCount: number
  totalModulesCount: number
  auditEventsLast24Hours: number
  welcomeSubtitle: string
  clientHighlights: string[]
  recentActivities: {
    id: string
    action: string
    entityName: string
    userName?: string | null
    createdAt: string
  }[]
  roleDistribution: {
    roleName: string
    accentColor?: string | null
    userCount: number
  }[]
}

// =============================================================================
// HRIS Phase 1 Core Types
// =============================================================================
export interface LegalEntityItem {
  id: string
  code: string
  name: string
  taxId?: string | null
  address?: string | null
  isDefault: boolean
  isActive: boolean
}

export interface WorkLocationItem {
  id: string
  legalEntityId: string
  legalEntityName: string
  code: string
  name: string
  address?: string | null
  timeZone: string
  latitude?: number | null
  longitude?: number | null
  geofenceRadiusMeters: number
  isActive: boolean
}

export interface OrgUnitTypeItem {
  id: string
  code: string
  name: string
  levelOrder: number
  isActive: boolean
}

export interface OrgUnitItem {
  id: string
  parentId?: string | null
  orgUnitTypeId: string
  orgUnitTypeCode: string
  orgUnitTypeName: string
  levelOrder: number
  legalEntityId: string
  legalEntityName: string
  code: string
  name: string
  costCenterCode?: string | null
  headEmployeeId?: string | null
  headEmployeeName?: string | null
  hierarchyPath: string
  effectiveFrom: string
  effectiveTo?: string | null
  isActive: boolean
  employeeCount: number
}

export interface JobGradeItem {
  id: string
  code: string
  name: string
  levelRank: number
  minSalary?: number | null
  maxSalary?: number | null
  description?: string | null
  isActive: boolean
}

export interface JobPositionItem {
  id: string
  code: string
  title: string
  defaultOrgUnitId?: string | null
  defaultOrgUnitName?: string | null
  defaultJobGradeId?: string | null
  defaultJobGradeName?: string | null
  isActive: boolean
}

export interface EmployeeStatusCounts {
  total: number
  active: number
  probation: number
  resigned: number
  expiringContracts: number
}

export interface EmployeeListItem {
  id: string
  employeeNumber: string
  attendanceDevicePin?: string | null
  userId?: string | null
  fullName: string
  email?: string | null
  phone?: string | null
  joinDate: string
  employmentStatus: string
  employmentType: string
  legalEntityName?: string | null
  orgUnitName?: string | null
  workLocationName?: string | null
  jobPositionTitle?: string | null
  jobGradeName?: string | null
  directManagerName?: string | null
  activeContractEndDate?: string | null
  customAttributes: Record<string, any>
}

export interface EmployeeListResult {
  pageData: PagedResponse<EmployeeListItem>
  counts: EmployeeStatusCounts
  effectiveDataScope: string
}

export interface EmployeeAssignmentItem {
  id: string
  employeeId: string
  effectiveFrom: string
  effectiveTo?: string | null
  changeReason: string
  legalEntityId: string
  legalEntityName: string
  orgUnitId: string
  orgUnitName: string
  workLocationId: string
  workLocationName: string
  jobPositionId: string
  jobPositionTitle: string
  jobGradeId?: string | null
  jobGradeName?: string | null
  directManagerEmployeeId?: string | null
  directManagerName?: string | null
  matrixManagerEmployeeId?: string | null
  matrixManagerName?: string | null
  notes?: string | null
  isCurrent: boolean
}

export interface EmployeeContractItem {
  id: string
  employeeId: string
  contractNumber: string
  contractType: string
  startDate: string
  endDate?: string | null
  probationEndDate?: string | null
  status: string
  notes?: string | null
  daysRemaining?: number | null
}

export interface ExpiringContractItem {
  contractId: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  orgUnitName?: string | null
  contractNumber: string
  contractType: string
  endDate: string
  daysRemaining: number
}

export interface EmployeeDetail {
  id: string
  employeeNumber: string
  attendanceDevicePin?: string | null
  userId?: string | null
  linkedUsername?: string | null
  fullName: string
  preferredName?: string | null
  email?: string | null
  phone?: string | null
  gender?: string | null
  dateOfBirth?: string | null
  nationalId?: string | null
  taxId?: string | null
  ptkpStatus?: string | null
  bankName?: string | null
  bankAccountNumber?: string | null
  bankAccountHolder?: string | null
  sensitiveDataMasked: boolean
  joinDate: string
  resignDate?: string | null
  employmentStatus: string
  employmentType: string
  customAttributes: Record<string, any>
  currentAssignment?: EmployeeAssignmentItem | null
  assignments: EmployeeAssignmentItem[]
  contracts: EmployeeContractItem[]
}

export interface CustomFieldDefinition {
  id: string
  entityType: string
  fieldKey: string
  label: string
  sectionName: string
  dataType: 'Text' | 'Number' | 'Date' | 'Select' | 'Boolean' | string
  options: string[]
  isRequired: boolean
  isVisibleInList: boolean
  sortOrder: number
  isActive: boolean
}

export interface ApprovalDelegationItem {
  id: string
  delegatorUserId: string
  delegatorName: string
  delegateUserId: string
  delegateName: string
  startDate: string
  endDate: string
  menuCode?: string | null
  reason?: string | null
  isActive: boolean
  isCurrentlyEffective: boolean
}

// =============================================================================
// HRIS Phase 2 Time, Roster, Attendance, Leave Ledger & Overtime Types
// =============================================================================
export interface ShiftDefinitionItem {
  id: string
  code: string
  name: string
  shiftMode: string
  startTime: string
  endTime: string
  isCrossMidnight: boolean
  coreStartTime?: string | null
  coreEndTime?: string | null
  requiredWorkMinutes: number
  breakMinutes: number
  autoDeductBreakAfterMinutes: number
  checkInWindowBeforeMinutes: number
  checkOutWindowAfterMinutes: number
  lateGraceMinutes: number
  earlyLeaveGraceMinutes: number
  halfDayThresholdMinutes: number
  isNightShift: boolean
  colorHex: string
  isActive: boolean
}

export interface WorkScheduleDayItem {
  dayIndex: number
  dayType: string
  shiftDefinitionId?: string | null
  shiftCode?: string | null
  shiftName?: string | null
  colorHex?: string | null
}

export interface WorkScheduleItem {
  id: string
  code: string
  name: string
  workWeekType: string
  cycleLengthDays: number
  referenceAnchorDate: string
  overtimePolicyId?: string | null
  overtimePolicyName?: string | null
  isActive: boolean
  days: WorkScheduleDayItem[]
}

export interface RosterDayCell {
  workDate: string
  dayType: string
  shiftDefinitionId?: string | null
  shiftCode?: string | null
  shiftName?: string | null
  colorHex?: string | null
  isOverride: boolean
  holidayName?: string | null
}

export interface RosterEmployeeRow {
  employeeId: string
  employeeNumber: string
  employeeName: string
  orgUnitName?: string | null
  scheduleCode?: string | null
  cycleOffsetDays: number
  days: RosterDayCell[]
}

export interface HolidayItem {
  id: string
  holidayDate: string
  name: string
  holidayType: string
  legalEntityId?: string | null
  legalEntityName?: string | null
  workLocationId?: string | null
  workLocationName?: string | null
  reducesAnnualLeave: boolean
}

export interface AttendanceDeviceItem {
  id: string
  serialNumber: string
  name: string
  workLocationId: string
  workLocationName: string
  vendorType: string
  apiKeyPrefix: string
  debounceSeconds: number
  lastHeartbeatAtUtc?: string | null
  lastSyncAtUtc?: string | null
  isOnline: boolean
  isActive: boolean
}

export interface AttendanceDeviceCreated {
  device: AttendanceDeviceItem
  plainTextApiKey: string
}

export interface PunchIngestResult {
  clientEventId: string
  status: string
  message?: string | null
  rawLogId?: string | null
  attributedWorkDate?: string | null
  isWithinGeofence?: boolean | null
  distanceMeters?: number | null
  anomalyFlags: string[]
}

export interface RawLogItem {
  id: string
  clientEventId: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  deviceName?: string | null
  source: string
  punchTimeUtc: string
  timeZone: string
  punchDirection: string
  latitude?: number | null
  longitude?: number | null
  distanceMeters?: number | null
  isWithinGeofence?: boolean | null
  isMockLocationSuspected: boolean
  livenessScore?: number | null
  isOfflineSynced: boolean
  ingestedAtUtc: string
  notes?: string | null
}

export interface DailySummaryItem {
  id: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  orgUnitName?: string | null
  workDate: string
  shiftCode?: string | null
  shiftName?: string | null
  dayType: string
  plannedStartUtc?: string | null
  plannedEndUtc?: string | null
  actualCheckInUtc?: string | null
  actualCheckOutUtc?: string | null
  lateMinutes: number
  earlyLeaveMinutes: number
  workedMinutes: number
  breakMinutes: number
  approvedOvertimeMinutes: number
  overtimeIndexUnits: number
  overtimeMealAllowanceEligible: boolean
  toilEarnedHours: number
  attendanceStatus: string
  anomalyFlags: string[]
  isLockedForPayroll: boolean
}

export interface AttendanceStatusCounts {
  total: number
  present: number
  late: number
  absent: number
  onLeave: number
  incomplete: number
  anomalies: number
}

export interface DailyAttendanceListResult {
  pageData: PagedResponse<DailySummaryItem>
  counts: AttendanceStatusCounts
}

export interface AttendanceDeltaAdjustmentItem {
  id: string
  workDate: string
  deltaWorkedMinutes: number
  deltaLateMinutes: number
  deltaOvertimeIndexUnits: number
  deltaToilEarnedHours: number
  previousStatus: string
  newStatus: string
  reason: string
  createdAtUtc: string
  createdBy?: string | null
}

export interface DailyInspectorData {
  summary?: DailySummaryItem | null
  rawLogs: RawLogItem[]
  deltas: AttendanceDeltaAdjustmentItem[]
}

export interface AttendanceCorrectionItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  workDate: string
  requestedCheckInUtc?: string | null
  requestedCheckOutUtc?: string | null
  reason: string
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface LeaveTypeItem {
  id: string
  code: string
  name: string
  isPaid: boolean
  deductsBalance: boolean
  allowHalfDay: boolean
  requiresAttachment: boolean
  attachmentRequiredAfterDays?: number | null
  includeRestDaysInCount: boolean
  maxConsecutiveDays?: number | null
  colorHex: string
  isActive: boolean
}

export interface LeavePolicyItem {
  id: string
  leaveTypeId: string
  leaveTypeName: string
  code: string
  name: string
  accrualMethod: string
  entitlementDaysPerYear: number
  minTenureMonths: number
  maxCarryOverDays: number
  carryOverExpiryMonths: number
  allowNegativeBalance: boolean
  maxNegativeDays: number
  isDefault: boolean
  isActive: boolean
}

export interface LeaveBalanceItem {
  employeeId: string
  leaveTypeId: string
  leaveTypeCode: string
  leaveTypeName: string
  colorHex: string
  deductsBalance: boolean
  totalCredited: number
  totalUsed: number
  pendingReserved: number
  availableBalance: number
}

export interface LeaveLedgerEntryItem {
  id: string
  employeeId: string
  leaveTypeId: string
  leaveTypeName: string
  transactionType: string
  daysDelta: number
  effectiveDate: string
  expiryDate?: string | null
  referenceKey: string
  notes?: string | null
  createdAtUtc: string
  createdBy?: string | null
}

export interface LeaveRequestItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  leaveTypeId: string
  leaveTypeCode: string
  leaveTypeName: string
  colorHex: string
  startDate: string
  endDate: string
  isHalfDay: boolean
  halfDaySession?: string | null
  totalDays: number
  reason: string
  delegateEmployeeId?: string | null
  delegateEmployeeName?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface OvertimePolicyItem {
  id: string
  code: string
  name: string
  calculationMode: string
  tierRulesJson: string
  dailyCapHours: number
  weeklyCapHours: number
  mealAllowanceThresholdHours: number
  minOvertimeMinutes: number
  roundingMinutes: number
  allowToilConversion: boolean
  toilConversionRatio: number
  toilExpiryDays: number
  requireActualPunchMatch: boolean
  isDefault: boolean
  isActive: boolean
}

export interface OvertimeRequestItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  overtimePolicyId: string
  overtimePolicyName: string
  workDate: string
  startTimeUtc: string
  endTimeUtc: string
  plannedMinutes: number
  actualMatchedMinutes: number
  approvedMinutes: number
  dayType: string
  calculatedIndexUnits: number
  compensationMode: string
  toilHoursCredited: number
  mealAllowanceEligible: boolean
  exceedsRegulatoryCap: boolean
  capWarningMessage?: string | null
  reason: string
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

// =============================================================================
// HRIS Phase 3 Flexible Payroll & Indonesia Statutory Compliance Types
// =============================================================================
export interface SalaryComponentItem {
  id: string
  code: string
  name: string
  componentType: 'Earning' | 'Deduction' | 'EmployerContribution' | 'BenefitInKind' | string
  calculationType: 'FixedAmount' | 'PercentageOfBase' | 'Formula' | 'SystemAuto' | string
  formulaExpression?: string | null
  isFixedWage: boolean
  isTaxablePph21: boolean
  taxIncomeCategory: 'Regular' | 'Irregular' | string
  isBpjsBase: boolean
  isProrated: boolean
  glAccountDebit?: string | null
  glAccountCredit?: string | null
  sortOrder: number
  isSystemComponent: boolean
  isActive: boolean
}

export interface FormulaPreviewResult {
  isValid: boolean
  result: number
  errorMessage?: string | null
  availableVariables: string[]
}

export interface StatutoryRuleVersionItem {
  id: string
  countryCode: string
  ruleCategory: string
  versionCode: string
  effectiveFrom: string
  effectiveTo?: string | null
  configJson: string
  description?: string | null
  isActive: boolean
}

export interface Pph21SimulationResult {
  terCategory: string
  terRatePercent: number
  bpjsKesEmployee: number
  bpjsJhtEmployee: number
  bpjsJpEmployee: number
  bpjsKesEmployer: number
  bpjsJkkEmployer: number
  bpjsJkmEmployer: number
  bpjsJhtEmployer: number
  bpjsJpEmployer: number
  taxAllowanceGrossUp: number
  taxableGross: number
  pph21Amount: number
  estimatedNetPay: number
  calculationSummary: string
}

export interface EmployeeCompensationSummary {
  employeeId: string
  employeeNumber: string
  employeeName: string
  orgUnitName?: string | null
  jobPositionTitle?: string | null
  ptkpStatus?: string | null
  currentCompensationId?: string | null
  effectiveFrom?: string | null
  taxCalculationMethod: string
  jkkRiskGroup: number
  basicSalary: number
  fixedAllowances: number
  totalFixedWage: number
  participatesBpjsKesehatan: boolean
  participatesBpjsJht: boolean
  participatesBpjsJp: boolean
}

export interface EmployeeCompensationLineItem {
  salaryComponentId: string
  componentCode: string
  componentName: string
  componentType: string
  isFixedWage: boolean
  amount: number
  customFormulaOverride?: string | null
}

export interface EmployeeCompensationDetail {
  id: string
  employeeId: string
  effectiveFrom: string
  effectiveTo?: string | null
  changeReason: string
  taxCalculationMethod: string
  isNpwpRegistered: boolean
  jkkRiskGroup: number
  participatesBpjsKesehatan: boolean
  participatesBpjsJht: boolean
  participatesBpjsJp: boolean
  currency: string
  notes?: string | null
  isCurrent: boolean
  lines: EmployeeCompensationLineItem[]
}

export interface RecurringAdjustmentItem {
  id: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  salaryComponentId: string
  componentCode: string
  componentName: string
  componentType: string
  amount: number
  startYearMonth: string
  endYearMonth?: string | null
  remainingInstallments?: number | null
  notes?: string | null
  isActive: boolean
}

export interface PayrollPeriodItem {
  id: string
  code: string
  name: string
  year: number
  month: number
  attendanceStartDate: string
  attendanceEndDate: string
  payDate: string
  isClosed: boolean
}

export interface PayrollRunItem {
  id: string
  documentNumber: string
  payrollPeriodId: string
  periodCode: string
  periodName: string
  payDate: string
  legalEntityId?: string | null
  legalEntityName?: string | null
  runType: string
  runStatus: string
  employeeCount: number
  totalGrossEarnings: number
  totalDeductions: number
  totalPph21: number
  totalEmployerContributions: number
  totalNetPay: number
  calculatedAtUtc?: string | null
  lockedAtUtc?: string | null
  lockedBy?: string | null
  notes?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface PayrollRunItemLine {
  id: string
  componentCode: string
  componentName: string
  componentType: string
  amount: number
  isTaxablePph21: boolean
  glAccountDebit?: string | null
  glAccountCredit?: string | null
  formulaNote?: string | null
}

export interface PayrollEmployeePayslip {
  id: string
  payrollRunId: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  legalEntityName?: string | null
  orgUnitName?: string | null
  costCenterCode?: string | null
  jobPositionTitle?: string | null
  ptkpStatus: string
  taxId?: string | null
  bankName?: string | null
  bankAccountNumber?: string | null
  bankAccountHolder?: string | null
  taxCalculationMethod: string
  terCategory: string
  terRatePercent: number
  prorateFactor: number
  attendanceDays: number
  absentDays: number
  unpaidLeaveDays: number
  lateMinutes: number
  overtimeIndexUnits: number
  overtimeMealCount: number
  retroDeltaCount: number
  basicSalary: number
  fixedAllowances: number
  variableEarnings: number
  overtimePay: number
  retroPay: number
  taxAllowanceGrossUp: number
  grossEarnings: number
  bpjsKesEmployee: number
  bpjsJhtEmployee: number
  bpjsJpEmployee: number
  pph21Amount: number
  otherDeductions: number
  totalDeductions: number
  bpjsKesEmployer: number
  bpjsJkkEmployer: number
  bpjsJkmEmployer: number
  bpjsJhtEmployer: number
  bpjsJpEmployer: number
  totalEmployerContributions: number
  netPay: number
  ytdGrossBefore: number
  ytdPph21Before: number
  calculationTraceJson?: string | null
  lines: PayrollRunItemLine[]
}

export interface AdHocPayrollInput {
  id: string
  payrollRunId: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  salaryComponentId: string
  componentCode: string
  componentName: string
  componentType: string
  amount: number
  notes?: string | null
}

export interface PayrollGlJournalLine {
  id: string
  legalEntityId?: string | null
  costCenterCode?: string | null
  accountCode: string
  accountName: string
  entryType: string
  amount: number
  description?: string | null
}

export interface PayrollRunDetail {
  run: PayrollRunItem
  items: PayrollEmployeePayslip[]
  adHocInputs: AdHocPayrollInput[]
  glLines: PayrollGlJournalLine[]
  glTotalDebit: number
  glTotalCredit: number
  isGlBalanced: boolean
  unlockedAttendanceCount?: number
  unappliedRetroDeltaCount?: number
  previousRunNetPay?: number | null
  netPayVariancePercent?: number | null
}

export interface MyPayslipSummary {
  runId: string
  itemId: string
  periodCode: string
  periodName: string
  runType: string
  payDate: string
  grossEarnings: number
  totalDeductions: number
  pph21Amount: number
  netPay: number
}

export interface BankExportTemplateItem {
  id: string
  code: string
  bankName: string
  delimiter: string
  includeHeader: boolean
  columnsConfigJson: string
  isDefault: boolean
}

// =============================================================================
// HRIS Phase 4 Wave 4.1: Secure Files, Reimbursement & Employee Loans Types
// =============================================================================
export interface StoredFileItem {
  id: string
  entityType: string
  ownerEmployeeId?: string | null
  originalFileName: string
  contentType: string
  fileSizeBytes: number
  sha256Hash: string
  createdAt: string
}

export interface ReimbursementTypeItem {
  id: string
  code: string
  name: string
  limitPeriod: string
  defaultLimitAmount: number
  requiresReceipt: boolean
  maxBackdateDays: number
  disbursementMode: string
  salaryComponentId?: string | null
  isTaxablePph21: boolean
  isActive: boolean
}

export interface ReimbursementQuotaItem {
  employeeId: string
  reimbursementTypeId: string
  typeCode: string
  typeName: string
  limitPeriod: string
  disbursementMode: string
  requiresReceipt: boolean
  quotaLimit: number
  usedAmount: number
  pendingReserved: number
  remainingAmount: number
}

export interface ReimbursementClaimItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  reimbursementTypeId: string
  typeCode: string
  typeName: string
  claimDate: string
  totalClaimedAmount: number
  totalApprovedAmount: number
  disbursementMode: string
  paymentStatus: string
  payrollRunId?: string | null
  paidAtUtc?: string | null
  paidReference?: string | null
  notes?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface ReimbursementReceiptItem {
  id: string
  transactionDate: string
  merchantName: string
  receiptNumber?: string | null
  description: string
  claimedAmount: number
  approvedAmount: number
  receiptFileId?: string | null
  reviewerRemarks?: string | null
}

export interface ReimbursementClaimDetail {
  claim: ReimbursementClaimItem
  items: ReimbursementReceiptItem[]
}

export interface LoanPolicyItem {
  id: string
  code: string
  name: string
  maxLoanAmount: number
  maxLoanMultiplierOfBasic: number
  maxTenorMonths: number
  minTenureMonths: number
  allowedEmploymentTypes: string
  interestType: string
  annualInterestRatePercent: number
  maxDsrPercent: number
  deductionComponentId?: string | null
  isActive: boolean
}

export interface LoanInstallmentItem {
  id: string
  installmentNumber: number
  dueYearMonth: string
  principalComponent: number
  interestComponent: number
  totalAmount: number
  balanceAfter: number
  status: string
  paidInPayrollRunId?: string | null
  paidAtUtc?: string | null
  notes?: string | null
}

export interface LoanSimulationResult {
  principalAmount: number
  interestType: string
  annualInterestRatePercent: number
  tenorMonths: number
  totalInterestAmount: number
  totalRepayableAmount: number
  monthlyInstallmentAmount: number
  fixedWage: number
  existingMonthlyInstallments: number
  dsrPercent: number
  maxDsrPercent: number
  isEligible: boolean
  ineligibilityReason?: string | null
  schedule: LoanInstallmentItem[]
}

export interface EmployeeLoanItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNumber: string
  employeeName: string
  loanPolicyId: string
  policyCode: string
  policyName: string
  principalAmount: number
  interestType: string
  annualInterestRatePercent: number
  tenorMonths: number
  totalInterestAmount: number
  totalRepayableAmount: number
  monthlyInstallmentAmount: number
  startDeductionYearMonth: string
  reason: string
  loanStatus: string
  disbursedAtUtc?: string | null
  disbursedBy?: string | null
  remainingBalance: number
  recurringAdjustmentId?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface EmployeeLoanDetail {
  loan: EmployeeLoanItem
  installments: LoanInstallmentItem[]
}
