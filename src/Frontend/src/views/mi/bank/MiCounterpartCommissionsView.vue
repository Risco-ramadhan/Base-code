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
import type {
  CalculateCommissionBreakdownResult,
  CommissionRoundingMatrix,
  MiBankCounterpartyLookups,
  MiCounterpartCommission,
} from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const calculating = ref(false)
const items = ref<MiCounterpartCommission[]>([])
const lookups = ref<MiBankCounterpartyLookups | null>(null)
const approvedFunds = ref<MiLookupOption[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterBoard = ref<string | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const defaultMatrix = (): CommissionRoundingMatrix => ({
  commission: { roundingMode: 'Normal', decimalPlaces: 2 },
  levy: { roundingMode: 'Normal', decimalPlaces: 2 },
  kpei: { roundingMode: 'Normal', decimalPlaces: 2 },
  vat: { roundingMode: 'Normal', decimalPlaces: 2 },
  wht: { roundingMode: 'Normal', decimalPlaces: 2 },
  incomeTaxSell: { roundingMode: 'Normal', decimalPlaces: 2 },
})

const dialogOpen = ref(false)
const editingItem = ref<MiCounterpartCommission | null>(null)
const vatRateHelper = ref(11)
const breakdownNote = ref('')

const form = ref({
  effectiveDate: new Date().toISOString().slice(0, 10),
  code: '',
  counterpartId: '' as string,
  fundId: null as string | null,
  fundLabel: 'All Funds',
  currencyId: '' as string,
  boardType: 'RG',
  includeTax: true,
  brokerFeePercent: 0.15,
  commissionPercent: 0.096396396396,
  levyPercent: 0.043,
  kpeiPercent: 0,
  vatPercent: 0.010603603604,
  whtPercent: 0.001927927928,
  incomeTaxSellPercent: 0.1,
  otcType: 'Percent' as 'Percent' | 'Amount',
  otcPercent: 0,
  otcAmount: 0,
  roundingMatrix: defaultMatrix(),
  remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiCounterpartCommission | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.counterpartId && !!form.value.currencyId && !!form.value.effectiveDate)

const boardOptions = computed(() => lookups.value?.masterValues?.['BoardType'] ?? [
  { code: 'RG', label: 'Regular Market (RG)' },
  { code: 'NG', label: 'Negotiated Market (NG)' },
  { code: 'TN', label: 'Cash / Tunai Market (TN)' },
])
const roundingOptions = computed(() => lookups.value?.masterValues?.['RoundingMode'] ?? [
  { code: 'Normal', label: 'Normal' },
  { code: 'RoundUp', label: 'Round Up' },
  { code: 'RoundDown', label: 'Round Down' },
])
const selectedCurrencyCode = computed(() => lookups.value?.currencies?.find((c) => c.id === form.value.currencyId)?.code ?? 'IDR')

const fmt6 = (v: number) => `${Number(v || 0).toFixed(6)}%`

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Code & Effective', key: 'code', width: '190px' },
  { title: 'Counterpart', key: 'counterpartCode', width: '190px' },
  { title: 'Board / Ccy / Fund', key: 'boardType', width: '170px' },
  { title: 'Broker Fee (All-In)', key: 'brokerFeePercent', align: 'end' as const, width: '140px' },
  { title: 'Comm / Levy / VAT', key: 'breakdown', width: '235px' },
  { title: 'Status', key: 'approvalStatus', width: '145px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiBankCounterpartyLookups>>('/mi/bank/lookups')
    lookups.value = data.data
  } catch {
    // ignore
  }
  try {
    const { data } = await api.get<ApiResponse<MiLookupOption[]>>('/mi/fund/lookups/approved-funds')
    approvedFunds.value = data.data
  } catch {
    // ignore
  }
}

const onFundSelected = (id: string | null) => {
  form.value.fundId = id
  const found = approvedFunds.value.find(f => f.id === id)
  form.value.fundLabel = found ? `${found.code} — ${found.name}` : 'All Funds'
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterBoard.value) params.boardType = filterBoard.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiCounterpartCommission>>>('/mi/bank/counterpart-commissions', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load commissions', 'error')
  } finally {
    loading.value = false
  }
}

const runBreakdownCalculation = async () => {
  calculating.value = true
  try {
    const { data } = await api.post<ApiResponse<CalculateCommissionBreakdownResult>>('/mi/bank/counterpart-commissions/calculate-breakdown', {
      brokerFeePercent: Number(form.value.brokerFeePercent),
      currencyCode: selectedCurrencyCode.value,
      vatRatePercent: Number(vatRateHelper.value),
      levyPercent: 0.043,
      whtRateOnCommissionPercent: 2,
    })
    form.value.commissionPercent = data.data.commissionPercent
    form.value.levyPercent = data.data.levyPercent
    form.value.kpeiPercent = data.data.kpeiPercent
    form.value.vatPercent = data.data.vatPercent
    form.value.whtPercent = data.data.whtPercent
    breakdownNote.value = data.data.formulaNote
    snackbar.notify('Broker Fee reverse breakdown calculated (12-decimal precision).')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Calculation failed', 'error')
  } finally {
    calculating.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  breakdownNote.value = ''
  const idrId = lookups.value?.currencies?.find((c) => c.code === 'IDR')?.id ?? ''
  const firstCtp = lookups.value?.counterparts?.[0]?.id ?? ''
  form.value = {
    effectiveDate: new Date().toISOString().slice(0, 10),
    code: '',
    counterpartId: firstCtp,
    fundId: null,
    fundLabel: 'All Funds',
    currencyId: idrId,
    boardType: 'RG',
    includeTax: true,
    brokerFeePercent: 0.15,
    commissionPercent: 0.096396396396,
    levyPercent: 0.043,
    kpeiPercent: 0,
    vatPercent: 0.010603603604,
    whtPercent: 0.001927927928,
    incomeTaxSellPercent: 0.1,
    otcType: 'Percent',
    otcPercent: 0,
    otcAmount: 0,
    roundingMatrix: defaultMatrix(),
    remarks: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiCounterpartCommission) => {
  editingItem.value = item
  breakdownNote.value = ''
  form.value = {
    effectiveDate: item.effectiveDate,
    code: item.code,
    counterpartId: item.counterpartId,
    fundId: item.fundId ?? null,
    fundLabel: item.fundLabel ?? 'All Funds',
    currencyId: item.currencyId,
    boardType: item.boardType,
    includeTax: item.includeTax,
    brokerFeePercent: item.brokerFeePercent,
    commissionPercent: item.commissionPercent,
    levyPercent: item.levyPercent,
    kpeiPercent: item.kpeiPercent,
    vatPercent: item.vatPercent,
    whtPercent: item.whtPercent,
    incomeTaxSellPercent: item.incomeTaxSellPercent,
    otcType: item.otcType === 'Amount' ? 'Amount' : 'Percent',
    otcPercent: item.otcPercent,
    otcAmount: item.otcAmount,
    roundingMatrix: JSON.parse(JSON.stringify(item.roundingMatrix || defaultMatrix())),
    remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      brokerFeePercent: Number(form.value.brokerFeePercent),
      commissionPercent: Number(form.value.commissionPercent),
      levyPercent: Number(form.value.levyPercent),
      kpeiPercent: Number(form.value.kpeiPercent),
      vatPercent: Number(form.value.vatPercent),
      whtPercent: Number(form.value.whtPercent),
      incomeTaxSellPercent: Number(form.value.incomeTaxSellPercent),
      otcPercent: form.value.otcType === 'Percent' ? Number(form.value.otcPercent) : 0,
      otcAmount: form.value.otcType === 'Amount' ? Number(form.value.otcAmount) : 0,
      remarks: form.value.remarks || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/bank/counterpart-commissions/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/counterpart-commissions/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Commission updated & submitted!' : 'Draft commission updated.')
    } else {
      await api.post('/mi/bank/counterpart-commissions', payload)
      snackbar.notify(submitImmediately ? 'Commission created & submitted!' : 'Commission saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiCounterpartCommission) => {
  if (!confirm(`Delete draft commission ${item.code}?`)) return
  try {
    await api.delete(`/mi/bank/counterpart-commissions/${item.id}`)
    snackbar.notify('Draft commission deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiCounterpartCommission, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/counterpart-commissions/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/counterpart-commissions/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Commission ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterBoard, search], () => {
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
      title="Counterpart Commission"
      subtitle="12-decimal brokerage fee, Levy, KPEI, VAT, WHT, Income Tax Sell & OTC commission matrix with reverse breakdown calculator"
      icon="mdi-calculator-variant-outline"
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
        <v-select
          v-model="filterBoard"
          :items="boardOptions"
          item-title="label"
          item-value="code"
          label="Board"
          density="compact"
          variant="outlined"
          clearable
          hide-details
          style="min-width: 185px; max-width: 215px"
        />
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
            <span class="mi-mono font-weight-bold">{{ item.code }}</span>
            <div class="mi-mono text-caption text-medium-emphasis">{{ item.effectiveDate }}</div>
          </div>
        </template>
        <template #item.counterpartCode="{ item }">
          <div>
            <span class="mi-mono font-weight-semibold">{{ item.counterpartCode }}</span>
            <div class="text-caption text-medium-emphasis text-truncate" style="max-width: 170px">{{ item.counterpartName }}</div>
          </div>
        </template>
        <template #item.boardType="{ item }">
          <div class="d-flex align-center ga-1 flex-wrap">
            <v-chip size="x-small" color="info" variant="tonal" class="mi-mono">{{ item.boardType }}</v-chip>
            <v-chip size="x-small" color="secondary" variant="outlined" class="mi-mono">{{ item.currencyCode }}</v-chip>
            <div class="text-caption text-medium-emphasis w-100">{{ item.fundLabel || 'All Funds' }}</div>
          </div>
        </template>
        <template #item.brokerFeePercent="{ item }">
          <span class="mi-mono font-weight-bold text-primary">{{ Number(item.brokerFeePercent).toFixed(4) }}%</span>
        </template>
        <template #item.breakdown="{ item }">
          <div class="mi-mono text-caption">
            C: {{ fmt6(item.commissionPercent) }}
            <div class="text-medium-emphasis">L: {{ Number(item.levyPercent).toFixed(4) }}% • V: {{ Number(item.vatPercent).toFixed(4) }}% • W: {{ Number(item.whtPercent).toFixed(4) }}%</div>
          </div>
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
      :title="editingItem ? `Commission — ${editingItem.code}` : 'New Counterpart Commission'"
      subtitle="Enter All-in Broker Fee % and run Reverse Breakdown to populate 12-decimal Commission, Levy, VAT & WHT"
      icon="mdi-calculator-variant-outline"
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
      <v-row dense>
        <v-col cols="12" sm="3">
          <v-text-field v-model="form.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.code" label="Commission Code *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="5">
          <v-autocomplete
            v-model="form.counterpartId"
            :items="lookups?.counterparts ?? []"
            :item-title="(c: MiLookupOption) => `${c.code} — ${c.name}`"
            item-value="id"
            label="Counterpart *"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="3">
          <v-autocomplete
            v-model="form.currencyId"
            :items="lookups?.currencies ?? []"
            :item-title="(c: MiLookupOption) => `${c.code} — ${c.name}`"
            item-value="id"
            label="Currency *"
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="3">
          <v-select v-model="form.boardType" :items="boardOptions" item-title="label" item-value="code" label="Board Type *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-autocomplete
            :model-value="form.fundId"
            :items="approvedFunds"
            :item-title="(f: MiLookupOption) => `${f.code} — ${f.name}`"
            item-value="id"
            label="Fund Scope (Blank = All Funds)"
            clearable
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
            @update:model-value="onFundSelected"
          />
        </v-col>
        <v-col cols="12" sm="2" class="d-flex align-center">
          <v-switch v-model="form.includeTax" label="Inc. Tax" color="primary" density="compact" hide-details :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <!-- All-in Broker Fee Reverse Breakdown Helper -->
      <v-card variant="tonal" color="primary" class="pa-3 my-3">
        <v-row dense align="center">
          <v-col cols="12" sm="4">
            <v-text-field
              v-model.number="form.brokerFeePercent"
              type="number"
              step="0.0001"
              min="0"
              label="All-In Broker Fee (%) *"
              variant="outlined"
              density="compact"
              hide-details
              bg-color="surface"
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field
              v-model.number="vatRateHelper"
              type="number"
              step="0.5"
              min="0"
              label="PPN / VAT Rate (%)"
              variant="outlined"
              density="compact"
              hide-details
              bg-color="surface"
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="5">
            <v-btn
              v-if="!isReadOnly"
              color="primary"
              variant="flat"
              prepend-icon="mdi-auto-fix"
              :loading="calculating"
              @click="runBreakdownCalculation"
            >
              Calculate {{ selectedCurrencyCode }} Breakdown
            </v-btn>
          </v-col>
          <v-col v-if="breakdownNote" cols="12" class="mt-1">
            <div class="text-caption mi-mono">{{ breakdownNote }}</div>
          </v-col>
        </v-row>
      </v-card>

      <!-- Component Rate & Rounding Matrix -->
      <div class="text-overline text-primary font-weight-bold mb-1">Component Rate & Rounding Matrix (12-Decimal Precision)</div>
      <v-table density="compact" class="mb-3 border rounded">
        <thead>
          <tr>
            <th style="width: 190px">Component</th>
            <th>Rate (%)</th>
            <th style="width: 185px">Rounding Mode</th>
            <th style="width: 115px">Decimals</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td class="font-weight-medium">Commission</td>
            <td><v-text-field v-model.number="form.commissionPercent" type="number" step="0.000001" min="0" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-select v-model="form.roundingMatrix.commission.roundingMode" :items="roundingOptions" item-title="label" item-value="code" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-text-field v-model.number="form.roundingMatrix.commission.decimalPlaces" type="number" min="0" max="8" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
          </tr>
          <tr>
            <td class="font-weight-medium">Levy (IDX/KSEI)</td>
            <td><v-text-field v-model.number="form.levyPercent" type="number" step="0.000001" min="0" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-select v-model="form.roundingMatrix.levy.roundingMode" :items="roundingOptions" item-title="label" item-value="code" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-text-field v-model.number="form.roundingMatrix.levy.decimalPlaces" type="number" min="0" max="8" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
          </tr>
          <tr>
            <td class="font-weight-medium">KPEI</td>
            <td><v-text-field v-model.number="form.kpeiPercent" type="number" step="0.000001" min="0" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-select v-model="form.roundingMatrix.kpei.roundingMode" :items="roundingOptions" item-title="label" item-value="code" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-text-field v-model.number="form.roundingMatrix.kpei.decimalPlaces" type="number" min="0" max="8" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
          </tr>
          <tr>
            <td class="font-weight-medium">VAT (PPN)</td>
            <td><v-text-field v-model.number="form.vatPercent" type="number" step="0.000001" min="0" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-select v-model="form.roundingMatrix.vat.roundingMode" :items="roundingOptions" item-title="label" item-value="code" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-text-field v-model.number="form.roundingMatrix.vat.decimalPlaces" type="number" min="0" max="8" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
          </tr>
          <tr>
            <td class="font-weight-medium">WHT (PPh 23)</td>
            <td><v-text-field v-model.number="form.whtPercent" type="number" step="0.000001" min="0" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-select v-model="form.roundingMatrix.wht.roundingMode" :items="roundingOptions" item-title="label" item-value="code" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-text-field v-model.number="form.roundingMatrix.wht.decimalPlaces" type="number" min="0" max="8" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
          </tr>
          <tr>
            <td class="font-weight-medium">Income Tax (Sell)</td>
            <td><v-text-field v-model.number="form.incomeTaxSellPercent" type="number" step="0.000001" min="0" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-select v-model="form.roundingMatrix.incomeTaxSell.roundingMode" :items="roundingOptions" item-title="label" item-value="code" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
            <td><v-text-field v-model.number="form.roundingMatrix.incomeTaxSell.decimalPlaces" type="number" min="0" max="8" variant="outlined" density="compact" hide-details :disabled="isReadOnly" /></td>
          </tr>
        </tbody>
      </v-table>

      <v-row dense>
        <v-col cols="12" sm="3">
          <v-select v-model="form.otcType" :items="[{ title: 'Percentage (%)', value: 'Percent' }, { title: 'Fixed Amount', value: 'Amount' }]" label="OTC Fee Basis" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col v-if="form.otcType === 'Percent'" cols="12" sm="3">
          <v-text-field v-model.number="form.otcPercent" type="number" step="0.0001" min="0" label="OTC Percent (%)" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col v-else cols="12" sm="3">
          <v-text-field v-model.number="form.otcAmount" type="number" min="0" label="OTC Fixed Amount" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" />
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected commission(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
