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
import type { MiBankCounterpartyLookups, MiConsignee } from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiConsignee[]>([])
const lookups = ref<MiBankCounterpartyLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterPpn = ref<'ALL' | 'PPN' | 'NON_PPN'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiConsignee | null>(null)
const form = ref({
  code: '',
  name: '',
  accountNo: '',
  bankInformation: '',
  beneficiaryName: '',
  taxId: '',
  currencyId: null as string | null,
  taxTypeCode: 'PPH23',
  isPPN: true,
  taxPercentage: 2,
  incomeType: '',
  personName: '',
  position: '',
  phone: '',
  fax: '',
  email: '',
  address: '',
  description: '',
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiConsignee | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())

const taxTypeOptions = computed(() => lookups.value?.masterValues?.['MVTaxType'] ?? [
  { code: 'PPH23', label: 'PPh Pasal 23 (2%)' },
  { code: 'PPH4_2', label: 'PPh Pasal 4 Ayat 2 (Final)' },
  { code: 'EXEMPT', label: 'Tax Exempt / SKB' },
])

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Consignee', key: 'code', width: '240px' },
  { title: 'Beneficiary & Bank', key: 'beneficiaryName', width: '220px' },
  { title: 'Tax / PPN', key: 'taxId', width: '185px' },
  { title: 'PIC Contact', key: 'personName', width: '175px' },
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
    if (filterPpn.value === 'PPN') params.isPpn = true
    if (filterPpn.value === 'NON_PPN') params.isPpn = false
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiConsignee>>>('/mi/bank/consignees', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load consignees', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  const idrId = lookups.value?.currencies?.find((c) => c.code === 'IDR')?.id ?? null
  form.value = {
    code: '', name: '', accountNo: '', bankInformation: '', beneficiaryName: '', taxId: '',
    currencyId: idrId, taxTypeCode: 'PPH23', isPPN: true, taxPercentage: 2, incomeType: '',
    personName: '', position: '', phone: '', fax: '', email: '', address: '', description: '',
  }
  dialogOpen.value = true
}

const openEdit = (item: MiConsignee) => {
  editingItem.value = item
  form.value = {
    code: item.code, name: item.name, accountNo: item.accountNo ?? '', bankInformation: item.bankInformation ?? '',
    beneficiaryName: item.beneficiaryName ?? '', taxId: item.taxId ?? '', currencyId: item.currencyId ?? null,
    taxTypeCode: item.taxTypeCode ?? 'PPH23', isPPN: item.isPPN, taxPercentage: item.taxPercentage,
    incomeType: item.incomeType ?? '', personName: item.personName ?? '', position: item.position ?? '',
    phone: item.phone ?? '', fax: item.fax ?? '', email: item.email ?? '', address: item.address ?? '',
    description: item.description ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      taxPercentage: Number(form.value.taxPercentage),
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/bank/consignees/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/consignees/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Consignee updated & submitted!' : 'Draft consignee updated.')
    } else {
      await api.post('/mi/bank/consignees', payload)
      snackbar.notify(submitImmediately ? 'Consignee created & submitted!' : 'Consignee saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiConsignee) => {
  if (!confirm(`Delete draft consignee ${item.code}?`)) return
  try {
    await api.delete(`/mi/bank/consignees/${item.id}`)
    snackbar.notify('Draft consignee deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiConsignee, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/consignees/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/consignees/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Consignee ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterPpn, search], () => {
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
      title="Consignee"
      subtitle="Corporate & third-party billing/receipt beneficiaries with bank details, NPWP, PPN, and withholding tax setup"
      icon="mdi-account-cash-outline"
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
        <v-btn-toggle v-model="filterPpn" density="compact" variant="outlined" color="primary" mandatory>
          <v-btn value="ALL" size="small">All</v-btn>
          <v-btn value="PPN" size="small">PKP / PPN</v-btn>
          <v-btn value="NON_PPN" size="small">Non-PPN</v-btn>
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
            <span class="mi-mono font-weight-bold">{{ item.code }}</span>
            <div class="text-caption text-medium-emphasis">{{ item.name }}</div>
          </div>
        </template>
        <template #item.beneficiaryName="{ item }">
          <div class="text-caption">
            <div class="font-weight-medium">{{ item.beneficiaryName || '-' }}</div>
            <div class="mi-mono text-medium-emphasis">{{ item.accountNo || '-' }} • {{ item.bankInformation || '-' }}</div>
          </div>
        </template>
        <template #item.taxId="{ item }">
          <div class="text-caption">
            <div class="d-flex align-center ga-1">
              <v-chip size="x-small" :color="item.isPPN ? 'primary' : 'default'" variant="tonal">{{ item.isPPN ? 'PPN' : 'Non-PPN' }}</v-chip>
              <span class="mi-mono">{{ item.taxTypeCode || '-' }} ({{ Number(item.taxPercentage).toFixed(2) }}%)</span>
            </div>
            <div class="mi-mono text-medium-emphasis mt-1">NPWP: {{ item.taxId || '-' }}</div>
          </div>
        </template>
        <template #item.personName="{ item }">
          <div class="text-caption">
            <div>{{ item.personName || '-' }}</div>
            <div class="text-medium-emphasis">{{ item.email || item.phone || '-' }}</div>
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
      :title="editingItem ? `Consignee — ${editingItem.code}` : 'New Consignee'"
      subtitle="Billing beneficiary, bank account transfer information, and PPN / Withholding tax configuration"
      icon="mdi-account-cash-outline"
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
      <div class="text-overline text-primary font-weight-bold mb-2">1. Consignee Identity & Beneficiary Bank</div>
      <v-row dense>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.code" label="Consignee Code *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="8">
          <v-text-field v-model="form.name" label="Consignee Name *" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.accountNo" label="Bank Account No" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.beneficiaryName" label="Beneficiary Name" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.bankInformation" label="Bank & Branch Info" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <v-divider class="my-3" />
      <div class="text-overline text-primary font-weight-bold mb-2">2. Tax & Billing Profile</div>
      <v-row dense>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.taxId" label="Tax ID / NPWP" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-autocomplete
            v-model="form.currencyId"
            :items="lookups?.currencies ?? []"
            :item-title="(c: MiLookupOption) => `${c.code} — ${c.name}`"
            item-value="id"
            label="Billing Currency"
            clearable
            variant="outlined"
            density="compact"
            :disabled="isReadOnly"
          />
        </v-col>
        <v-col cols="12" sm="4">
          <v-select v-model="form.taxTypeCode" :items="taxTypeOptions" item-title="label" item-value="code" label="Tax Type" clearable variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3" class="d-flex align-center">
          <v-switch v-model="form.isPPN" label="Subject to PPN" color="primary" density="compact" hide-details :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="3">
          <v-text-field v-model.number="form.taxPercentage" type="number" step="0.1" min="0" max="100" label="Tax Rate (%)" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="6">
          <v-text-field v-model="form.incomeType" label="Income / Service Type" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
      </v-row>

      <v-divider class="my-3" />
      <div class="text-overline text-primary font-weight-bold mb-2">3. Contact Person & Address</div>
      <v-row dense>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.personName" label="Contact Person" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.position" label="Position / Title" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.email" label="Email" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.phone" label="Phone" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.fax" label="Fax" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12" sm="4">
          <v-text-field v-model="form.description" label="Notes" variant="outlined" density="compact" :disabled="isReadOnly" />
        </v-col>
        <v-col cols="12">
          <v-textarea v-model="form.address" label="Billing Address" rows="2" variant="outlined" density="compact" :disabled="isReadOnly" />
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected consignee(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
