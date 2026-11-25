import type { ApprovalStatus } from './api'

export interface MiApprovableMeta {
  documentNumber: string
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  createdAt: string
  createdBy?: string | null
  updatedAt?: string | null
  updatedBy?: string | null
  submittedAt?: string | null
  submittedBy?: string | null
  finalizedAt?: string | null
  finalizedBy?: string | null
  statusRemarks?: string | null
  isEditable: boolean
}

export interface MiCurrency {
  id: string
  code: string
  name: string
  symbol?: string | null
  decimalPrecision: number
  isBaseCurrency: boolean
  workflow: MiApprovableMeta
}

export interface MiCurrencyRate {
  id: string
  rateDate: string
  fromCurrencyId: string
  fromCurrencyCode: string
  toCurrencyId: string
  toCurrencyCode: string
  rateType: string
  rate: number
  sourceTemplate?: string | null
  workflow: MiApprovableMeta
}

export interface MiMarketHoliday {
  id: string
  holidayDate: string
  marketCode: string
  description: string
  isSettlementHoliday: boolean
  isTradingHoliday: boolean
  workflow: MiApprovableMeta
}

export interface MiCompany {
  id: string
  code: string
  name: string
  npwp?: string | null
  email?: string | null
  phone?: string | null
  fax?: string | null
  address?: string | null
}

export interface MiDepartment {
  id: string
  companyId?: string | null
  companyName?: string | null
  code: string
  name: string
  description?: string | null
}

export interface MiBank {
  id: string
  code: string
  name: string
  swiftCode?: string | null
  biCode?: string | null
  interestDaysBasis: string
  interestPaymentType: string
  specificPaymentDay?: number | null
  isCustodian: boolean
  isTimeDepositEligible: boolean
  workflow: MiApprovableMeta
}

export interface MiBankBranch {
  id: string
  bankId: string
  bankCode: string
  bankName: string
  branchCode: string
  name: string
  city?: string | null
  address?: string | null
  workflow: MiApprovableMeta
}

export interface MiCounterpart {
  id: string
  code: string
  name: string
  counterpartType: string
  npwp?: string | null
  bicCode?: string | null
  email?: string | null
  phone?: string | null
  address?: string | null
  workflow: MiApprovableMeta
}

export interface MiCounterpartCommission {
  id: string
  effectiveDate: string
  counterpartId: string
  counterpartLabel: string
  fundId?: string | null
  fundCode?: string | null
  currencyId: string
  currencyCode: string
  boardType: string
  brokerageFeePct: number
  commissionPct: number
  levyPct: number
  kpeiPct: number
  vatPct: number
  whtPct: number
  workflow: MiApprovableMeta
}

export interface MiHolding { id: string; code: string; name: string; workflow: MiApprovableMeta }
export interface MiIssuer { id: string; holdingId?: string | null; holdingName?: string | null; code: string; name: string; rating?: string | null; countryCode: string; workflow: MiApprovableMeta }
export interface MiSector { id: string; code: string; name: string; workflow: MiApprovableMeta }
export interface MiSubSector { id: string; sectorId: string; sectorName: string; code: string; name: string; workflow: MiApprovableMeta }
export interface MiInstrumentUniverse { id: string; code: string; name: string; description?: string | null; workflow: MiApprovableMeta }

export interface MiInstrument {
  id: string
  code: string
  name: string
  isinCode?: string | null
  instrumentGroup: string
  subType: string
  issuerId?: string | null
  issuerName?: string | null
  subSectorId?: string | null
  subSectorName?: string | null
  instrumentUniverseId?: string | null
  universeName?: string | null
  currencyId: string
  currencyCode: string
  marketCode: string
  lotSize: number
  couponRatePct?: number | null
  issueDate?: string | null
  maturityDate?: string | null
  couponFrequencyPerYear?: number | null
  interestDaysBasis?: string | null
  isOffshore: boolean
  isActive: boolean
  workflow: MiApprovableMeta
}

export interface MiInstrumentSyariah {
  id: string; effectiveDate: string; instrumentId: string; instrumentCode: string; instrumentName: string; periodLabel: string; isSyariahCompliant: boolean; workflow: MiApprovableMeta
}
export interface MiBenchmarkIndex {
  id: string; indexDate: string; indexCode: string; indexName: string; indexValue: number; source?: string | null; workflow: MiApprovableMeta
}
export interface MiClosePrice {
  id: string; priceDate: string; instrumentId: string; instrumentCode: string; instrumentName: string; priceSource: string; closePrice: number; bidPrice?: number | null; askPrice?: number | null; dirtyPrice?: number | null; accruedInterest?: number | null; workflow: MiApprovableMeta
}
export interface MiInternalClosePrice {
  id: string; priceDate: string; fundId: string; fundCode: string; instrumentId: string; instrumentCode: string; instrumentName: string; closePrice: number; remarks?: string | null; workflow: MiApprovableMeta
}
export interface MiAumMarket {
  id: string; reportDate: string; fundManagerCode: string; fundManagerName: string; fundCategory?: string | null; totalAumAmount: number; currencyId: string; currencyCode: string; workflow: MiApprovableMeta
}

export interface MiFund {
  id: string
  fundCode: string
  fundName: string
  fundType: string
  currencyId: string
  currencyCode: string
  custodianBankId?: string | null
  custodianBankName?: string | null
  safekeepingAccountNo?: string | null
  sinvestCode?: string | null
  launchDate: string
  isDormant: boolean
  isMultishareParent: boolean
  isSyariah: boolean
  managementFeePct: number
  custodyFeePct: number
  maxSubscriptionFeePct: number
  maxRedemptionFeePct: number
  maxSwitchingFeePct: number
  navDecimalPrecision: number
  description?: string | null
  workflow: MiApprovableMeta
}

export interface MiFundCashAccount {
  id: string; fundId: string; fundCode: string; bankId: string; bankName: string; bankBranchId?: string | null; bankBranchName?: string | null
  currencyId: string; currencyCode: string; accountNumber: string; accountName: string; purpose: string; isPublic: boolean; isDefaultInvestment: boolean; workflow: MiApprovableMeta
}

export interface MiFundMultiShareClass {
  id: string; effectiveDate: string; parentFundId: string; parentFundCode: string; childFundId: string; childFundCode: string; shareClassCode: string; allocationRatioPct?: number | null; workflow: MiApprovableMeta
}

export interface MiAgent {
  id: string; agentCode: string; name: string; agentType: string; email?: string | null; phone?: string | null; fax?: string | null; address?: string | null; npwp?: string | null; bankId?: string | null; bankName?: string | null; bankAccountNo?: string | null; isActive: boolean; workflow: MiApprovableMeta
}

export interface MiAgentFeeRule {
  id: string; agentId: string; agentCode: string; agentName: string; fundId?: string | null; fundCode?: string | null; effectiveFrom: string; sharingFeeType: string; sharePct: number; isDirect: boolean; workflow: MiApprovableMeta
}

export interface MiBlacklistEntry {
  id: string; watchlistSource: string; externalCode: string; fullName: string; aliasName?: string | null; ktpNumber?: string | null; passportNumber?: string | null; occupation?: string | null; accountNumber?: string | null; bankName?: string | null; description?: string | null; workflow: MiApprovableMeta
}

export interface MiWatchlistMatch {
  entryId: string; watchlistSource: string; externalCode: string; fullName: string; ktpNumber?: string | null; accountNumber?: string | null; matchedField: string
}

export interface MiWatchlistScreenResult {
  isHit: boolean
  matches: MiWatchlistMatch[]
}

export interface MiRiskAppetiteTier {
  id: string; code: string; name: string; minScore: number; maxScore: number; riskLevelOrder: number; description?: string | null; workflow: MiApprovableMeta
}

export interface MiRiskQuestionOption {
  id: string; optionCode: string; optionText: string; scoreWeight: number; sortOrder: number
}

export interface MiRiskQuestionnaire {
  id: string; questionCode: string; sortOrder: number; targetInvestorType?: string | null; questionText: string; isActive: boolean; options: MiRiskQuestionOption[]; workflow: MiApprovableMeta
}

export interface MiFundRiskProfileRule {
  id: string; fundId: string; fundCode: string; fundName: string; riskAppetiteTierId: string; riskTierCode: string; riskTierName: string; notes?: string | null; workflow: MiApprovableMeta
}

export interface MiClientIndividualProfile {
  fullName: string; nikNumber?: string | null; passportNumber?: string | null; npwpNumber?: string | null; birthPlace?: string | null; birthDate?: string | null; gender?: string | null; nationality: string; identityCity?: string | null; identityAddress?: string | null; correspondenceAddress?: string | null; email?: string | null; phoneNumber?: string | null; occupation?: string | null; employerName?: string | null; incomeBracket?: string | null; sourceOfFund?: string | null; isPep: boolean; familyRelationshipSummary?: string | null
}

export interface MiClientInstitutionProfile {
  companyName: string; deedNumber?: string | null; deedDate?: string | null; npwpNumber?: string | null; nibNumber?: string | null; domicileCountry: string; legalForm?: string | null; industrySector?: string | null; assetSizeBracket?: string | null; incomeBracket?: string | null; annualRevenue?: number | null; officeAddress?: string | null; contactPersonName?: string | null; contactEmail?: string | null; contactPhone?: string | null; authorizedSignatoryName?: string | null
}

export interface MiClientBankAccount {
  id?: string; bankId: string; bankName?: string; bankBranchId?: string | null; bankBranchName?: string | null; currencyId: string; currencyCode?: string; accountNumber: string; accountHolderName: string; isDefaultRedemption: boolean
}

export interface MiClientBeneficialOwner {
  id?: string; fullName: string; relationship?: string | null; identityType?: string | null; identityNumber?: string | null; nationality?: string | null; ownershipPct?: number | null; isPep: boolean
}

export interface MiClientRiskAssessment {
  id: string; assessmentDate: string; totalScore: number; computedRiskTierId: string; computedRiskTierCode: string; computedRiskTierName: string; portfolioOverrideTierCode?: string | null; answersJson: string; isActive: boolean; notes?: string | null
}

export interface MiClientAmendmentSnapshot {
  id: string; versionNumber: number; changeType: string; snapshotJson: string; remarks?: string | null; recordedBy: string; recordedAt: string
}

export interface MiFundClientListItem {
  id: string; clientCode: string; cifNumber?: string | null; investorType: 'Individual' | 'Institution'; salesChannel: 'Direct' | 'APERD'
  agentId?: string | null; agentName?: string | null; displayName: string; sidNumber?: string | null; ifuaNumber?: string | null; ifuaStatus: 'Pending' | 'Active' | 'Suspended'
  isActive: boolean; isSuspended: boolean; onlineFlag: boolean; effectiveRiskAppetiteCode?: string | null
  isWatchlistFlagged: boolean; watchlistMatchSummary?: string | null; lastAmendmentAt?: string | null; workflow: MiApprovableMeta
}

export interface MiFundClientDetail extends MiFundClientListItem {
  suspensionReason?: string | null; assetOwner?: string | null; isSellingAgent: boolean; sellingAgentCode?: string | null; kycStatementType?: string | null; description?: string | null
  activeRiskAssessmentId?: string | null; effectiveRiskTierId?: string | null
  individualProfile?: MiClientIndividualProfile | null
  institutionProfile?: MiClientInstitutionProfile | null
  bankAccounts: MiClientBankAccount[]
  beneficialOwners: MiClientBeneficialOwner[]
  riskAssessments: MiClientRiskAssessment[]
  amendments: MiClientAmendmentSnapshot[]
}
