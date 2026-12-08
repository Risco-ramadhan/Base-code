import type { MiLookupOption, MiWorkflowBase } from './miCoreMaster'
import type { MiMasterValueOption } from './miBankCounterparty'

export interface MiInstrumentTypeLookup {
  id: string
  code: string
  name: string
  typeCode: string
  groupType: number
  bondType?: string | null
}

export interface MiInstrumentLookup {
  id: string
  code: string
  name: string
  groupType: number
  instrumentTypeCode: string
  currencyCode: string
}

export interface MiInstrumentMarketLookups {
  sectors: MiLookupOption[]
  subSectors: MiLookupOption[]
  industries: MiLookupOption[]
  subIndustries: MiLookupOption[]
  instrumentTypes: MiInstrumentTypeLookup[]
  boards: MiLookupOption[]
  issuers: MiLookupOption[]
  holdings: MiLookupOption[]
  banks: MiLookupOption[]
  bankBranches: MiLookupOption[]
  markets: MiLookupOption[]
  currencies: MiLookupOption[]
  counterparts: MiLookupOption[]
  instruments: MiInstrumentLookup[]
  indices: MiLookupOption[]
  masterValues: Record<string, MiMasterValueOption[]>
}

export interface MiSimpleImportResult {
  totalRows: number
  importedCount: number
  failedCount: number
  rowErrors: string[]
}

export interface MiSector extends MiWorkflowBase {
  code: string
  name: string
  description?: string | null
  subSectorCount: number
}

export interface MiSubSector extends MiWorkflowBase {
  sectorId: string
  sectorCode: string
  sectorName: string
  code: string
  name: string
  description?: string | null
  industryCount: number
}

export interface MiIndustry extends MiWorkflowBase {
  subSectorId: string
  subSectorCode: string
  subSectorName: string
  sectorCode: string
  code: string
  name: string
  description?: string | null
  subIndustryCount: number
}

export interface MiSubIndustry extends MiWorkflowBase {
  industryId: string
  industryCode: string
  industryName: string
  subSectorCode: string
  code: string
  name: string
  description?: string | null
}

export interface MiInstrumentType extends MiWorkflowBase {
  code: string
  name: string
  typeCode: string
  groupType: number
  groupTypeName: string
  bondType?: string | null
  description?: string | null
  instrumentCount: number
}

export interface MiBoard extends MiWorkflowBase {
  code: string
  name: string
  boardType: string
  description?: string | null
}

export interface MiInstrumentFeeSetup {
  id: string
  instrumentId: string
  effectiveDate: string
  fundId?: string | null
  fundLabel: string
  feeType: string
  feePercent: number
  remarks?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiInstrument extends MiWorkflowBase {
  code: string
  name: string
  shortName?: string | null
  instrumentTypeId: string
  instrumentTypeCode: string
  instrumentTypeName: string
  groupType: number
  bondType?: string | null
  isin?: string | null
  marketId?: string | null
  marketCode?: string | null
  currencyId: string
  currencyCode: string
  bloombergCode?: string | null
  bloombergISIN?: string | null
  bloombergSecId?: string | null
  bloombergUniqueId?: string | null
  isAffiliated: boolean
  companyTypeCode?: string | null
  issuerId?: string | null
  issuerCode?: string | null
  issuerName?: string | null
  holdingId?: string | null
  holdingCode?: string | null
  subSectorId?: string | null
  subSectorCode?: string | null
  subSectorName?: string | null
  sectorCode?: string | null
  issueDate?: string | null
  countryCode?: string | null
  sedol?: string | null
  lotInShare: number
  maturityDate?: string | null
  firstCouponDate?: string | null
  interestDaysType?: string | null
  interestType?: string | null
  interestPaymentType?: string | null
  interestPercent: number
  taxExpensePercent: number
  bondRating?: string | null
  sukukType?: string | null
  isBondDefault: boolean
  bankId?: string | null
  bankCode?: string | null
  bankName?: string | null
  bankBranchId?: string | null
  bankBranchCode?: string | null
  depositCategory?: string | null
  depositoType?: string | null
  reksadanaType?: string | null
  regulatorHaircut: number
  bankAccountNo?: string | null
  defaultPaymentDate?: number | null
  counterpartId?: string | null
  counterpartCode?: string | null
  remarks?: string | null
  feeSetupCount: number
  feeSetups: MiInstrumentFeeSetup[]
}

export interface CouponScheduleRow {
  periodNo: number
  couponFromDate: string
  couponToDate: string
  couponDays: number
  couponRatePercent: number
  description: string
}

export interface MiUniverseItem {
  id: string
  universeId: string
  instrumentTypeId?: string | null
  instrumentTypeCode?: string | null
  instrumentId?: string | null
  instrumentCode?: string | null
  instrumentName?: string | null
  bankId?: string | null
  bankCode?: string | null
  bankName?: string | null
  issuerId?: string | null
  issuerCode?: string | null
  valueDate: string
  bankLimit: number
  remarks?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiUniverse extends MiWorkflowBase {
  code: string
  name: string
  description?: string | null
  itemCount: number
  items: MiUniverseItem[]
}

export interface MiInstrumentSyariah extends MiWorkflowBase {
  effectiveDate: string
  instrumentId: string
  instrumentCode: string
  instrumentName: string
  instrumentTypeCode: string
  sourceReference?: string | null
  remarks?: string | null
}

export interface MiBondRating extends MiWorkflowBase {
  effectiveDate: string
  instrumentId: string
  instrumentCode: string
  instrumentName: string
  sourceFrom: string
  rating: string
  outlook?: string | null
  remarks?: string | null
}

export interface MiIndex extends MiWorkflowBase {
  code: string
  name: string
  provider?: string | null
  description?: string | null
  constituentCount: number
}

export interface MiInstrumentIndex extends MiWorkflowBase {
  effectiveDate: string
  indexId: string
  indexCode: string
  indexName: string
  instrumentId: string
  instrumentCode: string
  instrumentName: string
  sharesForIndex: number
  lastPrice: number
  marketCap: number
  weightPercent: number
  remarks?: string | null
}

export interface IndexWeightCheck {
  effectiveDate: string
  indexId: string
  indexCode: string
  indexName: string
  constituentCount: number
  totalWeightPercent: number
  isBalanced: boolean
}

export interface MiBenchmarkIndex extends MiWorkflowBase {
  priceDate: string
  indexId: string
  indexCode: string
  indexName: string
  closeInd: number
  remarks?: string | null
}

export interface BenchmarkMissingItem {
  indexId: string
  indexCode: string
  indexName: string
  lastAvailableDate?: string | null
  lastCloseInd?: number | null
}

export interface BenchmarkDailyCount {
  priceDate: string
  submittedCount: number
  approvedCount: number
}

export interface BenchmarkControlResult {
  reportDate: string
  totalActiveIndices: number
  totalMissing: number
  missingList: BenchmarkMissingItem[]
  dailyList: BenchmarkDailyCount[]
}

export interface MiClosePrice extends MiWorkflowBase {
  priceDate: string
  instrumentId: string
  instrumentCode: string
  instrumentName: string
  instrumentTypeCode: string
  closePriceValue: number
  lowPriceValue: number
  highPriceValue: number
  midPrice: number
  ibpaPriceValue: number
  totalNavReksadana: number
  priceSource: string
  remarks?: string | null
}

export interface MiInternalClosePrice extends MiWorkflowBase {
  priceDate: string
  fundId?: string | null
  fundLabel: string
  instrumentId: string
  instrumentCode: string
  instrumentName: string
  closePriceValue: number
  remarks?: string | null
}

export interface MiRangePrice extends MiWorkflowBase {
  minPrice: number
  maxPrice: number
  minPricePercent: number
  maxPricePercent: number
  remarks?: string | null
}

export interface MiBondPriceDetail {
  id: string
  bondPriceId: string
  fundId?: string | null
  fundLabel: string
  instrumentId: string
  instrumentCode: string
  instrumentName: string
  holding: number
  lastPrice: number
  todayPrice: number
  changePrice: number
  changeAmount: number
  isOutOfRange: boolean
}

export interface MiBondPrice extends MiWorkflowBase {
  priceDate: string
  logMessage?: string | null
  totalChangeAmount: number
  detailCount: number
  outOfRangeCount: number
  details: MiBondPriceDetail[]
  remarks?: string | null
}

export interface MiMarketAum extends MiWorkflowBase {
  aumDate: string
  amount: number
  source: string
  remarks?: string | null
}
