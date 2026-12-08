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
import type { MiBankCounterpartyLookups, MiCounterpart, MiCounterpartFeeSetup } from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const feeSaving = ref(false)
const items = ref<MiCounterpart[]>([])
const lookups = ref<MiBankCounterpartyLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterType = ref<string | null>(null)
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref<'profile' | 'fees'>('profile')
const editingItem = ref<MiCounterpart | null>(null)
const activeFees = ref<MiCounterpartFeeSetup[]>([])

const form = ref({
  code: '',
  name: '',
  bloombergCode: '',
  sinvestCode: '',
  counterpartType: 'Broker',
  marketId: null as string | null,
  countryCode: 'ID',
  currencyId: null as string | null,
  safekeepingAccountNo: '',
  placeOfSettlement: 'KSEI',
  alternateCode: '',
  alternateName: '',
  isBank: false,
  limitTrxForStampDuty: 10000000,
  feeStampDuty: 10000,
  roundingMode: 'Normal',
  decimalPlaces: 2,
  contactPerson: '',
  email: '',
  phone: '',
  fax: '',
  address: '',
  description: '',
})

const newFee = ref({
  effectiveDate: new Date().toISOString().slice(0, 10),
  feeType: 'Flat',
  rangeFrom: 0,
  rangeTo: null as number | null,
  portionPercent: 0.25,
  portionAmount: 0,
  remarks: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiCounterpart | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())

const counterpartTypeOptions = computed(() => lookups.value?.masterValues?.['CounterpartType'] ?? [
  { code: 'Broker', label: 'Equity / Securities Broker' },
  { code: 'Dealer', label: 'Fixed Income / Bond Dealer' },
  { code: 'MoneyMarket', label: 'Money Market Counterparty' },
  { code: 'APERD', label: 'Selling Agent (APERD)' },
])
const roundingOptions = computed(() => lookups.value?.masterValues?.['RoundingMode'] ?? [
  { code: 'Normal', label: 'Standard Half-Up' },
  { code: 'RoundUp', label: 'Round Up' },
  { code: 'RoundDown', label: 'Round Down' },
])

// Auto Stamp Duty rule: >= 10,000,000 -> auto-fill 10,000 if 0
watch(() => form.value.limitTrxForStampDuty, (val) => {
  if (!isReadOnly.value && Number(val) >= 10000000 && Number(form.value.feeStampDuty) === 0) {
    form.value.feeStampDuty = 10000
  }
})

const fmtMoney = (v?: number | null) => (v === null || v === undefined ? '∞' : Number(v).toLocaleString('id-ID', { maximumFractionDigits: 2 }))

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Counterpart', key: 'code', width: '240px' },
  { title: 'Type & Codes', key: 'counterpartType', width: '190px' },
  { title: 'Market / Ccy', key: 'marketCode', width: '130px' },
  { title: 'Stamp Duty', key: 'feeStampDuty', align: 'end' as const, width: '135px' },
  { title: 'Fee Tiers', key: 'feeSetupCount', align: 'center' as const, width: '95px' },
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
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (filterType.value) params.counterpartType = filterType.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiCounterpart>>>('/mi/bank/counterparts', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load counterparts', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  activeFees.value = []
  modalTab.value = 'profile'
  const idrId = lookups.value?.currencies?.find((c) => c.code === 'IDR')?.id ?? null
  const idxId = lookups.value?.markets?.find((m) => m.code === 'IDX')?.id ?? null
  form.value = {
    code: '', name: '', bloombergCode: '', sinvestCode: '', counterpartType: 'Broker',
    marketId: idxId, countryCode: 'ID', currencyId: idrId, safekeepingAccountNo: '',
    placeOfSettlement: 'KSEI', alternateCode: '', alternateName: '', isBank: false,
    limitTrxForStampDuty: 10000000, feeStampDuty: 10000, roundingMode: 'Normal', decimalPlaces: 2,
    contactPerson: '', email: '', phone: '', fax: '', address: '', description: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiCounterpart) => {
  editingItem.value = item
  activeFees.value = [...item.feeSetups]
  modalTab.value = 'profile'
  form.value = {
    code: item.code, name: item.name, bloombergCode: item.bloombergCode ?? '', sinvestCode: item.sinvestCode ?? '',
    counterpartType: item.counterpartType, marketId: item.marketId ?? null, countryCode: item.countryCode,
    currencyId: item.currencyId ?? null, safekeepingAccountNo: item.safekeepingAccountNo ?? '',
    placeOfSettlement: item.placeOfSettlement ?? '', alternateCode: item.alternateCode ?? '',
    alternateName: item.alternateName ?? '', isBank: item.isBank,
    limitTrxForStampDuty: item.limitTrxForStampDuty, feeStampDuty: item.feeStampDuty,
    roundingMode: item.roundingMode, decimalPlaces: item.decimalPlaces,
    contactPerson: item.contactPerson ?? '', email: item.email ?? '', phone: item.phone ?? '',
    fax: item.fax ?? '', address: item.address ?? '', description: item.description ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      limitTrxForStampDuty: Number(form.value.limitTrxForStampDuty),
      feeStampDuty: Number(form.value.feeStampDuty),
      decimalPlaces: Number(form.value.decimalPlaces),
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/bank/counterparts/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/counterparts/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Counterpart updated & submitted!' : 'Draft counterpart updated.')
    } else {
      await api.post('/mi/bank/counterparts', payload)
      snackbar.notify(submitImmediately ? 'Counterpart created & submitted!' : 'Counterpart saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const addFeeTier = async () => {
  if (!editingItem.value) return
  feeSaving.value = true
  try {
    const { data } = await api.post<ApiResponse<MiCounterpartFeeSetup>>(`/mi/bank/counterparts/${editingItem.value.id}/fees`, {
      effectiveDate: newFee.value.effectiveDate,
      feeType: newFee.value.feeType,
      rangeFrom: Number(newFee.value.rangeFrom),
      rangeTo: newFee.value.feeType === 'Tiering' && newFee.value.rangeTo !== null && String(newFee.value.rangeTo) !== '' ? Number(newFee.value.rangeTo) : null,
      portionPercent: Number(newFee.value.portionPercent),
      portionAmount: Number(newFee.value.portionAmount),
      remarks: newFee.value.remarks || null,
    })
    activeFees.value.unshift(data.data)
    newFee.value.remarks = ''
    snackbar.notify('Counterpart fee tier added.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add fee tier', 'error')
  } finally {
    feeSaving.value = false
  }
}

const deleteFeeTier = async (feeId: string) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/bank/counterparts/${editingItem.value.id}/fees/${feeId}`)
    activeFees.value = activeFees.value.filter((f) => f.id !== feeId)
    snackbar.notify('Fee tier removed.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to delete fee tier', 'error')
  }
}

const deleteDraft = async (item: MiCounterpart) => {
  if (!confirm(`Delete draft counterpart ${item.code}?`)) return
  try {
    await api.delete(`/mi/bank/counterparts/${item.id}`)
    snackbar.notify('Draft counterpart deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiCounterpart, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/counterparts/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/counterparts/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Counterpart ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterType, search], () => {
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
      title="Counterpart"
      subtitle="Brokers, Bond Dealers, Money Market counterparties & Selling Agents (APERD) with Stamp Duty & child Fee Tiers"
      icon="mdi-handshake-outline"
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
          v-model="filterType"
          :items="counterpartTypeOptions"
          item-title="label"
          item-value="code"
          label="Type"
          density="compact"
          variant="outlined"
          clearable
          hide-details
          style="min-width: 190px; max-width: 220px"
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
            <div class="d-flex align-center ga-1">
              <span class="mi-mono font-weight-bold">{{ item.code }}</span>
              <v-chip v-if="item.isBank" size="x-small" color="teal" variant="tonal">Bank</v-chip>
            </div>
            <div class="text-caption text-medium-emphasis">{{ item.name }}</div>
          </div>
        </template>
        <template #item.counterpartType="{ item }">
          <div class="text-caption">
            <v-chip size="x-small" color="info" variant="tonal" class="mr-1">{{ item.counterpartType }}</v-chip>
            <div class="mi-mono text-medium-emphasis mt-1">
              BBG: {{ item.bloombergCode || '-' }} • S-INV: {{ item.sinvestCode || '-' }}
            </div>
          </div>
        </template>
        <template #item.marketCode="{ item }">
          <div class="mi-mono text-caption">
            {{ item.marketCode || '-' }} / <strong>{{ item.currencyCode || '-' }}</strong>
          </div>
        </template>
        <template #item.feeStampDuty="{ item }">
          <div class="mi-mono text-caption">
            <strong>{{ fmtMoney(item.feeStampDuty) }}</strong>
            <div class="text-medium-emphasis">≥ {{ fmtMoney(item.limitTrxForStampDuty) }}</div>
          </div>
        </template>
        <template #item.feeSetupCount="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal" class="mi-mono">{{ item.feeSetupCount }}</v-chip>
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
      :title="editingItem ? `Counterpart — ${editingItem.code}` : 'New Counterpart'"
      subtitle="Securities broker/dealer settlement profile, Stamp Duty threshold (auto 10,000 when limit ≥ 10M), and child Fee Schedule"
      icon="mdi-handshake-outline"
      max-width="920"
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
        <v-tab value="profile" prepend-icon="mdi-briefcase-outline">Counterpart Profile</v-tab>
        <v-tab value="fees" prepend-icon="mdi-cash-multiple" :disabled="!editingItem">
          Counterpart Fees ({{ activeFees.length }})
        </v-tab>
      </v-tabs>

      <v-window v-model="modalTab">
        <v-window-item value="profile">
          <v-row dense>
            <v-col cols="12" sm="3">
              <v-text-field v-model="form.code" label="Counterpart Code *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.name" label="Counterpart Name *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-select
                v-model="form.counterpartType"
                :items="counterpartTypeOptions"
                item-title="label"
                item-value="code"
                label="Counterpart Type *"
                variant="outlined"
                density="compact"
                :disabled="isReadOnly"
              />
            </v-col>
            <v-col cols="12" sm="3">
              <v-text-field v-model="form.bloombergCode" label="Bloomberg Code" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-text-field v-model="form.sinvestCode" label="S-INVEST Code" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-autocomplete
                v-model="form.marketId"
                :items="lookups?.markets ?? []"
                :item-title="(m: MiLookupOption) => `${m.code} — ${m.name}`"
                item-value="id"
                label="Primary Market"
                clearable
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
                label="Default Currency"
                clearable
                variant="outlined"
                density="compact"
                :disabled="isReadOnly"
              />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.safekeepingAccountNo" label="Safekeeping Account No" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-text-field v-model="form.placeOfSettlement" label="Place of Settlement (e.g. KSEI)" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="2">
              <v-text-field v-model="form.countryCode" label="Country" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3" class="d-flex align-center">
              <v-switch v-model="form.isBank" label="Is Bank Entity" color="teal" density="compact" hide-details :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-text-field v-model.number="form.limitTrxForStampDuty" type="number" min="0" label="Limit Trx Stamp Duty" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3">
              <v-text-field v-model.number="form.feeStampDuty" type="number" min="0" label="Fee Stamp Duty (Materai)" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.roundingMode" :items="roundingOptions" item-title="label" item-value="code" label="Rounding Mode" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="2">
              <v-text-field v-model.number="form.decimalPlaces" type="number" min="0" max="8" label="Decimals" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.contactPerson" label="Contact Person" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.email" label="Email" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.phone" label="Phone" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12">
              <v-text-field v-model="form.address" label="Address" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
          </v-row>
        </v-window-item>

        <v-window-item value="fees">
          <v-card v-if="auth.hasPermission('MI.BankCounterparty.Edit')" variant="tonal" color="primary" class="pa-3 mb-4">
            <div class="text-caption font-weight-bold mb-2">Add Counterpart / APERD Fee Tier</div>
            <v-row dense align="center">
              <v-col cols="12" sm="3">
                <v-text-field v-model="newFee.effectiveDate" type="date" label="Effective Date" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col cols="12" sm="2">
                <v-select v-model="newFee.feeType" :items="['Flat', 'Tiering', 'APERD']" label="Type" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col v-if="newFee.feeType === 'Tiering'" cols="12" sm="2">
                <v-text-field v-model.number="newFee.rangeFrom" type="number" min="0" label="From" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col v-if="newFee.feeType === 'Tiering'" cols="12" sm="2">
                <v-text-field v-model.number="newFee.rangeTo" type="number" min="0" label="To (opt)" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col cols="12" sm="2">
                <v-text-field v-model.number="newFee.portionPercent" type="number" step="0.01" min="0" label="Portion %" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col cols="12" sm="2">
                <v-text-field v-model.number="newFee.portionAmount" type="number" min="0" label="Amount" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col cols="12" sm="9" class="mt-2">
                <v-text-field v-model="newFee.remarks" label="Remarks" variant="outlined" density="compact" hide-details bg-color="surface" />
              </v-col>
              <v-col cols="12" sm="3" class="mt-2">
                <v-btn block color="primary" variant="flat" size="small" prepend-icon="mdi-plus" :loading="feeSaving" @click="addFeeTier">
                  Add Tier
                </v-btn>
              </v-col>
            </v-row>
          </v-card>

          <v-table density="compact">
            <thead>
              <tr>
                <th>Effective</th>
                <th>Type</th>
                <th>Range</th>
                <th class="text-right">Portion %</th>
                <th class="text-right">Amount</th>
                <th>Remarks</th>
                <th class="text-right">Action</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="f in activeFees" :key="f.id">
                <td class="mi-mono text-caption">{{ f.effectiveDate }}</td>
                <td><v-chip size="x-small" variant="tonal" color="info">{{ f.feeType }}</v-chip></td>
                <td class="mi-mono text-caption">{{ f.feeType === 'Tiering' ? `${fmtMoney(f.rangeFrom)} – ${fmtMoney(f.rangeTo)}` : '-' }}</td>
                <td class="mi-mono text-right font-weight-semibold">{{ Number(f.portionPercent).toFixed(4) }}%</td>
                <td class="mi-mono text-right">{{ fmtMoney(f.portionAmount) }}</td>
                <td class="text-caption">{{ f.remarks || '-' }}</td>
                <td class="text-right">
                  <v-btn v-if="auth.hasPermission('MI.BankCounterparty.Edit')" icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="deleteFeeTier(f.id)" />
                </td>
              </tr>
              <tr v-if="activeFees.length === 0">
                <td colspan="7" class="text-center text-caption text-medium-emphasis py-4">No fee tiers configured yet.</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly && modalTab === 'profile'" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">
          Save Draft
        </v-btn>
        <v-btn
          v-if="!isReadOnly && modalTab === 'profile' && auth.hasPermission('MI.BankCounterparty.Submit')"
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected counterpart(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
