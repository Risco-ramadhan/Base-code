import type { ApprovalStatus, PagedResponse } from './api'

export interface WorkflowStatusCounts {
  draft: number
  pending: number
  approved: number
  rejected: number
  void: number
}

export interface ShiftDto {
  id: string
  companyId: string
  companyName: string
  code: string
  name: string
  startTime: string
  endTime: string
  breakMinutes: number
  graceLateMinutes: number
  isOvernight: boolean
  isActive: boolean
}

export interface HolidayDto {
  id: string
  holidayCalendarId: string
  holidayDate: string
  name: string
  holidayType: string
  isPaid: boolean
}

export interface HolidayCalendarDto {
  id: string
  year: number
  name: string
  isDefault: boolean
  holidays: HolidayDto[]
}

export interface LeaveTypeDto {
  id: string
  code: string
  name: string
  category: string
  isPaid: boolean
  deductsBalance: boolean
  requiresAttachment: boolean
  defaultQuotaDays: number
  isActive: boolean
}

export interface LeavePolicyDto {
  id: string
  companyId: string
  companyName: string
  leaveTypeId: string
  leaveTypeName: string
  quotaDays: number
  carryForwardAllowed: boolean
  maxCarryForwardDays: number
  expiryMonth: number
}

export interface TimeLeaveSetupDto {
  shifts: ShiftDto[]
  holidayCalendars: HolidayCalendarDto[]
  leaveTypes: LeaveTypeDto[]
  leavePolicies: LeavePolicyDto[]
}

export interface DailyAttendanceDto {
  id: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyId: string
  companyName: string
  workDate: string
  shiftCode?: string | null
  shiftName?: string | null
  scheduledIn?: string | null
  scheduledOut?: string | null
  actualIn?: string | null
  actualOut?: string | null
  lateMinutes: number
  earlyOutMinutes: number
  workMinutes: number
  overtimeMinutes: number
  attendanceStatus: string
  isWithinGeofence: boolean
  isLockedForPayroll: boolean
  notes?: string | null
}

export interface MyTodayAttendanceDto {
  employeeId?: string | null
  employeeNo?: string | null
  employeeName?: string | null
  companyName?: string | null
  workLocationName?: string | null
  locationLatitude?: number | null
  locationLongitude?: number | null
  geofenceRadiusMeters: number
  shiftName?: string | null
  shiftHours?: string | null
  todayRecord?: DailyAttendanceDto | null
}

export interface AttendanceCorrectionItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyName: string
  workDate: string
  requestedIn?: string | null
  requestedOut?: string | null
  reason: string
  isAppliedToAttendance: boolean
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface AttendanceCorrectionListResult {
  pageData: PagedResponse<AttendanceCorrectionItem>
  counts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface OvertimeRequestItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyName: string
  workDate: string
  startTime: string
  endTime: string
  durationHours: number
  overtimeType: string
  reason: string
  isAppliedToAttendance: boolean
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface OvertimeListResult {
  pageData: PagedResponse<OvertimeRequestItem>
  counts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface LeaveBalanceDto {
  id: string
  employeeId: string
  employeeNo: string
  employeeName: string
  leaveTypeId: string
  leaveTypeCode: string
  leaveTypeName: string
  periodYear: number
  entitlement: number
  carryForward: number
  taken: number
  pendingReserved: number
  availableBalance: number
}

export interface LeaveLedgerItem {
  id: string
  entryType: string
  daysDelta: number
  balanceAfter: number
  notes?: string | null
  actorName: string
  createdAt: string
}

export interface LeaveRequestItem {
  id: string
  documentNumber: string
  employeeId: string
  employeeNo: string
  employeeName: string
  companyName: string
  leaveTypeId: string
  leaveTypeCode: string
  leaveTypeName: string
  startDate: string
  endDate: string
  dayPortion: string
  totalDays: number
  reason: string
  attachmentUrl?: string | null
  isBalanceReserved: boolean
  isBalanceCommitted: boolean
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  statusRemarks?: string | null
  canCurrentUserApprove: boolean
}

export interface LeaveRequestListResult {
  pageData: PagedResponse<LeaveRequestItem>
  counts: WorkflowStatusCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}
