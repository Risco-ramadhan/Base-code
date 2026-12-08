import type { ApprovalStatus, PagedResponse } from './api'

export interface MiStatusCounts {
  draft: number
  pending: number
  approved: number
  rejected: number
  void: number
  total: number
}

export interface MiListResult<T> {
  page: PagedResponse<T>
  counts: MiStatusCounts
  requiresApproval: boolean
  approvalStepCount: number
}

export interface MiLookupOption {
  id: string
  code: string
  name: string
  extra?: string | null
}

export interface MiBulkActionItemResult {
  id: string
  documentNumber?: string | null
  success: boolean
  message: string
  newStatus?: ApprovalStatus | null
}

export interface MiBulkActionResult {
  totalRequested: number
  succeededCount: number
  failedCount: number
  results: MiBulkActionItemResult[]
}

export interface MiWorkflowBase {
  id: string
  documentNumber: string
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
  updatedAt?: string | null
  updatedBy?: string | null
  canCurrentUserApprove: boolean
}

export interface ActiveCompanySummary {
  id?: string | null
  code?: string | null
  name: string
  defaultCurrencyCode?: string | null
  mkbdCode?: string | null
  sinvestFundCode?: string | null
}

export interface MiCompany extends MiWorkflowBase {
  code: string
  name: string
  npwp?: string | null
  noIDPJK?: string | null
  contactPerson?: string | null
  emailCP?: string | null
  phone?: string | null
  fax?: string | null
  address?: string | null
  directorOne?: string | null
  directorTwo?: string | null
  directorThree?: string | null
  mkbdCode?: string | null
  sinvestFundCode?: string | null
  ppeMinimalMKBD: number
  miMinimalMKBD: number
  defaultCurrencyId?: string | null
  defaultCurrencyCode?: string | null
  isPrimary: boolean
}

export interface MiDepartment extends MiWorkflowBase {
  code: string
  name: string
  isGroup: boolean
  level: number
  parentId?: string | null
  parentCode?: string | null
  parentName?: string | null
  depth: number
  hierarchyPath: string
  showInFinance: boolean
}

export interface RestructureDepartmentResult {
  updatedCount: number
  maxDepth: number
  executedAt: string
}

export interface MiMasterValue extends MiWorkflowBase {
  categoryCode: string
  subType?: string | null
  code: string
  parentCode?: string | null
  descOne: string
  descTwo?: string | null
  descThree?: string | null
  priority: number
  score?: number | null
  isHighRisk: boolean
  frontCode?: string | null
  frontSync: boolean
}

export interface MiCurrency extends MiWorkflowBase {
  code: string
  name: string
  symbol?: string | null
  decimalPrecision: number
  isBaseCurrency: boolean
}

export interface MiCurrencyRate extends MiWorkflowBase {
  rateDate: string
  fromCurrencyId: string
  fromCurrencyCode: string
  fromCurrencyName: string
  toCurrencyId: string
  toCurrencyCode: string
  toCurrencyName: string
  rate: number
  rateSource: string
}

export interface HolidayCheckResult {
  isHoliday: boolean
  isWeekend: boolean
  holidayDescription?: string | null
}

export interface ImportCurrencyRateRowResult {
  rowNumber: number
  rateDate?: string | null
  fromCode?: string | null
  toCode?: string | null
  rate?: number | null
  success: boolean
  message: string
  documentNumber?: string | null
}

export interface ImportCurrencyRateResult {
  totalRows: number
  importedCount: number
  failedCount: number
  rows: ImportCurrencyRateRowResult[]
}

export interface MiMarket extends MiWorkflowBase {
  code: string
  name: string
  countryCode: string
}

export interface MiMarketHoliday extends MiWorkflowBase {
  holidayDate: string
  marketId: string
  marketCode: string
  marketName: string
  description: string
  isTradingHoliday: boolean
  isSettlementHoliday: boolean
}

export interface WorkingDayCalendar {
  calendarDate: string
  marketId: string
  marketCode: string
  isHoliday: boolean
  isWeekend: boolean
  dT1: string
  dT2: string
  dT3: string
  dtM1: string
  dtM2: string
  dtM3: string
}

export interface GenerateWorkingDaysResult {
  marketId: string
  marketCode: string
  fromDate: string
  toDate: string
  totalDaysGenerated: number
  holidayCount: number
  weekendCount: number
}

export interface MiSinvestSetup extends MiWorkflowBase {
  effectiveFrom: string
  fundId?: string | null
  fundLabel?: string | null
  sinvestMoneyMarketFeePercent: number
  sinvestBondFeePercent: number
  sinvestEquityFeePercent: number
  sInvestFeeDays: number
  ojkFeePercent: number
}
