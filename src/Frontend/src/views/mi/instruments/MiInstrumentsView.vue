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
import type { CouponScheduleRow, MiInstrument, MiInstrumentMarketLookups } from '@/types/miInstrumentMarket'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiInstrument[]>([])
const lookups = ref<MiInstrumentMarketLookups | null>(null)
const approvedFunds = ref<{ id: string; code: string; name: string }[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterGroupType = ref<number | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref<'general' | 'fees' | 'coupons'>('general')
const editingItem = ref<MiInstrument | null>(null)
const couponRows = ref<CouponScheduleRow[]>([])
const loadingCoupons = ref(false)

const copyDialogOpen = ref(false)
const copySource = ref<MiInstrument | null>(null)
const copyForm = ref({ newCode: '', newName: '', newShortName: '' })

const newFee = ref({ effectiveDate: new Date().toISOString().slice(0, 10), fundId: null as string | null, fundLabel: 'All Funds', feeType: 'ManagementFee', feePercent: 1.5, remarks: '' })

const defaultForm = () => ({
  code: '', name: '', shortName: '', instrumentTypeId: '', isin: '', marketId: null as string | null, currencyId: '',
  bloombergCode: '', bloombergISIN: '', bloombergSecId: '', bloombergUniqueId: '', isAffiliated: false, companyTypeCode: '',
  issuerId: null as string | null, holdingId: null as string | null, subSectorId: null as string | null,
  issueDate: '' as string, countryCode: 'ID', sedol: '', lotInShare: 100,
  maturityDate: '' as string, firstCouponDate: '' as string, interestDaysType: 'Actual365', interestType: 'Fixed',
  interestPaymentType: 'SemiAnnual', interestPercent: 0, taxExpensePercent: 0, bondRating: '', sukukType: '', isBondDefault: false,
  bankId: null as string | null, bankBranchId: null as string | null, depositCategory: '1M', depositoType: 'OnCall',
  reksadanaType: 'EquityFund', regulatorHaircut: 0, bankAccountNo: '', defaultPaymentDate: null as number | null,
  counterpartId: null as string | null, remarks: '',
})
const form = ref(defaultForm())

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiInstrument | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const selectedType = computed(() => lookups.value?.instrumentTypes.find(t => t.id === form.value.instrumentTypeId) ?? null)
const selectedCurrency = computed(() => lookups.value?.currencies.find(c => c.id === form.value.currencyId) ?? null)
const activeGroupType = computed(() => selectedType.value?.groupType ?? editingItem.value?.groupType ?? 1)
const isOffshoreEquity = computed(() => activeGroupType.value === 1 && !!selectedCurrency.value && selectedCurrency.value.code.toUpperCase() !== 'IDR')
const isZeroCouponBond = computed(() => activeGroupType.value === 2 && (selectedType.value?.bondType ?? '').toLowerCase() === 'zerocoupon')
const filteredBranches = computed(() => {
  if (!lookups.value) return []
  if (!form.value.bankId) return lookups.value.bankBranches
  return lookups.value.bankBranches.filter(b => b.extra?.toLowerCase() === form.value.bankId?.toLowerCase())
})

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim() && !!form.value.instrumentTypeId && !!form.value.currencyId)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Code / Ticker', key: 'code', width: '130px' },
  { title: 'Instrument Name', key: 'name' },
  { title: 'Type / Class', key: 'instrumentTypeCode', width: '140px' },
  { title: 'CCY', key: 'currencyCode', width: '75px' },
  { title: 'Key Metrics', key: 'metrics', sortable: false, width: '180px' },
  { title: 'Status', key: 'approvalStatus', width: '140px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '205px' },
]

const groupChipColor = (g: number) => ({ 1: 'primary', 2: 'info', 3: 'success', 4: 'warning' }[g] || 'secondary')
const groupLabel = (g: number) => ({ 1: 'Equity', 2: 'Bond', 3: 'TD', 4: 'Mutual Fund' }[g] || 'Other')

const loadLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiInstrumentMarketLookups>>('/mi/instruments/lookups')
    lookups.value = data.data
  } catch { /* silent */ }
  try {
    const { data } = await api.get<ApiResponse<{ id: string; code: string; name: string }[]>>('/mi/fund/lookups/approved-funds')
    approvedFunds.value = data.data
  } catch { /* silent */ }
}

const onFeeFundSelected = (id: string | null) => {
  newFee.value.fundId = id
  const found = approvedFunds.value.find(f => f.id === id)
  newFee.value.fundLabel = found ? `${found.code} — ${found.name}` : 'All Funds'
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterGroupType.value) params.groupType = filterGroupType.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiInstrument>>>('/mi/instruments/list', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load instruments', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  modalTab.value = 'general'
  couponRows.value = []
  form.value = defaultForm()
  if (lookups.value?.instrumentTypes.length) form.value.instrumentTypeId = lookups.value.instrumentTypes[0].id
  if (lookups.value?.currencies.length) form.value.currencyId = lookups.value.currencies[0].id
  dialogOpen.value = true
}

const openEdit = async (item: MiInstrument) => {
  editingItem.value = item
  modalTab.value = 'general'
  couponRows.value = []
  form.value = {
    code: item.code, name: item.name, shortName: item.shortName ?? '',
    instrumentTypeId: item.instrumentTypeId, isin: item.isin ?? '', marketId: item.marketId ?? null, currencyId: item.currencyId,
    bloombergCode: item.bloombergCode ?? '', bloombergISIN: item.bloombergISIN ?? '',
    bloombergSecId: item.bloombergSecId ?? '', bloombergUniqueId: item.bloombergUniqueId ?? '',
    isAffiliated: item.isAffiliated, companyTypeCode: item.companyTypeCode ?? '',
    issuerId: item.issuerId ?? null, holdingId: item.holdingId ?? null, subSectorId: item.subSectorId ?? null,
    issueDate: item.issueDate ?? '', countryCode: item.countryCode ?? 'ID', sedol: item.sedol ?? '', lotInShare: item.lotInShare,
    maturityDate: item.maturityDate ?? '', firstCouponDate: item.firstCouponDate ?? '',
    interestDaysType: item.interestDaysType ?? 'Actual365', interestType: item.interestType ?? 'Fixed',
    interestPaymentType: item.interestPaymentType ?? 'SemiAnnual', interestPercent: item.interestPercent,
    taxExpensePercent: item.taxExpensePercent, bondRating: item.bondRating ?? '', sukukType: item.sukukType ?? '', isBondDefault: item.isBondDefault,
    bankId: item.bankId ?? null, bankBranchId: item.bankBranchId ?? null,
    depositCategory: item.depositCategory ?? '1M', depositoType: item.depositoType ?? 'OnCall',
    reksadanaType: item.reksadanaType ?? 'EquityFund', regulatorHaircut: item.regulatorHaircut,
    bankAccountNo: item.bankAccountNo ?? '', defaultPaymentDate: item.defaultPaymentDate ?? null,
    counterpartId: item.counterpartId ?? null, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const loadCouponSchedule = async () => {
  if (!editingItem.value || editingItem.value.groupType !== 2) return
  loadingCoupons.value = true
  try {
    const { data } = await api.get<ApiResponse<CouponScheduleRow[]>>(`/mi/instruments/list/${editingItem.value.id}/coupon-schedule`)
    couponRows.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Cannot generate coupon schedule', 'warning')
    couponRows.value = []
  } finally {
    loadingCoupons.value = false
  }
}

watch(modalTab, (t) => {
  if (t === 'coupons' && editingItem.value?.groupType === 2 && couponRows.value.length === 0) loadCouponSchedule()
})

watch(() => form.value.issuerId, (issId) => {
  if (!issId || !lookups.value) return
  const iss = lookups.value.issuers.find(x => x.id === issId)
  if (iss?.extra) form.value.holdingId = iss.extra
})

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      shortName: form.value.shortName || null,
      isin: form.value.isin || null,
      bloombergCode: form.value.bloombergCode || null,
      bloombergISIN: form.value.bloombergISIN || null,
      bloombergSecId: form.value.bloombergSecId || null,
      bloombergUniqueId: form.value.bloombergUniqueId || null,
      companyTypeCode: form.value.companyTypeCode || null,
      issueDate: form.value.issueDate || null,
      maturityDate: form.value.maturityDate || null,
      firstCouponDate: form.value.firstCouponDate || null,
      sedol: form.value.sedol || null,
      bondRating: form.value.bondRating || null,
      sukukType: form.value.sukukType || null,
      bankAccountNo: form.value.bankAccountNo || null,
      remarks: form.value.remarks || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/instruments/list/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/instruments/list/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Instrument updated & submitted!' : 'Draft instrument updated.')
    } else {
      await api.post('/mi/instruments/list', payload)
      snackbar.notify(submitImmediately ? 'Instrument created & submitted!' : 'Instrument saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const addFeeSetup = async () => {
  if (!editingItem.value) return
  try {
    const { data } = await api.post(`/mi/instruments/list/${editingItem.value.id}/fee-setups`, newFee.value)
    editingItem.value.feeSetups = [data.data, ...editingItem.value.feeSetups]
    snackbar.notify('Fee setup added.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add fee setup', 'error')
  }
}

const removeFeeSetup = async (feeId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/instruments/list/${editingItem.value.id}/fee-setups/${feeId}`)
    editingItem.value.feeSetups = editingItem.value.feeSetups.filter(x => x.id !== feeId)
    snackbar.notify('Fee setup removed.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openCopyDialog = (item: MiInstrument) => {
  copySource.value = item
  copyForm.value = { newCode: `${item.code}-COPY`, newName: `${item.name} (Copy)`, newShortName: item.shortName ?? '' }
  copyDialogOpen.value = true
}

const confirmCopy = async () => {
  if (!copySource.value) return
  saving.value = true
  try {
    await api.post(`/mi/instruments/list/${copySource.value.id}/copy`, copyForm.value)
    snackbar.notify(`Copied ${copySource.value.code} -> ${copyForm.value.newCode} (Draft).`)
    copyDialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Copy failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiInstrument) => {
  if (!confirm(`Delete draft instrument ${item.code}?`)) return
  try {
    await api.delete(`/mi/instruments/list/${item.id}`)
    snackbar.notify('Draft instrument deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiInstrument, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}

const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/instruments/list/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      await api.post(`/mi/instruments/list/${promptTarget.value.id}/${promptAction.value.toLowerCase()}`, { remarks: remarks || null })
      snackbar.notify(`Instrument ${promptAction.value.toLowerCase()} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterGroupType, search], () => { page.value = 1; fetchList() })
onMounted(() => { loadLookups(); fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Instrument (Security Master)"
      subtitle="Multi-asset securities: Equity, Bond (with Coupon Scheduler), Time Deposit, and Mutual Fund"
      icon="mdi-chart-box-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.InstrumentMarket.Create')"
      :can-submit="auth.hasPermission('MI.InstrumentMarket.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.InstrumentMarket.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    >
      <template #filters>
        <v-chip-group v-model="filterGroupType" class="mt-2">
          <v-chip :value="null" size="small" variant="tonal" filter>All Assets</v-chip>
          <v-chip :value="1" size="small" color="primary" variant="tonal" filter>Equity</v-chip>
          <v-chip :value="2" size="small" color="info" variant="tonal" filter>Bond</v-chip>
          <v-chip :value="3" size="small" color="success" variant="tonal" filter>Time Deposit</v-chip>
          <v-chip :value="4" size="small" color="warning" variant="tonal" filter>Mutual Fund</v-chip>
        </v-chip-group>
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
          <div class="mi-mono font-weight-bold">{{ item.code }}</div>
          <div v-if="item.isin" class="text-caption text-medium-emphasis mi-mono">{{ item.isin }}</div>
        </template>
        <template #item.name="{ item }">
          <div class="font-weight-medium">{{ item.name }}</div>
          <div class="text-caption text-medium-emphasis">
            <span v-if="item.issuerCode">Issuer: {{ item.issuerCode }}</span>
            <span v-if="item.bankCode">Bank: {{ item.bankCode }}</span>
            <span v-if="item.subSectorCode"> • {{ item.subSectorCode }}</span>
          </div>
        </template>
        <template #item.instrumentTypeCode="{ item }">
          <v-chip size="x-small" :color="groupChipColor(item.groupType)" variant="tonal" class="mi-mono">
            {{ item.instrumentTypeCode }} • {{ groupLabel(item.groupType) }}
          </v-chip>
        </template>
        <template #item.currencyCode="{ item }">
          <span class="mi-mono font-weight-semibold">{{ item.currencyCode }}</span>
        </template>
        <template #item.metrics="{ item }">
          <div class="text-caption mi-mono">
            <template v-if="item.groupType === 1">Lot: {{ item.lotInShare }} <span v-if="item.sedol">• SEDOL: {{ item.sedol }}</span></template>
            <template v-else-if="item.groupType === 2">{{ item.interestPercent }}% • Mat {{ item.maturityDate }}</template>
            <template v-else-if="item.groupType === 3">{{ item.interestPercent }}% • {{ item.depositCategory || 'TD' }}</template>
            <template v-else-if="item.groupType === 4">{{ item.reksadanaType }} • Fees: {{ item.feeSetupCount }}</template>
          </div>
        </template>
        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>
        <template #item.actions="{ item }">
          <div class="d-flex align-center justify-end gap-1">
            <v-tooltip text="Copy Instrument" location="top">
              <template #activator="{ props }">
                <v-btn v-if="auth.hasPermission('MI.InstrumentMarket.Create')" v-bind="props" icon="mdi-content-copy" size="x-small" variant="text" @click="openCopyDialog(item)" />
              </template>
            </v-tooltip>
            <MiRowActions
              :item="item"
              permission-prefix="MI.InstrumentMarket"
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
      :title="editingItem ? `Instrument — ${editingItem.code}` : 'New Security Instrument'"
      :subtitle="`Dynamic Asset Class Form (${groupLabel(activeGroupType)})`"
      icon="mdi-chart-box-outline"
      max-width="960"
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
      <v-tabs v-if="editingItem" v-model="modalTab" color="primary" class="mb-4 border-b">
        <v-tab value="general">Instrument Details</v-tab>
        <v-tab value="fees">Fee Setups ({{ editingItem.feeSetups.length }})</v-tab>
        <v-tab v-if="editingItem.groupType === 2" value="coupons">Coupon Schedule</v-tab>
      </v-tabs>

      <div v-if="modalTab === 'general'">
        <v-row dense>
          <v-col cols="12" sm="4">
            <v-autocomplete
              v-model="form.instrumentTypeId"
              :items="lookups?.instrumentTypes ?? []"
              item-value="id"
              :item-title="(x: any) => `${x.code} — ${x.name}`"
              label="Instrument Type *"
              variant="outlined"
              density="comfortable"
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.code" label="Instrument Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-autocomplete
              v-model="form.currencyId"
              :items="lookups?.currencies ?? []"
              item-value="id"
              :item-title="(x: any) => `${x.code} — ${x.name}`"
              label="Currency *"
              variant="outlined"
              density="comfortable"
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="8">
            <v-text-field v-model="form.name" label="Instrument Full Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.isin" label="ISIN" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-autocomplete
              v-model="form.marketId"
              :items="lookups?.markets ?? []"
              item-value="id"
              :item-title="(x: any) => `${x.code} — ${x.name}`"
              label="Market"
              clearable
              variant="outlined"
              density="comfortable"
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.bloombergCode" label="Bloomberg Ticker" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4" class="d-flex align-center">
            <v-switch v-model="form.isAffiliated" label="Affiliated Party" color="primary" hide-details :disabled="isReadOnly" />
          </v-col>

          <!-- EQUITY (GroupType = 1) -->
          <template v-if="activeGroupType === 1">
            <v-col cols="12"><div class="text-overline text-primary mt-2">Equity Attributes</div></v-col>
            <v-col cols="12" sm="4">
              <v-autocomplete v-model="form.issuerId" :items="lookups?.issuers ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Issuer" clearable variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-autocomplete v-model="form.subSectorId" :items="lookups?.subSectors ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Sub Sector" clearable variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="form.lotInShare" type="number" label="Lot Size (Default 100)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.issueDate" type="date" label="Listing / Issue Date" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.countryCode" label="Country Code" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col v-if="isOffshoreEquity" cols="12" sm="4">
              <v-text-field v-model="form.sedol" label="SEDOL (Required for Non-IDR) *" variant="outlined" density="comfortable" color="warning" :disabled="isReadOnly" />
            </v-col>
          </template>

          <!-- BOND (GroupType = 2) -->
          <template v-if="activeGroupType === 2">
            <v-col cols="12"><div class="text-overline text-info mt-2">Bond / Fixed Income Attributes</div></v-col>
            <v-col cols="12" sm="4">
              <v-autocomplete v-model="form.issuerId" :items="lookups?.issuers ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Issuer" clearable variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.issueDate" type="date" label="Issue Date" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.maturityDate" type="date" label="Maturity Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col v-if="!isZeroCouponBond" cols="12" sm="4">
              <v-text-field v-model="form.firstCouponDate" type="date" label="First Coupon Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.interestPaymentType" :items="['Monthly', 'Quarterly', 'SemiAnnual', 'Annual']" label="Coupon Frequency" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.interestDaysType" :items="['Actual365', 'Actual360', 'ActualActual', '30360']" label="Day Count Basis" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="form.interestPercent" type="number" step="0.0001" label="Coupon Rate (%)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="form.taxExpensePercent" type="number" step="0.01" label="Tax Expense (%)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.bondRating" label="Bond Rating (e.g. idAAA)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
          </template>

          <!-- TIME DEPOSIT (GroupType = 3) -->
          <template v-if="activeGroupType === 3">
            <v-col cols="12"><div class="text-overline text-success mt-2">Time Deposit Attributes</div></v-col>
            <v-col cols="12" sm="6">
              <v-autocomplete v-model="form.bankId" :items="lookups?.banks ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Bank *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-autocomplete v-model="form.bankBranchId" :items="filteredBranches" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="Bank Branch" clearable variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.maturityDate" type="date" label="Maturity Date *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.depositCategory" :items="['OnCall', '1M', '3M', '6M', '12M']" label="Deposit Tenor" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="form.interestPercent" type="number" step="0.01" label="Interest Rate (%)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
          </template>

          <!-- MUTUAL FUND (GroupType = 4) -->
          <template v-if="activeGroupType === 4">
            <v-col cols="12"><div class="text-overline text-warning mt-2">Mutual Fund Attributes</div></v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.reksadanaType" :items="['MoneyMarket', 'FixedIncome', 'Balanced', 'EquityFund', 'Protected', 'IndexFund']" label="Reksadana Type *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="form.regulatorHaircut" type="number" step="0.01" label="Regulator Haircut (%)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-autocomplete v-model="form.counterpartId" :items="lookups?.counterparts ?? []" item-value="id" :item-title="(x: any) => `${x.code} — ${x.name}`" label="MI / Counterpart" clearable variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.bankAccountNo" label="Subscription Bank Account No" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.issueDate" type="date" label="Launch / Issue Date" variant="outlined" density="comfortable" :disabled="isReadOnly" />
            </v-col>
          </template>

          <v-col cols="12">
            <v-textarea v-model="form.remarks" label="Remarks" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
        </v-row>
      </div>

      <!-- Child Tab: Instrument Fee Setups -->
      <div v-else-if="modalTab === 'fees' && editingItem">
        <v-row dense class="mb-3">
          <v-col cols="12" sm="3"><v-text-field v-model="newFee.effectiveDate" type="date" label="Effective Date" variant="outlined" density="compact" /></v-col>
          <v-col cols="12" sm="3">
            <v-autocomplete
              :model-value="newFee.fundId"
              :items="approvedFunds"
              :item-title="(x: any) => `${x.code} — ${x.name}`"
              item-value="id"
              label="Fund (Blank = All)"
              clearable
              variant="outlined"
              density="compact"
              @update:model-value="onFeeFundSelected"
            />
          </v-col>
          <v-col cols="12" sm="2"><v-text-field v-model="newFee.feeType" label="Fee Type" variant="outlined" density="compact" /></v-col>
          <v-col cols="12" sm="2"><v-text-field v-model.number="newFee.feePercent" type="number" step="0.01" label="Fee (%)" variant="outlined" density="compact" /></v-col>
          <v-col cols="12" sm="2"><v-btn color="primary" block variant="tonal" prepend-icon="mdi-plus" @click="addFeeSetup">Add</v-btn></v-col>
        </v-row>
        <v-table density="compact">
          <thead><tr><th>Effective Date</th><th>Fund</th><th>Fee Type</th><th class="text-end">Fee %</th><th class="text-end">Action</th></tr></thead>
          <tbody>
            <tr v-for="f in editingItem.feeSetups" :key="f.id">
              <td class="mi-mono">{{ f.effectiveDate }}</td>
              <td>{{ f.fundLabel }}</td>
              <td>{{ f.feeType }}</td>
              <td class="text-end mi-mono">{{ f.feePercent }}%</td>
              <td class="text-end"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="removeFeeSetup(f.id)" /></td>
            </tr>
            <tr v-if="!editingItem.feeSetups.length"><td colspan="5" class="text-center text-medium-emphasis py-4">No fee overrides configured.</td></tr>
          </tbody>
        </v-table>
      </div>

      <!-- Child Tab: Bond Coupon Schedule -->
      <div v-else-if="modalTab === 'coupons' && editingItem">
        <div class="d-flex justify-space-between align-center mb-3">
          <div class="text-caption text-medium-emphasis">Generated from Issue Date ({{ editingItem.issueDate }}), Maturity ({{ editingItem.maturityDate }}), Frequency ({{ editingItem.interestPaymentType }})</div>
          <v-btn size="small" variant="tonal" prepend-icon="mdi-refresh" :loading="loadingCoupons" @click="loadCouponSchedule">Regenerate</v-btn>
        </div>
        <v-table density="compact" fixed-header height="300">
          <thead><tr><th>#</th><th>From Date</th><th>To / Pay Date</th><th class="text-end">Days</th><th class="text-end">Rate %</th><th>Description</th></tr></thead>
          <tbody>
            <tr v-for="c in couponRows" :key="c.periodNo">
              <td class="mi-mono">{{ c.periodNo }}</td>
              <td class="mi-mono">{{ c.couponFromDate }}</td>
              <td class="mi-mono font-weight-semibold">{{ c.couponToDate }}</td>
              <td class="text-end mi-mono">{{ c.couponDays }}</td>
              <td class="text-end mi-mono">{{ c.couponRatePercent }}%</td>
              <td>{{ c.description }}</td>
            </tr>
            <tr v-if="!couponRows.length"><td colspan="6" class="text-center text-medium-emphasis py-4">No coupon schedule rows generated (check ZeroCoupon or dates).</td></tr>
          </tbody>
        </v-table>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="modalTab === 'general' && !isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="modalTab === 'general' && !isReadOnly && auth.hasPermission('MI.InstrumentMarket.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">
          Save & Submit
        </v-btn>
      </template>
    </MiModalShell>

    <!-- Copy Instrument Dialog -->
    <v-dialog v-model="copyDialogOpen" max-width="460">
      <v-card class="pa-4">
        <div class="text-h6 mb-1">Copy Instrument — {{ copySource?.code }}</div>
        <div class="text-caption text-medium-emphasis mb-4">Duplicates attributes and fee setups into a new Draft instrument.</div>
        <v-text-field v-model="copyForm.newCode" label="New Code *" variant="outlined" density="comfortable" class="mb-2" />
        <v-text-field v-model="copyForm.newName" label="New Full Name *" variant="outlined" density="comfortable" class="mb-2" />
        <v-text-field v-model="copyForm.newShortName" label="Short Name" variant="outlined" density="comfortable" />
        <div class="d-flex justify-end gap-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="copyDialogOpen = false">Cancel</v-btn>
          <v-btn variant="flat" color="primary" :loading="saving" :disabled="!copyForm.newCode.trim() || !copyForm.newName.trim()" @click="confirmCopy">Copy as Draft</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog
      v-model="promptOpen"
      :action="promptAction"
      :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected instrument(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
