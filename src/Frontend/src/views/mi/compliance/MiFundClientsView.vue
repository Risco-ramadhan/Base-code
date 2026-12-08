<script setup lang="ts">
import { ref, watch, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiMasterHeader from '@/components/mi/MiMasterHeader.vue'
import MiModalShell from '@/components/mi/MiModalShell.vue'
import MiRowActions from '@/components/mi/MiRowActions.vue'
import MiWorkflowPromptDialog, { type WorkflowPromptAction } from '@/components/mi/MiWorkflowPromptDialog.vue'
import type { ApiResponse, ApprovalStatus } from '@/types/api'
import type { MiBulkActionResult, MiListResult, MiStatusCounts } from '@/types/miCoreMaster'
import type {
  ClientRiskScoreSummary, MiClientComplianceLookups, MiFundClientMaster, MiRiskQuestionnaire,
} from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiFundClientMaster[]>([])
const lookups = ref<MiClientComplianceLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterInvestorType = ref<number | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref('kyc')
const editingItem = ref<MiFundClientMaster | null>(null)

const defaultForm = () => ({
  clientCode: '', oldClientCode: '', name: '', investorType: 1,
  clientCategoryCode: 'RETAIL' as string | null, internalCategoryCode: '',
  sid: '', npwp: '', npwpRegistrationDate: null as string | null,
  countryCode: 'ID', nationalityCode: 'ID', provinceCode: 'DKI', cityCode: 'Jakarta',
  email: '', mobilePhone: '', homePhone: '', officePhone: '', fax: '',
  firstName: '', middleName: '', lastName: '', birthPlace: '', birthDate: null as string | null,
  genderCode: 'M', maritalStatusCode: '', religionCode: '', educationCode: '',
  occupationCode: 'PRIVATE' as string | null, otherOccupation: '',
  incomeRangeCode: 'INC_100M_500M' as string | null, sourceOfFundCode: 'SALARY' as string | null,
  investmentObjectiveCode: 'GROWTH' as string | null, identityTypeCode: 'KTP', identityNumber: '',
  identityExpiredDate: null as string | null, identityAddress: '', domicileAddress: '',
  spouseName: '', motherMaidenName: '',
  companyName: '', companyTypeCode: 'PT' as string | null, characteristicCode: 'PRIVATE_CORP' as string | null,
  lineOfBusinessCode: 'FINANCE' as string | null, domicileTypeCode: 'LOCAL', nibNumber: '',
  siupNo: '', siupExpiredDate: null as string | null, skdNo: '', skdExpiredDate: null as string | null,
  articlesOfAssocNo: '', establishedDate: null as string | null, establishedPlace: '',
  asset1Year: null as number | null, profit1Year: null as number | null, companyAddress: '',
  isPep: false, pepRelationCode: '', pepName: '', isFaceToFace: true, referralCode: '',
  fatcaStatusCode: 'NON_US' as string | null, fatcaCrsCode: '', tinNumber: '', tinIssuanceCountry: '',
  giinNumber: '', substantialUsOwnerName: '', substantialUsOwnerAddress: '', substantialUsOwnerTin: '',
  kycAmendmentDate: null as string | null, remarks: '',
})
const form = ref(defaultForm())

// Child sub-forms
const newAccount = ref({
  accountCode: '', ifuaCode: '', agentId: null as string | null, openingDateSinvest: null as string | null,
  bitIsSuspend: false, cantSubscription: false, cantRedemption: false, cantSwitching: false,
  dormantDate: null as string | null, statusApuppt: 'NORMAL', remarks: '',
})
const newBank = ref({
  bankBranchId: null as string | null, bankBranchName: '', currencyId: '' as string,
  accountNo: '', accountName: '', accountType: 'SAVINGS', bitIsDefault: true, isActive: true,
})
const newParty = ref({
  partyRole: 'BeneficialOwner', fullName: '', jobPosition: '', identityTypeCode: 'KTP',
  identityNumber: '', identityExpiredDate: null as string | null, npwpNo: '', nationalityCode: 'ID',
  ownershipPercent: null as number | null, relationshipCode: '', email: '', phone: '', address: '',
})
const childSaving = ref(false)

// Risk Questionnaire scorer
const activeQuestions = ref<MiRiskQuestionnaire[]>([])
const selectedAnswers = ref<Record<string, string>>({})
const savingRisk = ref(false)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiFundClientMaster | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() =>
  !!form.value.clientCode.trim() &&
  (form.value.investorType === 1
    ? !!(form.value.name.trim() || form.value.firstName.trim())
    : !!(form.value.name.trim() || form.value.companyName.trim())))
const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '135px' },
  { title: 'Investor', key: 'clientCode', width: '235px' },
  { title: 'Type / SID', key: 'investorType', width: '165px' },
  { title: 'Risk Appetite', key: 'investorRiskProfileCode', width: '140px' },
  { title: 'AML CDD / PEP', key: 'kycRiskProfileCode', width: '160px' },
  { title: 'Children', key: 'children', sortable: false, width: '130px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiClientComplianceLookups>>('/mi/compliance/lookups')
    lookups.value = data.data
    if (!newBank.value.currencyId && data.data.currencies.length > 0) {
      newBank.value.currencyId = data.data.currencies[0].id
    }
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterInvestorType.value) params.investorType = filterInvestorType.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiFundClientMaster>>>('/mi/compliance/fund-clients', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
    if (editingItem.value) {
      const fresh = items.value.find(x => x.id === editingItem.value!.id)
      if (fresh) editingItem.value = fresh
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Direct Investors', 'error')
  } finally { loading.value = false }
}

const loadActiveQuestions = async (invType: number, existingAnswers: MiFundClientMaster['riskAnswers']) => {
  try {
    const { data } = await api.get<ApiResponse<MiRiskQuestionnaire[]>>('/mi/compliance/risk-questionnaires/active', {
      params: { investorType: invType },
    })
    activeQuestions.value = data.data
    const map: Record<string, string> = {}
    for (const a of existingAnswers) map[a.questionnaireId] = a.answerId
    selectedAnswers.value = map
  } catch { activeQuestions.value = [] }
}

const openCreate = () => {
  editingItem.value = null
  form.value = defaultForm()
  modalTab.value = 'kyc'
  dialogOpen.value = true
}

const openEdit = async (item: MiFundClientMaster) => {
  editingItem.value = item
  modalTab.value = 'kyc'
  form.value = {
    clientCode: item.clientCode, oldClientCode: item.oldClientCode ?? '', name: item.name, investorType: item.investorType,
    clientCategoryCode: item.clientCategoryCode ?? null, internalCategoryCode: item.internalCategoryCode ?? '',
    sid: item.sid ?? '', npwp: item.npwp ?? '', npwpRegistrationDate: item.npwpRegistrationDate ?? null,
    countryCode: item.countryCode || 'ID', nationalityCode: item.nationalityCode || 'ID',
    provinceCode: item.provinceCode ?? '', cityCode: item.cityCode ?? '',
    email: item.email ?? '', mobilePhone: item.mobilePhone ?? '', homePhone: item.homePhone ?? '',
    officePhone: item.officePhone ?? '', fax: item.fax ?? '',
    firstName: item.firstName ?? '', middleName: item.middleName ?? '', lastName: item.lastName ?? '',
    birthPlace: item.birthPlace ?? '', birthDate: item.birthDate ?? null,
    genderCode: item.genderCode ?? 'M', maritalStatusCode: item.maritalStatusCode ?? '',
    religionCode: item.religionCode ?? '', educationCode: item.educationCode ?? '',
    occupationCode: item.occupationCode ?? null, otherOccupation: item.otherOccupation ?? '',
    incomeRangeCode: item.incomeRangeCode ?? null, sourceOfFundCode: item.sourceOfFundCode ?? null,
    investmentObjectiveCode: item.investmentObjectiveCode ?? null, identityTypeCode: item.identityTypeCode ?? 'KTP',
    identityNumber: item.identityNumber ?? '', identityExpiredDate: item.identityExpiredDate ?? null,
    identityAddress: item.identityAddress ?? '', domicileAddress: item.domicileAddress ?? '',
    spouseName: item.spouseName ?? '', motherMaidenName: item.motherMaidenName ?? '',
    companyName: item.companyName ?? '', companyTypeCode: item.companyTypeCode ?? null,
    characteristicCode: item.characteristicCode ?? null, lineOfBusinessCode: item.lineOfBusinessCode ?? null,
    domicileTypeCode: item.domicileTypeCode ?? 'LOCAL', nibNumber: item.nibNumber ?? '',
    siupNo: item.siupNo ?? '', siupExpiredDate: item.siupExpiredDate ?? null,
    skdNo: item.skdNo ?? '', skdExpiredDate: item.skdExpiredDate ?? null,
    articlesOfAssocNo: item.articlesOfAssocNo ?? '', establishedDate: item.establishedDate ?? null,
    establishedPlace: item.establishedPlace ?? '', asset1Year: item.asset1Year ?? null,
    profit1Year: item.profit1Year ?? null, companyAddress: item.companyAddress ?? '',
    isPep: item.isPep, pepRelationCode: item.pepRelationCode ?? '', pepName: item.pepName ?? '',
    isFaceToFace: item.isFaceToFace, referralCode: item.referralCode ?? '',
    fatcaStatusCode: item.fatcaStatusCode ?? null, fatcaCrsCode: item.fatcaCrsCode ?? '',
    tinNumber: item.tinNumber ?? '', tinIssuanceCountry: item.tinIssuanceCountry ?? '',
    giinNumber: item.giinNumber ?? '', substantialUsOwnerName: item.substantialUsOwnerName ?? '',
    substantialUsOwnerAddress: item.substantialUsOwnerAddress ?? '', substantialUsOwnerTin: item.substantialUsOwnerTin ?? '',
    kycAmendmentDate: item.kycAmendmentDate ?? null, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
  await loadActiveQuestions(item.investorType, item.riskAnswers)
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      npwpRegistrationDate: form.value.npwpRegistrationDate || null,
      birthDate: form.value.birthDate || null,
      identityExpiredDate: form.value.identityExpiredDate || null,
      siupExpiredDate: form.value.siupExpiredDate || null,
      skdExpiredDate: form.value.skdExpiredDate || null,
      establishedDate: form.value.establishedDate || null,
      kycAmendmentDate: form.value.kycAmendmentDate || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/compliance/fund-clients/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/fund-clients/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Investor submitted.' : 'Draft updated.')
      dialogOpen.value = false
    } else {
      const { data } = await api.post<ApiResponse<MiFundClientMaster>>('/mi/compliance/fund-clients', payload)
      snackbar.notify(submitImmediately ? 'Investor created & submitted.' : 'Investor saved as Draft. You can now manage Accounts, Banks, Parties & Risk Questionnaire.')
      if (submitImmediately) dialogOpen.value = false
      else {
        editingItem.value = data.data
        await loadActiveQuestions(data.data.investorType, [])
      }
    }
    await Promise.all([fetchLookups(), fetchList()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally { saving.value = false }
}

const addAccount = async () => {
  if (!editingItem.value || !newAccount.value.accountCode.trim()) return
  childSaving.value = true
  try {
    await api.post(`/mi/compliance/fund-clients/${editingItem.value.id}/accounts`, {
      ...newAccount.value,
      openingDateSinvest: newAccount.value.openingDateSinvest || null,
      dormantDate: newAccount.value.dormantDate || null,
    })
    newAccount.value.accountCode = ''; newAccount.value.ifuaCode = ''
    snackbar.notify('Sub-account added.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Failed to add account', 'error') }
  finally { childSaving.value = false }
}
const deleteAccount = async (accId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/compliance/fund-clients/${editingItem.value.id}/accounts/${accId}`)
    snackbar.notify('Sub-account removed.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Remove failed', 'error') }
}

const addBank = async () => {
  if (!editingItem.value || !newBank.value.currencyId || !newBank.value.accountNo.trim() || !newBank.value.accountName.trim()) return
  childSaving.value = true
  try {
    await api.post(`/mi/compliance/fund-clients/${editingItem.value.id}/banks`, newBank.value)
    newBank.value.accountNo = ''; newBank.value.accountName = ''
    snackbar.notify('Bank account added.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Failed to add bank', 'error') }
  finally { childSaving.value = false }
}
const deleteBank = async (bankId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/compliance/fund-clients/${editingItem.value.id}/banks/${bankId}`)
    snackbar.notify('Bank removed.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Remove failed', 'error') }
}

const addParty = async () => {
  if (!editingItem.value || !newParty.value.fullName.trim()) return
  childSaving.value = true
  try {
    await api.post(`/mi/compliance/fund-clients/${editingItem.value.id}/parties`, {
      ...newParty.value,
      identityExpiredDate: newParty.value.identityExpiredDate || null,
    })
    newParty.value.fullName = ''; newParty.value.identityNumber = ''
    snackbar.notify('Related party added.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Failed to add party', 'error') }
  finally { childSaving.value = false }
}
const deleteParty = async (partyId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/compliance/fund-clients/${editingItem.value.id}/parties/${partyId}`)
    snackbar.notify('Party removed.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Remove failed', 'error') }
}

const saveRiskAnswers = async () => {
  if (!editingItem.value) return
  const answers = Object.entries(selectedAnswers.value)
    .filter(([, ansId]) => !!ansId)
    .map(([questionnaireId, answerId]) => ({ questionnaireId, answerId }))
  if (answers.length === 0) {
    snackbar.notify('Please select at least one questionnaire answer.', 'warning')
    return
  }
  savingRisk.value = true
  try {
    const { data } = await api.post<ApiResponse<ClientRiskScoreSummary>>(
      `/mi/compliance/fund-clients/${editingItem.value.id}/risk-answers`,
      { answers },
    )
    snackbar.notify(`Scored ${data.data.totalScore} pts -> Risk Profile: ${data.data.investorRiskProfileCode || 'Unmapped'}`)
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save risk answers', 'error')
  } finally { savingRisk.value = false }
}

const deleteDraft = async (item: MiFundClientMaster) => {
  if (!confirm(`Delete draft Investor ${item.clientCode}?`)) return
  try {
    await api.delete(`/mi/compliance/fund-clients/${item.id}`)
    snackbar.notify('Draft investor deleted.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error') }
}

const openWorkflowPrompt = (item: MiFundClientMaster, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/fund-clients/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/fund-clients/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Investor ${ep} completed.`)
    }
    promptOpen.value = false
    await Promise.all([fetchLookups(), fetchList()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally { promptLoading.value = false }
}

watch([activeStatus, filterInvestorType, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Investor Master (Direct KYC)"
      subtitle="Full Direct Individual & Institutional KYC, FATCA/CRS, Sub-Accounts (IFUA), Settlement Banks, Related Parties & Risk Appetite Questionnaire"
      icon="mdi-account-check-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.ClientCompliance.Create')"
      :can-submit="auth.hasPermission('MI.ClientCompliance.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.ClientCompliance.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #extra-actions>
        <v-btn-toggle v-model="filterInvestorType" density="compact" variant="outlined" color="primary">
          <v-btn :value="null" size="small">All</v-btn>
          <v-btn :value="1" size="small">Individual</v-btn>
          <v-btn :value="2" size="small">Institution</v-btn>
        </v-btn-toggle>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="headers" :items="items" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.clientCode="{ item }">
          <div>
            <span class="mi-mono font-weight-bold text-primary">{{ item.clientCode }}</span>
            <v-chip v-if="item.hasAmlAlert" size="x-small" color="error" variant="flat" class="ml-1">AML ALERT</v-chip>
            <div class="text-caption text-truncate" style="max-width: 215px">{{ item.name }}</div>
          </div>
        </template>
        <template #item.investorType="{ item }">
          <div>
            <v-chip size="x-small" :color="item.investorType === 1 ? 'info' : 'secondary'" variant="tonal">{{ item.investorType === 1 ? 'Individual' : 'Institution' }}</v-chip>
            <div class="mi-mono text-caption text-medium-emphasis">{{ item.sid || 'No SID' }}</div>
          </div>
        </template>
        <template #item.investorRiskProfileCode="{ item }">
          <div class="text-caption">
            <v-chip v-if="item.investorRiskProfileCode" size="x-small" color="primary" variant="tonal">{{ item.investorRiskProfileCode }}</v-chip>
            <span v-else class="text-medium-emphasis">—</span>
            <div class="mi-mono text-caption text-medium-emphasis">{{ item.totalQuestionnaireScore }} pts</div>
          </div>
        </template>
        <template #item.kycRiskProfileCode="{ item }">
          <div class="d-flex ga-1 flex-wrap align-center">
            <v-chip v-if="item.kycRiskProfileCode" size="x-small" :color="item.kycRiskProfileCode === 'HIGH' ? 'error' : item.kycRiskProfileCode === 'MEDIUM' ? 'warning' : 'success'" variant="flat">{{ item.kycRiskProfileCode }}</v-chip>
            <v-chip v-if="item.isPep" size="x-small" color="warning" variant="outlined">PEP</v-chip>
          </div>
          <div class="mi-mono text-caption text-medium-emphasis">CDD: {{ item.amlRiskScore }}</div>
        </template>
        <template #item.children="{ item }">
          <div class="mi-mono text-caption text-medium-emphasis">
            A:{{ item.accounts.length }} • B:{{ item.banks.length }} • P:{{ item.parties.length }}
          </div>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEdit(item)" @delete="deleteDraft(item)" @workflow="openWorkflowPrompt(item, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Investor KYC — ${editingItem.clientCode} (${editingItem.name})` : 'New Direct Investor (KYC)'"
      icon="mdi-account-check-outline" max-width="1060"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-tabs v-model="modalTab" color="primary" density="compact" class="mb-3 border-b">
        <v-tab value="kyc">1. KYC Profile</v-tab>
        <v-tab value="fatca">2. PEP & FATCA/CRS</v-tab>
        <v-tab value="accounts" :disabled="!editingItem">3. Sub-Accounts ({{ editingItem?.accounts.length ?? 0 }})</v-tab>
        <v-tab value="banks" :disabled="!editingItem">4. Banks ({{ editingItem?.banks.length ?? 0 }})</v-tab>
        <v-tab value="parties" :disabled="!editingItem">5. Parties/BO ({{ editingItem?.parties.length ?? 0 }})</v-tab>
        <v-tab value="risk" :disabled="!editingItem">6. Risk Questionnaire</v-tab>
      </v-tabs>

      <!-- Tab 1: General & Conditional Individual / Institution KYC -->
      <v-row v-if="modalTab === 'kyc'" dense>
        <v-col cols="12" sm="3"><v-text-field v-model="form.clientCode" label="Client Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.investorType" :items="[{ title: 'Individual', value: 1 }, { title: 'Institution', value: 2 }]" label="Investor Type *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-select v-model="form.clientCategoryCode" :items="mv('ClientCategory')" item-title="label" item-value="code" label="Category" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.sid" label="SID (KSEI)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>

        <template v-if="form.investorType === 1">
          <v-col cols="12" sm="4"><v-text-field v-model="form.firstName" label="First Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.middleName" label="Middle Name" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.lastName" label="Last Name" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="3"><v-text-field v-model="form.identityTypeCode" label="ID Type (KTP/PASSPORT)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="3"><v-text-field v-model="form.identityNumber" label="Identity No (NIK)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="3"><v-text-field v-model="form.birthPlace" label="Birth Place" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="3"><v-text-field v-model="form.birthDate" type="date" label="Birth Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-select v-model="form.occupationCode" :items="mv('Occupation')" item-title="label" item-value="code" label="Occupation (AML)" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-select v-model="form.incomeRangeCode" :items="mv('IncomeRange')" item-title="label" item-value="code" label="Income Range" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-select v-model="form.sourceOfFundCode" :items="mv('SourceOfFund')" item-title="label" item-value="code" label="Source of Fund" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-select v-model="form.investmentObjectiveCode" :items="mv('InvestmentObjective')" item-title="label" item-value="code" label="Investment Objective" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.motherMaidenName" label="Mother Maiden Name" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.spouseName" label="Spouse Name" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        </template>

        <template v-else>
          <v-col cols="12" sm="6"><v-text-field v-model="form.companyName" label="Company Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="3"><v-select v-model="form.companyTypeCode" :items="mv('CompanyType')" item-title="label" item-value="code" label="Company Type" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="3"><v-select v-model="form.characteristicCode" :items="mv('CompanyCharacteristic')" item-title="label" item-value="code" label="Characteristic" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-select v-model="form.lineOfBusinessCode" :items="mv('HRBusiness')" item-title="label" item-value="code" label="Line of Business (AML)" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.nibNumber" label="NIB Number" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.articlesOfAssocNo" label="Deed / AoA No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.siupNo" label="SIUP No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model="form.establishedDate" type="date" label="Established Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          <v-col cols="12" sm="4"><v-text-field v-model.number="form.asset1Year" type="number" label="Total Asset (1Y)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        </template>

        <v-col cols="12" sm="3"><v-text-field v-model="form.npwp" label="NPWP" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.email" label="Email" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.mobilePhone" label="Mobile Phone" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.countryCode" label="Domicile Country (ID)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.provinceCode" label="Province Code (DKI)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.cityCode" label="City" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.domicileAddress" label="Domicile / Company Address" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <!-- Tab 2: PEP & FATCA/CRS -->
      <v-row v-else-if="modalTab === 'fatca'" dense>
        <v-col cols="12" sm="3"><v-switch v-model="form.isPep" label="Politically Exposed (PEP)" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.pepRelationCode" label="PEP Relation" variant="outlined" density="compact" :disabled="isReadOnly || !form.isPep" /></v-col>
        <v-col cols="12" sm="5"><v-text-field v-model="form.pepName" label="PEP Name / Position" variant="outlined" density="compact" :disabled="isReadOnly || !form.isPep" /></v-col>
        <v-col cols="12" sm="3"><v-switch v-model="form.isFaceToFace" label="Face-to-Face KYC" color="success" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.fatcaStatusCode" :items="mv('FatcaStatus')" item-title="label" item-value="code" label="FATCA / CRS Status" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="5"><v-text-field v-model="form.tinNumber" label="Foreign TIN / SSN" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.tinIssuanceCountry" label="TIN Issuance Country" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.giinNumber" label="GIIN Number (FFI)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.kycAmendmentDate" type="date" label="KYC Amendment Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.remarks" label="Compliance Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <!-- Tab 3: Sub-Accounts / IFUA -->
      <div v-else-if="modalTab === 'accounts' && editingItem">
        <v-table density="compact" class="mb-3">
          <thead><tr><th>Account Code</th><th>IFUA</th><th>Agent</th><th>Restrictions</th><th>APU-PPT</th><th /></tr></thead>
          <tbody>
            <tr v-for="a in editingItem.accounts" :key="a.id">
              <td class="mi-mono font-weight-bold">{{ a.accountCode }}</td>
              <td class="mi-mono text-caption">{{ a.ifuaCode || '—' }}</td>
              <td class="text-caption">{{ a.agentCode || 'DIRECT' }}</td>
              <td class="text-caption">
                <v-chip v-if="a.bitIsSuspend" size="x-small" color="error" class="mr-1">SUSPEND</v-chip>
                <v-chip v-if="a.cantSubscription" size="x-small" color="warning" class="mr-1">No Sub</v-chip>
                <v-chip v-if="a.cantRedemption" size="x-small" color="warning" class="mr-1">No Red</v-chip>
                <v-chip v-if="a.cantSwitching" size="x-small" color="warning">No Sw</v-chip>
                <span v-if="!a.bitIsSuspend && !a.cantSubscription && !a.cantRedemption && !a.cantSwitching" class="text-success">Active</span>
              </td>
              <td class="text-caption">{{ a.statusApuppt || '—' }}</td>
              <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" variant="text" color="error" @click="deleteAccount(a.id)" /></td>
            </tr>
            <tr v-if="editingItem.accounts.length === 0"><td colspan="6" class="text-center text-caption text-medium-emphasis py-3">No sub-accounts yet.</td></tr>
          </tbody>
        </v-table>
        <v-row v-if="!isReadOnly" dense class="align-center">
          <v-col cols="6" sm="3"><v-text-field v-model="newAccount.accountCode" label="Account Code *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="3"><v-text-field v-model="newAccount.ifuaCode" label="IFUA Code" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="3"><v-autocomplete v-model="newAccount.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Agent" clearable variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="3"><v-btn block color="primary" variant="tonal" size="small" :loading="childSaving" @click="addAccount">+ Add Account</v-btn></v-col>
          <v-col cols="3"><v-checkbox v-model="newAccount.bitIsSuspend" label="Suspend" density="compact" hide-details /></v-col>
          <v-col cols="3"><v-checkbox v-model="newAccount.cantSubscription" label="Block Sub" density="compact" hide-details /></v-col>
          <v-col cols="3"><v-checkbox v-model="newAccount.cantRedemption" label="Block Red" density="compact" hide-details /></v-col>
          <v-col cols="3"><v-checkbox v-model="newAccount.cantSwitching" label="Block Switch" density="compact" hide-details /></v-col>
        </v-row>
      </div>

      <!-- Tab 4: Banks -->
      <div v-else-if="modalTab === 'banks' && editingItem">
        <v-table density="compact" class="mb-3">
          <thead><tr><th>Bank Branch</th><th>CCY</th><th>Account No</th><th>Beneficiary Name</th><th>Default</th><th /></tr></thead>
          <tbody>
            <tr v-for="b in editingItem.banks" :key="b.id">
              <td class="text-caption">{{ b.bankBranchName || b.bankBranchCode || '—' }}</td>
              <td class="mi-mono">{{ b.currencyCode }}</td>
              <td class="mi-mono font-weight-semibold">{{ b.accountNo }}</td>
              <td class="text-caption">{{ b.accountName }}</td>
              <td><v-chip v-if="b.bitIsDefault" size="x-small" color="primary" variant="tonal">Default</v-chip></td>
              <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" variant="text" color="error" @click="deleteBank(b.id)" /></td>
            </tr>
            <tr v-if="editingItem.banks.length === 0"><td colspan="6" class="text-center text-caption text-medium-emphasis py-3">No bank accounts yet.</td></tr>
          </tbody>
        </v-table>
        <v-row v-if="!isReadOnly" dense class="align-center">
          <v-col cols="12" sm="3"><v-autocomplete v-model="newBank.bankBranchId" :items="lookups?.bankBranches ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Bank Branch" clearable variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="4" sm="2"><v-select v-model="newBank.currencyId" :items="lookups?.currencies ?? []" item-title="code" item-value="id" label="CCY *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="8" sm="2"><v-text-field v-model="newBank.accountNo" label="Account No *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="8" sm="3"><v-text-field v-model="newBank.accountName" label="Account Name *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="4" sm="2"><v-btn block color="primary" variant="tonal" size="small" :loading="childSaving" @click="addBank">+ Add Bank</v-btn></v-col>
        </v-row>
      </div>

      <!-- Tab 5: Related Parties / Beneficial Owners -->
      <div v-else-if="modalTab === 'parties' && editingItem">
        <v-table density="compact" class="mb-3">
          <thead><tr><th>Role</th><th>Full Name</th><th>Position</th><th>ID Number</th><th class="text-end">Own %</th><th /></tr></thead>
          <tbody>
            <tr v-for="p in editingItem.parties" :key="p.id">
              <td><v-chip size="x-small" color="info" variant="tonal">{{ p.partyRole }}</v-chip></td>
              <td class="text-caption font-weight-medium">{{ p.fullName }}</td>
              <td class="text-caption">{{ p.jobPosition || '—' }}</td>
              <td class="mi-mono text-caption">{{ p.identityNumber || '—' }}</td>
              <td class="text-end mi-mono text-caption">{{ p.ownershipPercent != null ? `${p.ownershipPercent}%` : '—' }}</td>
              <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" variant="text" color="error" @click="deleteParty(p.id)" /></td>
            </tr>
            <tr v-if="editingItem.parties.length === 0"><td colspan="6" class="text-center text-caption text-medium-emphasis py-3">No related parties / beneficial owners yet.</td></tr>
          </tbody>
        </v-table>
        <v-row v-if="!isReadOnly" dense class="align-center">
          <v-col cols="6" sm="3"><v-select v-model="newParty.partyRole" :items="['Shareholder', 'BOD', 'AuthorizedOfficer', 'BeneficialOwner', 'Heir']" label="Party Role *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="3"><v-text-field v-model="newParty.fullName" label="Full Name *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="2"><v-text-field v-model="newParty.identityNumber" label="ID No" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="2"><v-text-field v-model.number="newParty.ownershipPercent" type="number" label="Own %" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="12" sm="2"><v-btn block color="primary" variant="tonal" size="small" :loading="childSaving" @click="addParty">+ Add Party</v-btn></v-col>
        </v-row>
      </div>

      <!-- Tab 6: Risk Questionnaire Scorer -->
      <div v-else-if="modalTab === 'risk' && editingItem">
        <v-alert type="info" variant="tonal" density="compact" class="mb-3">
          Current Score: <strong>{{ editingItem.totalQuestionnaireScore }} pts</strong> —
          Risk Appetite Profile: <strong>{{ editingItem.investorRiskProfileCode || 'Not Evaluated' }}</strong>
        </v-alert>
        <div v-if="activeQuestions.length === 0" class="text-caption text-medium-emphasis py-4 text-center">
          No active Approved Risk Questionnaires configured for this investor type.
        </div>
        <div v-else>
          <v-card v-for="q in activeQuestions" :key="q.id" variant="outlined" class="mb-2 pa-3">
            <div class="text-body-2 font-weight-semibold mb-1">{{ q.priorityNo }}. {{ q.questionIdText }}</div>
            <v-radio-group v-model="selectedAnswers[q.id]" density="compact" hide-details :disabled="isReadOnly">
              <v-radio
                v-for="ans in q.answers" :key="ans.id"
                :value="ans.id"
                :label="`${ans.prefixAnswer}. ${ans.answerIdText} (${ans.score} pts)`"
              />
            </v-radio-group>
          </v-card>
          <div v-if="!isReadOnly" class="d-flex justify-end mt-3">
            <v-btn color="primary" variant="flat" prepend-icon="mdi-calculator-variant-outline" :loading="savingRisk" @click="saveRiskAnswers">
              Calculate & Save Risk Profile
            </v-btn>
          </div>
        </div>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected investor(s)` : `${promptTarget?.clientCode} — ${promptTarget?.name}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
