<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiFundClientListItem, MiFundClientDetail, MiAgent, MiBank, MiBankBranch, MiCurrency, MiRiskQuestionnaire,
  MiMasterValue, MiTextExportFile, BulkSidIfuaImportResult, BatchRiskProfileRow,
  MiClientBankAccount, MiClientBeneficialOwner, MiClientFamilyMember, MiClientHeir,
  MiClientShareholder, MiClientKeyPerson, MiClientAgentAssignment, MiClientDocument
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const filterViewMode = ref<'ALL' | 'SID' | 'IFUA' | 'PENDING_IFUA'>('ALL')
const filterInvestorType = ref<string | null>(null)
const filterChannel = ref<string | null>(null)
const filterIfua = ref<string | null>(null)
const filterStatus = ref<string | null>(null)
const search = ref('')

const clients = ref<MiFundClientListItem[]>([])
const agents = ref<MiAgent[]>([])
const banks = ref<MiBank[]>([])
const bankBranches = ref<MiBankBranch[]>([])
const currencies = ref<MiCurrency[]>([])
const questionnaires = ref<MiRiskQuestionnaire[]>([])
const masterValues = ref<MiMasterValue[]>([])

const mvOptions = (typeCode: string, fallback: string[]) => {
  const matched = masterValues.value
    .filter(m => m.typeCode.toUpperCase() === typeCode.toUpperCase() && m.isActive)
    .map(m => ({ title: `${m.code} — ${m.descOne}`, value: m.code }))
  return matched.length ? matched : fallback.map(x => ({ title: x, value: x }))
}

const branchesForBank = (bankId?: string | null) =>
  bankId ? bankBranches.value.filter(b => b.bankId === bankId) : []

// KPI Summaries
const indCount = computed(() => clients.value.filter(c => c.investorType === 'Individual').length)
const insCount = computed(() => clients.value.filter(c => c.investorType === 'Institution').length)
const activeIfuaCount = computed(() => clients.value.filter(c => c.ifuaStatus === 'Active' && !c.isSuspended).length)
const flaggedClientCount = computed(() => clients.value.filter(c => c.isWatchlistFlagged || c.isSuspended || c.cantSubscribe || c.cantRedeem || c.cantSwitch).length)

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

// Create / Edit Complex 5-Tab KYC Dialog
const formDialog = ref(false)
const formTab = ref('core')
const clientTabOrder = ['core', 'profile', 'structure', 'bo_fatca', 'banks_docs'] as const
const clientTabIndex = computed(() => clientTabOrder.indexOf(formTab.value as any))
const prevClientTab = () => { if (clientTabIndex.value > 0) formTab.value = clientTabOrder[clientTabIndex.value - 1] }
const nextClientTab = () => { if (clientTabIndex.value < clientTabOrder.length - 1) formTab.value = clientTabOrder[clientTabIndex.value + 1] }

const editingId = ref<string | null>(null)
const saving = ref(false)
const clientFormRef = ref<any>(null)
const clientFormError = ref('')

const defaultIndividual = () => ({
  fullName: '', firstName: '', middleName: '', lastName: '',
  identityType: 'KTP', nikNumber: '', passportNumber: '',
  identityRegDate: null as string | null, identityExpDate: null as string | null, identityLifetime: true,
  npwpNumber: '', npwpRegDate: null as string | null,
  birthPlace: '', birthDate: null as string | null, birthCountry: 'ID',
  gender: 'Male', religion: '', maritalStatus: 'Single', education: 'S1', mothersMaidenName: '', spouseName: '',
  nationality: 'ID', email: '', phoneNumber: '', mobilePhone: '', faxNumber: '',
  identityCountry: 'ID', identityProvince: '', identityCity: '', identityDistrict: '', identitySubDistrict: '', identityRt: '', identityRw: '', identityZipCode: '', identityAddress: '',
  correspondenceSameAsIdentity: true, correspondenceCountry: 'ID', correspondenceProvince: '', correspondenceCity: '', correspondenceDistrict: '', correspondenceSubDistrict: '', correspondenceRt: '', correspondenceRw: '', correspondenceZipCode: '', correspondenceAddress: '',
  domicileSameAsIdentity: true, domicileCountry: 'ID', domicileProvince: '', domicileCity: '', domicileDistrict: '', domicileSubDistrict: '', domicileRt: '', domicileRw: '', domicileZipCode: '', domicileAddress: '',
  occupation: '', employerName: '', jobPosition: '', lengthOfEmploymentMonths: null as number | null,
  incomeBracket: '', additionalIncomeBracket: '',
  sourceOfFund: 'Salary', sourceOfFundOther: '',
  investmentObjective: 'CapitalGrowth', investmentObjectiveOther: '',
  officeCountry: 'ID', officeProvince: '', officeCity: '', officeDistrict: '', officeSubDistrict: '', officeZipCode: '', officeAddress: '', officePhone: '',
  isPep: false, isUsPerson: false, fatcaStatus: 'NonUS', tinNumber: '', foreignTinNumber: '', tinIssuanceCountry: 'ID',
  familyRelationshipSummary: ''
})

const defaultInstitution = () => ({
  companyName: '', companyType: 'PT', characteristic: 'Private', lineOfBusiness: 'FinancialServices', lineOfBusinessOther: '',
  deedNumber: '', deedDate: null as string | null, establishmentPlace: '', establishmentDate: null as string | null, establishmentCountry: 'ID',
  npwpNumber: '', npwpRegDate: null as string | null, nibNumber: '',
  siupNumber: '', siupExpDate: null as string | null, skdNumber: '', skdExpDate: null as string | null,
  domicileCountry: 'ID', legalForm: 'PT', industrySector: '',
  assetSizeBracket: '', incomeBracket: '', annualRevenue: null as number | null,
  assetLast1Year: null as number | null, assetLast2Year: null as number | null, assetLast3Year: null as number | null,
  operatingProfitLast1Year: null as number | null, operatingProfitLast2Year: null as number | null, operatingProfitLast3Year: null as number | null,
  sourceOfFund: 'OperatingRevenue', sourceOfFundOther: '',
  investmentObjective: 'TreasuryManagement', investmentObjectiveOther: '',
  companyCountry: 'ID', companyProvince: '', companyCity: '', companyDistrict: '', companySubDistrict: '', companyZipCode: '', officeAddress: '',
  domicileSameAsCompany: true, domicileProvince: '', domicileCity: '', domicileDistrict: '', domicileSubDistrict: '', domicileZipCode: '', domicileAddress: '',
  contactPersonName: '', contactEmail: '', contactPhone: '', faxNumber: '', website: '', authorizedSignatoryName: '',
  fatcaStatus: 'ActiveNFFE', giinNumber: '', substantialUsOwnerName: '', substantialUsOwnerAddress: '', substantialUsOwnerTin: ''
})

const createEmptyClientForm = () => ({
  clientCode: '', cifNumber: '',
  investorType: 'Individual' as 'Individual' | 'Institution',
  salesChannel: 'Direct' as 'Direct' | 'APERD',
  agentId: (agents.value[0]?.id ?? null) as string | null,
  displayName: '', sidNumber: '', ifuaNumber: '',
  cantSubscribe: false, cantRedeem: false, cantSwitch: false, isAffiliated: false,
  openingDateSinvest: null as string | null, deactivationDate: null as string | null,
  activeStatusMaster: 'Active', activeStatusSubRek: 'Active',
  onlineFlag: true, assetOwner: 'Self',
  isSellingAgent: false, sellingAgentCode: '', kycStatementType: 'Electronic', description: '',
  submitImmediately: false,
  individualProfile: defaultIndividual(),
  institutionProfile: defaultInstitution(),
  bankAccounts: banks.value.length && currencies.value.length
    ? [{ bankId: banks.value[0].id, bankBranchId: null, currencyId: currencies.value[0].id, accountNumber: '', accountHolderName: '', bicCode: '', biMemberCode: '', isDefaultRedemption: true, activeStatus: true, noBank: 1 }] as MiClientBankAccount[]
    : [] as MiClientBankAccount[],
  beneficialOwners: [] as MiClientBeneficialOwner[],
  familyMembers: [] as MiClientFamilyMember[],
  heirs: [] as MiClientHeir[],
  shareholders: [] as MiClientShareholder[],
  keyPersons: [] as MiClientKeyPerson[],
  agentAssignments: [] as MiClientAgentAssignment[],
  documents: [] as MiClientDocument[]
})

const clientForm = ref(createEmptyClientForm())

// Computed live totals for Ownership / Allocation validation
const totalShareholderPct = computed(() => clientForm.value.shareholders.reduce((acc, s) => acc + Number(s.ownershipPct || 0), 0))
const totalHeirPct = computed(() => clientForm.value.heirs.reduce((acc, h) => acc + Number(h.allocationPct || 0), 0))
const totalBoPct = computed(() => clientForm.value.beneficialOwners.reduce((acc, b) => acc + Number(b.ownershipPct || 0), 0))

// Validation Rules
const reqRule = (label: string) => (v: any) => (v !== null && v !== undefined && String(v).trim() !== '') || `${label} is required`
const nikRule = (v: string) => {
  if (!v || !v.trim()) return true
  return v.replace(/\D/g, '').length === 16 || 'NIK / KTP must be exactly 16 digits'
}
const npwpRule = (v: string) => {
  if (!v || !v.trim()) return true
  const len = v.replace(/\D/g, '').length
  return len === 15 || len === 16 || 'NPWP must be 15 or 16 digits'
}
const nibRule = (v: string) => {
  if (!v || !v.trim()) return true
  return v.replace(/\D/g, '').length === 13 || 'NIB must be exactly 13 digits'
}
const emailRule = (v: string) => {
  if (!v || !v.trim()) return true
  return /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(v.trim()) || 'Invalid email address'
}
const ageRule = (v: string | null) => {
  if (!v) return true
  const bd = new Date(v)
  const today = new Date()
  if (bd > today) return 'Birth date cannot be in the future'
  const age = today.getFullYear() - bd.getFullYear() - (today < new Date(today.getFullYear(), bd.getMonth(), bd.getDate()) ? 1 : 0)
  return age >= 17 || 'Investor must be at least 17 years old'
}

// Detail Drawer / Dialog
const detailDialog = ref(false)
const detailTab = ref('summary')
const selectedDetail = ref<MiFundClientDetail | null>(null)

// SID/IFUA Dialog
const sidDialog = ref(false)
const sidTargetId = ref<string | null>(null)
const sidForm = ref({ sidNumber: '', ifuaNumber: '', ifuaStatus: 'Active', remarks: '' })

// Suspend Dialog
const suspendDialog = ref(false)
const suspendTarget = ref<MiFundClientListItem | null>(null)
const suspendReason = ref('')

// Dual KYC Risk Assessment Dialog
const riskDialog = ref(false)
const riskModeTab = ref('questionnaire')
const riskTarget = ref<MiFundClientListItem | null>(null)
const selectedAnswers = ref<Record<string, string>>({})
const riskNotes = ref('')
const weightedForm = ref({ factor1Score: 3, factor2Score: 3, factor3Score: 2, factor4Score: 2, factor5Score: 2, notes: '' })

const computedWeightedPreview = computed(() => {
  const f = weightedForm.value
  if (riskTarget.value?.investorType === 'Institution') {
    return (0.20 * (Number(f.factor1Score) + Number(f.factor2Score) + Number(f.factor3Score) + Number(f.factor4Score) + Number(f.factor5Score))).toFixed(2)
  }
  return (0.25 * (Number(f.factor1Score) + Number(f.factor2Score) + Number(f.factor3Score) + Number(f.factor4Score))).toFixed(2)
})

// Export S-INVEST PTP Dialog
const exportDialog = ref(false)
const exportMode = ref<'NewSID' | 'NewIFUA' | 'Amendment'>('NewSID')
const exportInvestorType = ref<'Individual' | 'Institution'>('Individual')
const exportDateFrom = ref(new Date(new Date().setFullYear(new Date().getFullYear() - 1)).toISOString().slice(0, 10))
const exportDateTo = ref(new Date().toISOString().slice(0, 10))
const exporting = ref(false)

// Bulk Upload SID / IFUA Dialog
const bulkSidDialog = ref(false)
const bulkSidInvestorType = ref<'Individual' | 'Institution'>('Individual')
const bulkSidRawText = ref('')
const bulkSidLoading = ref(false)
const bulkSidResult = ref<BulkSidIfuaImportResult | null>(null)

// Batch Weighted Risk Profile from FCP Dialog
const batchRiskDialog = ref(false)
const batchRiskDate = ref(new Date().toISOString().slice(0, 10))
const batchRiskType = ref<'Individual' | 'Institution'>('Individual')
const batchRiskLoading = ref(false)
const batchRiskRows = ref<BatchRiskProfileRow[]>([])

const downloadTextFile = (file: MiTextExportFile) => {
  const blob = new Blob([file.content], { type: file.contentType || 'text/plain;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = file.fileName
  document.body.appendChild(a)
  a.click()
  document.body.removeChild(a)
  URL.revokeObjectURL(url)
}

const runExportSinvest = async () => {
  exporting.value = true
  try {
    const { data } = await api.get<ApiResponse<MiTextExportFile>>('/mi/clients/export-sinvest', {
      params: {
        exportType: exportMode.value,
        investorType: exportInvestorType.value,
        dateFrom: exportDateFrom.value,
        dateTo: exportDateTo.value
      }
    })
    downloadTextFile(data.data)
    snackbar.notify(`Exported ${data.data.rowCount} records (${data.data.fileName}).`)
    exportDialog.value = false
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Export S-INVEST failed', 'error')
  } finally {
    exporting.value = false
  }
}

const onBulkSidFileSelected = (ev: Event) => {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const reader = new FileReader()
  reader.onload = () => { bulkSidRawText.value = String(reader.result || '') }
  reader.readAsText(file)
}

const runBulkSidImport = async () => {
  if (!bulkSidRawText.value.trim()) { snackbar.notify('Please upload or paste SID/IFUA text content.', 'warning'); return }
  bulkSidLoading.value = true
  try {
    const { data } = await api.post<ApiResponse<BulkSidIfuaImportResult>>('/mi/clients/import-sid-ifua', {
      investorType: bulkSidInvestorType.value,
      rawText: bulkSidRawText.value
    })
    bulkSidResult.value = data.data
    snackbar.notify(`Bulk SID/IFUA finished: ${data.data.updatedCount} updated, ${data.data.skippedCount} skipped.`)
    await loadClients()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Bulk SID/IFUA upload failed', 'error')
  } finally {
    bulkSidLoading.value = false
  }
}

const runBatchRiskProfile = async () => {
  batchRiskLoading.value = true
  try {
    const { data } = await api.post<ApiResponse<BatchRiskProfileRow[]>>('/mi/clients/batch-risk-profile', {
      positionDate: batchRiskDate.value,
      investorType: batchRiskType.value
    })
    batchRiskRows.value = data.data
    snackbar.notify(`Batch Weighted Risk Profile generated for ${data.data.length} investors from FCP.`)
    await loadClients()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Batch risk profile generation failed', 'error')
  } finally {
    batchRiskLoading.value = false
  }
}

const loadClients = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (filterViewMode.value && filterViewMode.value !== 'ALL') params.viewMode = filterViewMode.value
    if (filterInvestorType.value) params.investorType = filterInvestorType.value
    if (filterChannel.value) params.salesChannel = filterChannel.value
    if (filterIfua.value) params.ifuaStatus = filterIfua.value
    if (filterStatus.value) params.status = filterStatus.value
    if (search.value.trim()) params.search = search.value.trim()

    const { data } = await api.get<ApiResponse<MiFundClientListItem[]>>('/mi/clients', { params })
    clients.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load fund clients', 'error')
  } finally {
    loading.value = false
  }
}

const loadLookups = async () => {
  try {
    const [ag, b, br, c, q, mv] = await Promise.all([
      api.get<ApiResponse<MiAgent[]>>('/mi/funds/agents'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
      api.get<ApiResponse<MiBankBranch[]>>('/mi/reference/bank-branches'),
      api.get<ApiResponse<MiCurrency[]>>('/mi/reference/currencies'),
      api.get<ApiResponse<MiRiskQuestionnaire[]>>('/mi/compliance/questionnaires'),
      api.get<ApiResponse<MiMasterValue[]>>('/mi/reference/master-values'),
    ])
    agents.value = ag.data.data
    banks.value = b.data.data
    bankBranches.value = br.data.data
    currencies.value = c.data.data
    questionnaires.value = q.data.data
    masterValues.value = mv.data.data
  } catch { /* ignore */ }
}

const openCreate = () => {
  editingId.value = null
  clientFormError.value = ''
  formTab.value = 'core'
  clientForm.value = createEmptyClientForm()
  formDialog.value = true
}

const openDetail = async (id: string) => {
  try {
    const { data } = await api.get<ApiResponse<MiFundClientDetail>>(`/mi/clients/${id}`)
    selectedDetail.value = data.data
    detailTab.value = 'summary'
    detailDialog.value = true
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load client detail', 'error')
  }
}

const openEdit = async (id: string) => {
  try {
    const { data } = await api.get<ApiResponse<MiFundClientDetail>>(`/mi/clients/${id}`)
    const d = data.data
    editingId.value = d.id
    clientFormError.value = ''
    formTab.value = 'core'
    clientForm.value = {
      clientCode: d.clientCode, cifNumber: d.cifNumber ?? '', investorType: d.investorType, salesChannel: d.salesChannel,
      agentId: d.agentId ?? null, displayName: d.displayName, sidNumber: d.sidNumber ?? '', ifuaNumber: d.ifuaNumber ?? '',
      cantSubscribe: d.cantSubscribe, cantRedeem: d.cantRedeem, cantSwitch: d.cantSwitch, isAffiliated: d.isAffiliated,
      openingDateSinvest: d.openingDateSinvest ?? null, deactivationDate: d.deactivationDate ?? null,
      activeStatusMaster: d.activeStatusMaster ?? 'Active', activeStatusSubRek: d.activeStatusSubRek ?? 'Active',
      onlineFlag: d.onlineFlag, assetOwner: d.assetOwner ?? '', isSellingAgent: d.isSellingAgent, sellingAgentCode: d.sellingAgentCode ?? '',
      kycStatementType: d.kycStatementType ?? 'Electronic', description: d.description ?? '', submitImmediately: false,
      individualProfile: d.individualProfile ? { ...defaultIndividual(), ...Object.fromEntries(Object.entries(d.individualProfile).map(([k, v]) => [k, v ?? (defaultIndividual() as any)[k]])) } as any : defaultIndividual(),
      institutionProfile: d.institutionProfile ? { ...defaultInstitution(), ...Object.fromEntries(Object.entries(d.institutionProfile).map(([k, v]) => [k, v ?? (defaultInstitution() as any)[k]])) } as any : defaultInstitution(),
      bankAccounts: d.bankAccounts.map(b => ({ ...b, bicCode: b.bicCode ?? '', biMemberCode: b.biMemberCode ?? '', activeStatus: b.activeStatus ?? true })),
      beneficialOwners: d.beneficialOwners.map(bo => ({ ...bo })),
      familyMembers: d.familyMembers.map(f => ({ ...f })),
      heirs: d.heirs.map(h => ({ ...h })),
      shareholders: d.shareholders.map(s => ({ ...s })),
      keyPersons: d.keyPersons.map(k => ({ ...k })),
      agentAssignments: d.agentAssignments.map(a => ({ ...a })),
      documents: d.documents.map(doc => ({ ...doc }))
    }
    formDialog.value = true
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Load failed', 'error') }
}

const setDefaultBank = (idx: number) => {
  clientForm.value.bankAccounts.forEach((b, i) => { b.isDefaultRedemption = i === idx })
}

const saveClient = async () => {
  clientFormError.value = ''
  if (clientFormRef.value) {
    const { valid } = await clientFormRef.value.validate()
    if (!valid) {
      clientFormError.value = 'Please fix highlighted validation errors across KYC tabs before saving.'
      return
    }
  }
  if (totalShareholderPct.value > 100.0001) {
    clientFormError.value = `Total Shareholder ownership (${totalShareholderPct.value.toFixed(2)}%) exceeds 100%.`
    formTab.value = 'structure'
    return
  }
  if (totalHeirPct.value > 100.0001) {
    clientFormError.value = `Total Heir allocation (${totalHeirPct.value.toFixed(2)}%) exceeds 100%.`
    formTab.value = 'structure'
    return
  }
  if (totalBoPct.value > 100.0001) {
    clientFormError.value = `Total Beneficial Owner ownership (${totalBoPct.value.toFixed(2)}%) exceeds 100%.`
    formTab.value = 'bo_fatca'
    return
  }

  saving.value = true
  try {
    const f = clientForm.value
    const payload = {
      ...f,
      openingDateSinvest: f.openingDateSinvest || null,
      deactivationDate: f.deactivationDate || null,
      individualProfile: f.investorType === 'Individual'
        ? {
            ...f.individualProfile,
            fullName: f.individualProfile.fullName || f.displayName,
            birthDate: f.individualProfile.birthDate || null,
            identityRegDate: f.individualProfile.identityRegDate || null,
            identityExpDate: f.individualProfile.identityLifetime ? null : (f.individualProfile.identityExpDate || null),
            npwpRegDate: f.individualProfile.npwpRegDate || null,
            lengthOfEmploymentMonths: f.individualProfile.lengthOfEmploymentMonths || null
          }
        : null,
      institutionProfile: f.investorType === 'Institution'
        ? {
            ...f.institutionProfile,
            companyName: f.institutionProfile.companyName || f.displayName,
            deedDate: f.institutionProfile.deedDate || null,
            establishmentDate: f.institutionProfile.establishmentDate || null,
            npwpRegDate: f.institutionProfile.npwpRegDate || null,
            siupExpDate: f.institutionProfile.siupExpDate || null,
            skdExpDate: f.institutionProfile.skdExpDate || null
          }
        : null,
      bankAccounts: f.bankAccounts.filter(b => b.accountNumber.trim()),
      beneficialOwners: f.beneficialOwners.filter(bo => bo.fullName.trim()),
      familyMembers: f.familyMembers.filter(m => m.fullName.trim()),
      heirs: f.heirs.filter(h => h.fullName.trim()),
      shareholders: f.shareholders.filter(s => s.fullName.trim()),
      keyPersons: f.keyPersons.filter(k => k.fullName.trim()),
      agentAssignments: f.agentAssignments.filter(a => a.agentId),
      documents: f.documents.filter(d => d.documentType.trim() && d.documentNumber.trim())
    }
    const { data } = editingId.value
      ? await api.put<ApiResponse<MiFundClientDetail>>(`/mi/clients/${editingId.value}`, payload)
      : await api.post<ApiResponse<MiFundClientDetail>>('/mi/clients', payload)

    formDialog.value = false
    if (data.data.isWatchlistFlagged) {
      snackbar.notify(`Client saved — WATCHLIST HIT DETECTED: ${data.data.watchlistMatchSummary}`, 'warning')
    } else {
      snackbar.notify('Fund client KYC saved cleanly.')
    }
    await loadClients()
  } catch (err: any) {
    clientFormError.value = err?.response?.data?.message || 'Failed to save fund client'
    snackbar.notify(clientFormError.value, 'error')
  } finally {
    saving.value = false
  }
}

const openSidDialog = (c: MiFundClientListItem) => {
  sidTargetId.value = c.id
  sidForm.value = { sidNumber: c.sidNumber ?? '', ifuaNumber: c.ifuaNumber ?? '', ifuaStatus: c.ifuaStatus, remarks: '' }
  sidDialog.value = true
}

const saveSidIfua = async () => {
  if (!sidTargetId.value) return
  try {
    await api.put(`/mi/clients/${sidTargetId.value}/sid-ifua`, sidForm.value)
    sidDialog.value = false
    snackbar.notify('SID / IFUA updated & recorded in amendment history.')
    await loadClients()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Update failed', 'error') }
}

const openSuspendDialog = (c: MiFundClientListItem) => {
  suspendTarget.value = c
  suspendReason.value = ''
  suspendDialog.value = true
}

const saveSuspend = async () => {
  if (!suspendTarget.value) return
  try {
    await api.post(`/mi/clients/${suspendTarget.value.id}/suspend`, {
      isSuspended: !suspendTarget.value.isSuspended,
      reason: suspendReason.value
    })
    suspendDialog.value = false
    snackbar.notify(suspendTarget.value.isSuspended ? 'Account reactivated.' : 'Account suspended.')
    await loadClients()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Suspend toggle failed', 'error') }
}

const openRiskDialog = (c: MiFundClientListItem) => {
  riskTarget.value = c
  riskModeTab.value = 'questionnaire'
  selectedAnswers.value = {}
  riskNotes.value = ''
  weightedForm.value = { factor1Score: 3, factor2Score: 3, factor3Score: 2, factor4Score: 2, factor5Score: 2, notes: '' }
  riskDialog.value = true
}

const submitRiskAssessment = async () => {
  if (!riskTarget.value) return
  if (riskModeTab.value === 'weighted') {
    try {
      const { data } = await api.post<ApiResponse<MiFundClientDetail>>(`/mi/clients/${riskTarget.value.id}/weighted-risk-profile`, {
        factor1Score: Number(weightedForm.value.factor1Score),
        factor2Score: Number(weightedForm.value.factor2Score),
        factor3Score: Number(weightedForm.value.factor3Score),
        factor4Score: Number(weightedForm.value.factor4Score),
        factor5Score: riskTarget.value.investorType === 'Institution' ? Number(weightedForm.value.factor5Score) : null,
        notes: weightedForm.value.notes || null
      })
      riskDialog.value = false
      snackbar.notify(`Weighted Risk Profile synced: ${data.data.effectiveRiskAppetiteCode} (Score ${data.data.weightedRiskScore}/5.00)`)
      await loadClients()
    } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Weighted risk calculation failed', 'error') }
    return
  }

  const optionIds = Object.values(selectedAnswers.value).filter(Boolean)
  if (optionIds.length === 0) {
    snackbar.notify('Please select an answer for at least one question.', 'warning')
    return
  }
  try {
    const { data } = await api.post<ApiResponse<MiFundClientDetail>>(`/mi/clients/${riskTarget.value.id}/risk-assessment`, {
      selectedOptionIds: optionIds,
      notes: riskNotes.value || null
    })
    riskDialog.value = false
    snackbar.notify(`KYC Risk Appetite synced: ${data.data.effectiveRiskAppetiteCode}`)
    await loadClients()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Risk scoring failed', 'error') }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(async () => {
  await Promise.all([loadLookups(), loadClients()])
})
</script>

<template>
  <div>
    <!-- Page Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Fund Clients &amp; Full KYC Registry</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Unified Individual &amp; Institution Investor Master with 3-Tier Addresses, Governance, FATCA/CRS, Watchlist Screening &amp; Risk Profile Sync.
        </p>
      </div>
      <div class="d-flex flex-wrap ga-2">
        <v-btn variant="outlined" color="secondary" prepend-icon="mdi-file-export-outline" @click="exportDialog = true">Export S-INVEST</v-btn>
        <v-btn variant="outlined" color="info" prepend-icon="mdi-upload-outline" @click="bulkSidResult = null; bulkSidDialog = true">Upload SID/IFUA</v-btn>
        <v-btn variant="outlined" color="warning" prepend-icon="mdi-shield-sync-outline" @click="batchRiskDialog = true">Batch Risk (FCP)</v-btn>
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadClients">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-account-plus-outline" @click="openCreate">Register Fund Client</v-btn>
      </div>
    </div>

    <!-- KPI Summary Row -->
    <v-row dense class="mb-5">
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4 h-100">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Total Investors</div><div class="text-h5 font-weight-bold mt-1">{{ clients.length }}</div></div>
            <v-avatar color="primary" variant="tonal" rounded="lg" size="42"><v-icon>mdi-account-group-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4 h-100">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Ind / Institution</div><div class="text-h5 font-weight-bold mt-1">{{ indCount }} / {{ insCount }}</div></div>
            <v-avatar color="info" variant="tonal" rounded="lg" size="42"><v-icon>mdi-domain</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4 h-100">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Active IFUA</div><div class="text-h5 font-weight-bold text-success mt-1">{{ activeIfuaCount }}</div></div>
            <v-avatar color="success" variant="tonal" rounded="lg" size="42"><v-icon>mdi-card-account-details-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4 h-100">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Flagged / Restricted</div><div class="text-h5 font-weight-bold text-warning mt-1">{{ flaggedClientCount }}</div></div>
            <v-avatar color="warning" variant="tonal" rounded="lg" size="42"><v-icon>mdi-shield-alert-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Filter Bar -->
    <v-card class="materio-card pa-4 mb-4">
      <div class="d-flex flex-wrap align-center ga-2 mb-3">
        <span class="text-caption font-weight-bold text-medium-emphasis mr-1">REGISTRY VIEW:</span>
        <v-btn-toggle v-model="filterViewMode" color="primary" density="compact" variant="outlined" mandatory @update:model-value="loadClients">
          <v-btn value="ALL" size="small">All Clients</v-btn>
          <v-btn value="SID" size="small">SID Ready</v-btn>
          <v-btn value="IFUA" size="small">IFUA Active</v-btn>
          <v-btn value="PENDING_IFUA" size="small">Pending IFUA</v-btn>
        </v-btn-toggle>
      </div>
      <v-row dense align="center">
        <v-col cols="12" sm="6" md="4">
          <v-text-field v-model="search" label="Search Code / Name / SID / IFUA" prepend-inner-icon="mdi-magnify" density="compact" variant="outlined" hide-details @keyup.enter="loadClients" />
        </v-col>
        <v-col cols="6" sm="3" md="2">
          <v-select v-model="filterInvestorType" :items="['Individual', 'Institution']" label="Investor Type" clearable density="compact" variant="outlined" hide-details @update:model-value="loadClients" />
        </v-col>
        <v-col cols="6" sm="3" md="2">
          <v-select v-model="filterChannel" :items="['Direct', 'APERD']" label="Channel" clearable density="compact" variant="outlined" hide-details @update:model-value="loadClients" />
        </v-col>
        <v-col cols="6" sm="3" md="2">
          <v-select v-model="filterIfua" :items="['Pending', 'Active', 'Suspended']" label="IFUA Status" clearable density="compact" variant="outlined" hide-details @update:model-value="loadClients" />
        </v-col>
        <v-col cols="6" sm="3" md="2">
          <v-select v-model="filterStatus" :items="['Draft', 'Pending', 'Approved', 'Rejected', 'Void']" label="Approval" clearable density="compact" variant="outlined" hide-details @update:model-value="loadClients" />
        </v-col>
      </v-row>
    </v-card>

    <!-- Main Clients Table -->
    <v-card class="materio-card overflow-hidden">
      <v-table density="comfortable" class="mi-data-table">
        <thead>
          <tr>
            <th>Client &amp; Document</th>
            <th>Investor &amp; Channel</th>
            <th>SID / IFUA</th>
            <th>KYC Risk Appetite</th>
            <th>Compliance &amp; Flags</th>
            <th>Approval</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="c in clients" :key="c.id">
            <td>
              <div class="font-weight-bold text-primary cursor-pointer" @click="openDetail(c.id)">{{ c.displayName }}</div>
              <div class="text-caption text-medium-emphasis">{{ c.clientCode }} &middot; {{ c.workflow.documentNumber }}</div>
            </td>
            <td>
              <div class="d-flex ga-1 mb-1">
                <v-chip size="x-small" :color="c.investorType === 'Individual' ? 'info' : 'deep-purple'" variant="tonal">{{ c.investorType }}</v-chip>
                <v-chip size="x-small" :color="c.salesChannel === 'APERD' ? 'warning' : 'success'" variant="outlined">{{ c.salesChannel }}</v-chip>
              </div>
              <div class="text-caption text-medium-emphasis">{{ c.agentName || 'No Agent' }}</div>
            </td>
            <td class="text-caption">
              <div>SID: <strong>{{ c.sidNumber || '-' }}</strong></div>
              <div>IFUA: {{ c.ifuaNumber || '-' }} <v-chip size="x-small" :color="c.ifuaStatus === 'Active' ? 'success' : c.ifuaStatus === 'Suspended' ? 'error' : 'warning'" variant="tonal">{{ c.ifuaStatus }}</v-chip></div>
            </td>
            <td>
              <v-chip v-if="c.effectiveRiskAppetiteCode" size="small" :color="c.effectiveRiskAppetiteCode === 'AGGRESSIVE' ? 'error' : c.effectiveRiskAppetiteCode === 'MODERATE' ? 'warning' : 'success'" variant="tonal" class="font-weight-bold">
                {{ c.effectiveRiskAppetiteCode }}
              </v-chip>
              <span v-else class="text-caption text-medium-emphasis">Not Assessed</span>
              <div v-if="c.weightedRiskScore" class="text-caption text-medium-emphasis mt-1">Score: {{ Number(c.weightedRiskScore).toFixed(2) }} / 5</div>
            </td>
            <td>
              <div class="d-flex flex-wrap ga-1">
                <v-chip v-if="c.isWatchlistFlagged" size="x-small" color="error" prepend-icon="mdi-alert" variant="flat">WATCHLIST</v-chip>
                <v-chip v-if="c.isSuspended" size="x-small" color="error" variant="tonal">SUSPENDED</v-chip>
                <v-chip v-if="c.cantSubscribe" size="x-small" color="warning" variant="outlined">No Subs</v-chip>
                <v-chip v-if="c.cantRedeem" size="x-small" color="warning" variant="outlined">No Redemp</v-chip>
                <v-chip v-if="c.cantSwitch" size="x-small" color="warning" variant="outlined">No Switch</v-chip>
                <v-chip v-if="c.isAffiliated" size="x-small" color="info" variant="tonal">Affiliated</v-chip>
                <v-chip v-if="!c.isWatchlistFlagged && !c.isSuspended && !c.cantSubscribe && !c.cantRedeem && !c.cantSwitch" size="x-small" color="success" variant="tonal">Clear</v-chip>
              </div>
            </td>
            <td><ApprovalStatusChip :status="c.workflow.approvalStatus" :current-step="c.workflow.currentStepOrder" :total-steps="c.workflow.totalSteps" /></td>
            <td>
              <div class="d-flex align-center ga-1 flex-wrap">
                <v-tooltip text="Inspect Full KYC Detail">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-eye-outline" size="x-small" variant="text" @click="openDetail(c.id)" /></template>
                </v-tooltip>
                <v-tooltip v-if="c.workflow.isEditable" text="Edit Draft KYC">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEdit(c.id)" /></template>
                </v-tooltip>
                <v-tooltip text="KYC Risk Profile (Questionnaire / Weighted)">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-clipboard-pulse-outline" size="x-small" color="info" variant="tonal" @click="openRiskDialog(c)" /></template>
                </v-tooltip>
                <v-tooltip text="Update SID / IFUA">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-card-account-details-outline" size="x-small" variant="text" @click="openSidDialog(c)" /></template>
                </v-tooltip>
                <v-tooltip :text="c.isSuspended ? 'Reactivate Account' : 'Suspend Account'">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" :icon="c.isSuspended ? 'mdi-lock-open-outline' : 'mdi-lock-alert-outline'" size="x-small" :color="c.isSuspended ? 'success' : 'error'" variant="text" @click="openSuspendDialog(c)" /></template>
                </v-tooltip>
                <MiWorkflowActions :workflow="c.workflow" :endpoint-base="`/mi/clients/${c.id}/workflow`" @done="loadClients" @timeline="openTimeline" />
              </div>
            </td>
          </tr>
          <tr v-if="!clients.length">
            <td colspan="7" class="text-center py-8 text-medium-emphasis">No fund clients found.</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Professional 5-Tab Complex KYC Dialog -->
    <v-dialog v-model="formDialog" max-width="1160" scrollable persistent>
      <v-card class="rounded-lg overflow-hidden">
        <!-- Sticky Header -->
        <div class="mi-dialog-header d-flex align-center justify-space-between">
          <div class="d-flex align-center ga-3">
            <v-avatar :color="clientForm.investorType === 'Individual' ? 'info' : 'deep-purple'" variant="tonal" rounded="lg" size="42">
              <v-icon>{{ clientForm.investorType === 'Individual' ? 'mdi-account-outline' : 'mdi-domain' }}</v-icon>
            </v-avatar>
            <div>
              <div class="d-flex align-center ga-2">
                <span class="text-h6 font-weight-bold" style="line-height: 1.2">
                  {{ editingId ? 'Edit Draft Fund Client KYC' : 'Register New Fund Client (Full KYC)' }}
                </span>
                <v-chip size="x-small" :color="clientForm.investorType === 'Individual' ? 'info' : 'deep-purple'" variant="tonal" class="font-weight-bold">
                  {{ clientForm.investorType }}
                </v-chip>
              </div>
              <div class="text-caption text-medium-emphasis mt-1">
                Step {{ clientTabIndex + 1 }} of 5 &mdash; Complete KYC identification, addresses, governance, FATCA/CRS &amp; bank accounts
              </div>
            </div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="formDialog = false" />
        </div>

        <!-- Tabs -->
        <v-tabs v-model="formTab" color="primary" class="mi-dialog-tabs" show-arrows>
          <v-tab value="core" prepend-icon="mdi-card-account-details-outline">1. Core &amp; Flags</v-tab>
          <v-tab value="profile" prepend-icon="mdi-account-box-outline">
            {{ clientForm.investorType === 'Individual' ? '2. Personal & Address' : '2. Legal & 3Y Fin' }}
          </v-tab>
          <v-tab value="structure" prepend-icon="mdi-account-group-outline">
            {{ clientForm.investorType === 'Individual' ? '3. Work & Family' : '3. Shareholders & BoD' }}
          </v-tab>
          <v-tab value="bo_fatca" prepend-icon="mdi-shield-account-outline">4. BO &amp; FATCA</v-tab>
          <v-tab value="banks_docs" prepend-icon="mdi-bank-outline">5. Banks &amp; Docs</v-tab>
        </v-tabs>

        <!-- Scrollable Body -->
        <v-card-text class="mi-dialog-body" style="max-height: 68vh">
          <v-alert v-if="clientFormError" type="error" variant="tonal" density="comfortable" class="mb-4" closable @click:close="clientFormError = ''">
            {{ clientFormError }}
          </v-alert>

          <v-form ref="clientFormRef">
            <v-window v-model="formTab">
              <!-- TAB 1: Core & Restrictions -->
              <v-window-item value="core">
                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-badge-outline</v-icon></span><span>Investor Identity &amp; Sales Channel</span></div>
                    <span class="text-caption text-medium-emphasis">Fields marked * are required</span>
                  </div>
                  <v-row>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.clientCode" label="Client Code *" :rules="[reqRule('Client Code')]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.investorType" :items="['Individual','Institution']" label="Investor Type *" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.salesChannel" :items="['Direct','APERD']" label="Sales Channel *" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.cifNumber" label="CIF Number" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" md="6"><v-text-field v-model="clientForm.displayName" label="Display / Full Legal Name *" :rules="[reqRule('Display Name')]" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.agentId" :items="agents" item-title="name" item-value="id" label="Primary Agent / APERD" clearable variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.assetOwner" label="Asset Owner" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-card-account-details-outline</v-icon></span><span>KSEI SID, IFUA &amp; Account Lifecycle</span></div>
                  </div>
                  <v-row>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.sidNumber" label="SID (KSEI)" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.ifuaNumber" label="IFUA Number" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.openingDateSinvest" type="date" label="S-INVEST Opening Date" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.kycStatementType" :items="['Electronic','Hardcopy','Both']" label="Statement Type" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.activeStatusMaster" :items="['Active','Dormant','Closed']" label="Master Status" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.activeStatusSubRek" :items="['Active','Frozen','Closed']" label="Sub-Rek Status" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.deactivationDate" type="date" label="Deactivation Date" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.sellingAgentCode" :disabled="!clientForm.isSellingAgent" label="SA Code (if Selling Agent)" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-shield-lock-outline</v-icon></span><span>Transaction Restrictions &amp; Compliance Flags</span></div>
                  </div>
                  <v-row dense>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile"><div><div class="text-body-2 font-weight-semibold text-error">Cant Subscribe</div><div class="text-caption text-medium-emphasis">Blocks new subscriptions</div></div><v-switch v-model="clientForm.cantSubscribe" color="error" density="compact" hide-details /></div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile"><div><div class="text-body-2 font-weight-semibold text-error">Cant Redeem</div><div class="text-caption text-medium-emphasis">Blocks redemptions</div></div><v-switch v-model="clientForm.cantRedeem" color="error" density="compact" hide-details /></div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile"><div><div class="text-body-2 font-weight-semibold text-error">Cant Switch</div><div class="text-caption text-medium-emphasis">Blocks fund switching</div></div><v-switch v-model="clientForm.cantSwitch" color="error" density="compact" hide-details /></div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile"><div><div class="text-body-2 font-weight-semibold">Affiliated Party</div><div class="text-caption text-medium-emphasis">Related party to MI</div></div><v-switch v-model="clientForm.isAffiliated" color="warning" density="compact" hide-details /></div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile"><div><div class="text-body-2 font-weight-semibold">Online / FrontSync</div><div class="text-caption text-medium-emphasis">Enabled for online channel</div></div><v-switch v-model="clientForm.onlineFlag" color="primary" density="compact" hide-details /></div>
                    </v-col>
                    <v-col cols="12" sm="6" md="4">
                      <div class="mi-flag-tile"><div><div class="text-body-2 font-weight-semibold">Is Selling Agent</div><div class="text-caption text-medium-emphasis">Act as APERD / SA entity</div></div><v-switch v-model="clientForm.isSellingAgent" color="info" density="compact" hide-details /></div>
                    </v-col>
                  </v-row>
                  <v-textarea v-model="clientForm.description" label="Internal KYC Remarks" rows="2" variant="outlined" density="compact" class="mt-4" hide-details />
                </div>
              </v-window-item>

              <!-- TAB 2: Profile & Addresses -->
              <v-window-item value="profile">
                <template v-if="clientForm.investorType === 'Individual'">
                  <div class="mi-section-card">
                    <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-details-outline</v-icon></span><span>Personal Identity &amp; Contact Information</span></div></div>
                    <v-row>
                      <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.firstName" label="First Name" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.middleName" label="Middle Name" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.lastName" label="Last Name" variant="outlined" density="compact" /></v-col>

                      <v-col cols="6" md="2"><v-select v-model="clientForm.individualProfile.identityType" :items="['KTP','Passport','KITAS']" label="ID Type" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.nikNumber" label="NIK / KTP (16 digits)" :rules="[nikRule]" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.passportNumber" label="Passport No" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.identityRegDate" type="date" label="ID Reg Date" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="1"><v-switch v-model="clientForm.individualProfile.identityLifetime" label="Life" color="primary" density="compact" hide-details /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.identityExpDate" :disabled="clientForm.individualProfile.identityLifetime" type="date" label="ID Expiry Date" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.npwpNumber" label="NPWP (15/16 digits)" :rules="[npwpRule]" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.npwpRegDate" type="date" label="NPWP Reg Date" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.birthPlace" label="Birth Place" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.birthDate" type="date" label="Birth Date (>= 17y)" :rules="[ageRule]" variant="outlined" density="compact" /></v-col>

                      <v-col cols="6" md="2"><v-select v-model="clientForm.individualProfile.gender" :items="['Male','Female']" label="Gender" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-select v-model="clientForm.individualProfile.religion" :items="mvOptions('RELIGION', ['Islam','Kristen','Katolik','Hindu','Buddha','Konghucu','Other'])" label="Religion" clearable variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-select v-model="clientForm.individualProfile.maritalStatus" :items="mvOptions('MARITAL_STATUS', ['Single','Married','Divorced','Widowed'])" label="Marital Status" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-select v-model="clientForm.individualProfile.education" :items="mvOptions('EDUCATION', ['SMA','D3','S1','S2','S3','Other'])" label="Education" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="2"><v-text-field v-model="clientForm.individualProfile.mothersMaidenName" label="Mother's Maiden Name" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="2"><v-text-field v-model="clientForm.individualProfile.spouseName" label="Spouse Name" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.email" label="Email Address" :rules="[emailRule]" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.mobilePhone" label="Mobile Phone" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="2"><v-text-field v-model="clientForm.individualProfile.phoneNumber" label="Home Phone" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-select v-model="clientForm.individualProfile.nationality" :items="mvOptions('COUNTRY', ['ID','SG','US','MY','JP'])" label="Nationality" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-switch v-model="clientForm.individualProfile.isPep" label="PEP Status" color="warning" density="compact" hide-details /></v-col>
                    </v-row>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-map-marker-outline</v-icon></span><span>Address 1: Identity Address (KTP / Official ID)</span></div></div>
                    <v-row>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.identityCountry" label="Country" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.individualProfile.identityProvince" label="Province" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.individualProfile.identityCity" label="City / Kota" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.identityDistrict" label="Kecamatan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.identitySubDistrict" label="Kelurahan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="4" md="2"><v-text-field v-model="clientForm.individualProfile.identityRt" label="RT" variant="outlined" density="compact" /></v-col>
                      <v-col cols="4" md="2"><v-text-field v-model="clientForm.individualProfile.identityRw" label="RW" variant="outlined" density="compact" /></v-col>
                      <v-col cols="4" md="2"><v-text-field v-model="clientForm.individualProfile.identityZipCode" label="Zip Code" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="6"><v-text-field v-model="clientForm.individualProfile.identityAddress" label="Identity Street Address" variant="outlined" density="compact" /></v-col>
                    </v-row>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title">
                      <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-email-fast-outline</v-icon></span><span>Address 2: Correspondence Address</span></div>
                      <v-switch v-model="clientForm.individualProfile.correspondenceSameAsIdentity" label="Same as Identity Address" color="primary" density="compact" hide-details />
                    </div>
                    <v-row v-if="!clientForm.individualProfile.correspondenceSameAsIdentity">
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.individualProfile.correspondenceProvince" label="Province" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.individualProfile.correspondenceCity" label="City" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.correspondenceDistrict" label="Kecamatan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.correspondenceSubDistrict" label="Kelurahan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.correspondenceZipCode" label="Zip Code" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12"><v-text-field v-model="clientForm.individualProfile.correspondenceAddress" label="Correspondence Street Address" variant="outlined" density="compact" hide-details /></v-col>
                    </v-row>
                    <div v-else class="text-caption text-medium-emphasis">Will automatically mirror the Identity Address upon saving.</div>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title">
                      <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-home-outline</v-icon></span><span>Address 3: Domicile Address</span></div>
                      <v-switch v-model="clientForm.individualProfile.domicileSameAsIdentity" label="Same as Identity Address" color="primary" density="compact" hide-details />
                    </div>
                    <v-row v-if="!clientForm.individualProfile.domicileSameAsIdentity">
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.individualProfile.domicileProvince" label="Province" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.individualProfile.domicileCity" label="City" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.domicileDistrict" label="Kecamatan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.domicileSubDistrict" label="Kelurahan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.domicileZipCode" label="Zip Code" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12"><v-text-field v-model="clientForm.individualProfile.domicileAddress" label="Domicile Street Address" variant="outlined" density="compact" hide-details /></v-col>
                    </v-row>
                    <div v-else class="text-caption text-medium-emphasis">Will automatically mirror the Identity Address upon saving.</div>
                  </div>
                </template>

                <!-- INSTITUTION PROFILE -->
                <template v-else>
                  <div class="mi-section-card">
                    <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-domain</v-icon></span><span>Legal Entity Permits &amp; Corporate Registration</span></div></div>
                    <v-row>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.institutionProfile.companyType" :items="mvOptions('COMPANY_TYPE', ['PT','Yayasan','DanaPensiun','Asuransi','Bank','Koperasi','Sekuritas','Other'])" label="Company Type" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.institutionProfile.characteristic" :items="mvOptions('CHARACTERISTIC', ['Private','BUMN','Multinational','FinancialInstitution','Government','NonProfit'])" label="Characteristic" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.institutionProfile.lineOfBusiness" :items="mvOptions('LINE_OF_BUSINESS', ['FinancialServices','Manufacturing','Trading','Technology','Energy','Healthcare','OTHERS'])" label="Line of Business" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.lineOfBusinessOther" :disabled="clientForm.institutionProfile.lineOfBusiness !== 'OTHERS'" label="Other Line of Business *" :rules="clientForm.institutionProfile.lineOfBusiness === 'OTHERS' ? [reqRule('Other Line of Business')] : []" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.deedNumber" label="Deed / Akta No" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.deedDate" type="date" label="Deed Date" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.establishmentPlace" label="Establishment Place" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.establishmentDate" type="date" label="Establishment Date" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.npwpNumber" label="Company NPWP (15/16d)" :rules="[npwpRule]" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.npwpRegDate" type="date" label="NPWP Reg Date" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.nibNumber" label="NIB (13 digits)" :rules="[nibRule]" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.institutionProfile.domicileCountry" :items="mvOptions('COUNTRY', ['ID','SG','US','MY','JP'])" label="Domicile Country" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.siupNumber" label="SIUP No" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.siupExpDate" type="date" label="SIUP Exp Date" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.skdNumber" label="SKD No" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.skdExpDate" type="date" label="SKD Exp Date" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.contactPersonName" label="Contact Person" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.contactEmail" label="Contact Email" :rules="[emailRule]" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="2"><v-text-field v-model="clientForm.institutionProfile.contactPhone" label="Contact Phone" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="2"><v-text-field v-model="clientForm.institutionProfile.faxNumber" label="Fax Number" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="2"><v-text-field v-model="clientForm.institutionProfile.website" label="Website" variant="outlined" density="compact" /></v-col>
                    </v-row>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-chart-box-outline</v-icon></span><span>3-Year Financial Summary &amp; Source of Funds</span></div></div>
                    <v-row>
                      <v-col cols="12" md="4"><v-text-field v-model.number="clientForm.institutionProfile.assetLast1Year" type="number" label="Total Asset (Year -1)" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model.number="clientForm.institutionProfile.assetLast2Year" type="number" label="Total Asset (Year -2)" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model.number="clientForm.institutionProfile.assetLast3Year" type="number" label="Total Asset (Year -3)" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model.number="clientForm.institutionProfile.operatingProfitLast1Year" type="number" label="Operating Profit (Y-1)" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model.number="clientForm.institutionProfile.operatingProfitLast2Year" type="number" label="Operating Profit (Y-2)" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model.number="clientForm.institutionProfile.operatingProfitLast3Year" type="number" label="Operating Profit (Y-3)" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.institutionProfile.sourceOfFund" :items="['OperatingRevenue','ShareholderEquity','InvestmentReturns','Grant','OTHERS']" label="Source of Fund" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.sourceOfFundOther" :disabled="clientForm.institutionProfile.sourceOfFund !== 'OTHERS'" label="Other Source" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.institutionProfile.investmentObjective" :items="['TreasuryManagement','CapitalGrowth','IncomeGeneration','Liquidity','OTHERS']" label="Investment Objective" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.institutionProfile.investmentObjectiveOther" :disabled="clientForm.institutionProfile.investmentObjective !== 'OTHERS'" label="Other Objective" variant="outlined" density="compact" /></v-col>
                    </v-row>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-office-building-marker-outline</v-icon></span><span>Company Address &amp; Primary Signatory</span></div></div>
                    <v-row>
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.institutionProfile.companyProvince" label="Province" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="clientForm.institutionProfile.companyCity" label="City" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.institutionProfile.companyDistrict" label="Kecamatan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.institutionProfile.companySubDistrict" label="Kelurahan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.institutionProfile.companyZipCode" label="Zip Code" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="8"><v-text-field v-model="clientForm.institutionProfile.officeAddress" label="Company Street Address" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.authorizedSignatoryName" label="Primary Authorized Signatory" variant="outlined" density="compact" /></v-col>
                    </v-row>
                  </div>
                </template>
              </v-window-item>

              <!-- TAB 3: Employment/Family/Heirs OR Shareholders/KeyPersons -->
              <v-window-item value="structure">
                <template v-if="clientForm.investorType === 'Individual'">
                  <div class="mi-section-card">
                    <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-briefcase-outline</v-icon></span><span>Employment, Income &amp; Office Address</span></div></div>
                    <v-row>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.individualProfile.occupation" :items="mvOptions('OCCUPATION', ['PrivateEmployee','CivilServant','Entrepreneur','Professional','Student','Housewife','Retired','Other'])" label="Occupation" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.employerName" label="Employer / Company Name" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.jobPosition" label="Job Position" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model.number="clientForm.individualProfile.lengthOfEmploymentMonths" type="number" label="Tenure (Months)" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-select v-model="clientForm.individualProfile.incomeBracket" :items="['<100M','100M-500M','500M-1B','1B-5B','>5B']" label="Annual Income" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.individualProfile.additionalIncomeBracket" :items="['None','<100M','100M-500M','>500M']" label="Additional Income" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-select v-model="clientForm.individualProfile.sourceOfFund" :items="mvOptions('SOURCE_OF_FUND', ['Salary','BusinessProfit','Inheritance','Savings','InvestmentReturn','OTHERS'])" label="Source of Fund" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.sourceOfFundOther" :disabled="clientForm.individualProfile.sourceOfFund !== 'OTHERS'" label="Other Source of Fund *" :rules="clientForm.individualProfile.sourceOfFund === 'OTHERS' ? [reqRule('Other Source of Fund')] : []" variant="outlined" density="compact" /></v-col>

                      <v-col cols="12" md="3"><v-select v-model="clientForm.individualProfile.investmentObjective" :items="mvOptions('INVESTMENT_OBJECTIVE', ['CapitalGrowth','Income','Speculation','Liquidity','Retirement','OTHERS'])" label="Investment Objective" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.investmentObjectiveOther" :disabled="clientForm.individualProfile.investmentObjective !== 'OTHERS'" label="Other Objective *" :rules="clientForm.individualProfile.investmentObjective === 'OTHERS' ? [reqRule('Other Objective')] : []" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.officeProvince" label="Office Province" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="3"><v-text-field v-model="clientForm.individualProfile.officeCity" label="Office City" variant="outlined" density="compact" /></v-col>

                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.officeDistrict" label="Office Kecamatan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.officeSubDistrict" label="Office Kelurahan" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.officeZipCode" label="Office Zip" variant="outlined" density="compact" /></v-col>
                      <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.officeAddress" label="Office Street Address" variant="outlined" density="compact" /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="clientForm.individualProfile.officePhone" label="Office Phone" variant="outlined" density="compact" /></v-col>
                    </v-row>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title">
                      <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-heart-outline</v-icon></span><span>Family Relationships ({{ clientForm.familyMembers.length }})</span></div>
                      <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.familyMembers.push({ relationship: 'Spouse', fullName: '', mobilePhone: '', occupation: '', identityNumber: '' })">Add Family Member</v-btn>
                    </div>
                    <div v-if="!clientForm.familyMembers.length" class="mi-empty-box">No family members added yet. Click "Add Family Member" to record spouse or parents.</div>
                    <div v-for="(fm, idx) in clientForm.familyMembers" :key="idx" class="mi-repeater-item">
                      <div class="d-flex justify-space-between align-center mb-2">
                        <span class="text-caption font-weight-bold text-primary">Family Member #{{ idx + 1 }}</span>
                        <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.familyMembers.splice(idx, 1)" />
                      </div>
                      <v-row dense>
                        <v-col cols="12" sm="6" md="2"><v-select v-model="fm.relationship" :items="['Spouse','Father','Mother','Child','Sibling']" label="Relationship" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" sm="6" md="3"><v-text-field v-model="fm.fullName" label="Full Name *" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="fm.identityNumber" label="NIK / ID" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="fm.mobilePhone" label="Mobile Phone" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" md="3"><v-text-field v-model="fm.occupation" label="Occupation" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="fm.birthPlace" label="Birth Place" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="fm.birthDate" type="date" label="Birth Date" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="3"><v-text-field v-model="fm.officeName" label="Office / Employer" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="fm.jobPosition" label="Position" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" md="3"><v-text-field v-model="fm.address" label="Address" density="compact" variant="outlined" hide-details /></v-col>
                      </v-row>
                    </div>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title">
                      <div class="mi-section-title-left">
                        <span class="mi-section-icon"><v-icon size="16">mdi-account-child-outline</v-icon></span>
                        <span>Heirs / Ahli Waris ({{ clientForm.heirs.length }})</span>
                        <v-chip size="x-small" :color="totalHeirPct > 100 ? 'error' : 'info'" variant="tonal">Total: {{ totalHeirPct.toFixed(1) }}%</v-chip>
                      </div>
                      <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.heirs.push({ fullName: '', relationship: 'Child', identityNumber: '', phoneNumber: '', allocationPct: Math.max(0, 100 - totalHeirPct) })">Add Heir</v-btn>
                    </div>
                    <div v-if="!clientForm.heirs.length" class="mi-empty-box">No heirs designated yet.</div>
                    <div v-for="(h, idx) in clientForm.heirs" :key="idx" class="mi-repeater-item">
                      <div class="d-flex justify-space-between align-center mb-2">
                        <span class="text-caption font-weight-bold text-primary">Heir #{{ idx + 1 }}</span>
                        <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.heirs.splice(idx, 1)" />
                      </div>
                      <v-row dense>
                        <v-col cols="12" sm="6" md="3"><v-text-field v-model="h.fullName" label="Heir Full Name *" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-select v-model="h.relationship" :items="['Spouse','Child','Parent','Sibling','Other']" label="Relationship" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="h.relationshipOther" :disabled="h.relationship !== 'Other'" label="Other Rel." density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="h.identityNumber" label="NIK / ID" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="h.phoneNumber" label="Phone" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="1"><v-text-field v-model.number="h.allocationPct" type="number" suffix="%" label="%" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" md="4"><v-text-field v-model="h.email" label="Heir Email" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" md="8"><v-text-field v-model="h.address" label="Heir Address" density="compact" variant="outlined" hide-details /></v-col>
                      </v-row>
                    </div>
                  </div>
                </template>

                <!-- INSTITUTION SHAREHOLDERS & KEY PERSONS -->
                <template v-else>
                  <div class="mi-section-card">
                    <div class="mi-section-title">
                      <div class="mi-section-title-left">
                        <span class="mi-section-icon"><v-icon size="16">mdi-chart-pie</v-icon></span>
                        <span>Shareholders / Pemegang Saham ({{ clientForm.shareholders.length }})</span>
                        <v-chip size="x-small" :color="totalShareholderPct > 100 ? 'error' : totalShareholderPct === 100 ? 'success' : 'warning'" variant="tonal">
                          Total: {{ totalShareholderPct.toFixed(2) }}% / 100%
                        </v-chip>
                      </div>
                      <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.shareholders.push({ shareholderType: 'Entity', fullName: '', nationality: 'ID', identityOrNibNumber: '', ownershipPct: Math.max(0, 100 - totalShareholderPct), isPep: false })">Add Shareholder</v-btn>
                    </div>
                    <div v-if="!clientForm.shareholders.length" class="mi-empty-box">No shareholders added yet. Total ownership cannot exceed 100%.</div>
                    <div v-for="(s, idx) in clientForm.shareholders" :key="idx" class="mi-repeater-item">
                      <div class="d-flex justify-space-between align-center mb-2">
                        <span class="text-caption font-weight-bold text-primary">Shareholder #{{ idx + 1 }}</span>
                        <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.shareholders.splice(idx, 1)" />
                      </div>
                      <v-row dense align="center">
                        <v-col cols="12" sm="4" md="2"><v-select v-model="s.shareholderType" :items="['Individual','Entity']" label="Type" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" sm="8" md="3"><v-text-field v-model="s.fullName" label="Shareholder Legal Name *" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="s.identityOrNibNumber" label="NIK / NIB" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="s.registrationDate" type="date" label="Reg Date" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model.number="s.ownershipPct" type="number" step="0.01" suffix="%" label="Ownership *" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="1"><v-switch v-model="s.isPep" label="PEP" color="warning" density="compact" hide-details /></v-col>
                        <v-col cols="6" md="3"><v-text-field v-model="s.nationality" label="Nationality / Country" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" md="9"><v-text-field v-model="s.registeredAddress" label="Registered Address" density="compact" variant="outlined" hide-details /></v-col>
                      </v-row>
                    </div>
                  </div>

                  <div class="mi-section-card">
                    <div class="mi-section-title">
                      <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-tie-outline</v-icon></span><span>Board of Directors (BoD) &amp; Authorized Officers ({{ clientForm.keyPersons.length }})</span></div>
                      <div class="d-flex ga-2">
                        <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.keyPersons.push({ roleType: 'BoD', fullName: '', positionTitle: 'Director', email: '', identityType: 'KTP', identityNumber: '', isPep: false })">Add BoD</v-btn>
                        <v-btn size="small" color="secondary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.keyPersons.push({ roleType: 'AuthorizedOfficer', fullName: '', positionTitle: 'Treasury Head', email: '', identityType: 'KTP', identityNumber: '', isPep: false })">Add Auth Officer</v-btn>
                      </div>
                    </div>
                    <div v-if="!clientForm.keyPersons.length" class="mi-empty-box">No Directors or Authorized Officers added yet.</div>
                    <div v-for="(kp, idx) in clientForm.keyPersons" :key="idx" class="mi-repeater-item">
                      <div class="d-flex justify-space-between align-center mb-2">
                        <div class="d-flex align-center ga-2">
                          <span class="text-caption font-weight-bold text-primary">Key Person #{{ idx + 1 }}</span>
                          <v-chip size="x-small" :color="kp.roleType === 'BoD' ? 'primary' : 'secondary'" variant="tonal">{{ kp.roleType }}</v-chip>
                        </div>
                        <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.keyPersons.splice(idx, 1)" />
                      </div>
                      <v-row dense align="center">
                        <v-col cols="12" sm="4" md="2"><v-select v-model="kp.roleType" :items="['BoD','AuthorizedOfficer']" label="Role" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" sm="8" md="3"><v-text-field v-model="kp.fullName" label="Full Name *" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.positionTitle" label="Position Title" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-select v-model="kp.identityType" :items="['KTP','Passport','KITAS']" label="ID Type" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.identityNumber" label="NIK / Passport" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="1"><v-switch v-model="kp.isPep" label="PEP" color="warning" density="compact" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.identityExpDate" type="date" label="ID Exp Date" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.npwpNumber" label="NPWP" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.birthPlace" label="Birth Place" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.birthDate" type="date" label="Birth Date" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.phoneNumber" label="Phone" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="kp.email" label="Work Email" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12"><v-text-field v-model="kp.address" label="Address" density="compact" variant="outlined" hide-details /></v-col>
                      </v-row>
                    </div>
                  </div>
                </template>
              </v-window-item>

              <!-- TAB 4: Beneficial Owners & FATCA/CRS -->
              <v-window-item value="bo_fatca">
                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left">
                      <span class="mi-section-icon"><v-icon size="16">mdi-account-star-outline</v-icon></span>
                      <span>Beneficial Owners ({{ clientForm.beneficialOwners.length }})</span>
                      <v-chip size="x-small" :color="totalBoPct > 100 ? 'error' : 'info'" variant="tonal">Total: {{ totalBoPct.toFixed(1) }}%</v-chip>
                    </div>
                    <div class="d-flex ga-2">
                      <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.beneficialOwners.push({ boKind: 'Individual', fullName: '', relationship: 'Ultimate Owner', identityType: 'KTP', identityNumber: '', nationality: 'ID', ownershipPct: 100, isPep: false })">Add Individual BO</v-btn>
                      <v-btn size="small" color="deep-purple" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.beneficialOwners.push({ boKind: 'Entity', fullName: '', relationship: 'Parent Holding', companyType: 'PT', nibNumber: '', npwpNumber: '', nationality: 'ID', ownershipPct: 100, isPep: false })">Add Entity BO</v-btn>
                    </div>
                  </div>
                  <div v-if="!clientForm.beneficialOwners.length" class="mi-empty-box">No Beneficial Owners recorded. Every BO is automatically screened against DTTOT / OFAC / Judol watchlists.</div>
                  <div v-for="(bo, idx) in clientForm.beneficialOwners" :key="idx" class="mi-repeater-item">
                    <div class="d-flex justify-space-between align-center mb-2">
                      <div class="d-flex align-center ga-2">
                        <span class="text-caption font-weight-bold text-primary">Beneficial Owner #{{ idx + 1 }}</span>
                        <v-chip size="x-small" :color="bo.boKind === 'Entity' ? 'deep-purple' : 'info'" variant="tonal">{{ bo.boKind }}</v-chip>
                      </div>
                      <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.beneficialOwners.splice(idx, 1)" />
                    </div>
                    <v-row dense align="center">
                      <v-col cols="12" sm="4" md="2"><v-select v-model="bo.boKind" :items="['Individual','Entity']" label="BO Kind" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="12" sm="8" md="4"><v-text-field v-model="bo.fullName" label="Full / Company Name *" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="12" sm="4" md="2"><v-text-field v-model="bo.relationship" label="Relationship" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" sm="4" md="2"><v-text-field v-model="bo.identityNumber" :label="bo.boKind === 'Entity' ? 'NIB / Reg No' : 'NIK / Passport'" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="3" sm="2" md="1"><v-text-field v-model.number="bo.ownershipPct" type="number" suffix="%" label="Own" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="3" sm="2" md="1"><v-switch v-model="bo.isPep" label="PEP" color="warning" density="compact" hide-details /></v-col>
                      <template v-if="bo.boKind === 'Individual'">
                        <v-col cols="6" md="3"><v-text-field v-model="bo.email" label="Email" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="2"><v-text-field v-model="bo.phoneNumber" label="Phone" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="3"><v-text-field v-model="bo.occupation" label="Occupation" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="4"><v-text-field v-model="bo.address" label="Address" density="compact" variant="outlined" hide-details /></v-col>
                      </template>
                      <template v-else>
                        <v-col cols="6" md="3"><v-text-field v-model="bo.companyType" label="Company Type" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="6" md="3"><v-text-field v-model="bo.npwpNumber" label="NPWP" density="compact" variant="outlined" hide-details /></v-col>
                        <v-col cols="12" md="6"><v-text-field v-model="bo.address" label="Company Address" density="compact" variant="outlined" hide-details /></v-col>
                      </template>
                    </v-row>
                  </div>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-earth</v-icon></span><span>FATCA / CRS Tax Residency Compliance</span></div></div>
                  <v-row v-if="clientForm.investorType === 'Individual'" align="center">
                    <v-col cols="12" sm="6" md="3"><v-switch v-model="clientForm.individualProfile.isUsPerson" label="US Person / Tax Resident" color="warning" density="compact" hide-details /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.individualProfile.fatcaStatus" :items="['NonUS','USPerson','Recalcitrant']" label="FATCA Status" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="4" md="2"><v-text-field v-model="clientForm.individualProfile.tinNumber" label="Local TIN" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="4" md="2"><v-text-field v-model="clientForm.individualProfile.foreignTinNumber" label="Foreign TIN" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="4" md="2"><v-text-field v-model="clientForm.individualProfile.tinIssuanceCountry" label="TIN Country" variant="outlined" density="compact" /></v-col>
                  </v-row>
                  <v-row v-else>
                    <v-col cols="12" sm="6" md="3"><v-select v-model="clientForm.institutionProfile.fatcaStatus" :items="['ActiveNFFE','PassiveNFFE','ParticipatingFFI','USPerson']" label="Entity FATCA Status" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.institutionProfile.giinNumber" label="GIIN Number" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.institutionProfile.substantialUsOwnerName" label="Substantial US Owner Name" variant="outlined" density="compact" /></v-col>
                    <v-col cols="12" sm="6" md="3"><v-text-field v-model="clientForm.institutionProfile.substantialUsOwnerTin" label="Substantial US Owner TIN" variant="outlined" density="compact" /></v-col>
                  </v-row>
                </div>
              </v-window-item>

              <!-- TAB 5: Banks, Multi-Agent & KYC Documents -->
              <v-window-item value="banks_docs">
                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-bank-outline</v-icon></span><span>Redemption Bank Accounts (S-INVEST PTP Ready)</span></div>
                    <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.bankAccounts.push({ bankId: banks[0]?.id ?? '', bankBranchId: null, currencyId: currencies[0]?.id ?? '', accountNumber: '', accountHolderName: clientForm.displayName, bicCode: '', biMemberCode: '', isDefaultRedemption: clientForm.bankAccounts.length === 0 })">Add Bank Account</v-btn>
                  </div>
                  <div v-if="!clientForm.bankAccounts.length" class="mi-empty-box">At least 1 Redemption Bank Account is mandatory before submitting KYC to Approval.</div>
                  <div v-for="(ba, idx) in clientForm.bankAccounts" :key="idx" class="mi-repeater-item">
                    <div class="d-flex justify-space-between align-center mb-3">
                      <div class="d-flex align-center ga-2">
                        <span class="text-caption font-weight-bold text-primary">Bank Account #{{ idx + 1 }}</span>
                        <v-chip v-if="ba.isDefaultRedemption" size="x-small" color="success" variant="flat">Default Redemption</v-chip>
                      </div>
                      <div class="d-flex align-center ga-2">
                        <v-btn v-if="!ba.isDefaultRedemption" size="x-small" variant="outlined" color="success" @click="setDefaultBank(idx)">Set as Default</v-btn>
                        <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.bankAccounts.splice(idx, 1)" />
                      </div>
                    </div>
                    <v-row dense align="center">
                      <v-col cols="12" sm="6" md="3"><v-select v-model="ba.bankId" :items="banks" item-title="name" item-value="id" label="Bank *" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="12" sm="6" md="3"><v-select v-model="ba.bankBranchId" :items="branchesForBank(ba.bankId)" item-title="name" item-value="id" label="Bank Branch" clearable density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" sm="3" md="2"><v-select v-model="ba.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" sm="3" md="4"><v-text-field v-model="ba.accountNumber" label="Account Number *" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="12" sm="6" md="4"><v-text-field v-model="ba.accountHolderName" label="Account Holder Name *" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="ba.bicCode" label="BIC / SWIFT Code (S-INVEST)" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="ba.biMemberCode" label="BI Member Code" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="2"><v-switch v-model="ba.activeStatus" label="Active" color="success" density="compact" hide-details /></v-col>
                    </v-row>
                  </div>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-tie-voice-outline</v-icon></span><span>Multi-Agent Assignment History ({{ clientForm.agentAssignments.length }})</span></div>
                    <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.agentAssignments.push({ agentId: agents[0]?.id ?? '', effectiveDate: new Date().toISOString().slice(0,10), isPrimary: clientForm.agentAssignments.length === 0, remarks: '' })">Assign Agent</v-btn>
                  </div>
                  <div v-if="!clientForm.agentAssignments.length" class="mi-empty-box">Optional: assign multiple Selling Agents / RMs with effective dates.</div>
                  <div v-for="(ag, idx) in clientForm.agentAssignments" :key="idx" class="mi-repeater-item">
                    <v-row dense align="center">
                      <v-col cols="12" md="4"><v-select v-model="ag.agentId" :items="agents" item-title="name" item-value="id" label="Agent" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="ag.effectiveDate" type="date" label="Effective Date" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="ag.remarks" label="Remarks" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="1"><v-switch v-model="ag.isPrimary" label="Pri" color="primary" density="compact" hide-details /></v-col>
                      <v-col cols="6" md="1" class="text-right"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.agentAssignments.splice(idx, 1)" /></v-col>
                    </v-row>
                  </div>
                </div>

                <div class="mi-section-card">
                  <div class="mi-section-title">
                    <div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-file-document-check-outline</v-icon></span><span>KYC Document Checklist ({{ clientForm.documents.length }})</span></div>
                    <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.documents.push({ documentType: 'KTP', documentNumber: '', fileName: '', expiryDate: null, isVerified: false })">Add Document</v-btn>
                  </div>
                  <div v-if="!clientForm.documents.length" class="mi-empty-box">No KYC documents recorded yet.</div>
                  <div v-for="(doc, idx) in clientForm.documents" :key="idx" class="mi-repeater-item">
                    <v-row dense align="center">
                      <v-col cols="6" md="2"><v-select v-model="doc.documentType" :items="['KTP','PASSPORT','NPWP','AKTA','NIB','SIUP','SKD','FORM_KYC','FATCA_W9']" label="Doc Type" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="doc.documentNumber" label="Document No *" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="3"><v-text-field v-model="doc.fileName" label="File Ref / Name" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="2"><v-text-field v-model="doc.expiryDate" type="date" label="Expiry" density="compact" variant="outlined" hide-details /></v-col>
                      <v-col cols="6" md="1"><v-switch v-model="doc.isVerified" label="OK" color="success" density="compact" hide-details /></v-col>
                      <v-col cols="6" md="1" class="text-right"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.documents.splice(idx, 1)" /></v-col>
                    </v-row>
                  </div>
                </div>

                <div class="mi-section-card">
                  <v-switch v-model="clientForm.submitImmediately" label="Submit immediately into 2-Step KYC Approval Workflow (Runs strict mandatory checks + automatic Watchlist screening)" color="primary" hide-details />
                </div>
              </v-window-item>
            </v-window>
          </v-form>
        </v-card-text>

        <!-- Sticky Footer with Step Navigation -->
        <v-card-actions class="mi-dialog-footer d-flex justify-space-between align-center">
          <div class="d-flex ga-2">
            <v-btn variant="outlined" prepend-icon="mdi-chevron-left" :disabled="clientTabIndex === 0" @click="prevClientTab">Previous</v-btn>
            <v-btn v-if="clientTabIndex < clientTabOrder.length - 1" variant="tonal" color="primary" append-icon="mdi-chevron-right" @click="nextClientTab">Next Section</v-btn>
          </div>
          <div class="d-flex ga-2">
            <v-btn variant="text" @click="formDialog = false">Cancel</v-btn>
            <v-btn color="primary" variant="flat" prepend-icon="mdi-content-save-outline" :loading="saving" @click="saveClient">Save Fund Client KYC</v-btn>
          </div>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Polished Full KYC Detail & Amendment Dialog -->
    <v-dialog v-model="detailDialog" max-width="960" scrollable>
      <v-card v-if="selectedDetail" class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="d-flex align-center ga-2">
              <span class="text-h6 font-weight-bold">{{ selectedDetail.displayName }}</span>
              <v-chip size="x-small" color="primary" variant="tonal">{{ selectedDetail.clientCode }}</v-chip>
              <v-chip size="x-small" :color="selectedDetail.investorType === 'Individual' ? 'info' : 'deep-purple'" variant="outlined">{{ selectedDetail.investorType }}</v-chip>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">SID: {{ selectedDetail.sidNumber || '-' }} &middot; IFUA: {{ selectedDetail.ifuaNumber || '-' }} ({{ selectedDetail.ifuaStatus }})</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="detailDialog = false" />
        </div>
        <v-tabs v-model="detailTab" color="primary" class="mi-dialog-tabs">
          <v-tab value="summary">Overview &amp; Profile</v-tab>
          <v-tab value="relations">Governance &amp; Relations</v-tab>
          <v-tab value="banks">Banks &amp; Docs ({{ selectedDetail.bankAccounts.length }} / {{ selectedDetail.documents.length }})</v-tab>
          <v-tab value="amendments">Amendment Log ({{ selectedDetail.amendments.length }})</v-tab>
        </v-tabs>
        <v-card-text class="mi-dialog-body" style="max-height: 68vh">
          <v-alert v-if="selectedDetail.isWatchlistFlagged" type="error" variant="tonal" density="compact" class="mb-4">
            <strong>WATCHLIST HIT:</strong> {{ selectedDetail.watchlistMatchSummary }}
          </v-alert>
          <v-window v-model="detailTab">
            <v-window-item value="summary">
              <div class="mi-section-card">
                <v-row>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Risk Appetite</div><div class="mi-kv-value">{{ selectedDetail.effectiveRiskAppetiteCode || 'Unassessed' }} <span v-if="selectedDetail.weightedRiskScore">({{ selectedDetail.weightedRiskScore }}/5)</span></div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Sales Channel / Agent</div><div class="mi-kv-value">{{ selectedDetail.salesChannel }} &middot; {{ selectedDetail.agentName || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Transaction Restrictions</div><div class="mi-kv-value">{{ [selectedDetail.cantSubscribe ? 'NoSubs' : '', selectedDetail.cantRedeem ? 'NoRedemp' : '', selectedDetail.cantSwitch ? 'NoSwitch' : ''].filter(Boolean).join(', ') || 'None (Unrestricted)' }}</div></v-col>
                </v-row>
              </div>
              <div v-if="selectedDetail.individualProfile" class="mi-section-card">
                <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-account-outline</v-icon></span><span>Individual KYC Profile</span></div></div>
                <v-row>
                  <v-col cols="6" md="4"><div class="mi-kv-label">NIK / Passport</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.nikNumber || selectedDetail.individualProfile.passportNumber || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">NPWP</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.npwpNumber || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Birth Place / Date</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.birthPlace || '-' }} {{ selectedDetail.individualProfile.birthDate || '' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Occupation / Income</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.occupation || '-' }} / {{ selectedDetail.individualProfile.incomeBracket || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Source of Fund</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.sourceOfFund || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">FATCA / TIN</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.fatcaStatus || 'NonUS' }} ({{ selectedDetail.individualProfile.tinNumber || '-' }})</div></v-col>
                  <v-col cols="12"><div class="mi-kv-label">Identity Address</div><div class="mi-kv-value">{{ selectedDetail.individualProfile.identityAddress || '-' }} {{ selectedDetail.individualProfile.identityCity || '' }} {{ selectedDetail.individualProfile.identityProvince || '' }}</div></v-col>
                </v-row>
              </div>
              <div v-if="selectedDetail.institutionProfile" class="mi-section-card">
                <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-domain</v-icon></span><span>Institution Legal &amp; Financial Profile</span></div></div>
                <v-row>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Type / Characteristic</div><div class="mi-kv-value">{{ selectedDetail.institutionProfile.companyType || '-' }} / {{ selectedDetail.institutionProfile.characteristic || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">NPWP / NIB</div><div class="mi-kv-value">{{ selectedDetail.institutionProfile.npwpNumber || '-' }} / {{ selectedDetail.institutionProfile.nibNumber || '-' }}</div></v-col>
                  <v-col cols="6" md="4"><div class="mi-kv-label">Deed No / Date</div><div class="mi-kv-value">{{ selectedDetail.institutionProfile.deedNumber || '-' }} ({{ selectedDetail.institutionProfile.deedDate || '-' }})</div></v-col>
                  <v-col cols="12"><div class="mi-kv-label">3-Year Assets</div><div class="mi-kv-value">Y-1: {{ selectedDetail.institutionProfile.assetLast1Year?.toLocaleString() ?? '-' }} &middot; Y-2: {{ selectedDetail.institutionProfile.assetLast2Year?.toLocaleString() ?? '-' }} &middot; Y-3: {{ selectedDetail.institutionProfile.assetLast3Year?.toLocaleString() ?? '-' }}</div></v-col>
                  <v-col cols="12"><div class="mi-kv-label">Company Address</div><div class="mi-kv-value">{{ selectedDetail.institutionProfile.officeAddress || '-' }} {{ selectedDetail.institutionProfile.companyCity || '' }}</div></v-col>
                </v-row>
              </div>
            </v-window-item>
            <v-window-item value="relations">
              <div class="mi-section-card">
                <div v-if="selectedDetail.shareholders.length" class="mb-4">
                  <div class="mi-kv-label mb-2">Shareholders</div>
                  <div class="d-flex flex-wrap ga-2"><v-chip v-for="s in selectedDetail.shareholders" :key="s.id" size="small" variant="tonal" color="primary">{{ s.fullName }} ({{ s.ownershipPct }}%)</v-chip></div>
                </div>
                <div v-if="selectedDetail.keyPersons.length" class="mb-4">
                  <div class="mi-kv-label mb-2">BoD &amp; Authorized Officers</div>
                  <div class="d-flex flex-wrap ga-2"><v-chip v-for="k in selectedDetail.keyPersons" :key="k.id" size="small" color="primary" variant="outlined">[{{ k.roleType }}] {{ k.fullName }} &mdash; {{ k.positionTitle }}</v-chip></div>
                </div>
                <div v-if="selectedDetail.beneficialOwners.length" class="mb-4">
                  <div class="mi-kv-label mb-2">Beneficial Owners</div>
                  <div class="d-flex flex-wrap ga-2"><v-chip v-for="bo in selectedDetail.beneficialOwners" :key="bo.id" size="small" color="warning" variant="tonal">[{{ bo.boKind }}] {{ bo.fullName }} ({{ bo.ownershipPct ?? '-' }}%)</v-chip></div>
                </div>
                <div v-if="selectedDetail.familyMembers.length" class="mb-4">
                  <div class="mi-kv-label mb-2">Family Members</div>
                  <div class="d-flex flex-wrap ga-2"><v-chip v-for="f in selectedDetail.familyMembers" :key="f.id" size="small">{{ f.relationship }}: {{ f.fullName }}</v-chip></div>
                </div>
                <div v-if="selectedDetail.heirs.length">
                  <div class="mi-kv-label mb-2">Heirs (Ahli Waris)</div>
                  <div class="d-flex flex-wrap ga-2"><v-chip v-for="h in selectedDetail.heirs" :key="h.id" size="small" color="success" variant="tonal">{{ h.fullName }} ({{ h.relationship }}, {{ h.allocationPct ?? '-' }}%)</v-chip></div>
                </div>
                <div v-if="!selectedDetail.shareholders.length && !selectedDetail.keyPersons.length && !selectedDetail.beneficialOwners.length && !selectedDetail.familyMembers.length && !selectedDetail.heirs.length" class="mi-empty-box">No governance or family relations recorded yet.</div>
              </div>
            </v-window-item>
            <v-window-item value="banks">
              <div class="mi-section-card">
                <div class="mi-section-title"><div class="mi-section-title-left"><span>Bank Accounts</span></div></div>
                <v-table density="compact" class="mi-data-table border rounded-lg">
                  <thead><tr><th>Bank</th><th>Account No</th><th>Holder</th><th>BIC / BI Code</th><th>Default</th></tr></thead>
                  <tbody>
                    <tr v-for="b in selectedDetail.bankAccounts" :key="b.id">
                      <td>{{ b.bankName }} ({{ b.currencyCode }})</td>
                      <td class="font-weight-bold">{{ b.accountNumber }}</td>
                      <td>{{ b.accountHolderName }}</td>
                      <td>{{ b.bicCode || '-' }} / {{ b.biMemberCode || '-' }}</td>
                      <td><v-chip v-if="b.isDefaultRedemption" size="x-small" color="success">Default</v-chip></td>
                    </tr>
                  </tbody>
                </v-table>
              </div>
              <div class="mi-section-card">
                <div class="mi-section-title"><div class="mi-section-title-left"><span>KYC Documents</span></div></div>
                <v-table density="compact" class="mi-data-table border rounded-lg">
                  <thead><tr><th>Type</th><th>Number</th><th>File</th><th>Expiry</th><th>Verified</th></tr></thead>
                  <tbody>
                    <tr v-for="d in selectedDetail.documents" :key="d.id">
                      <td class="font-weight-bold">{{ d.documentType }}</td>
                      <td>{{ d.documentNumber }}</td>
                      <td>{{ d.fileName || '-' }}</td>
                      <td>{{ d.expiryDate || '-' }}</td>
                      <td><v-chip size="x-small" :color="d.isVerified ? 'success' : 'warning'">{{ d.isVerified ? 'Verified' : 'Pending' }}</v-chip></td>
                    </tr>
                  </tbody>
                </v-table>
              </div>
            </v-window-item>
            <v-window-item value="amendments">
              <div class="mi-section-card">
                <v-table density="compact" class="mi-data-table border rounded-lg">
                  <thead><tr><th>Ver</th><th>Type</th><th>Remarks</th><th>By</th><th>At</th></tr></thead>
                  <tbody>
                    <tr v-for="a in selectedDetail.amendments" :key="a.id">
                      <td class="font-weight-bold">v{{ a.versionNumber }}</td>
                      <td><v-chip size="x-small" variant="outlined">{{ a.changeType }}</v-chip></td>
                      <td class="text-caption">{{ a.remarks }}</td>
                      <td class="text-caption">{{ a.recordedBy }}</td>
                      <td class="text-caption">{{ new Date(a.recordedAt).toLocaleString() }}</td>
                    </tr>
                  </tbody>
                </v-table>
              </div>
            </v-window-item>
          </v-window>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer justify-end"><v-btn variant="tonal" @click="detailDialog = false">Close</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- SID / IFUA Dialog -->
    <v-dialog v-model="sidDialog" max-width="480">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">Update Client SID / IFUA</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="sidForm.sidNumber" label="SID (KSEI)" variant="outlined" density="compact" />
          <v-text-field v-model="sidForm.ifuaNumber" label="IFUA Number" variant="outlined" density="compact" />
          <v-select v-model="sidForm.ifuaStatus" :items="['Pending','Active','Suspended']" label="IFUA Status" variant="outlined" density="compact" />
          <v-text-field v-model="sidForm.remarks" label="Amendment Remarks" variant="outlined" density="compact" />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="sidDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveSidIfua">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Suspend Dialog -->
    <v-dialog v-model="suspendDialog" max-width="480">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">{{ suspendTarget?.isSuspended ? 'Reactivate Client Account' : 'Suspend Client Account' }}</div></div>
        <v-card-text class="mi-dialog-body">
          <v-textarea v-model="suspendReason" label="Mandatory Reason *" rows="3" variant="outlined" />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="suspendDialog = false">Cancel</v-btn><v-btn :color="suspendTarget?.isSuspended ? 'success' : 'error'" variant="flat" @click="saveSuspend">Confirm</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Dual KYC Risk Assessment Dialog -->
    <v-dialog v-model="riskDialog" max-width="720" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">KYC Risk Profile Assessment</div>
            <div class="text-caption text-medium-emphasis">{{ riskTarget?.displayName }} ({{ riskTarget?.investorType }})</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="riskDialog = false" />
        </div>
        <v-tabs v-model="riskModeTab" color="primary" class="mi-dialog-tabs">
          <v-tab value="questionnaire">Questionnaire Scoring</v-tab>
          <v-tab value="weighted">Weighted Risk Generator ({{ riskTarget?.investorType === 'Institution' ? '20% x 5' : '25% x 4' }})</v-tab>
        </v-tabs>
        <v-card-text class="mi-dialog-body">
          <v-window v-model="riskModeTab">
            <v-window-item value="questionnaire">
              <div v-for="q in questionnaires" :key="q.id" class="mi-section-card">
                <div class="font-weight-semibold mb-2">{{ q.questionCode }}. {{ q.questionText }}</div>
                <v-radio-group v-model="selectedAnswers[q.id]" density="compact" hide-details>
                  <v-radio v-for="opt in q.options" :key="opt.id" :label="`${opt.optionCode}. ${opt.optionText} (Weight: ${opt.scoreWeight})`" :value="opt.id" />
                </v-radio-group>
              </div>
              <v-text-field v-model="riskNotes" label="Assessment Notes" variant="outlined" density="compact" />
            </v-window-item>
            <v-window-item value="weighted">
              <div class="mi-section-card">
                <v-alert type="info" variant="tonal" density="compact" class="mb-4">
                  <template v-if="riskTarget?.investorType === 'Institution'">Formula: <strong>20% &times; (Characteristic + Line of Business + Fund Type + Domicile + Channel)</strong></template>
                  <template v-else>Formula: <strong>25% &times; (Occupation + Fund Type + Domicile + Channel)</strong></template>
                  <div class="mt-1">Live Computed Score: <strong>{{ computedWeightedPreview }} / 5.00</strong></div>
                </v-alert>
                <v-row>
                  <v-col cols="6"><v-text-field v-model.number="weightedForm.factor1Score" type="number" min="1" max="5" step="0.5" :label="riskTarget?.investorType === 'Institution' ? 'Characteristic (1-5)' : 'Occupation (1-5)'" variant="outlined" density="compact" /></v-col>
                  <v-col cols="6"><v-text-field v-model.number="weightedForm.factor2Score" type="number" min="1" max="5" step="0.5" :label="riskTarget?.investorType === 'Institution' ? 'Line of Business (1-5)' : 'Fund Type (1-5)'" variant="outlined" density="compact" /></v-col>
                  <v-col cols="6"><v-text-field v-model.number="weightedForm.factor3Score" type="number" min="1" max="5" step="0.5" :label="riskTarget?.investorType === 'Institution' ? 'Fund Type (1-5)' : 'Domicile (1-5)'" variant="outlined" density="compact" /></v-col>
                  <v-col cols="6"><v-text-field v-model.number="weightedForm.factor4Score" type="number" min="1" max="5" step="0.5" :label="riskTarget?.investorType === 'Institution' ? 'Domicile (1-5)' : 'Channel (1-5)'" variant="outlined" density="compact" /></v-col>
                  <v-col v-if="riskTarget?.investorType === 'Institution'" cols="12"><v-text-field v-model.number="weightedForm.factor5Score" type="number" min="1" max="5" step="0.5" label="Channel Score (1-5)" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12"><v-text-field v-model="weightedForm.notes" label="Compliance Notes" variant="outlined" density="compact" hide-details /></v-col>
                </v-row>
              </div>
            </v-window-item>
          </v-window>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer />
          <v-btn variant="text" @click="riskDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" @click="submitRiskAssessment">Compute &amp; Sync Risk Profile</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Export S-INVEST PTP Dialog -->
    <v-dialog v-model="exportDialog" max-width="500">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">Export S-INVEST PTP (.txt)</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="exportDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-select v-model="exportMode" :items="[
            { title: 'New SID Registration (Investors without SID)', value: 'NewSID' },
            { title: 'New IFUA Registration (Has SID, Pending IFUA)', value: 'NewIFUA' },
            { title: 'Investor KYC Amendment (Active IFUA)', value: 'Amendment' }
          ]" label="S-INVEST Export Mode" variant="outlined" density="compact" />
          <v-select v-model="exportInvestorType" :items="['Individual', 'Institution']" label="Investor Type *" variant="outlined" density="compact" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="exportDateFrom" type="date" label="Date From *" variant="outlined" density="compact" /></v-col>
            <v-col cols="6"><v-text-field v-model="exportDateTo" type="date" label="Date To *" variant="outlined" density="compact" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer />
          <v-btn variant="text" @click="exportDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-download-outline" :loading="exporting" @click="runExportSinvest">Download .txt</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Bulk Upload SID / IFUA Dialog -->
    <v-dialog v-model="bulkSidDialog" max-width="640" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Bulk Upload SID / IFUA (.txt / .csv)</div>
            <div class="text-caption text-medium-emphasis">Format per line: ClientCode | SID | IFUA</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="bulkSidDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-select v-model="bulkSidInvestorType" :items="['Individual', 'Institution']" label="Investor Type *" variant="outlined" density="compact" />
          <input type="file" accept=".txt,.csv" @change="onBulkSidFileSelected" />
          <v-textarea v-model="bulkSidRawText" label="Or Paste KSEI SID/IFUA Lines" rows="6" variant="outlined" placeholder="CL001|IDD1234567890|IFUA00001234" />
          <v-alert v-if="bulkSidResult" :type="bulkSidResult.updatedCount > 0 ? 'success' : 'warning'" variant="tonal" density="compact">
            <strong>Updated:</strong> {{ bulkSidResult.updatedCount }} &middot; <strong>Skipped:</strong> {{ bulkSidResult.skippedCount }}
            <ul v-if="bulkSidResult.messages.length" class="pl-4 mt-1 text-caption">
              <li v-for="(m, i) in bulkSidResult.messages.slice(0, 8)" :key="i">{{ m }}</li>
            </ul>
          </v-alert>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer />
          <v-btn variant="text" @click="bulkSidDialog = false">Close</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-upload" :loading="bulkSidLoading" @click="runBulkSidImport">Process Upload</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Batch Weighted Risk Profile from FCP Dialog -->
    <v-dialog v-model="batchRiskDialog" max-width="820" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Batch Weighted Risk Profile Generator (FCP-Based)</div>
            <div class="text-caption text-medium-emphasis">Recalculates weighted KYC Risk Profile for all investors holding active FCP positions as of date</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="batchRiskDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row dense align="center" class="mb-3">
            <v-col cols="12" sm="5"><v-text-field v-model="batchRiskDate" type="date" label="FCP Position Date *" variant="outlined" density="compact" hide-details /></v-col>
            <v-col cols="12" sm="4"><v-select v-model="batchRiskType" :items="['Individual', 'Institution']" label="Investor Type *" variant="outlined" density="compact" hide-details /></v-col>
            <v-col cols="12" sm="3"><v-btn block color="warning" variant="flat" prepend-icon="mdi-calculator-variant" :loading="batchRiskLoading" @click="runBatchRiskProfile">Generate</v-btn></v-col>
          </v-row>
          <v-table v-if="batchRiskRows.length" density="compact" class="mi-data-table border rounded-lg">
            <thead>
              <tr><th>Client</th><th>SID / IFUA</th><th>Occupation / Type</th><th>Score</th><th>Risk Profile</th></tr>
            </thead>
            <tbody>
              <tr v-for="r in batchRiskRows" :key="r.fundClientId">
                <td><div class="font-weight-semibold">{{ r.displayName }}</div><div class="text-caption text-medium-emphasis">{{ r.clientCode }}</div></td>
                <td class="text-caption">SID: {{ r.sidNumber || '-' }}<br />IFUA: {{ r.ifuaNumber || '-' }}</td>
                <td class="text-caption">{{ r.occupationOrCompanyType || '-' }}</td>
                <td class="font-weight-bold">{{ Number(r.weightedScore).toFixed(2) }}</td>
                <td><v-chip size="x-small" color="primary" variant="tonal">{{ r.riskProfileCode }} ({{ r.riskProfileName }})</v-chip></td>
              </tr>
            </tbody>
          </v-table>
          <div v-else class="mi-empty-box">Click Generate to compute weighted KYC Risk Profiles directly from Fund Client Positions (FCP).</div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer justify-end"><v-btn variant="tonal" @click="batchRiskDialog = false">Close</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" />
  </div>
</template>
