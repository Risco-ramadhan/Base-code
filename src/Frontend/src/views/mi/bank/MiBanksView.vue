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
import type { MiBulkActionResult, MiListResult, MiLookupOption, MiStatusCounts } from '@/types/miCoreMaster'
import type { MiBank, MiBankCounterpartyLookups, MiMasterValueOption } from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiBank[]>([])
const lookups = ref<MiBankCounterpartyLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterSyariah = ref<'ALL' | 'SYARIAH' | 'CONV'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiBank | null>(null)
const form = ref({
  code: '',
  name: '',
  biCode: '',
  clearingCode: '',
  rtgsCode: '',
  sinvestCode: '',
  ptpCodeIDR: '',
  ptpCodeUSD: '',
  nkpdCode: '',
  countryCode: 'ID',
  issuerId: null as string | null,
  isSyariah: false,
  feeLLG: 2900,
  feeRTGS: 30000,
  minForRTGS: 100000000,
  stampDuty: 10000,
  journalRoundingMode: 'Normal',
  journalDecimalPlaces: 2,
  interestDaysType: 'Actual365',
  interestPaymentType: 'Maturity',
  paymentInterestSpecificDay: null as number | null,
  paymentModeOnMaturity: 'Normal',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiBank | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const isFixedDate = computed(() => form.value.interestPaymentType === 'FixedDate')
const specificDayError = computed(() => {
  if (!isFixedDate.value) return ''
  const d = Number(form.value.paymentInterestSpecificDay)
  return d >= 1 && d <= 31 ? '' : 'Required (1–31) when Interest Payment Type is FixedDate'
})
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim() && !specificDayError.value)

const mv = (key: string, fallback: MiMasterValueOption[]) => lookups.value?.masterValues?.[key] ?? fallback
const roundingOptions = computed(() => mv('RoundingMode', [
  { code: 'Normal', label: 'Standard Half-Up' },
  { code: 'RoundUp', label: 'Round Up' },
  { code: 'RoundDown', label: 'Round Down' },
]))
const interestDaysOptions = computed(() => mv('InterestDaysType', [
  { code: 'Actual365', label: 'Actual / 365' },
  { code: 'Actual360', label: 'Actual / 360' },
  { code: 'ActualActual', label: 'Actual / Actual' },
  { code: '30360', label: '30 / 360' },
]))
const interestPaymentOptions = computed(() => mv('InterestPaymentType', [
  { code: 'Maturity', label: 'On Maturity Date' },
  { code: 'Monthly', label: 'Monthly Anniversary' },
  { code: 'EndOfMonth', label: 'End of Month' },
  { code: 'FixedDate', label: 'Fixed Specific Day' },
]))
const maturityModeOptions = computed(() => mv('PaymentModeOnMaturity', [
  { code: 'Normal', label: 'Standard Transfer' },
  { code: 'ARO', label: 'Auto Roll Over (Principal)' },
  { code: 'AROPlusInterest', label: 'ARO (Principal + Interest)' },
]))

const fmtCurrency = (v: number) => Number(v || 0).toLocaleString('id-ID', { maximumFractionDigits: 2 })

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Bank', key: 'code', width: '230px' },
  { title: 'Clearing / BI / S-INVEST', key: 'codes', width: '205px' },
  { title: 'Fees (LLG / RTGS)', key: 'fees', width: '175px' },
  { title: 'Interest Policy', key: 'interest', width: '190px' },
  { title: 'Branches', key: 'branchCount', align: 'center' as const, width: '90px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiBankCounterpartyLookups>>('/mi/bank/lookups')
    lookups.value = data.data
  } catch {
    // fallback defaults
  }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterSyariah.value === 'SYARIAH') params.isSyariah = true
    if (filterSyariah.value === 'CONV') params.isSyariah = false
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiBank>>>('/mi/bank/banks', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load banks', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  form.value = {
    code: '', name: '', biCode: '', clearingCode: '', rtgsCode: '', sinvestCode: '',
    ptpCodeIDR: '', ptpCodeUSD: '', nkpdCode: '', countryCode: 'ID', issuerId: null, isSyariah: false,
    feeLLG: 2900, feeRTGS: 30000, minForRTGS: 100000000, stampDuty: 10000,
    journalRoundingMode: 'Normal', journalDecimalPlaces: 2,
    interestDaysType: 'Actual365', interestPaymentType: 'Maturity', paymentInterestSpecificDay: null,
    paymentModeOnMaturity: 'Normal',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiBank) => {
  editingItem.value = item
  form.value = {
    code: item.code, name: item.name,
    biCode: item.biCode ?? '', clearingCode: item.clearingCode ?? '', rtgsCode: item.rtgsCode ?? '',
    sinvestCode: item.sinvestCode ?? '', ptpCodeIDR: item.ptpCodeIDR ?? '', ptpCodeUSD: item.ptpCodeUSD ?? '',
    nkpdCode: item.nkpdCode ?? '', countryCode: item.countryCode, issuerId: item.issuerId ?? null,
    isSyariah: item.isSyariah, feeLLG: item.feeLLG, feeRTGS: item.feeRTGS,
    minForRTGS: item.minForRTGS, stampDuty: item.stampDuty,
    journalRoundingMode: item.journalRoundingMode, journalDecimalPlaces: item.journalDecimalPlaces,
    interestDaysType: item.interestDaysType, interestPaymentType: item.interestPaymentType,
    paymentInterestSpecificDay: item.paymentInterestSpecificDay ?? null,
    paymentModeOnMaturity: item.paymentModeOnMaturity,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      feeLLG: Number(form.value.feeLLG),
      feeRTGS: Number(form.value.feeRTGS),
      minForRTGS: Number(form.value.minForRTGS),
      stampDuty: Number(form.value.stampDuty),
      journalDecimalPlaces: Number(form.value.journalDecimalPlaces),
      paymentInterestSpecificDay: isFixedDate.value ? Number(form.value.paymentInterestSpecificDay) : null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/bank/banks/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/banks/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Bank updated & submitted!' : 'Draft bank updated.')
    } else {
      await api.post('/mi/bank/banks', payload)
      snackbar.notify(submitImmediately ? 'Bank created & submitted!' : 'Bank saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiBank) => {
  if (!confirm(`Delete draft bank ${item.code}?`)) return
  try {
    await api.delete(`/mi/bank/banks/${item.id}`)
    snackbar.notify('Draft bank deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiBank, action: WorkflowPromptAction) => {
  promptIsBulk.value = false
  promptTarget.value = item
  promptAction.value = action
  promptOpen.value = true
}

const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true
  promptTarget.value = null
  promptAction.value = action
  promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/banks/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/banks/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Bank ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterSyariah, search], () => {
  page.value = 1
  fetchList()
})

onMounted(async () => {
  await Promise.all([fetchLookups(), fetchList()])
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Bank"
      subtitle="Master Bank profiles (BI/Clearing/RTGS/S-INVEST/PTP codes, LLG & RTGS transfer fees, interest & rounding conventions)"
      icon="mdi-bank"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.BankCounterparty.Create')"
      :can-submit="auth.hasPermission('MI.BankCounterparty.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.BankCounterparty.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #filters>
        <v-btn-toggle v-model="filterSyariah" density="compact" variant="outlined" color="primary" mandatory>
          <v-btn value="ALL" size="small">All</v-btn>
          <v-btn value="CONV" size="small">Conventional</v-btn>
          <v-btn value="SYARIAH" size="small">Syariah</v-btn>
        </v-btn-toggle>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds"
        v-model:page="page"
        v-model:items-per-page="pageSize"
        :headers="headers"
        :items="items"
        :items-length="totalCount"
        :loading="loading"
        item-value="id"
        show-select
        hover
        @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }">
          <span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span>
        </template>
        <template #item.code="{ item }">
          <div>
            <div class="d-flex align-center ga-1">
              <span class="mi-mono font-weight-bold">{{ item.code }}</span>
              <v-chip v-if="item.isSyariah" size="x-small" color="success" variant="tonal">Syariah</v-chip>
            </div>
            <div class="text-caption text-medium-emphasis">{{ item.name }}</div>
          </div>
        </template>
        <template #item.codes="{ item }">
          <div class="mi-mono text-caption">
            BI: <strong>{{ item.biCode || '-' }}</strong> • RTGS: <strong>{{ item.rtgsCode || '-' }}</strong>
            <div class="text-medium-emphasis">S-INV: {{ item.sinvestCode || '-' }} • Issuer: {{ item.issuerCode || '-' }}</div>
          </div>
        </template>
        <template #item.fees="{ item }">
          <div class="mi-mono text-caption">
            LLG: <strong>{{ fmtCurrency(item.feeLLG) }}</strong>
            <div class="text-medium-emphasis">RTGS: {{ fmtCurrency(item.feeRTGS) }}</div>
          </div>
        </template>
        <template #item.interest="{ item }">
          <div class="text-caption">
            <span class="mi-mono font-weight-semibold">{{ item.interestDaysType }}</span>
            <div class="text-medium-emphasis">
              {{ item.interestPaymentType }}<span v-if="item.paymentInterestSpecificDay"> (Day {{ item.paymentInterestSpecificDay }})</span> • {{ item.paymentModeOnMaturity }}
            </div>
          </div>
        </template>
        <template #item.branchCount="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal" class="mi-mono">{{ item.branchCount }}</v-chip>
        </template>
        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item"
            permission-prefix="MI.BankCounterparty"
            @edit="openEdit(item)"
            @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Bank — ${editingItem.code}` : 'New Bank'"
      subtitle="Master bank clearing codes, transfer fee policy, journal rounding, and time-deposit interest conventions"
      icon="mdi-bank"
      max-width="860"
      :document-number="editingItem?.documentNumber"
      :status="editingItem?.approvalStatus"
      :current-step="editingItem?.currentStepOrder"
      :total-steps="editingItem?.totalSteps"
      :created-by="editingItem?.createdBy"
      :created-at="editingItem?.createdAt"
      :updated-by="editingItem?.updatedBy"
      :updated-at="editingItem?.updatedAt"
      :loading="saving"
      :read-only="isReadOnly"
    >
      <div class="text-overline text-primary font-weight-bold mb-2">1. Identity & Regulatory / Clearing Codes</div>
      <v-row dense>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.code" label="Bank Code *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.name" label="Bank Name *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-switch v-model="form.isSyariah" label="Syariah Bank" color="success" density="compact" hide-details :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.biCode" label="BI Code" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.clearingCode" label="Clearing Code" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.rtgsCode" label="RTGS / SWIFT Code" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.sinvestCode" label="S-INVEST Code" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.ptpCodeIDR" label="PTP Code (IDR)" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.ptpCodeUSD" label="PTP Code (USD)" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.nkpdCode" label="NKPD Code" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.countryCode" label="Country ISO" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-autocomplete
            v-model="form.issuerId"
            :items="lookups?.issuers ?? []"
            :item-title="(x: MiLookupOption) => `${x.code} — ${x.name}`"
            item-value="id"
            label="Linked Issuer (Optional)"
            clearable
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
      </v-row>

      <v-divider class="my-3" />
      <div class="text-overline text-primary font-weight-bold mb-2">2. Transfer Fees & Stamp Duty</div>
      <v-row dense>
        <v-col cols="12" sm="3">
          <v-text-field v-model.number="form.feeLLG" type="number" min="0" label="LLG / SKN Fee" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model.number="form.feeRTGS" type="number" min="0" label="RTGS Fee" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model.number="form.minForRTGS" type="number" min="0" label="Min Amount for RTGS" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model.number="form.stampDuty" type="number" min="0" label="Stamp Duty (Materai)" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <v-divider class="my-3" />
      <div class="text-overline text-primary font-weight-bold mb-2">3. Journal Rounding & Interest Payment Conventions</div>
      <v-row dense>
        <v-col cols="12" sm="4">
          <v-select
            v-model="form.journalRoundingMode"
            :items="roundingOptions"
            item-title="label"
            item-value="code"
            label="Journal Rounding Mode"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="2">
          <v-text-field v-model.number="form.journalDecimalPlaces" type="number" min="0" max="8" label="Decimals" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-select
            v-model="form.interestDaysType"
            :items="interestDaysOptions"
            item-title="label"
            item-value="code"
            label="Interest Day Count Basis"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" :sm="isFixedDate ? 4 : 6">
          <v-select
            v-model="form.interestPaymentType"
            :items="interestPaymentOptions"
            item-title="label"
            item-value="code"
            label="Interest Payment Type"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col v-if="isFixedDate" cols="12" sm="3">
          <v-text-field
            v-model.number="form.paymentInterestSpecificDay"
            type="number"
            min="1"
            max="31"
            label="Specific Day (1–31) *"
            :error-messages="specificDayError"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" :sm="isFixedDate ? 5 : 6">
          <v-select
            v-model="form.paymentModeOnMaturity"
            :items="maturityModeOptions"
            item-title="label"
            item-value="code"
            label="Payment Mode on Maturity"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
      </v-row>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">
          Save Draft
        </v-btn>
        <v-btn
          v-if="!isReadOnly && auth.hasPermission('MI.BankCounterparty.Submit')"
          variant="flat"
          color="primary"
          prepend-icon="mdi-send-check-outline"
          :loading="saving"
          :disabled="!formValid"
          @click="saveRecord(true)"
        >
          Save & Submit
        </v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected bank(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
