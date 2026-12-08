import type { MiLookupOption, MiWorkflowBase } from './miCoreMaster'
import type { MiMasterValueOption } from './miBankCounterparty'

export interface MiClientComplianceLookups {
  offices: MiLookupOption[]
  departments: MiLookupOption[]
  currencies: MiLookupOption[]
  bankBranches: MiLookupOption[]
  funds: MiLookupOption[]
  agents: MiLookupOption[]
  directClients: MiLookupOption[]
  users: MiLookupOption[]
  masterValues: Record<string, MiMasterValueOption[]>
}

// 1. Office & Branch
export interface MiOffice extends MiWorkflowBase {
  code: string
  name: string
  address?: string | null
  cityCode?: string | null
  countryCode: string
  zipCode?: string | null
  phone?: string | null
  faxNo?: string | null
  email?: string | null
  managerName?: string | null
  cashRefPaymentLabel?: string | null
  paymentInstruction?: string | null
  isGroup: boolean
  parentOfficeId?: string | null
  parentOfficeCode?: string | null
  parentOfficeName?: string | null
  depth: number
  remarks?: string | null
}

// 2. Employee & Officer
export interface MiEmployee extends MiWorkflowBase {
  code: string
  name: string
  nik?: string | null
  npwp?: string | null
  genderCode?: string | null
  birthDate?: string | null
  maritalStatusCode?: string | null
  childrenCount: number
  addressKtp?: string | null
  addressDomicile?: string | null
  bpjsTkNo?: string | null
  bpjsKesNo?: string | null
  bankAccountNo?: string | null
  positionCode?: string | null
  otherPosition?: string | null
  chiefCode?: string | null
  departmentId?: string | null
  departmentCode?: string | null
  officeId?: string | null
  officeCode?: string | null
  subRedempCode?: string | null
  dateOfWork?: string | null
  skNumber?: string | null
  skDate?: string | null
  skExpiredDate?: string | null
  skFormatCode?: string | null
  licenseName?: string | null
  licenseExpiredDate?: string | null
  licenseStatusCode?: string | null
  bitReportToOjk: boolean
  remarks?: string | null
}

export interface ExpiringEmployeeLicense {
  id: string
  code: string
  name: string
  skNumber?: string | null
  skExpiredDate?: string | null
  licenseName?: string | null
  licenseExpiredDate?: string | null
  daysUntilExpiry: number
}

// 3. Authorized Signature
export interface MiSignature extends MiWorkflowBase {
  name: string
  position: string
  bitIsDefault1: boolean
  bitIsDefault2: boolean
  bitIsDefault3: boolean
  bitIsDefault4: boolean
  remarks?: string | null
}

// 4. Direct Investor KYC + 4 Child Tables
export interface MiFundClientAccount {
  id: string
  fundClientMasterId: string
  accountCode: string
  ifuaCode?: string | null
  agentId?: string | null
  agentCode?: string | null
  openingDateSinvest?: string | null
  bitIsSuspend: boolean
  cantSubscription: boolean
  cantRedemption: boolean
  cantSwitching: boolean
  dormantDate?: string | null
  statusApuppt?: string | null
  remarks?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiFundClientBank {
  id: string
  fundClientMasterId: string
  bankBranchId?: string | null
  bankBranchCode?: string | null
  bankBranchName?: string | null
  currencyId: string
  currencyCode: string
  accountNo: string
  accountName: string
  accountType?: string | null
  bitIsDefault: boolean
  isActive: boolean
  createdAt: string
  createdBy?: string | null
}

export interface MiFundClientParty {
  id: string
  fundClientMasterId: string
  partyRole: string
  fullName: string
  jobPosition?: string | null
  identityTypeCode?: string | null
  identityNumber?: string | null
  identityExpiredDate?: string | null
  npwpNo?: string | null
  nationalityCode?: string | null
  ownershipPercent?: number | null
  relationshipCode?: string | null
  email?: string | null
  phone?: string | null
  address?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiFundClientRiskAnswer {
  id: string
  fundClientMasterId: string
  questionnaireId: string
  questionIdText: string
  answerId: string
  prefixAnswer: string
  answerIdText: string
  scoreSnapshot: number
  answeredAt: string
}

export interface ClientRiskScoreSummary {
  fundClientMasterId: string
  totalScore: number
  investorRiskProfileCode?: string | null
  investorRiskProfileLabel?: string | null
  answers: MiFundClientRiskAnswer[]
}

export interface MiFundClientMaster extends MiWorkflowBase {
  clientCode: string
  oldClientCode?: string | null
  name: string
  investorType: number
  clientCategoryCode?: string | null
  internalCategoryCode?: string | null
  sid?: string | null
  npwp?: string | null
  npwpRegistrationDate?: string | null
  countryCode: string
  nationalityCode: string
  provinceCode?: string | null
  cityCode?: string | null
  email?: string | null
  mobilePhone?: string | null
  homePhone?: string | null
  officePhone?: string | null
  fax?: string | null
  firstName?: string | null
  middleName?: string | null
  lastName?: string | null
  birthPlace?: string | null
  birthDate?: string | null
  genderCode?: string | null
  maritalStatusCode?: string | null
  religionCode?: string | null
  educationCode?: string | null
  occupationCode?: string | null
  otherOccupation?: string | null
  incomeRangeCode?: string | null
  sourceOfFundCode?: string | null
  investmentObjectiveCode?: string | null
  identityTypeCode?: string | null
  identityNumber?: string | null
  identityExpiredDate?: string | null
  identityAddress?: string | null
  domicileAddress?: string | null
  spouseName?: string | null
  motherMaidenName?: string | null
  companyName?: string | null
  companyTypeCode?: string | null
  characteristicCode?: string | null
  lineOfBusinessCode?: string | null
  domicileTypeCode?: string | null
  nibNumber?: string | null
  siupNo?: string | null
  siupExpiredDate?: string | null
  skdNo?: string | null
  skdExpiredDate?: string | null
  articlesOfAssocNo?: string | null
  establishedDate?: string | null
  establishedPlace?: string | null
  asset1Year?: number | null
  profit1Year?: number | null
  companyAddress?: string | null
  isPep: boolean
  pepRelationCode?: string | null
  pepName?: string | null
  isFaceToFace: boolean
  referralCode?: string | null
  fatcaStatusCode?: string | null
  fatcaCrsCode?: string | null
  tinNumber?: string | null
  tinIssuanceCountry?: string | null
  giinNumber?: string | null
  substantialUsOwnerName?: string | null
  substantialUsOwnerAddress?: string | null
  substantialUsOwnerTin?: string | null
  totalQuestionnaireScore: number
  investorRiskProfileCode?: string | null
  amlRiskScore: number
  kycRiskProfileCode?: string | null
  hasAmlAlert: boolean
  kycAmendmentDate?: string | null
  remarks?: string | null
  accounts: MiFundClientAccount[]
  banks: MiFundClientBank[]
  parties: MiFundClientParty[]
  riskAnswers: MiFundClientRiskAnswer[]
}

// 5. APERD Investor KYC
export interface MiFundClientAperdOfficer {
  id: string
  fundClientAperdId: string
  fullName: string
  jobPosition?: string | null
  identityNumber?: string | null
  email?: string | null
  phone?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiFundClientAperdBank {
  id: string
  fundClientAperdId: string
  bankBranchId?: string | null
  bankBranchName?: string | null
  currencyId: string
  currencyCode: string
  accountNo: string
  accountName: string
  bitIsDefault: boolean
  createdAt: string
  createdBy?: string | null
}

export interface MiFundClientAperd extends MiWorkflowBase {
  clientCode: string
  name: string
  investorType: number
  agentId: string
  agentCode: string
  agentName: string
  saCode?: string | null
  sid?: string | null
  ifuaCode?: string | null
  npwp?: string | null
  identityNumber?: string | null
  email?: string | null
  mobilePhone?: string | null
  nationalityCode: string
  provinceCode?: string | null
  cityCode?: string | null
  address?: string | null
  occupationCode?: string | null
  companyName?: string | null
  investorRiskProfileCode?: string | null
  kycRiskProfileCode?: string | null
  isPep: boolean
  fatcaStatusCode?: string | null
  tinNumber?: string | null
  bitIsSuspend: boolean
  cantSubscription: boolean
  cantRedemption: boolean
  cantSwitching: boolean
  hasAmlAlert: boolean
  remarks?: string | null
  officers: MiFundClientAperdOfficer[]
  banks: MiFundClientAperdBank[]
}

// 6. Investor KYC Document
export interface MiFundClientDocument extends MiWorkflowBase {
  fundClientMasterId: string
  clientCode: string
  clientName: string
  documentTypeCode: string
  documentTitle: string
  fileName?: string | null
  contentType?: string | null
  fileSizeBytes: number
  hasFile: boolean
  expiredDate?: string | null
  remarks?: string | null
}

// 7. Risk Profile & Scoring
export interface MiRiskProfileScore extends MiWorkflowBase {
  investorType: number
  fromValue: number
  toValue: number
  riskProfileCode: string
  riskProfileLabel: string
  remarks?: string | null
}

export interface MiKycRiskProfileScore extends MiWorkflowBase {
  fromValue: number
  toValue: number
  kycRiskLevelCode: string
  kycRiskLevelLabel: string
  remarks?: string | null
}

export interface MiFundRiskProfile extends MiWorkflowBase {
  fundId: string
  fundCode: string
  fundName: string
  riskProfileCode: string
  riskProfileLabel: string
  remarks?: string | null
}

// 8. Risk Questionnaire
export interface MiRiskQuestionnaireAnswer {
  id: string
  questionnaireId: string
  prefixAnswer: string
  answerIdText: string
  answerEnText?: string | null
  score: number
  createdAt: string
  createdBy?: string | null
}

export interface MiRiskQuestionnaire extends MiWorkflowBase {
  investorType: number
  priorityNo: number
  questionIdText: string
  questionEnText?: string | null
  description?: string | null
  isEnabled: boolean
  remarks?: string | null
  answers: MiRiskQuestionnaireAnswer[]
}

// 9. AML Watchlist, High-Risk Values, Alert PIC & Screening Logs
export interface MiBlackListName extends MiWorkflowBase {
  refDocNo?: string | null
  watchlistTypeCode: string
  name: string
  nameAlias?: string | null
  identityTypeCode?: string | null
  identityNumber?: string | null
  passportNumber?: string | null
  npwpNo?: string | null
  birthPlace?: string | null
  birthDate?: string | null
  nationalityCode?: string | null
  genderCode?: string | null
  occupation?: string | null
  address?: string | null
  bankName?: string | null
  bankAccountNo?: string | null
  sourceData?: string | null
  listedDate?: string | null
  expiredDate?: string | null
  description?: string | null
}

export interface MiHighRiskValue extends MiWorkflowBase {
  parameterCategory: string
  code: string
  label: string
  isHighRisk: boolean
  kycScore: number
  riskCddLevel: string
  remarks?: string | null
}

export interface MiHighRiskAlertPic extends MiWorkflowBase {
  fundId: string
  fundCode: string
  fundName: string
  userId: string
  username: string
  fullName: string
  alertCategory: string
  remarks?: string | null
}

export interface MiAmlScreeningLog {
  id: string
  batchCode: string
  targetScope: string
  fundClientMasterId?: string | null
  fundClientAperdId?: string | null
  clientCode: string
  clientName: string
  matchedWatchlistId?: string | null
  matchedWatchlistName?: string | null
  matchedWatchlistType?: string | null
  similarityPercent: number
  thresholdUsed: number
  highRiskReasons?: string | null
  calculatedAmlScore: number
  calculatedRiskLevel?: string | null
  screenedAt: string
  screenedBy?: string | null
}

export interface AmlScreeningRunSummary {
  batchCode: string
  targetScope: string
  thresholdPercent: number
  totalClientsEvaluated: number
  watchlistHitCount: number
  highRiskFlaggedCount: number
  findings: MiAmlScreeningLog[]
}
