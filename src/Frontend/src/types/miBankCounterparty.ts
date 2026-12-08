import type { MiLookupOption, MiWorkflowBase } from './miCoreMaster'

export interface MiMasterValueOption {
  code: string
  label: string
  subType?: string | null
}

export interface MiBankCounterpartyLookups {
  holdings: MiLookupOption[]
  issuers: MiLookupOption[]
  banks: MiLookupOption[]
  bankBranches: MiLookupOption[]
  markets: MiLookupOption[]
  currencies: MiLookupOption[]
  counterparts: MiLookupOption[]
  masterValues: Record<string, MiMasterValueOption[]>
}

export interface MiHolding extends MiWorkflowBase {
  code: string
  name: string
  description?: string | null
  issuerCount: number
}

export interface MiIssuer extends MiWorkflowBase {
  code: string
  name: string
  holdingId?: string | null
  holdingCode?: string | null
  holdingName?: string | null
  description?: string | null
}

export interface MiBank extends MiWorkflowBase {
  code: string
  name: string
  biCode?: string | null
  clearingCode?: string | null
  rtgsCode?: string | null
  sinvestCode?: string | null
  ptpCodeIDR?: string | null
  ptpCodeUSD?: string | null
  nkpdCode?: string | null
  countryCode: string
  issuerId?: string | null
  issuerCode?: string | null
  issuerName?: string | null
  isSyariah: boolean
  feeLLG: number
  feeRTGS: number
  minForRTGS: number
  stampDuty: number
  journalRoundingMode: string
  journalDecimalPlaces: number
  interestDaysType: string
  interestPaymentType: string
  paymentInterestSpecificDay?: number | null
  paymentModeOnMaturity: string
  branchCount: number
}

export interface MiBankBranchContact {
  id?: string
  sortOrder: number
  contactName: string
  attn?: string | null
  phone?: string | null
  fax?: string | null
  email?: string | null
  isPrimary: boolean
}

export interface MiBankBranch extends MiWorkflowBase {
  code: string
  name: string
  bankId: string
  bankCode: string
  bankName: string
  branchType: 'BankAccount' | 'Custodian' | string
  bankAccountNo?: string | null
  bankAccountName?: string | null
  ptpCode?: string | null
  cityName?: string | null
  address?: string | null
  contactPerson?: string | null
  interestDaysType?: string | null
  isEnabled: boolean
  isDefault: boolean
  remarks?: string | null
  contactCount: number
  contacts: MiBankBranchContact[]
}

export interface MiBankInterestSetup extends MiWorkflowBase {
  effectiveDate: string
  bankBranchId?: string | null
  bankBranchCode?: string | null
  bankBranchName?: string | null
  bankCode?: string | null
  feeType: 'Flat' | 'Tiering' | string
  minimumBalance: number
  interestPercent: number
  interestDays: number
  rangeFrom?: number | null
  rangeTo?: number | null
  remarks?: string | null
}

export interface MiCounterpartFeeSetup {
  id: string
  counterpartId: string
  effectiveDate: string
  feeType: string
  rangeFrom: number
  rangeTo?: number | null
  portionPercent: number
  portionAmount: number
  remarks?: string | null
  createdAt: string
  createdBy?: string | null
  updatedAt?: string | null
  updatedBy?: string | null
}

export interface MiCounterpart extends MiWorkflowBase {
  code: string
  name: string
  bloombergCode?: string | null
  sinvestCode?: string | null
  counterpartType: string
  marketId?: string | null
  marketCode?: string | null
  countryCode: string
  currencyId?: string | null
  currencyCode?: string | null
  safekeepingAccountNo?: string | null
  placeOfSettlement?: string | null
  alternateCode?: string | null
  alternateName?: string | null
  isBank: boolean
  limitTrxForStampDuty: number
  feeStampDuty: number
  roundingMode: string
  decimalPlaces: number
  contactPerson?: string | null
  email?: string | null
  phone?: string | null
  fax?: string | null
  address?: string | null
  description?: string | null
  feeSetupCount: number
  feeSetups: MiCounterpartFeeSetup[]
}

export interface ComponentRoundingSpec {
  roundingMode: string
  decimalPlaces: number
}

export interface CommissionRoundingMatrix {
  commission: ComponentRoundingSpec
  levy: ComponentRoundingSpec
  kpei: ComponentRoundingSpec
  vat: ComponentRoundingSpec
  wht: ComponentRoundingSpec
  incomeTaxSell: ComponentRoundingSpec
}

export interface MiCounterpartCommission extends MiWorkflowBase {
  effectiveDate: string
  code: string
  counterpartId: string
  counterpartCode: string
  counterpartName: string
  fundId?: string | null
  fundLabel?: string | null
  currencyId: string
  currencyCode: string
  boardType: string
  includeTax: boolean
  brokerFeePercent: number
  commissionPercent: number
  levyPercent: number
  kpeiPercent: number
  vatPercent: number
  whtPercent: number
  incomeTaxSellPercent: number
  otcType: 'Percent' | 'Amount' | string
  otcPercent: number
  otcAmount: number
  roundingMatrix: CommissionRoundingMatrix
  remarks?: string | null
}

export interface CalculateCommissionBreakdownResult {
  brokerFeePercent: number
  commissionPercent: number
  levyPercent: number
  kpeiPercent: number
  vatPercent: number
  whtPercent: number
  currencyCode: string
  formulaNote: string
}

export interface MiConsignee extends MiWorkflowBase {
  code: string
  name: string
  accountNo?: string | null
  bankInformation?: string | null
  beneficiaryName?: string | null
  taxId?: string | null
  currencyId?: string | null
  currencyCode?: string | null
  taxTypeCode?: string | null
  isPPN: boolean
  taxPercentage: number
  incomeType?: string | null
  personName?: string | null
  position?: string | null
  phone?: string | null
  fax?: string | null
  email?: string | null
  address?: string | null
  description?: string | null
}
