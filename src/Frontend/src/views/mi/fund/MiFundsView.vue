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
import type { MatureFundItem, MiFund, MiFundAgentLookups } from '@/types/miFundAgent'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiFund[]>([])
const lookups = ref<MiFundAgentLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterCategory = ref<string | null>(null)
const filterInternal = ref<string | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref<'general' | 'nav' | 'flags'>('general')
const editingItem = ref<MiFund | null>(null)

const copyDialogOpen = ref(false)
const copyTarget = ref<MiFund | null>(null)
const copyForm = ref({ newCode: '', newName: '', newSinvestCode: '', newFundTypeCode: '' })
const copying = ref(false)

const matureDialogOpen = ref(false)
const matureAsOfDate = ref(new Date().toISOString().slice(0, 10))
const matureItems = ref<MatureFundItem[]>([])
const matureLoading = ref(false)

const defaultForm = () => ({
  code: '',
  name: '',
  currencyId: lookups.value?.currencies?.find(c => c.code === 'IDR')?.id ?? '',
  fundTypeCode: 'CONV',
  fundCategoryCode: 'FIXED_INCOME',
  fundTypeInternalCode: 'RD',
  bankBranchId: null as string | null,
  counterpartId: null as string | null,
  effectiveDate: new Date().toISOString().slice(0, 10),
  issueDate: new Date().toISOString().slice(0, 10),
  maturityDate: null as string | null,
  closingDate: null as string | null,
  ojkEffectiveLetterDate: null as string | null,
  npwp: '',
  ojkLetter: '',
  maxUnits: 1000000000,
  initialNav: 1000,
  internalCode: '',
  accountingCode: '',
  bloombergCode: '',
  isin: '',
  fundSid: '',
  safekeepingAccountNo: '',
  nkpdName: '',
  sinvestCode: '',
  mFeeMethod: 'NET',
  sharingFeeCalculation: 'DAILY',
  defaultPaymentDate: 15,
  whtDueDate: '',
  closePriceMethodIbpa: 'MARKET',
  entryApproveTimeCutoff: '13:00',
  kpdNoContract: '',
  kpdDateFromContract: null as string | null,
  kpdDateToContract: null as string | null,
  kpdNoAdendum: '',
  kpdDateAdendum: null as string | null,
  navRoundingMode: 'ROUND',
  navDecimalPlaces: 4,
  unitRoundingMode: 'ROUND',
  unitDecimalPlaces: 4,
  subscriptionFeePercent: 0,
  redemptionFeePercent: 0,
  switchingFeePercent: 0,
  remainingBalanceUnit: 0,
  maxRedemptPerDay: 0,
  maxSwitchingPerDay: 0,
  minSubs: 100000,
  subsequentAmount: 100000,
  minBalRedsAmt: 0,
  minBalSwitchAmt: 0,
  minBalSwitchToAmt: 0,
  bitNeedRecon: true,
  bitSinvestFee: true,
  bitInternalClosePrice: false,
  bitInvestmentHighRisk: false,
  bitNonWht: false,
  bitSyariahFund: false,
  bitDormantFund: false,
  bitAllowSwitching: true,
  bitExposureSwitchOut: false,
  bitPartialRedemption: true,
  remarks: '',
})
const form = ref(defaultForm())

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiFund | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const isKpd = computed(() => form.value.fundTypeInternalCode.toUpperCase() === 'KPD')
const formValid = computed(() => {
  if (!form.value.code.trim() || !form.value.name.trim() || !form.value.currencyId) return false
  if (isKpd.value && !form.value.kpdNoContract.trim()) return false
  return true
})

const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Code & Name', key: 'code', width: '240px' },
  { title: 'Category / Type', key: 'fundCategoryCode', width: '175px' },
  { title: 'Custodian / Ccy', key: 'custodian', width: '165px' },
  { title: 'S-INVEST / ISIN', key: 'regulatory', width: '165px' },
  { title: 'Flags', key: 'flags', width: '130px', sortable: false },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '205px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiFundAgentLookups>>('/mi/fund/lookups')
    lookups.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterCategory.value) params.categoryCode = filterCategory.value
    if (filterInternal.value) params.internalTypeCode = filterInternal.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiFund>>>('/mi/fund/funds', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load funds', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  modalTab.value = 'general'
  form.value = defaultForm()
  dialogOpen.value = true
}

const openEdit = (item: MiFund) => {
  editingItem.value = item
  modalTab.value = 'general'
  form.value = {
    code: item.code, name: item.name, currencyId: item.currencyId,
    fundTypeCode: item.fundTypeCode, fundCategoryCode: item.fundCategoryCode, fundTypeInternalCode: item.fundTypeInternalCode,
    bankBranchId: item.bankBranchId ?? null, counterpartId: item.counterpartId ?? null,
    effectiveDate: item.effectiveDate, issueDate: item.issueDate,
    maturityDate: item.maturityDate ?? null, closingDate: item.closingDate ?? null, ojkEffectiveLetterDate: item.ojkEffectiveLetterDate ?? null,
    npwp: item.npwp ?? '', ojkLetter: item.ojkLetter ?? '', maxUnits: item.maxUnits, initialNav: item.initialNav,
    internalCode: item.internalCode ?? '', accountingCode: item.accountingCode ?? '', bloombergCode: item.bloombergCode ?? '',
    isin: item.isin ?? '', fundSid: item.fundSid ?? '', safekeepingAccountNo: item.safekeepingAccountNo ?? '',
    nkpdName: item.nkpdName ?? '', sinvestCode: item.sinvestCode ?? '',
    mFeeMethod: item.mFeeMethod, sharingFeeCalculation: item.sharingFeeCalculation, defaultPaymentDate: item.defaultPaymentDate,
    whtDueDate: item.whtDueDate ?? '', closePriceMethodIbpa: item.closePriceMethodIbpa ?? 'MARKET', entryApproveTimeCutoff: item.entryApproveTimeCutoff ?? '13:00',
    kpdNoContract: item.kpdNoContract ?? '', kpdDateFromContract: item.kpdDateFromContract ?? null,
    kpdDateToContract: item.kpdDateToContract ?? null, kpdNoAdendum: item.kpdNoAdendum ?? '', kpdDateAdendum: item.kpdDateAdendum ?? null,
    navRoundingMode: item.navRoundingMode, navDecimalPlaces: item.navDecimalPlaces,
    unitRoundingMode: item.unitRoundingMode, unitDecimalPlaces: item.unitDecimalPlaces,
    subscriptionFeePercent: item.subscriptionFeePercent, redemptionFeePercent: item.redemptionFeePercent, switchingFeePercent: item.switchingFeePercent,
    remainingBalanceUnit: item.remainingBalanceUnit, maxRedemptPerDay: item.maxRedemptPerDay, maxSwitchingPerDay: item.maxSwitchingPerDay,
    minSubs: item.minSubs, subsequentAmount: item.subsequentAmount, minBalRedsAmt: item.minBalRedsAmt,
    minBalSwitchAmt: item.minBalSwitchAmt, minBalSwitchToAmt: item.minBalSwitchToAmt,
    bitNeedRecon: item.bitNeedRecon, bitSinvestFee: item.bitSinvestFee, bitInternalClosePrice: item.bitInternalClosePrice,
    bitInvestmentHighRisk: item.bitInvestmentHighRisk, bitNonWht: item.bitNonWht, bitSyariahFund: item.bitSyariahFund,
    bitDormantFund: item.bitDormantFund, bitAllowSwitching: item.bitAllowSwitching, bitExposureSwitchOut: item.bitExposureSwitchOut,
    bitPartialRedemption: item.bitPartialRedemption, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      maturityDate: form.value.maturityDate || null,
      closingDate: form.value.closingDate || null,
      ojkEffectiveLetterDate: form.value.ojkEffectiveLetterDate || null,
      kpdDateFromContract: form.value.kpdDateFromContract || null,
      kpdDateToContract: form.value.kpdDateToContract || null,
      kpdDateAdendum: form.value.kpdDateAdendum || null,
      remarks: form.value.remarks || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/fund/funds/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/fund/funds/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Fund updated & submitted!' : 'Draft fund updated.')
    } else {
      await api.post('/mi/fund/funds', payload)
      snackbar.notify(submitImmediately ? 'Fund created & submitted!' : 'Fund saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const openCopyDialog = (item: MiFund) => {
  copyTarget.value = item
  copyForm.value = { newCode: `${item.code}-COPY`, newName: `${item.name} (Copy)`, newSinvestCode: '', newFundTypeCode: item.fundTypeCode }
  copyDialogOpen.value = true
}

const executeCopy = async () => {
  if (!copyTarget.value || !copyForm.value.newCode.trim() || !copyForm.value.newName.trim()) return
  copying.value = true
  try {
    await api.post(`/mi/fund/funds/${copyTarget.value.id}/copy`, {
      newCode: copyForm.value.newCode.trim(),
      newName: copyForm.value.newName.trim(),
      newSinvestCode: copyForm.value.newSinvestCode.trim() || null,
      newFundTypeCode: copyForm.value.newFundTypeCode || null,
    })
    snackbar.notify(`Fund copied to '${copyForm.value.newCode.toUpperCase()}' as Draft.`)
    copyDialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Copy failed', 'error')
  } finally {
    copying.value = false
  }
}

const openMatureCheck = async () => {
  matureDialogOpen.value = true
  await runMatureCheck()
}

const runMatureCheck = async () => {
  matureLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<MatureFundItem[]>>('/mi/fund/funds/mature', { params: { asOfDate: matureAsOfDate.value } })
    matureItems.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to check mature funds', 'error')
  } finally {
    matureLoading.value = false
  }
}

const deleteDraft = async (item: MiFund) => {
  if (!confirm(`Delete draft Fund ${item.code}?`)) return
  try {
    await api.delete(`/mi/fund/funds/${item.id}`)
    snackbar.notify('Draft fund deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiFund, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/fund/funds/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/fund/funds/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Fund ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterCategory, filterInternal, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Fund Master"
      subtitle="Mutual Funds, KPD, ETF, Syariah portfolios — OJK/S-INVEST registration, NAV rounding, transaction limits & conditional KPD contracts"
      icon="mdi-briefcase-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.FundAgent.Create')"
      :can-submit="auth.hasPermission('MI.FundAgent.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.FundAgent.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #extra-actions>
        <v-btn variant="tonal" color="warning" prepend-icon="mdi-calendar-alert-outline" size="small" @click="openMatureCheck">
          Mature Funds
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card mb-3 pa-3">
      <v-row dense align="center">
        <v-col cols="12" sm="4">
          <v-select
            v-model="filterCategory"
            :items="mv('FundCategory')"
            item-title="label"
            item-value="code"
            label="Filter Category"
            clearable
            variant="outlined"
            density="compact"
            hide-details
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-select
            v-model="filterInternal"
            :items="mv('FundTypeInternal')"
            item-title="label"
            item-value="code"
            label="Filter Internal Type (RD / KPD)"
            clearable
            variant="outlined"
            density="compact"
            hide-details
          />
        </v-col>
      </v-row>
    </v-card>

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
            <span class="mi-mono font-weight-bold text-primary">{{ item.code }}</span>
            <div class="text-caption text-truncate" style="max-width: 220px">{{ item.name }}</div>
          </div>
        </template>
        <template #item.fundCategoryCode="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip size="x-small" color="info" variant="tonal">{{ item.fundCategoryCode }}</v-chip>
            <v-chip size="x-small" :color="item.fundTypeInternalCode === 'KPD' ? 'warning' : 'secondary'" variant="outlined">
              {{ item.fundTypeInternalCode }}
            </v-chip>
          </div>
        </template>
        <template #item.custodian="{ item }">
          <div>
            <v-chip size="x-small" variant="outlined" class="mi-mono mr-1">{{ item.currencyCode }}</v-chip>
            <span class="text-caption">{{ item.bankBranchCode || '—' }}</span>
          </div>
        </template>
        <template #item.regulatory="{ item }">
          <div class="mi-mono text-caption">
            <div>{{ item.sinvestCode || '—' }}</div>
            <div class="text-medium-emphasis">{{ item.isin || '' }}</div>
          </div>
        </template>
        <template #item.flags="{ item }">
          <div class="d-flex ga-1 flex-wrap">
            <v-chip v-if="item.bitSyariahFund" size="x-small" color="success" variant="tonal">Syariah</v-chip>
            <v-chip v-if="item.bitDormantFund" size="x-small" color="error" variant="tonal">Dormant</v-chip>
            <v-chip size="x-small" variant="outlined">{{ item.cashRefCount }} Cash</v-chip>
          </div>
        </template>
        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>
        <template #item.actions="{ item }">
          <div class="d-flex justify-end align-center ga-1">
            <v-tooltip text="Copy Fund as new Draft">
              <template #activator="{ props }">
                <v-btn
                  v-if="auth.hasPermission('MI.FundAgent.Create')"
                  v-bind="props"
                  icon="mdi-content-copy"
                  size="x-small"
                  variant="text"
                  color="info"
                  @click="openCopyDialog(item)"
                />
              </template>
            </v-tooltip>
            <MiRowActions
              :item="item"
              permission-prefix="MI.FundAgent"
              @edit="openEdit(item)"
              @delete="deleteDraft(item)"
              @workflow="openWorkflowPrompt(item, $event)"
              @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
            />
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Fund — ${editingItem.code}` : 'New Fund Master'"
      subtitle="Configure general attributes, Custodian, OJK/S-INVEST codes, NAV rounding, limits, and conditional KPD contract"
      icon="mdi-briefcase-outline"
      max-width="980"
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
      <v-tabs v-model="modalTab" color="primary" density="compact" class="mb-4">
        <v-tab value="general" prepend-icon="mdi-information-outline">General & Regulatory</v-tab>
        <v-tab value="nav" prepend-icon="mdi-calculator-variant-outline">NAV, Fees & Limits</v-tab>
        <v-tab value="flags" prepend-icon="mdi-toggle-switch-outline">Operational Flags</v-tab>
      </v-tabs>

      <v-window v-model="modalTab">
        <v-window-item value="general">
          <v-row dense>
            <v-col cols="12" sm="4"><v-text-field v-model="form.code" label="Fund Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="8"><v-text-field v-model="form.name" label="Fund Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3">
              <v-select v-model="form.currencyId" :items="lookups?.currencies ?? []" item-title="code" item-value="id" label="Currency *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-select v-model="form.fundCategoryCode" :items="mv('FundCategory')" item-title="label" item-value="code" label="Fund Category *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-select v-model="form.fundTypeCode" :items="mv('FundType')" item-title="label" item-value="code" label="Fund Type *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-select v-model="form.fundTypeInternalCode" :items="mv('FundTypeInternal')" item-title="label" item-value="code" label="Internal Type *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-autocomplete v-model="form.bankBranchId" :items="lookups?.custodianBranches ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Custodian Bank Branch" clearable variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-autocomplete v-model="form.counterpartId" :items="lookups?.counterparts ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Default Counterpart" clearable variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.issueDate" type="date" label="Issue Date *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.maturityDate" type="date" label="Maturity Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.ojkEffectiveLetterDate" type="date" label="OJK Letter Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.sinvestCode" label="S-INVEST Code" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.isin" label="ISIN" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.fundSid" label="Fund SID" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.npwp" label="NPWP" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.ojkLetter" label="OJK Effective Letter" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.safekeepingAccountNo" label="Safekeeping Account No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.bloombergCode" label="Bloomberg Ticker" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          </v-row>

          <v-alert v-if="isKpd" type="warning" variant="tonal" density="compact" class="mt-3 mb-2">
            <strong>KPD Discretionary Contract Required</strong> — Contract Number is mandatory when Internal Type is KPD.
          </v-alert>
          <v-row v-if="isKpd" dense class="mt-1">
            <v-col cols="12" sm="4"><v-text-field v-model="form.kpdNoContract" label="KPD Contract No *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.kpdDateFromContract" type="date" label="Contract From" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.kpdDateToContract" type="date" label="Contract To" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="form.kpdNoAdendum" label="Addendum No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="form.kpdDateAdendum" type="date" label="Addendum Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          </v-row>
        </v-window-item>

        <v-window-item value="nav">
          <v-row dense>
            <v-col cols="12" sm="3"><v-text-field v-model.number="form.initialNav" type="number" label="Initial NAV" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model.number="form.maxUnits" type="number" label="Max Units" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-select v-model="form.mFeeMethod" :items="mv('MFeeMethod')" item-title="label" item-value="code" label="M-Fee Method" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-select v-model="form.sharingFeeCalculation" :items="mv('SharingFeeCalculation')" item-title="label" item-value="code" label="Sharing Fee Calc" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-select v-model="form.navRoundingMode" :items="mv('RoundingMode')" item-title="label" item-value="code" label="NAV Rounding" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model.number="form.navDecimalPlaces" type="number" min="0" max="8" label="NAV Decimals" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-select v-model="form.unitRoundingMode" :items="mv('RoundingMode')" item-title="label" item-value="code" label="Unit Rounding" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="3"><v-text-field v-model.number="form.unitDecimalPlaces" type="number" min="0" max="8" label="Unit Decimals" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.subscriptionFeePercent" type="number" step="0.01" label="Max Subs Fee (%)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.redemptionFeePercent" type="number" step="0.01" label="Max Redemp Fee (%)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.switchingFeePercent" type="number" step="0.01" label="Max Switch Fee (%)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.minSubs" type="number" label="Min Initial Subs" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.subsequentAmount" type="number" label="Min Top-Up" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.minBalRedsAmt" type="number" label="Min Balance After Redemp" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="form.defaultPaymentDate" type="number" min="1" max="31" label="Default Payment Day" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-select v-model="form.closePriceMethodIbpa" :items="mv('ClosePriceMethodIBPA')" item-title="label" item-value="code" label="IBPA Price Method" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.entryApproveTimeCutoff" label="Cut-Off Time (HH:mm)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          </v-row>
        </v-window-item>

        <v-window-item value="flags">
          <v-row dense>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitNeedRecon" label="Need Custodian Recon" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitSinvestFee" label="S-INVEST Fee Active" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitSyariahFund" label="Syariah Fund" color="success" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitAllowSwitching" label="Allow Switching" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitPartialRedemption" label="Partial Redemption" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitInternalClosePrice" label="Use Internal Close Price" color="info" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitInvestmentHighRisk" label="High Risk Portfolio" color="warning" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitNonWht" label="Non-WHT Exempt" color="secondary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" sm="4"><v-switch v-model="form.bitDormantFund" label="Dormant Fund" color="error" density="compact" hide-details :disabled="isReadOnly" /></v-col>
            <v-col cols="12" class="mt-3"><v-textarea v-model="form.remarks" label="Remarks" rows="2" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
          </v-row>
        </v-window-item>
      </v-window>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.FundAgent.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">
          Save & Submit
        </v-btn>
      </template>
    </MiModalShell>

    <!-- Copy Fund Dialog -->
    <v-dialog v-model="copyDialogOpen" max-width="500">
      <v-card class="materio-card pa-4">
        <div class="text-h6 mb-1">Copy Fund — {{ copyTarget?.code }}</div>
        <div class="text-caption text-medium-emphasis mb-4">Duplicates configuration, rounding, limits & flags into a new Draft Fund.</div>
        <v-text-field v-model="copyForm.newCode" label="New Fund Code *" variant="outlined" density="compact" class="mb-2" />
        <v-text-field v-model="copyForm.newName" label="New Fund Name *" variant="outlined" density="compact" class="mb-2" />
        <v-text-field v-model="copyForm.newSinvestCode" label="New S-INVEST Code (Optional)" variant="outlined" density="compact" class="mb-3" />
        <div class="d-flex justify-end ga-2">
          <v-btn variant="tonal" color="secondary" @click="copyDialogOpen = false">Cancel</v-btn>
          <v-btn color="primary" :loading="copying" @click="executeCopy">Create Copy</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Mature Fund Check Dialog -->
    <v-dialog v-model="matureDialogOpen" max-width="720">
      <v-card class="materio-card pa-4">
        <div class="d-flex justify-space-between align-center mb-3">
          <div>
            <div class="text-h6">Mature Fund Check</div>
            <div class="text-caption text-medium-emphasis">Approved funds maturing on or before the selected date</div>
          </div>
          <div class="d-flex align-center ga-2">
            <v-text-field v-model="matureAsOfDate" type="date" density="compact" variant="outlined" hide-details style="width: 170px" />
            <v-btn color="primary" size="small" :loading="matureLoading" @click="runMatureCheck">Check</v-btn>
          </div>
        </div>
        <v-table density="compact">
          <thead>
            <tr>
              <th>Code</th><th>Fund Name</th><th>Category</th><th>Maturity Date</th><th class="text-end">Days Diff</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="!matureItems.length"><td colspan="5" class="text-center text-medium-emphasis py-4">No funds mature on or before {{ matureAsOfDate }}.</td></tr>
            <tr v-for="m in matureItems" :key="m.id">
              <td class="mi-mono font-weight-bold">{{ m.code }}</td>
              <td>{{ m.name }}</td>
              <td><v-chip size="x-small" variant="tonal">{{ m.fundCategoryCode }}</v-chip></td>
              <td class="mi-mono">{{ m.maturityDate }}</td>
              <td class="text-end mi-mono">{{ m.daysOverdueOrRemaining }}d</td>
            </tr>
          </tbody>
        </v-table>
        <div class="d-flex justify-end mt-3"><v-btn variant="tonal" @click="matureDialogOpen = false">Close</v-btn></div>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected fund(s)` : `${promptTarget?.code} — ${promptTarget?.name}`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
