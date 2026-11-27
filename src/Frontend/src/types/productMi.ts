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

export interface MiMasterValue {
  id: string
  typeCode: string
  code: string
  descOne: string
  descTwo?: string | null
  priority: number
  score?: number | null
  isHighRisk: boolean
  isActive: boolean
  workflow: MiApprovableMeta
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
  countryCode: string
  sapCustId?: string | null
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
  bankIsCustodian: boolean
  branchCode: string
  name: string
  city?: string | null
  address?: string | null
  isDefaultBankBranch: boolean
  workflow: MiApprovableMeta
}

export interface MiCounterpart {
  id: string
  code: string
  name: string
  counterpartType: string
  offshoreName?: string | null
  sinvestCode?: string | null
  marketCode?: string | null
  decimalPlaces: number
  roundingMode: 'HalfUp' | 'RoundDown' | 'RoundUp'
  stampDutyFee?: number | null
  limitTransactionStampDuty?: number | null
  contactPerson?: string | null
  fax?: string | null
  description?: string | null
  countryCode: string
  currencyId?: string | null
  currencyCode?: string | null
  safekeepingAccountNo?: string | null
  placeOfSettlement?: string | null
  npwp?: string | null
  bicCode?: string | null
  email?: string | null
  phone?: string | null
  address?: string | null
  workflow: MiApprovableMeta
}

export interface MiCounterpartCommission {
  id: string
  commissionCode?: string | null
  effectiveDate: string
  counterpartId: string
  counterpartLabel: string
  fundId?: string | null
  fundCode?: string | null
  currencyId: string
  currencyCode: string
  boardType: string
  defaultTax: boolean
  brokerageFeePct: number
  commissionPct: number
  levyPct: number
  kpeiPct: number
  vatPct: number
  whtPct: number
  incomeTaxSellPct: number
  otcType?: string | null
  otcValue?: number | null
  roundingCommission: 'HalfUp' | 'RoundDown' | 'RoundUp'
  decimalCommission: number
  roundingLevy: 'HalfUp' | 'RoundDown' | 'RoundUp'
  decimalLevy: number
  roundingKpei: 'HalfUp' | 'RoundDown' | 'RoundUp'
  decimalKpei: number
  roundingVat: 'HalfUp' | 'RoundDown' | 'RoundUp'
  decimalVat: number
  roundingWht: 'HalfUp' | 'RoundDown' | 'RoundUp'
  decimalWht: number
  roundingIncomeTaxSell: 'HalfUp' | 'RoundDown' | 'RoundUp'
  decimalIncomeTaxSell: number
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
  shortName?: string | null
  isinCode?: string | null
  bloombergIsin?: string | null
  bloombergCode?: string | null
  sedol?: string | null
  countryCode: string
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
  lotInShare: number
  couponRatePct?: number | null
  issueDate?: string | null
  maturityDate?: string | null
  couponFrequencyPerYear?: number | null
  interestDaysBasis?: string | null
  isAffiliated: boolean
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
  id: string; priceDate: string; instrumentId: string; instrumentCode: string; instrumentName: string; priceSource: string; closePrice: number; lowPrice?: number | null; highPrice?: number | null; bidPrice?: number | null; askPrice?: number | null; dirtyPrice?: number | null; accruedInterest?: number | null; workflow: MiApprovableMeta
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
  fundCategory?: string | null
  fundTypeInternal?: string | null
  currencyId: string
  currencyCode: string
  custodianBankId?: string | null
  custodianBankName?: string | null
  custodianBankBranchId?: string | null
  custodianBankBranchName?: string | null
  safekeepingAccountNo?: string | null
  sinvestCode?: string | null
  fundSid?: string | null
  internalCode?: string | null
  bloombergCode?: string | null
  isinCode?: string | null
  nkpdName?: string | null
  npwp?: string | null
  ojkLetterNo?: string | null
  maxUnits?: number | null
  issueDate?: string | null
  effectiveDate?: string | null
  launchDate: string
  maturityDate?: string | null
  isDormant: boolean
  isMultishareParent: boolean
  isSyariah: boolean
  needRecon: boolean
  useSinvestFee: boolean
  useInternalClosePrice: boolean
  isHighRiskInvestment: boolean
  isNonWht: boolean
  allowSwitching: boolean
  managementFeePct: number
  custodyFeePct: number
  maxSubscriptionFeePct: number
  maxRedemptionFeePct: number
  maxSwitchingFeePct: number
  defaultSubscriptionFeePct: number
  defaultRedemptionFeePct: number
  defaultSwitchingFeePct: number
  managementFeeMethod?: string | null
  sharingFeeCalculation?: string | null
  defaultRedemptionPaymentDays: number
  navRoundingMode: 'HalfUp' | 'RoundDown' | 'RoundUp'
  navDecimalPrecision: number
  unitRoundingMode: 'HalfUp' | 'RoundDown' | 'RoundUp'
  unitDecimalPlaces: number
  minInitialSubscription: number
  minSubsequentSubscription: number
  minRedemptionAmount: number
  minRemainingBalanceUnits: number
  minRemainingBalanceAmount: number
  maxRedemptionPerDayPct?: number | null
  maxRedemptionPerDayAmount?: number | null
  maxSwitchingPerDayAmount?: number | null
  minSwitchOutAmount: number
  minSwitchInAmount: number
  description?: string | null
  workflow: MiApprovableMeta
}

export interface MiFundCashAccount {
  id: string; fundId: string; fundCode: string; bankId: string; bankName: string; bankBranchId?: string | null; bankBranchName?: string | null
  currencyId: string; currencyCode: string; agentId?: string | null; agentCode?: string | null; agentName?: string | null
  accountNumber: string; accountName: string; purpose: string; isPublic: boolean; isDefaultInvestment: boolean; workflow: MiApprovableMeta
}

export interface MiFundMultiShareClass {
  id: string; effectiveDate: string; parentFundId: string; parentFundCode: string; childFundId: string; childFundCode: string; shareClassCode: string; allocationRatioPct?: number | null; workflow: MiApprovableMeta
}

export interface MiAgent {
  id: string; agentCode: string; name: string; agentType: string; email?: string | null; phone?: string | null; fax?: string | null; address?: string | null; npwp?: string | null; bankId?: string | null; bankName?: string | null; bankAccountNo?: string | null; isActive: boolean
  managementFeeCalculation?: string | null; sharingFeeCalculation?: string | null
  usePph23: boolean; usePph21: boolean; usePpn: boolean
  activeDate?: string | null; agentLevel?: string | null; agentGroup?: string | null
  parentAgentId?: string | null; parentAgentCode?: string | null; parentAgentName?: string | null
  parentEffectiveDate?: string | null; depth: number; allowedFifo: boolean; description?: string | null
  workflow: MiApprovableMeta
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
  fullName: string; firstName?: string | null; middleName?: string | null; lastName?: string | null
  identityType?: string | null; nikNumber?: string | null; passportNumber?: string | null
  identityRegDate?: string | null; identityExpDate?: string | null; identityLifetime: boolean
  npwpNumber?: string | null; npwpRegDate?: string | null
  birthPlace?: string | null; birthDate?: string | null; birthCountry?: string | null
  gender?: string | null; religion?: string | null; maritalStatus?: string | null; education?: string | null; mothersMaidenName?: string | null; spouseName?: string | null
  nationality: string; email?: string | null; phoneNumber?: string | null; mobilePhone?: string | null; faxNumber?: string | null
  identityCountry?: string | null; identityProvince?: string | null; identityCity?: string | null; identityDistrict?: string | null; identitySubDistrict?: string | null; identityRt?: string | null; identityRw?: string | null; identityZipCode?: string | null; identityAddress?: string | null
  correspondenceSameAsIdentity: boolean; correspondenceCountry?: string | null; correspondenceProvince?: string | null; correspondenceCity?: string | null; correspondenceDistrict?: string | null; correspondenceSubDistrict?: string | null; correspondenceRt?: string | null; correspondenceRw?: string | null; correspondenceZipCode?: string | null; correspondenceAddress?: string | null
  domicileSameAsIdentity: boolean; domicileCountry?: string | null; domicileProvince?: string | null; domicileCity?: string | null; domicileDistrict?: string | null; domicileSubDistrict?: string | null; domicileRt?: string | null; domicileRw?: string | null; domicileZipCode?: string | null; domicileAddress?: string | null
  occupation?: string | null; employerName?: string | null; jobPosition?: string | null; lengthOfEmploymentMonths?: number | null
  incomeBracket?: string | null; additionalIncomeBracket?: string | null
  sourceOfFund?: string | null; sourceOfFundOther?: string | null
  investmentObjective?: string | null; investmentObjectiveOther?: string | null
  officeCountry?: string | null; officeProvince?: string | null; officeCity?: string | null; officeDistrict?: string | null; officeSubDistrict?: string | null; officeZipCode?: string | null; officeAddress?: string | null; officePhone?: string | null
  isPep: boolean; isUsPerson: boolean; fatcaStatus?: string | null; tinNumber?: string | null; foreignTinNumber?: string | null; tinIssuanceCountry?: string | null
  familyRelationshipSummary?: string | null
}

export interface MiClientInstitutionProfile {
  companyName: string; companyType?: string | null; characteristic?: string | null; lineOfBusiness?: string | null; lineOfBusinessOther?: string | null
  deedNumber?: string | null; deedDate?: string | null; establishmentPlace?: string | null; establishmentDate?: string | null; establishmentCountry?: string | null
  npwpNumber?: string | null; npwpRegDate?: string | null; nibNumber?: string | null
  siupNumber?: string | null; siupExpDate?: string | null; skdNumber?: string | null; skdExpDate?: string | null
  domicileCountry: string; legalForm?: string | null; industrySector?: string | null
  assetSizeBracket?: string | null; incomeBracket?: string | null; annualRevenue?: number | null
  assetLast1Year?: number | null; assetLast2Year?: number | null; assetLast3Year?: number | null
  operatingProfitLast1Year?: number | null; operatingProfitLast2Year?: number | null; operatingProfitLast3Year?: number | null
  sourceOfFund?: string | null; sourceOfFundOther?: string | null; investmentObjective?: string | null; investmentObjectiveOther?: string | null
  companyCountry?: string | null; companyProvince?: string | null; companyCity?: string | null; companyDistrict?: string | null; companySubDistrict?: string | null; companyZipCode?: string | null; officeAddress?: string | null
  domicileSameAsCompany: boolean; domicileProvince?: string | null; domicileCity?: string | null; domicileDistrict?: string | null; domicileSubDistrict?: string | null; domicileZipCode?: string | null; domicileAddress?: string | null
  contactPersonName?: string | null; contactEmail?: string | null; contactPhone?: string | null; faxNumber?: string | null; website?: string | null; authorizedSignatoryName?: string | null
  fatcaStatus?: string | null; giinNumber?: string | null; substantialUsOwnerName?: string | null; substantialUsOwnerAddress?: string | null; substantialUsOwnerTin?: string | null
}

export interface MiClientBankAccount {
  id?: string; bankId: string; bankName?: string; bankBranchId?: string | null; bankBranchName?: string | null; currencyId: string; currencyCode?: string
  accountNumber: string; accountHolderName: string; bicCode?: string | null; biMemberCode?: string | null; isDefaultRedemption: boolean
  activeStatus?: boolean; noBank?: number
}

export interface MiClientBeneficialOwner {
  id?: string; boKind: 'Individual' | 'Entity'; fullName: string; relationship?: string | null
  identityType?: string | null; identityNumber?: string | null; identityExpDate?: string | null; nationality?: string | null
  birthPlace?: string | null; birthDate?: string | null; email?: string | null; phoneNumber?: string | null
  occupation?: string | null; incomeBracket?: string | null; sourceOfFund?: string | null; address?: string | null
  companyType?: string | null; characteristic?: string | null; lineOfBusiness?: string | null; nibNumber?: string | null; npwpNumber?: string | null
  ownershipPct?: number | null; isPep: boolean
}

export interface MiClientFamilyMember {
  id?: string; relationship: string; fullName: string; mobilePhone?: string | null; birthPlace?: string | null; birthDate?: string | null
  identityType?: string | null; identityNumber?: string | null; occupation?: string | null; incomeBracket?: string | null
  sourceOfFund?: string | null; officeName?: string | null; jobPosition?: string | null; address?: string | null
}

export interface MiClientHeir {
  id?: string; fullName: string; relationship: string; relationshipOther?: string | null; identityType?: string | null; identityNumber?: string | null
  phoneNumber?: string | null; email?: string | null; allocationPct?: number | null; address?: string | null
}

export interface MiClientShareholder {
  id?: string; shareholderType: 'Individual' | 'Entity'; fullName: string; nationality?: string | null
  identityOrNibNumber?: string | null; registrationDate?: string | null; ownershipPct: number; isPep: boolean; registeredAddress?: string | null
}

export interface MiClientKeyPerson {
  id?: string; roleType: 'BoD' | 'AuthorizedOfficer'; fullName: string; positionTitle?: string | null
  email?: string | null; phoneNumber?: string | null; birthPlace?: string | null; birthDate?: string | null
  nationality?: string | null; identityType?: string | null; identityNumber?: string | null; identityExpDate?: string | null
  npwpNumber?: string | null; isPep: boolean; address?: string | null
}

export interface MiClientAgentAssignment {
  id?: string; agentId: string; agentCode?: string; agentName?: string; effectiveDate: string; isPrimary: boolean; remarks?: string | null
}

export interface MiClientDocument {
  id?: string; documentType: string; documentNumber: string; fileName?: string | null; storagePath?: string | null; expiryDate?: string | null; isVerified: boolean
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
  isActive: boolean; isSuspended: boolean; cantSubscribe: boolean; cantRedeem: boolean; cantSwitch: boolean; isAffiliated: boolean
  onlineFlag: boolean; effectiveRiskAppetiteCode?: string | null; weightedRiskScore?: number | null
  isWatchlistFlagged: boolean; watchlistMatchSummary?: string | null; lastAmendmentAt?: string | null; workflow: MiApprovableMeta
}

export interface MiFundClientDetail extends MiFundClientListItem {
  suspensionReason?: string | null; openingDateSinvest?: string | null; deactivationDate?: string | null
  activeStatusMaster?: string | null; activeStatusSubRek?: string | null
  assetOwner?: string | null; isSellingAgent: boolean; sellingAgentCode?: string | null; kycStatementType?: string | null; description?: string | null
  activeRiskAssessmentId?: string | null; effectiveRiskTierId?: string | null
  individualProfile?: MiClientIndividualProfile | null
  institutionProfile?: MiClientInstitutionProfile | null
  bankAccounts: MiClientBankAccount[]
  beneficialOwners: MiClientBeneficialOwner[]
  familyMembers: MiClientFamilyMember[]
  heirs: MiClientHeir[]
  shareholders: MiClientShareholder[]
  keyPersons: MiClientKeyPerson[]
  agentAssignments: MiClientAgentAssignment[]
  documents: MiClientDocument[]
  riskAssessments: MiClientRiskAssessment[]
  amendments: MiClientAmendmentSnapshot[]
}

export interface MiTextExportFile {
  fileName: string; contentType: string; content: string; rowCount: number
}

export interface BulkSidIfuaImportResult {
  updatedCount: number; skippedCount: number; messages: string[]
}

export interface BatchRiskProfileRow {
  positionDate: string; fundClientId: string; clientCode: string; sidNumber?: string | null; ifuaNumber?: string | null
  displayName: string; occupationOrCompanyType?: string | null; weightedScore: number; riskProfileCode: string; riskProfileName: string
}

// =========================================================================
// Fase 2 — Unit Registry Core & APERD Interfaces
// =========================================================================
export interface MiUnitTransaction {
  id: string; entryDate: string; navDate: string; paymentDate?: string | null
  transactionType: 'Subscription' | 'Redemption' | 'SwitchingOut' | 'SwitchingIn' | 'UnitTransfer'
  transactionChannel: 'Direct' | 'APERD' | 'RegularInstruction'
  transactionSubType: string
  fundId: string; fundCode: string; fundName: string; fundCashAccountId?: string | null; fundCashAccountSummary?: string | null
  counterpartFundId?: string | null; counterpartFundCode?: string | null; counterpartCashAccountId?: string | null; linkedSwitchPairId?: string | null
  transferGroupId?: string | null; transferDirection?: 'OUT' | 'IN' | null; counterpartClientId?: string | null; counterpartClientName?: string | null
  fundClientId: string; clientCode: string; clientName: string; clientIfua?: string | null; clientBankAccountId?: string | null; clientBankSummary?: string | null
  agentId?: string | null; agentName?: string | null; currencyId: string; currencyCode: string
  inputMode: 'Amount' | 'Unit' | 'AllUnit'; grossAmount: number; feeType: 'Percent' | 'Amount'; feeCalculationType: 'Include' | 'Exclude'
  feePct: number; feeAmount: number; taxAmount: number; netAmount: number; totalCashAmount: number
  navPerUnit: number; estimatedUnits: number; settledUnits: number
  paymentMethod?: string | null; transferType?: string | null; sinvestReference?: string | null; description?: string | null
  isHighRiskBreached: boolean; breachReason?: string | null
  postingStatus: 'Draft' | 'Posted' | 'Revised' | 'Voided'
  postedAt?: string | null; postedBy?: string | null; revisedAt?: string | null; revisedBy?: string | null
  distributedIncomeId?: string | null; regularInstructionId?: string | null
  workflow: MiApprovableMeta
}

export interface ImportUnitTrxResult {
  importedCount: number; skippedCount: number; messages: string[]
}

export interface MiUnitTransactionPreviewContext {
  fundId: string; fundCode: string; currencyCode: string
  navPerUnit: number; navSource: string; counterpartNavPerUnit?: number | null
  clientCurrentUnits: number; isInitialSubscription: boolean
  defaultPaymentDate: string; defaultRedemptionPaymentDays: number
  defaultClientBankAccountId?: string | null; defaultAgentId?: string | null
  clientIsSuspended: boolean; clientCantSubscribe: boolean; clientCantRedeem: boolean; clientCantSwitch: boolean
  clientIsWatchlistFlagged: boolean; clientEffectiveRiskCode?: string | null; fundRequiredRiskCode?: string | null
  fundAllowSwitching: boolean; fundIsDormant: boolean
  minInitialSubscription: number; minSubsequentSubscription: number
  minRedemptionAmount: number; minRemainingBalanceUnits: number; minRemainingBalanceAmount: number
  maxRedemptionPerDayAmount?: number | null; maxSwitchingPerDayAmount?: number | null
  minSwitchOutAmount: number; minSwitchInAmount: number
  defaultSubscriptionFeePct: number; defaultRedemptionFeePct: number; defaultSwitchingFeePct: number
  maxSubscriptionFeePct: number; maxRedemptionFeePct: number; maxSwitchingFeePct: number
  navDecimalPrecision: number; unitDecimalPlaces: number
  clientBankAccounts: MiClientBankAccount[]
  fundCashAccounts: MiFundCashAccount[]
}

export interface MiAperdStagingRow {
  id: string; batchId: string; valueDate: string; paymentDate?: string | null
  sellingAgentCode: string; sellingAgentName?: string | null; saReferenceNo: string; referenceNo?: string | null
  fundCode: string; resolvedFundId?: string | null; counterpartFundCode?: string | null; resolvedCounterpartFundId?: string | null
  clientSid?: string | null; ifuaNo?: string | null
  resolvedFundClientId?: string | null; resolvedClientName?: string | null
  transactionType: string; grossAmount: number; feePct: number; feeAmount: number; netAmount: number; unitAmount?: number | null
  paymentStatus: string; processingStatus: 'Staged' | 'Validated' | 'Promoted' | 'Failed'
  validationError?: string | null; promotedUnitTransactionId?: string | null
}

export interface MiAperdImportBatch {
  id: string; batchNumber: string; valueDate: string; sellingAgentCode: string; fileName?: string | null
  totalRows: number; validRows: number; promotedRows: number; failedRows: number; notes?: string | null; createdAt: string
  rows: MiAperdStagingRow[]
}

export interface MiDistributedIncomeAllocation {
  id: string; fundClientId: string; clientCode: string; clientName: string
  clientSid?: string | null; clientIfua?: string | null; salesChannel: 'Direct' | 'APERD'
  agentCode?: string | null; agentName?: string | null
  eligibleUnits: number; grossIncomeAmount: number; taxAmount: number; netIncomeAmount: number
  payoutMode: string; reinvestedUnits: number
}

export interface MiDistributedIncome {
  id: string; fundId: string; fundCode: string; fundName: string
  cumDate: string; exDate: string; paymentDate: string; distributionPolicyType: string
  distributionMode: string; calculationBasis: string
  navDate: string; navPerUnit: number; eligibleUnitPosition: number; totalCashAmount: number; incomePerUnit: number; cashThresholdAmount?: number | null
  postingStatus: string; postedAt?: string | null; postedBy?: string | null; revisedAt?: string | null; revisedBy?: string | null
  notes?: string | null; allocationCount: number; allocations: MiDistributedIncomeAllocation[]
  workflow: MiApprovableMeta
}

export interface DistributedIncomePreviewCalc {
  fundId: string; fundCode: string; cumDate: string; navDate: string
  resolvedNavPerUnit: number; navSource: string; eligibleUnitPosition: number
  eligibleDirectClients: number; eligibleAperdClients: number
  computedIncomePerUnit: number; computedTotalCashAmount: number
}

export interface MiRegularInstructionProject {
  id: string; projectCode: string; name: string; bankId?: string | null; bankName?: string | null; description?: string | null; workflow: MiApprovableMeta
}

export interface MiRegularInstruction {
  id: string; fundClientId: string; clientCode: string; clientName: string; clientIfua?: string | null; fundId: string; fundCode: string
  fundCashAccountId?: string | null; cashAccountNo?: string | null; projectId?: string | null; projectName?: string | null
  transactionType: string; startDate: string; expirationDate: string; debitDayOfMonth: number
  grossAmount: number; feeType: string; feeValue: number; netAmount: number
  lastGeneratedDate?: string | null; generatedCount: number; isActive: boolean; notes?: string | null; workflow: MiApprovableMeta
}

export interface GenerateRegularInstructionPreviewRow {
  regularInstructionId: string; documentNumber: string; executionDate: string
  projectName?: string | null; clientIfua?: string | null; clientCode: string; clientName: string
  fundCode: string; currencyCode: string; grossAmount: number; feeAmount: number; netAmount: number
  bankName?: string | null; accountNumber?: string | null; accountName?: string | null; alreadyGenerated: boolean
}

export interface GenerateRegularInstructionResult {
  executionDate: string; generatedCount: number; skippedCount: number; totalGrossAmount: number
  createdDocumentNumbers: string[]
}

export interface MiUnitClientPosition {
  id: string; positionDate: string; positionScope: 'Direct' | 'APERD'
  fundId: string; fundCode: string; fundClientId: string; clientCode: string; clientName: string
  clientSid?: string | null; clientIfua?: string | null
  openingUnits: number; subscriptionUnits: number; redemptionUnits: number
  switchInUnits: number; switchOutUnits: number; dividendUnits: number; closingUnits: number
  navPerUnit: number; marketValue: number; averageUnitCostNav: number; batchTag?: string | null
}

export interface MiUnitFeeSummary {
  id: string; periodFrom: string; periodTo: string; positionDate: string
  fundId: string; fundCode: string; fundClientId: string; clientCode: string; clientName: string
  clientSid?: string | null; clientIfua?: string | null
  agentId?: string | null; agentName?: string | null; feeScope: string; closingUnits: number; aumValue: number
  managementFeePct: number; managementFeeAmount: number; sharingFeePct: number; sharingFeeAmount: number
  useDsc: boolean; dscHoldingDays?: number | null; dscFeePct: number; dscFeeAmount: number; batchTag?: string | null
}

export interface MiUnitReconcileItem {
  id: string; fundId: string; fundCode: string; fundClientId: string; clientCode: string; clientName: string
  externalAccountRef?: string | null; internalUnits: number; externalUnits: number; varianceUnits: number; adjustmentUnits: number
  matchStatus: 'Matched' | 'Variance' | 'Adjusted'; adjustmentRemarks?: string | null; adjustedAt?: string | null; adjustedBy?: string | null
}

export interface MiUnitReconcileBatch {
  id: string; batchNumber: string; asOfDate: string; sourceType: 'IFUA' | 'SA_APERD'
  totalItems: number; matchedCount: number; varianceCount: number; adjustedCount: number; notes?: string | null; createdAt: string
  items: MiUnitReconcileItem[]
}

// =========================================================================
// Fase 3 — Front Office OMS, Dealing, Settlement, Corporate Actions & Alerts
// =========================================================================
export interface MiFundExposureLimit {
  id: string; fundId?: string | null; fundCode?: string | null; ruleCategory: string; targetCode: string
  minRating?: string | null; minPct?: number | null; maxPct?: number | null; isHardBlock: boolean
  effectiveFrom: string; effectiveTo?: string | null; notes?: string | null; workflow: MiApprovableMeta
}

export interface MiHighRiskAlert {
  id: string; alertDate: string; alertSource: string; alertCategory: string
  referenceEntityType: string; referenceEntityId?: string | null; referenceDocNo?: string | null
  fundId?: string | null; fundCode?: string | null; fundClientId?: string | null; clientName?: string | null
  triggerReason: string; resolutionStatus: 'Open' | 'Cleared' | 'Suspended' | 'ReportedPPATK'
  resolutionNotes?: string | null; resolvedBy?: string | null; resolvedAt?: string | null
}

export interface MiAmlTransactionAlert {
  id: string; alertDate: string; fundId?: string | null; fundCode?: string | null; fundClientId?: string | null; clientName?: string | null
  amlRuleCode: string; transactionAmount: number; triggerSummary: string
  resolutionStatus: 'Open' | 'Cleared' | 'Suspended' | 'ReportedPPATK'
  resolutionNotes?: string | null; resolvedBy?: string | null; resolvedAt?: string | null
}

export interface MiInvestmentOrder {
  id: string; orderDate: string; valueDate: string
  fundId: string; fundCode: string; fundName: string; fundCashAccountId?: string | null
  instrumentId: string; instrumentCode: string; instrumentName: string; instrumentSubType: string
  currencyId: string; currencyCode: string; instrumentGroup: 'Equity' | 'Bond' | 'TimeDeposit' | 'MutualFund'
  orderAction: 'Buy' | 'Sell' | 'Placement' | 'Rollover' | 'Liquidate'; inputMethod: string
  orderQuantity: number; targetPrice: number; orderGrossAmount: number
  cashAvailableSnapshot: number; aumNettSnapshot: number
  dealingStatus: string; settlementStatus: string
  isExposureBreached: boolean; breachNotes?: string | null; remarks?: string | null
  equityDetail?: { orderLots: number; boardType: string; isOffshore: boolean; indicativeBrokerName?: string | null } | null
  bondDetail?: { bondSubType: string; nominalAmount: number; cleanPrice: number; yieldPct?: number | null; accruedDays: number; accruedInterest: number; isNettMode: boolean; isCrossFund: boolean; counterpartFundCode?: string | null } | null
  timeDepositDetail?: { bankId: string; bankName: string; parentDepositOrderId?: string | null; principalAmount: number; interestRatePct: number; interestDaysBasis: string; placementDate: string; maturityDate: string; tenorDays: number; interestPaymentType: string; amountToTransfer: number } | null
  mutualFundDetail?: { estimatedNav: number; estimatedUnits: number; feePct: number; feeAmount: number } | null
  executionCount: number
  workflow: MiApprovableMeta
}

export interface MiInvestmentExecution {
  id: string; investmentOrderId: string; orderDocNo: string; fundCode: string; instrumentCode: string; instrumentGroup: string; orderAction: string
  counterpartId: string; counterpartName: string; dealDate: string
  donePrice: number; doneLot: number; doneVolume: number; principalAmount: number
  acqDate?: string | null; acqPrice?: number | null; acqVolume?: number | null
  commissionAmount: number; levyAmount: number; kpeiAmount: number; vatAmount: number; whtAmount: number; capitalGainTaxAmount: number
  netProceeds: number; brokerReference?: string | null; settlementCount: number; workflow: MiApprovableMeta
}

export interface MiInvestmentSettlement {
  id: string; investmentExecutionId: string; executionDocNo: string; orderDocNo: string; fundCode: string; instrumentCode: string; instrumentGroup: string
  scheduledSettlementDate: string; actualSettlementDate?: string | null; settlementMode: string
  fundCashAccountId?: string | null; cashAccountNo?: string | null; settlementAmount: number
  isMaturedDeposit: boolean; ptpExportedAt?: string | null; settlementStatus: string
  settlementReference?: string | null; notes?: string | null; workflow: MiApprovableMeta
}

export interface MiCorporateActionEntitlement {
  id: string; fundId: string; fundCode: string; eligibleQuantity: number
  grossEntitlementAmount: number; taxAmount: number; netEntitlementAmount: number; additionalUnits: number
}

export interface MiCorporateAction {
  id: string; instrumentId: string; instrumentCode: string; instrumentName: string; actionType: string
  cumDate: string; exDate: string; recordingDate: string; paymentDate: string
  ratioNumerator?: number | null; ratioDenominator?: number | null; amountPerUnit: number; taxRatePct: number
  accountingGenerated: boolean; notes?: string | null; entitlements: MiCorporateActionEntitlement[]; workflow: MiApprovableMeta
}

export interface MiExercise {
  id: string; exerciseDate: string; fundId: string; fundCode: string
  sourceInstrumentId: string; sourceInstrumentCode: string; targetInstrumentId: string; targetInstrumentCode: string
  exerciseQuantity: number; exercisePrice: number; totalExerciseAmount: number; notes?: string | null; workflow: MiApprovableMeta
}

export interface MiAssetMovement {
  id: string; movementDate: string; fromFundId: string; fromFundCode: string; toFundId: string; toFundCode: string
  instrumentId: string; instrumentCode: string; instrumentGroup: string
  currentBalanceUnits: number; movePercentage: number; moveUnits: number; valuationPrice: number; moveValue: number
  reason?: string | null; workflow: MiApprovableMeta
}

// =========================================================================
// Fase 4 — Fund Accounting, EOD Trails, Close NAV, Journals, TB & Reports
// =========================================================================
export interface MiEodBatchRun {
  id: string; batchNumber: string; valuationDate: string; fundId?: string | null; fundCode?: string | null
  batchScope: string; runStatus: 'Running' | 'Completed' | 'Superseded' | 'Voided'
  stepSummaryJson: string; logMessages?: string | null; voidReason?: string | null; voidedBy?: string | null; voidedAt?: string | null; createdAt: string
}

export interface MiPortfolioValuation {
  id: string; eodBatchRunId?: string | null; valuationDate: string; fundId: string; fundCode: string
  instrumentId: string; instrumentCode: string; instrumentName: string; instrumentGroup: string
  holdingUnits: number; avgCostPrice: number; avgFxRate: number; marketClosePrice: number
  marketValueBase: number; unrealizedGainLoss: number; accruedCouponOrInterest: number
}

export interface MiCloseNav {
  id: string; eodBatchRunId?: string | null; navDate: string; fundId: string; fundCode: string; fundName: string
  totalAssets: number; totalLiabilities: number; netAssetValue: number; outstandingUnits: number
  navPerUnit: number; navSource: string; isSyncedToClosePrice: boolean; notes?: string | null; workflow: MiApprovableMeta
}

export interface MiChartOfAccountMapping {
  id: string; custodianBankId?: string | null; custodianBankCode?: string | null; custodianAccountCode: string; custodianAccountName: string
  internalAccountCode: string; internalAccountName: string; normalBalance: string
  toleranceAmount: number; journalEventCode?: string | null; isActive: boolean; workflow: MiApprovableMeta
}

export interface MiJournalLine {
  id: string; lineNo: number; internalAccountCode: string; accountName: string
  debitAmount: number; creditAmount: number; currencyId: string; currencyCode: string; fxRate: number; baseAmount: number
}

export interface MiJournalHeader {
  id: string; journalNumber: string; eodBatchRunId?: string | null; postingDate: string; fundId: string; fundCode: string
  journalEventCode: string; sourceEntityType?: string | null; description: string
  totalDebit: number; totalCredit: number; isReversal: boolean; reversedJournalId?: string | null; createdAt: string
  lines: MiJournalLine[]
}

export interface MiTbReconcileItem {
  id: string; internalAccountCode: string; accountName: string; custodianAccountCode?: string | null
  glBalance: number; bkBalance: number; variance: number; toleranceAmount: number
  matchStatus: 'Matched' | 'WithinTolerance' | 'Mismatch'
}

export interface MiTbReconcileBatch {
  id: string; valueDate: string; custodianBankId: string; custodianBankName: string
  fundId: string; fundCode: string; fundName: string; isMultishareParent: boolean
  totalAccounts: number; matchedCount: number; withinToleranceCount: number; mismatchCount: number
  notes?: string | null; items: MiTbReconcileItem[]; workflow: MiApprovableMeta
}

export interface MiTbReconcileLock {
  id: string; valueDate: string; fundId: string; fundCode: string; isLocked: boolean
  lockedAt?: string | null; lockedBy?: string | null; unlockedAt?: string | null; unlockedBy?: string | null; remarks?: string | null
}

export interface MiRiskProfileMonitoringRow {
  sidNumber?: string | null; ifuaNumber?: string | null; clientCode: string; clientName: string
  fundCode: string; investorRiskProfile?: string | null; fundRiskProfile?: string | null
  unitPosition: number; cashPosition: number; isRiskMismatch: boolean
}

export interface MiPvrReportRow {
  valuationDate: string; fundCode: string; instrumentCode: string; instrumentName: string; instrumentGroup: string
  holdingUnits: number; avgCostPrice: number; avgFxRate: number; marketClosePrice: number
  marketValueBase: number; unrealizedGainLoss: number; weightPct: number
}

export interface MiTrialBalanceRow {
  fundCode: string; internalAccountCode: string; accountName: string
  totalDebit: number; totalCredit: number; netBalance: number
}
