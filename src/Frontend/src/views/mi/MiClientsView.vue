<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiFundClientListItem, MiFundClientDetail, MiAgent, MiBank, MiCurrency, MiRiskQuestionnaire
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const filterInvestorType = ref<string | null>(null)
const filterChannel = ref<string | null>(null)
const filterIfua = ref<string | null>(null)
const filterStatus = ref<string | null>(null)
const search = ref('')

const clients = ref<MiFundClientListItem[]>([])
const agents = ref<MiAgent[]>([])
const banks = ref<MiBank[]>([])
const currencies = ref<MiCurrency[]>([])
const questionnaires = ref<MiRiskQuestionnaire[]>([])

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

// Create / Edit Dialog
const formDialog = ref(false)
const editingId = ref<string | null>(null)
const saving = ref(false)
const clientForm = ref({
  clientCode: '', cifNumber: '', investorType: 'Individual' as 'Individual' | 'Institution',
  salesChannel: 'Direct' as 'Direct' | 'APERD', agentId: null as string | null,
  displayName: '', sidNumber: '', ifuaNumber: '', onlineFlag: true, assetOwner: 'Self',
  isSellingAgent: false, sellingAgentCode: '', kycStatementType: 'Electronic', description: '',
  submitImmediately: false,
  individualProfile: {
    fullName: '', nikNumber: '', passportNumber: '', npwpNumber: '', birthPlace: '', birthDate: null as string | null,
    gender: 'Male', nationality: 'ID', identityCity: '', identityAddress: '', correspondenceAddress: '',
    email: '', phoneNumber: '', occupation: '', employerName: '', incomeBracket: '', sourceOfFund: '', isPep: false, familyRelationshipSummary: ''
  },
  institutionProfile: {
    companyName: '', deedNumber: '', deedDate: null as string | null, npwpNumber: '', nibNumber: '',
    domicileCountry: 'ID', legalForm: 'PT', industrySector: '', assetSizeBracket: '', incomeBracket: '',
    annualRevenue: null as number | null, officeAddress: '', contactPersonName: '', contactEmail: '', contactPhone: '', authorizedSignatoryName: ''
  },
  bankAccounts: [] as Array<{ bankId: string; bankBranchId: string | null; currencyId: string; accountNumber: string; accountHolderName: string; isDefaultRedemption: boolean }>,
  beneficialOwners: [] as Array<{ fullName: string; relationship: string; identityType: string; identityNumber: string; nationality: string; ownershipPct: number; isPep: boolean }>
})

// Detail Drawer / Dialog
const detailDialog = ref(false)
const selectedDetail = ref<MiFundClientDetail | null>(null)

// SID/IFUA Dialog
const sidDialog = ref(false)
const sidTargetId = ref<string | null>(null)
const sidForm = ref({ sidNumber: '', ifuaNumber: '', ifuaStatus: 'Active', remarks: '' })

// Suspend Dialog
const suspendDialog = ref(false)
const suspendTarget = ref<MiFundClientListItem | null>(null)
const suspendReason = ref('')

// KYC Risk Assessment Dialog
const riskDialog = ref(false)
const riskTarget = ref<MiFundClientListItem | null>(null)
const selectedAnswers = ref<Record<string, string>>({})
const riskNotes = ref('')

const loadClients = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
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
    const [ag, b, c, q] = await Promise.all([
      api.get<ApiResponse<MiAgent[]>>('/mi/funds/agents'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
      api.get<ApiResponse<MiCurrency[]>>('/mi/reference/currencies'),
      api.get<ApiResponse<MiRiskQuestionnaire[]>>('/mi/compliance/questionnaires'),
    ])
    agents.value = ag.data.data
    banks.value = b.data.data
    currencies.value = c.data.data
    questionnaires.value = q.data.data
  } catch { /* ignore */ }
}

const openCreate = () => {
  editingId.value = null
  clientForm.value = {
    clientCode: '', cifNumber: '', investorType: 'Individual', salesChannel: 'Direct', agentId: agents.value[0]?.id ?? null,
    displayName: '', sidNumber: '', ifuaNumber: '', onlineFlag: true, assetOwner: 'Self',
    isSellingAgent: false, sellingAgentCode: '', kycStatementType: 'Electronic', description: '', submitImmediately: false,
    individualProfile: { fullName: '', nikNumber: '', passportNumber: '', npwpNumber: '', birthPlace: '', birthDate: null, gender: 'Male', nationality: 'ID', identityCity: '', identityAddress: '', correspondenceAddress: '', email: '', phoneNumber: '', occupation: '', employerName: '', incomeBracket: '', sourceOfFund: '', isPep: false, familyRelationshipSummary: '' },
    institutionProfile: { companyName: '', deedNumber: '', deedDate: null, npwpNumber: '', nibNumber: '', domicileCountry: 'ID', legalForm: 'PT', industrySector: '', assetSizeBracket: '', incomeBracket: '', annualRevenue: null, officeAddress: '', contactPersonName: '', contactEmail: '', contactPhone: '', authorizedSignatoryName: '' },
    bankAccounts: banks.value.length && currencies.value.length ? [{ bankId: banks.value[0].id, bankBranchId: null, currencyId: currencies.value[0].id, accountNumber: '', accountHolderName: '', isDefaultRedemption: true }] : [],
    beneficialOwners: []
  }
  formDialog.value = true
}

const openDetail = async (id: string) => {
  try {
    const { data } = await api.get<ApiResponse<MiFundClientDetail>>(`/mi/clients/${id}`)
    selectedDetail.value = data.data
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
    clientForm.value = {
      clientCode: d.clientCode, cifNumber: d.cifNumber ?? '', investorType: d.investorType, salesChannel: d.salesChannel,
      agentId: d.agentId ?? null, displayName: d.displayName, sidNumber: d.sidNumber ?? '', ifuaNumber: d.ifuaNumber ?? '',
      onlineFlag: d.onlineFlag, assetOwner: d.assetOwner ?? '', isSellingAgent: d.isSellingAgent, sellingAgentCode: d.sellingAgentCode ?? '',
      kycStatementType: d.kycStatementType ?? 'Electronic', description: d.description ?? '', submitImmediately: false,
      individualProfile: d.individualProfile ? { ...d.individualProfile, nikNumber: d.individualProfile.nikNumber ?? '', passportNumber: d.individualProfile.passportNumber ?? '', npwpNumber: d.individualProfile.npwpNumber ?? '', birthPlace: d.individualProfile.birthPlace ?? '', birthDate: d.individualProfile.birthDate ?? null, gender: d.individualProfile.gender ?? 'Male', identityCity: d.individualProfile.identityCity ?? '', identityAddress: d.individualProfile.identityAddress ?? '', correspondenceAddress: d.individualProfile.correspondenceAddress ?? '', email: d.individualProfile.email ?? '', phoneNumber: d.individualProfile.phoneNumber ?? '', occupation: d.individualProfile.occupation ?? '', employerName: d.individualProfile.employerName ?? '', incomeBracket: d.individualProfile.incomeBracket ?? '', sourceOfFund: d.individualProfile.sourceOfFund ?? '', familyRelationshipSummary: d.individualProfile.familyRelationshipSummary ?? '' }
        : { fullName: d.displayName, nikNumber: '', passportNumber: '', npwpNumber: '', birthPlace: '', birthDate: null, gender: 'Male', nationality: 'ID', identityCity: '', identityAddress: '', correspondenceAddress: '', email: '', phoneNumber: '', occupation: '', employerName: '', incomeBracket: '', sourceOfFund: '', isPep: false, familyRelationshipSummary: '' },
      institutionProfile: d.institutionProfile ? { ...d.institutionProfile, deedNumber: d.institutionProfile.deedNumber ?? '', deedDate: d.institutionProfile.deedDate ?? null, npwpNumber: d.institutionProfile.npwpNumber ?? '', nibNumber: d.institutionProfile.nibNumber ?? '', legalForm: d.institutionProfile.legalForm ?? 'PT', industrySector: d.institutionProfile.industrySector ?? '', assetSizeBracket: d.institutionProfile.assetSizeBracket ?? '', incomeBracket: d.institutionProfile.incomeBracket ?? '', annualRevenue: d.institutionProfile.annualRevenue ?? null, officeAddress: d.institutionProfile.officeAddress ?? '', contactPersonName: d.institutionProfile.contactPersonName ?? '', contactEmail: d.institutionProfile.contactEmail ?? '', contactPhone: d.institutionProfile.contactPhone ?? '', authorizedSignatoryName: d.institutionProfile.authorizedSignatoryName ?? '' }
        : { companyName: d.displayName, deedNumber: '', deedDate: null, npwpNumber: '', nibNumber: '', domicileCountry: 'ID', legalForm: 'PT', industrySector: '', assetSizeBracket: '', incomeBracket: '', annualRevenue: null, officeAddress: '', contactPersonName: '', contactEmail: '', contactPhone: '', authorizedSignatoryName: '' },
      bankAccounts: d.bankAccounts.map(b => ({ bankId: b.bankId, bankBranchId: b.bankBranchId ?? null, currencyId: b.currencyId, accountNumber: b.accountNumber, accountHolderName: b.accountHolderName, isDefaultRedemption: b.isDefaultRedemption })),
      beneficialOwners: d.beneficialOwners.map(bo => ({ fullName: bo.fullName, relationship: bo.relationship ?? '', identityType: bo.identityType ?? 'KTP', identityNumber: bo.identityNumber ?? '', nationality: bo.nationality ?? 'ID', ownershipPct: bo.ownershipPct ?? 100, isPep: bo.isPep }))
    }
    formDialog.value = true
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Load failed', 'error') }
}

const saveClient = async () => {
  saving.value = true
  try {
    const payload = {
      ...clientForm.value,
      individualProfile: clientForm.value.investorType === 'Individual' ? { ...clientForm.value.individualProfile, fullName: clientForm.value.individualProfile.fullName || clientForm.value.displayName } : null,
      institutionProfile: clientForm.value.investorType === 'Institution' ? { ...clientForm.value.institutionProfile, companyName: clientForm.value.institutionProfile.companyName || clientForm.value.displayName } : null,
      bankAccounts: clientForm.value.bankAccounts.filter(b => b.accountNumber.trim()),
      beneficialOwners: clientForm.value.beneficialOwners.filter(bo => bo.fullName.trim())
    }
    const { data } = editingId.value
      ? await api.put<ApiResponse<MiFundClientDetail>>(`/mi/clients/${editingId.value}`, payload)
      : await api.post<ApiResponse<MiFundClientDetail>>('/mi/clients', payload)

    formDialog.value = false
    if (data.data.isWatchlistFlagged) {
      snackbar.notify(`Client saved — WATCHLIST HIT DETECTED: ${data.data.watchlistMatchSummary}`, 'warning')
    } else {
      snackbar.notify('Fund client saved cleanly.')
    }
    await loadClients()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save fund client', 'error')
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
  selectedAnswers.value = {}
  riskNotes.value = ''
  riskDialog.value = true
}

const submitRiskAssessment = async () => {
  if (!riskTarget.value) return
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
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Fund Clients &amp; KYC Registry</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Unified Investor Master (Individual &amp; Institution, Direct &amp; APERD) with 2-Step Approval, Automatic Watchlist Screening, KYC Risk Appetite Sync &amp; Amendment History.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadClients">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-account-plus-outline" @click="openCreate">Register Fund Client</v-btn>
      </div>
    </div>

    <v-card class="pa-4 mb-4">
      <v-row dense align="center">
        <v-col cols="12" sm="6" md="3">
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
        <v-col cols="6" sm="3" md="3">
          <v-select v-model="filterStatus" :items="['Draft', 'Pending', 'Approved', 'Rejected', 'Void']" label="Approval Status" clearable density="compact" variant="outlined" hide-details @update:model-value="loadClients" />
        </v-col>
      </v-row>
    </v-card>

    <v-card>
      <v-table density="comfortable">
        <thead>
          <tr>
            <th>Client / Doc No</th>
            <th>Investor &amp; Channel</th>
            <th>SID / IFUA</th>
            <th>KYC Risk Appetite</th>
            <th>Watchlist / Flags</th>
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
              <v-chip size="x-small" :color="c.investorType === 'Individual' ? 'info' : 'deep-purple'" variant="tonal" class="me-1">{{ c.investorType }}</v-chip>
              <v-chip size="x-small" :color="c.salesChannel === 'APERD' ? 'warning' : 'success'" variant="outlined">{{ c.salesChannel }}</v-chip>
              <div class="text-caption text-medium-emphasis mt-1">{{ c.agentName || 'No Agent' }}</div>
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
            </td>
            <td>
              <v-chip v-if="c.isWatchlistFlagged" size="x-small" color="error" prepend-icon="mdi-alert" variant="flat" class="me-1">WATCHLIST HIT</v-chip>
              <v-chip v-if="c.isSuspended" size="x-small" color="error" variant="tonal">SUSPENDED</v-chip>
              <v-chip v-if="!c.isWatchlistFlagged && !c.isSuspended" size="x-small" color="success" variant="tonal">Clear</v-chip>
            </td>
            <td>
              <ApprovalStatusChip :status="c.workflow.approvalStatus" :current-step="c.workflow.currentStepOrder" :total-steps="c.workflow.totalSteps" />
            </td>
            <td>
              <div class="d-flex align-center ga-1">
                <v-tooltip text="View KYC Detail & History">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-eye-outline" size="x-small" variant="text" @click="openDetail(c.id)" /></template>
                </v-tooltip>
                <v-tooltip v-if="c.workflow.isEditable" text="Edit Draft">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEdit(c.id)" /></template>
                </v-tooltip>
                <v-tooltip text="KYC Risk Questionnaire Scoring">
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

    <!-- Create / Edit Client Dialog -->
    <v-dialog v-model="formDialog" max-width="860" scrollable>
      <v-card>
        <v-card-title class="text-h6 font-weight-bold pt-4 px-5">
          {{ editingId ? 'Edit Draft Fund Client' : 'Register New Fund Client (KYC)' }}
        </v-card-title>
        <v-card-text class="px-5">
          <div class="text-subtitle-2 font-weight-bold text-primary mb-2">1. Core Identification (Mandatory fields marked *)</div>
          <v-row dense>
            <v-col cols="12" md="4"><v-text-field v-model="clientForm.clientCode" label="Client Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-select v-model="clientForm.investorType" :items="['Individual','Institution']" label="Investor Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-select v-model="clientForm.salesChannel" :items="['Direct','APERD']" label="Sales Channel *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="6"><v-text-field v-model="clientForm.displayName" label="Display / Full Legal Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="3"><v-text-field v-model="clientForm.cifNumber" label="CIF Number" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="3"><v-select v-model="clientForm.agentId" :items="agents" item-title="name" item-value="id" label="Agent / APERD" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model="clientForm.sidNumber" label="SID (KSEI)" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model="clientForm.ifuaNumber" label="IFUA" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model="clientForm.assetOwner" label="Asset Owner" variant="outlined" density="comfortable" /></v-col>
          </v-row>

          <v-divider class="my-4" />

          <!-- Individual Profile -->
          <div v-if="clientForm.investorType === 'Individual'">
            <div class="text-subtitle-2 font-weight-bold text-primary mb-2">2. Individual KYC Profile</div>
            <v-row dense>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.nikNumber" label="NIK / KTP Number" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.npwpNumber" label="NPWP" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.identityCity" label="Identity City" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.email" label="Email" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.phoneNumber" label="Phone" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.individualProfile.occupation" label="Occupation" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="clientForm.individualProfile.sourceOfFund" label="Source of Fund" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="6"><v-switch v-model="clientForm.individualProfile.isPep" label="Politically Exposed Person (PEP)" color="warning" hide-details /></v-col>
            </v-row>
          </div>

          <!-- Institution Profile -->
          <div v-else>
            <div class="text-subtitle-2 font-weight-bold text-primary mb-2">2. Institutional KYC Profile</div>
            <v-row dense>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.deedNumber" label="Deed Number (Akta)" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.npwpNumber" label="Company NPWP" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.nibNumber" label="NIB" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.legalForm" label="Legal Form (PT/Dapen/Yayasan)" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.contactPersonName" label="Contact Person" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="clientForm.institutionProfile.authorizedSignatoryName" label="Authorized Signatory" variant="outlined" density="comfortable" /></v-col>
            </v-row>
          </div>

          <v-divider class="my-4" />

          <div class="d-flex justify-space-between align-center mb-2">
            <div class="text-subtitle-2 font-weight-bold text-primary">3. Redemption Bank Account List</div>
            <v-btn size="x-small" variant="tonal" prepend-icon="mdi-plus" @click="clientForm.bankAccounts.push({ bankId: banks[0]?.id ?? '', bankBranchId: null, currencyId: currencies[0]?.id ?? '', accountNumber: '', accountHolderName: clientForm.displayName, isDefaultRedemption: clientForm.bankAccounts.length === 0 })">Add Bank</v-btn>
          </div>
          <v-row v-for="(ba, idx) in clientForm.bankAccounts" :key="idx" dense class="mb-2">
            <v-col cols="3"><v-select v-model="ba.bankId" :items="banks" item-title="code" item-value="id" label="Bank" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="2"><v-select v-model="ba.currencyId" :items="currencies" item-title="code" item-value="id" label="Ccy" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="3"><v-text-field v-model="ba.accountNumber" label="Account No" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="3"><v-text-field v-model="ba.accountHolderName" label="Holder Name" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="1" class="d-flex align-center"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="clientForm.bankAccounts.splice(idx, 1)" /></v-col>
          </v-row>

          <v-divider class="my-4" />
          <v-switch v-model="clientForm.submitImmediately" label="Submit immediately into 2-Step KYC Approval Workflow (Watchlist screening runs automatically)" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer />
          <v-btn variant="text" @click="formDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" :loading="saving" @click="saveClient">Save Fund Client</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Client KYC Detail & Amendment Snapshot Dialog -->
    <v-dialog v-model="detailDialog" max-width="820" scrollable>
      <v-card v-if="selectedDetail">
        <v-card-title class="d-flex align-center justify-space-between pt-4 px-5">
          <div>
            <div class="text-h6 font-weight-bold">{{ selectedDetail.displayName }}</div>
            <div class="text-caption text-medium-emphasis">{{ selectedDetail.clientCode }} &middot; {{ selectedDetail.investorType }} &middot; {{ selectedDetail.salesChannel }}</div>
          </div>
          <ApprovalStatusChip :status="selectedDetail.workflow.approvalStatus" :current-step="selectedDetail.workflow.currentStepOrder" :total-steps="selectedDetail.workflow.totalSteps" />
        </v-card-title>
        <v-card-text class="px-5">
          <v-alert v-if="selectedDetail.isWatchlistFlagged" type="error" variant="tonal" class="mb-4" density="compact">
            <strong>Watchlist Screening Hit:</strong> {{ selectedDetail.watchlistMatchSummary }}
          </v-alert>
          <v-row dense class="mb-4">
            <v-col cols="4"><strong>SID:</strong> {{ selectedDetail.sidNumber || '-' }}</v-col>
            <v-col cols="4"><strong>IFUA:</strong> {{ selectedDetail.ifuaNumber || '-' }} ({{ selectedDetail.ifuaStatus }})</v-col>
            <v-col cols="4"><strong>KYC Risk Appetite:</strong> {{ selectedDetail.effectiveRiskAppetiteCode || 'Unassessed' }}</v-col>
          </v-row>

          <div class="text-subtitle-2 font-weight-bold mb-2">Bank Accounts ({{ selectedDetail.bankAccounts.length }})</div>
          <v-table density="compact" class="border rounded mb-4">
            <thead><tr><th>Bank</th><th>Currency</th><th>Account No</th><th>Holder</th><th>Default</th></tr></thead>
            <tbody>
              <tr v-for="b in selectedDetail.bankAccounts" :key="b.id">
                <td>{{ b.bankName }}</td><td>{{ b.currencyCode }}</td><td>{{ b.accountNumber }}</td><td>{{ b.accountHolderName }}</td><td>{{ b.isDefaultRedemption ? 'Yes' : 'No' }}</td>
              </tr>
              <tr v-if="!selectedDetail.bankAccounts.length"><td colspan="5" class="text-center text-caption">No bank accounts</td></tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 font-weight-bold mb-2">KYC Risk Assessments ({{ selectedDetail.riskAssessments.length }})</div>
          <v-table density="compact" class="border rounded mb-4">
            <thead><tr><th>Date</th><th>Total Score</th><th>Computed Tier</th><th>Active</th><th>Notes</th></tr></thead>
            <tbody>
              <tr v-for="r in selectedDetail.riskAssessments" :key="r.id">
                <td>{{ r.assessmentDate.slice(0, 10) }}</td><td class="font-weight-bold">{{ r.totalScore }}</td><td>{{ r.computedRiskTierCode }} ({{ r.computedRiskTierName }})</td><td>{{ r.isActive ? 'Active' : 'Archived' }}</td><td class="text-caption">{{ r.notes || '-' }}</td>
              </tr>
              <tr v-if="!selectedDetail.riskAssessments.length"><td colspan="5" class="text-center text-caption">No risk assessments recorded yet</td></tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 font-weight-bold mb-2">Immutable Amendment Snapshots ({{ selectedDetail.amendments.length }})</div>
          <v-table density="compact" class="border rounded">
            <thead><tr><th>Ver</th><th>Change Type</th><th>Remarks</th><th>Recorded By</th><th>At</th></tr></thead>
            <tbody>
              <tr v-for="a in selectedDetail.amendments" :key="a.id">
                <td class="font-weight-bold">v{{ a.versionNumber }}</td>
                <td><v-chip size="x-small" variant="tonal" color="primary">{{ a.changeType }}</v-chip></td>
                <td class="text-caption">{{ a.remarks || '-' }}</td>
                <td class="text-caption">{{ a.recordedBy }}</td>
                <td class="text-caption">{{ a.recordedAt.slice(0, 16).replace('T', ' ') }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="detailDialog = false">Close</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- KYC Risk Questionnaire Scoring Dialog -->
    <v-dialog v-model="riskDialog" max-width="640" scrollable>
      <v-card v-if="riskTarget">
        <v-card-title class="text-subtitle-1 font-weight-bold pt-4 px-5">
          KYC Risk Appetite Assessment — {{ riskTarget.displayName }}
        </v-card-title>
        <v-card-text class="px-5">
          <div v-for="q in questionnaires" :key="q.id" class="mb-4 pa-3 border rounded">
            <div class="font-weight-bold mb-2">{{ q.questionCode }}. {{ q.questionText }}</div>
            <v-radio-group v-model="selectedAnswers[q.id]" hide-details density="compact">
              <v-radio v-for="opt in q.options" :key="opt.id" :value="opt.id" :label="`${opt.optionCode}. ${opt.optionText} (Score: ${opt.scoreWeight})`" />
            </v-radio-group>
          </div>
          <v-text-field v-model="riskNotes" label="Assessment Notes" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer />
          <v-btn variant="text" @click="riskDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" @click="submitRiskAssessment">Calculate &amp; Sync Risk Appetite</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Update SID / IFUA Dialog -->
    <v-dialog v-model="sidDialog" max-width="440">
      <v-card title="Update SID / IFUA">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="sidForm.sidNumber" label="SID Number" variant="outlined" density="comfortable" />
          <v-text-field v-model="sidForm.ifuaNumber" label="IFUA Number" variant="outlined" density="comfortable" />
          <v-select v-model="sidForm.ifuaStatus" :items="['Pending','Active','Suspended']" label="IFUA Status" variant="outlined" density="comfortable" />
          <v-text-field v-model="sidForm.remarks" label="Remarks" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="sidDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveSidIfua">Update</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Suspend Dialog -->
    <v-dialog v-model="suspendDialog" max-width="440">
      <v-card v-if="suspendTarget" :title="suspendTarget.isSuspended ? 'Reactivate Client Account' : 'Suspend Client Account'">
        <v-card-text>
          <v-textarea v-model="suspendReason" label="Mandatory Reason *" rows="3" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="suspendDialog = false">Cancel</v-btn><v-btn :color="suspendTarget.isSuspended ? 'success' : 'error'" variant="flat" @click="saveSuspend">Confirm</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadClients" />
  </div>
</template>
