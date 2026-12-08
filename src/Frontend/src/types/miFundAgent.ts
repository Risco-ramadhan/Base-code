import type { MiLookupOption, MiWorkflowBase } from './miCoreMaster'
import type { MiMasterValueOption } from './miBankCounterparty'

export interface MiFundAgentLookups {
  currencies: MiLookupOption[]
  custodianBranches: MiLookupOption[]
  bankBranches: MiLookupOption[]
  counterparts: MiLookupOption[]
  departments: MiLookupOption[]
  indices: MiLookupOption[]
  funds: MiLookupOption[]
  agents: MiLookupOption[]
  groupAgents: MiLookupOption[]
  masterValues: Record<string, MiMasterValueOption[]>
}

export interface MiFund extends MiWorkflowBase {
  code: string
  name: string
  currencyId: string
  currencyCode: string
  fundTypeCode: string
  fundCategoryCode: string
  fundTypeInternalCode: string
  bankBranchId?: string | null
  bankBranchCode?: string | null
  bankBranchName?: string | null
  counterpartId?: string | null
  counterpartCode?: string | null
  effectiveDate: string
  issueDate: string
  maturityDate?: string | null
  closingDate?: string | null
  ojkEffectiveLetterDate?: string | null
  npwp?: string | null
  ojkLetter?: string | null
  maxUnits: number
  initialNav: number
  internalCode?: string | null
  accountingCode?: string | null
  bloombergCode?: string | null
  isin?: string | null
  fundSid?: string | null
  safekeepingAccountNo?: string | null
  nkpdName?: string | null
  sinvestCode?: string | null
  mFeeMethod: string
  sharingFeeCalculation: string
  defaultPaymentDate: number
  whtDueDate?: string | null
  closePriceMethodIbpa?: string | null
  entryApproveTimeCutoff?: string | null
  kpdNoContract?: string | null
  kpdDateFromContract?: string | null
  kpdDateToContract?: string | null
  kpdNoAdendum?: string | null
  kpdDateAdendum?: string | null
  navRoundingMode: string
  navDecimalPlaces: number
  unitRoundingMode: string
  unitDecimalPlaces: number
  subscriptionFeePercent: number
  redemptionFeePercent: number
  switchingFeePercent: number
  remainingBalanceUnit: number
  maxRedemptPerDay: number
  maxSwitchingPerDay: number
  minSubs: number
  subsequentAmount: number
  minBalRedsAmt: number
  minBalSwitchAmt: number
  minBalSwitchToAmt: number
  bitNeedRecon: boolean
  bitSinvestFee: boolean
  bitInternalClosePrice: boolean
  bitInvestmentHighRisk: boolean
  bitNonWht: boolean
  bitSyariahFund: boolean
  bitDormantFund: boolean
  bitAllowSwitching: boolean
  bitExposureSwitchOut: boolean
  bitPartialRedemption: boolean
  remarks?: string | null
  cashRefCount: number
}

export interface MatureFundItem {
  id: string
  code: string
  name: string
  fundCategoryCode: string
  maturityDate: string
  daysOverdueOrRemaining: number
}

export interface MiFundFeeTier {
  id: string
  fundFeeId: string
  feeType: string
  effectiveDate: string
  dateAmortize?: string | null
  rangeFrom: number
  rangeTo?: number | null
  miFeePercent: number
  miFeeAmount: number
  remarks?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiFundOtherFeeSetup {
  id: string
  fundFeeId: string
  custodiFeeType: string
  valueType: string
  feeType: string
  effectiveDate: string
  aumFrom: number
  aumTo?: number | null
  feePercent: number
  feeAmount: number
  feeDays: number
  bitActDivDays: boolean
  remarks?: string | null
  createdAt: string
  createdBy?: string | null
}

export interface MiFundFee extends MiWorkflowBase {
  fundId: string
  fundCode: string
  fundName: string
  effectiveDate: string
  dateOfPayment: number
  managementFeePercent: number
  custodiFeePercent: number
  auditFeeAmount: number
  switchingFeePercent: number
  movementFeeAmount: number
  bitActDivDays: boolean
  managementFeeDays: number
  custodiFeeDays: number
  sinvestFeeDays: number
  bitPendingSubscription: boolean
  bitPendingRedemption: boolean
  bitPendingSwitchIn: boolean
  cbestEquityAmount: number
  cbestCorpBondAmount: number
  cbestGovBondAmount: number
  accruedInterestCalculation?: string | null
  taxInterestDeposit: boolean
  memo?: string | null
  tiers: MiFundFeeTier[]
  otherFees: MiFundOtherFeeSetup[]
}

export interface MiBackLoadSetup extends MiWorkflowBase {
  effectiveDate: string
  fundId: string
  fundCode: string
  fundName: string
  agentId?: string | null
  agentCode?: string | null
  agentName?: string | null
  holdingPeriodDays: number
  minimumSubs: number
  redempFeePercent: number
  remarks?: string | null
}

export interface MiFundIndex extends MiWorkflowBase {
  fundId: string
  fundCode: string
  fundName: string
  indexId: string
  indexCode: string
  indexName: string
  isPrimary: boolean
  remarks?: string | null
}

export interface MiFundIndexSetup extends MiWorkflowBase {
  effectiveDate: string
  fundId: string
  fundCode: string
  fundName: string
  indexId: string
  indexCode: string
  indexName: string
  weightPercent: number
  taxPercent: number
  additionalPercent: number
  remarks?: string | null
}

export interface FundIndexWeightCheck {
  effectiveDate: string
  fundId: string
  fundCode: string
  fundName: string
  indexCount: number
  totalWeightPercent: number
  isBalanced: boolean
}

export interface MiFundCashRef extends MiWorkflowBase {
  code: string
  name: string
  fundId: string
  fundCode: string
  fundName: string
  accountType: string
  currencyId: string
  currencyCode: string
  bankBranchId: string
  bankBranchCode: string
  bankBranchName: string
  bankAccountNo: string
  bankAccountName?: string | null
  safeKeepingAccountNo?: string | null
  agentId?: string | null
  agentCode?: string | null
  fundJournalAccountLabel?: string | null
  isPublic: boolean
  isDefaultInvestment: boolean
  defaultAutoDebit: boolean
  remarks?: string | null
}

export interface MiSwitchingFund extends MiWorkflowBase {
  fundFromId: string
  fundFromCode: string
  fundFromName: string
  fundToId: string
  fundToCode: string
  fundToName: string
  switchType: string
  remarks?: string | null
}

export interface MiCutOffDateAperdDsc extends MiWorkflowBase {
  cutoffDate: string
  agentId: string
  agentCode: string
  agentName: string
  fundId: string
  fundCode: string
  fundName: string
  remarks?: string | null
}

export interface MiAgent extends MiWorkflowBase {
  code: string
  name: string
  typeCode: string
  businessType: string
  mFeeMethod: string
  sharingFeeCalculation: string
  agentFeePercent: number
  email?: string | null
  phone?: string | null
  fax?: string | null
  address?: string | null
  npwpNo?: string | null
  bankAccountNo?: string | null
  bankInformation?: string | null
  beneficiaryName?: string | null
  parentAgentId?: string | null
  parentAgentCode?: string | null
  parentAgentName?: string | null
  parentEffectiveDate?: string | null
  hierarchyLevel: number
  isGroup: boolean
  depth: number
  departmentId?: string | null
  departmentCode?: string | null
  bitIsAgentBank: boolean
  bitIsAgentCsr: boolean
  bitAllowedFifo: boolean
  enableTransaction: boolean
  bitPpn: boolean
  bitPph23: boolean
  pph23Percent: number
  bitPph21: boolean
  bitNotActive: boolean
  joinDate?: string | null
  waperdNo?: string | null
  waperdExpiredDate?: string | null
  aajiNo?: string | null
  aajiExpiredDate?: string | null
  description?: string | null
  childCount: number
}

export interface AgentRestructureResult {
  agentsUpdated: number
  maxDepth: number
  executedAtUtc: string
}

export interface MiAgentFeeSetup extends MiWorkflowBase {
  effectiveDate: string
  fundId: string
  fundCode: string
  fundName: string
  agentId: string
  agentCode: string
  agentName: string
  typeTrx: string
  feeType: string
  dateAmortize?: string | null
  rangeFrom: number
  rangeTo?: number | null
  miFeePercent: number
  miFeeAmount: number
  ojkFee: number
  pksNumber?: string | null
  minimumDays: number
  remarks?: string | null
}

export interface MiParentAgentMovement extends MiWorkflowBase {
  movementDate: string
  agentId: string
  agentCode: string
  agentName: string
  oldParentAgentId?: string | null
  oldParentAgentCode?: string | null
  oldParentAgentName?: string | null
  newParentAgentId: string
  newParentAgentCode: string
  newParentAgentName: string
  memo?: string | null
  isApplied: boolean
}
