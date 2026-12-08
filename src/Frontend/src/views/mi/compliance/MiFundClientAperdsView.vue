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
import type { MiClientComplianceLookups, MiFundClientAperd } from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const childSaving = ref(false)
const items = ref<MiFundClientAperd[]>([])
const lookups = ref<MiClientComplianceLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref('kyc')
const editingItem = ref<MiFundClientAperd | null>(null)

const defaultForm = () => ({
  clientCode: '', name: '', investorType: 1, agentId: null as string | null,
  sid: '', ifuaCode: '', npwp: '', identityNumber: '', email: '', mobilePhone: '',
  nationalityCode: 'ID', provinceCode: 'DKI', cityCode: 'Jakarta', address: '',
  occupationCode: 'PRIVATE' as string | null, companyName: '',
  investorRiskProfileCode: 'MODERATE' as string | null, kycRiskProfileCode: 'LOW' as string | null,
  isPep: false, fatcaStatusCode: 'NON_US' as string | null, tinNumber: '',
  bitIsSuspend: false, cantSubscription: false, cantRedemption: false, cantSwitching: false, remarks: '',
})
const form = ref(defaultForm())

const newOfficer = ref({ fullName: '', jobPosition: '', identityNumber: '', email: '', phone: '' })
const newBank = ref({ bankBranchId: null as string | null, bankBranchName: '', currencyId: '', accountNo: '', accountName: '', bitIsDefault: true })

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiFundClientAperd | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.clientCode.trim() && !!form.value.name.trim() && !!form.value.agentId)
const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '135px' },
  { title: 'APERD Investor', key: 'clientCode', width: '235px' },
  { title: 'Selling Agent', key: 'agentCode', width: '180px' },
  { title: 'SID / IFUA', key: 'sid', width: '170px' },
  { title: 'Risk / Flags', key: 'kycRiskProfileCode', width: '150px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiClientComplianceLookups>>('/mi/compliance/lookups')
    lookups.value = data.data
    if (!newBank.value.currencyId && data.data.currencies.length > 0) newBank.value.currencyId = data.data.currencies[0].id
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiFundClientAperd>>>('/mi/compliance/fund-client-aperds', { params })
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
    snackbar.notify(err?.response?.data?.message || 'Failed to load APERD Investors', 'error')
  } finally { loading.value = false }
}

const openCreate = () => { editingItem.value = null; modalTab.value = 'kyc'; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiFundClientAperd) => {
  editingItem.value = item; modalTab.value = 'kyc'
  form.value = {
    clientCode: item.clientCode, name: item.name, investorType: item.investorType, agentId: item.agentId,
    sid: item.sid ?? '', ifuaCode: item.ifuaCode ?? '', npwp: item.npwp ?? '', identityNumber: item.identityNumber ?? '',
    email: item.email ?? '', mobilePhone: item.mobilePhone ?? '', nationalityCode: item.nationalityCode || 'ID',
    provinceCode: item.provinceCode ?? '', cityCode: item.cityCode ?? '', address: item.address ?? '',
    occupationCode: item.occupationCode ?? null, companyName: item.companyName ?? '',
    investorRiskProfileCode: item.investorRiskProfileCode ?? null, kycRiskProfileCode: item.kycRiskProfileCode ?? null,
    isPep: item.isPep, fatcaStatusCode: item.fatcaStatusCode ?? null, tinNumber: item.tinNumber ?? '',
    bitIsSuspend: item.bitIsSuspend, cantSubscription: item.cantSubscription,
    cantRedemption: item.cantRedemption, cantSwitching: item.cantSwitching, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/compliance/fund-client-aperds/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/fund-client-aperds/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'APERD investor submitted.' : 'Draft updated.')
      dialogOpen.value = false
    } else {
      const { data } = await api.post<ApiResponse<MiFundClientAperd>>('/mi/compliance/fund-client-aperds', payload)
      snackbar.notify(submitImmediately ? 'APERD investor created & submitted.' : 'Draft saved.')
      if (submitImmediately) dialogOpen.value = false
      else editingItem.value = data.data
    }
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
  finally { saving.value = false }
}

const addOfficer = async () => {
  if (!editingItem.value || !newOfficer.value.fullName.trim()) return
  childSaving.value = true
  try {
    await api.post(`/mi/compliance/fund-client-aperds/${editingItem.value.id}/officers`, newOfficer.value)
    newOfficer.value = { fullName: '', jobPosition: '', identityNumber: '', email: '', phone: '' }
    snackbar.notify('Officer added.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Failed to add officer', 'error') }
  finally { childSaving.value = false }
}
const deleteOfficer = async (officerId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/compliance/fund-client-aperds/${editingItem.value.id}/officers/${officerId}`)
    snackbar.notify('Officer removed.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Remove failed', 'error') }
}

const addBank = async () => {
  if (!editingItem.value || !newBank.value.currencyId || !newBank.value.accountNo.trim() || !newBank.value.accountName.trim()) return
  childSaving.value = true
  try {
    await api.post(`/mi/compliance/fund-client-aperds/${editingItem.value.id}/banks`, newBank.value)
    newBank.value.accountNo = ''; newBank.value.accountName = ''
    snackbar.notify('Bank added.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Failed to add bank', 'error') }
  finally { childSaving.value = false }
}
const deleteBank = async (bankId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/compliance/fund-client-aperds/${editingItem.value.id}/banks/${bankId}`)
    snackbar.notify('Bank removed.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Remove failed', 'error') }
}

const deleteDraft = async (item: MiFundClientAperd) => {
  if (!confirm(`Delete draft APERD Investor ${item.clientCode}?`)) return
  try {
    await api.delete(`/mi/compliance/fund-client-aperds/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error') }
}

const openWorkflowPrompt = (item: MiFundClientAperd, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/fund-client-aperds/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/fund-client-aperds/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`APERD investor ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error') }
  finally { promptLoading.value = false }
}

watch([activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="APERD Investor (KYC)"
      subtitle="Investors onboarded through Selling Agents (APERD) with SID/IFUA, Officers, Settlement Banks & Suspend/Transaction Restrictions"
      icon="mdi-account-group-outline"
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
    />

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
        <template #item.agentCode="{ item }">
          <div class="text-caption"><strong class="mi-mono">{{ item.agentCode }}</strong><div class="text-medium-emphasis text-truncate" style="max-width:165px">{{ item.agentName }}</div></div>
        </template>
        <template #item.sid="{ item }">
          <div class="mi-mono text-caption"><div>{{ item.sid || '—' }}</div><div class="text-medium-emphasis">{{ item.ifuaCode || '' }}</div></div>
        </template>
        <template #item.kycRiskProfileCode="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip v-if="item.kycRiskProfileCode" size="x-small" :color="item.kycRiskProfileCode === 'HIGH' ? 'error' : item.kycRiskProfileCode === 'MEDIUM' ? 'warning' : 'success'" variant="flat">{{ item.kycRiskProfileCode }}</v-chip>
            <v-chip v-if="item.bitIsSuspend" size="x-small" color="error" variant="outlined">SUSPEND</v-chip>
            <v-chip v-if="item.isPep" size="x-small" color="warning" variant="outlined">PEP</v-chip>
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
      :title="editingItem ? `APERD Investor — ${editingItem.clientCode}` : 'New APERD Investor'"
      icon="mdi-account-group-outline" max-width="940"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-tabs v-model="modalTab" color="primary" density="compact" class="mb-3 border-b">
        <v-tab value="kyc">1. APERD KYC & Restrictions</v-tab>
        <v-tab value="officers" :disabled="!editingItem">2. Officers ({{ editingItem?.officers.length ?? 0 }})</v-tab>
        <v-tab value="banks" :disabled="!editingItem">3. Banks ({{ editingItem?.banks.length ?? 0 }})</v-tab>
      </v-tabs>

      <v-row v-if="modalTab === 'kyc'" dense>
        <v-col cols="12" sm="3"><v-text-field v-model="form.clientCode" label="Client Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="5"><v-text-field v-model="form.name" label="Investor Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.investorType" :items="[{ title: 'Individual', value: 1 }, { title: 'Institution', value: 2 }]" label="Investor Type *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-autocomplete v-model="form.agentId" :items="lookups?.agents ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Selling Agent (APERD) *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.sid" label="SID (KSEI)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-text-field v-model="form.ifuaCode" label="IFUA Code" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.identityNumber" label="NIK / Reg No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.npwp" label="NPWP" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.email" label="Email" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.occupationCode" :items="mv('Occupation')" item-title="label" item-value="code" label="Occupation" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.investorRiskProfileCode" :items="mv('InvestorRiskProfile')" item-title="label" item-value="code" label="Risk Appetite" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.kycRiskProfileCode" :items="mv('KYCRiskProfile')" item-title="label" item-value="code" label="AML CDD Level" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="2"><v-switch v-model="form.isPep" label="PEP" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="2"><v-switch v-model="form.bitIsSuspend" label="Suspend" color="error" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="4" sm="2"><v-checkbox v-model="form.cantSubscription" label="No Sub" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="4" sm="3"><v-checkbox v-model="form.cantRedemption" label="No Redempt" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="4" sm="3"><v-checkbox v-model="form.cantSwitching" label="No Switch" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" class="mt-1"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <div v-else-if="modalTab === 'officers' && editingItem">
        <v-table density="compact" class="mb-3">
          <thead><tr><th>Full Name</th><th>Position</th><th>ID No</th><th>Email / Phone</th><th /></tr></thead>
          <tbody>
            <tr v-for="o in editingItem.officers" :key="o.id">
              <td class="font-weight-medium">{{ o.fullName }}</td>
              <td class="text-caption">{{ o.jobPosition || '—' }}</td>
              <td class="mi-mono text-caption">{{ o.identityNumber || '—' }}</td>
              <td class="text-caption">{{ o.email || o.phone || '—' }}</td>
              <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" variant="text" color="error" @click="deleteOfficer(o.id)" /></td>
            </tr>
            <tr v-if="editingItem.officers.length === 0"><td colspan="5" class="text-center text-caption text-medium-emphasis py-3">No officers added yet.</td></tr>
          </tbody>
        </v-table>
        <v-row v-if="!isReadOnly" dense class="align-center">
          <v-col cols="6" sm="3"><v-text-field v-model="newOfficer.fullName" label="Officer Name *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="3"><v-text-field v-model="newOfficer.jobPosition" label="Position" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="2"><v-text-field v-model="newOfficer.identityNumber" label="ID No" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="6" sm="2"><v-text-field v-model="newOfficer.email" label="Email" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="12" sm="2"><v-btn block color="primary" variant="tonal" size="small" :loading="childSaving" @click="addOfficer">+ Add</v-btn></v-col>
        </v-row>
      </div>

      <div v-else-if="modalTab === 'banks' && editingItem">
        <v-table density="compact" class="mb-3">
          <thead><tr><th>Bank</th><th>CCY</th><th>Account No</th><th>Account Name</th><th /></tr></thead>
          <tbody>
            <tr v-for="b in editingItem.banks" :key="b.id">
              <td class="text-caption">{{ b.bankBranchName || '—' }}</td>
              <td class="mi-mono">{{ b.currencyCode }}</td>
              <td class="mi-mono font-weight-semibold">{{ b.accountNo }}</td>
              <td class="text-caption">{{ b.accountName }}</td>
              <td class="text-end"><v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" variant="text" color="error" @click="deleteBank(b.id)" /></td>
            </tr>
            <tr v-if="editingItem.banks.length === 0"><td colspan="5" class="text-center text-caption text-medium-emphasis py-3">No bank accounts added yet.</td></tr>
          </tbody>
        </v-table>
        <v-row v-if="!isReadOnly" dense class="align-center">
          <v-col cols="12" sm="3"><v-autocomplete v-model="newBank.bankBranchId" :items="lookups?.bankBranches ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Bank Branch" clearable variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="4" sm="2"><v-select v-model="newBank.currencyId" :items="lookups?.currencies ?? []" item-title="code" item-value="id" label="CCY *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="8" sm="2"><v-text-field v-model="newBank.accountNo" label="Account No *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="8" sm="3"><v-text-field v-model="newBank.accountName" label="Account Name *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="4" sm="2"><v-btn block color="primary" variant="tonal" size="small" :loading="childSaving" @click="addBank">+ Add</v-btn></v-col>
        </v-row>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected APERD investor(s)` : `${promptTarget?.clientCode} — ${promptTarget?.name}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
