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
import type { MiBankBranch, MiBankBranchContact, MiBankCounterpartyLookups } from '@/types/miBankCounterparty'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiBankBranch[]>([])
const lookups = ref<MiBankCounterpartyLookups | null>(null)
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const filterBankId = ref<string | null>(null)
const filterBranchType = ref<'ALL' | 'BankAccount' | 'Custodian'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const modalTab = ref<'general' | 'contacts'>('general')
const editingItem = ref<MiBankBranch | null>(null)
const form = ref({
  code: '',
  name: '',
  bankId: '' as string,
  branchType: 'BankAccount' as 'BankAccount' | 'Custodian',
  bankAccountNo: '',
  bankAccountName: '',
  ptpCode: '',
  cityName: '',
  address: '',
  contactPerson: '',
  interestDaysType: 'Actual365',
  isEnabled: true,
  isDefault: false,
  remarks: '',
  contacts: [] as MiBankBranchContact[],
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiBankBranch | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const isCustodian = computed(() => form.value.branchType === 'Custodian')
const formValid = computed(() =>
  !!form.value.code.trim() &&
  !!form.value.name.trim() &&
  !!form.value.bankId &&
  form.value.contacts.every((c) => !!c.contactName.trim()),
)

const interestDaysOptions = computed(() => lookups.value?.masterValues?.['InterestDaysType'] ?? [
  { code: 'Actual365', label: 'Actual / 365' },
  { code: 'Actual360', label: 'Actual / 360' },
  { code: 'ActualActual', label: 'Actual / Actual' },
  { code: '30360', label: '30 / 360' },
])

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '145px' },
  { title: 'Branch / Custodian', key: 'code', width: '240px' },
  { title: 'Parent Bank', key: 'bankCode', width: '150px' },
  { title: 'Type & Default', key: 'branchType', width: '165px' },
  { title: 'Account / City', key: 'bankAccountNo', width: '190px' },
  { title: 'Contacts', key: 'contactCount', align: 'center' as const, width: '95px' },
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
    if (filterBankId.value) params.bankId = filterBankId.value
    if (filterBranchType.value !== 'ALL') params.branchType = filterBranchType.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiBankBranch>>>('/mi/bank/bank-branches', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load bank branches', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  modalTab.value = 'general'
  form.value = {
    code: '', name: '', bankId: lookups.value?.banks?.[0]?.id ?? '', branchType: 'BankAccount',
    bankAccountNo: '', bankAccountName: '', ptpCode: '', cityName: '', address: '',
    contactPerson: '', interestDaysType: 'Actual365', isEnabled: true, isDefault: false, remarks: '',
    contacts: [{ sortOrder: 1, contactName: '', attn: '', phone: '', fax: '', email: '', isPrimary: true }],
  }
  dialogOpen.value = true
}

const openEdit = (item: MiBankBranch) => {
  editingItem.value = item
  modalTab.value = 'general'
  form.value = {
    code: item.code,
    name: item.name,
    bankId: item.bankId,
    branchType: item.branchType === 'Custodian' ? 'Custodian' : 'BankAccount',
    bankAccountNo: item.bankAccountNo ?? '',
    bankAccountName: item.bankAccountName ?? '',
    ptpCode: item.ptpCode ?? '',
    cityName: item.cityName ?? '',
    address: item.address ?? '',
    contactPerson: item.contactPerson ?? '',
    interestDaysType: item.interestDaysType ?? 'Actual365',
    isEnabled: item.isEnabled,
    isDefault: item.isDefault,
    remarks: item.remarks ?? '',
    contacts: item.contacts.map((c) => ({ ...c })),
  }
  dialogOpen.value = true
}

const addContactRow = () => {
  form.value.contacts.push({
    sortOrder: form.value.contacts.length + 1,
    contactName: '',
    attn: '',
    phone: '',
    fax: '',
    email: '',
    isPrimary: form.value.contacts.length === 0,
  })
}

const removeContactRow = (idx: number) => {
  form.value.contacts.splice(idx, 1)
  form.value.contacts.forEach((c, i) => { c.sortOrder = i + 1 })
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const cleanContacts = form.value.contacts
      .filter((c) => c.contactName.trim().length > 0)
      .map((c, idx) => ({
        sortOrder: idx + 1,
        contactName: c.contactName.trim(),
        attn: c.attn || null,
        phone: c.phone || null,
        fax: c.fax || null,
        email: c.email || null,
        isPrimary: c.isPrimary,
      }))

    const payload = {
      code: form.value.code,
      name: form.value.name,
      bankId: form.value.bankId,
      branchType: form.value.branchType,
      bankAccountNo: form.value.bankAccountNo || null,
      bankAccountName: form.value.bankAccountName || null,
      ptpCode: isCustodian.value ? null : (form.value.ptpCode || null),
      cityName: form.value.cityName || null,
      address: form.value.address || null,
      contactPerson: form.value.contactPerson || null,
      interestDaysType: isCustodian.value ? null : form.value.interestDaysType,
      isEnabled: form.value.isEnabled,
      isDefault: isCustodian.value ? false : form.value.isDefault,
      remarks: form.value.remarks || null,
      contacts: cleanContacts,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/bank/bank-branches/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/bank/bank-branches/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Bank Branch updated & submitted!' : 'Draft bank branch updated.')
    } else {
      await api.post('/mi/bank/bank-branches', payload)
      snackbar.notify(submitImmediately ? 'Bank Branch created & submitted!' : 'Bank Branch saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiBankBranch) => {
  if (!confirm(`Delete draft bank branch ${item.code}?`)) return
  try {
    await api.delete(`/mi/bank/bank-branches/${item.id}`)
    snackbar.notify('Draft bank branch deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiBankBranch, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/bank/bank-branches/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`, data.data.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/bank/bank-branches/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Bank Branch ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, filterBankId, filterBranchType, search], () => {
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
      title="Bank Branch & Custodian"
      subtitle="Consolidated Bank Account (Deposito/Treasury) & Custodian branches with multi-contact directory"
      icon="mdi-source-branch"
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
          v-model="filterBankId"
          :items="lookups?.banks ?? []"
          :item-title="(b: MiLookupOption) => `${b.code} — ${b.name}`"
          item-value="id"
          label="Bank"
          density="compact"
          variant="outlined"
          clearable
          hide-details
          style="min-width: 200px; max-width: 230px"
        />
        <v-btn-toggle v-model="filterBranchType" density="compact" variant="outlined" color="primary" mandatory>
          <v-btn value="ALL" size="small">All</v-btn>
          <v-btn value="BankAccount" size="small">Bank Account</v-btn>
          <v-btn value="Custodian" size="small">Custodian</v-btn>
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
        <template #item.bankCode="{ item }">
          <v-chip size="x-small" color="secondary" variant="tonal" class="mi-mono">{{ item.bankCode }}</v-chip>
        </template>
        <template #item.branchType="{ item }">
          <div class="d-flex align-center ga-1 flex-wrap">
            <v-chip size="x-small" :color="item.branchType === 'Custodian' ? 'deep-purple' : 'info'" variant="tonal">
              {{ item.branchType }}
            </v-chip>
            <v-chip v-if="item.isDefault" size="x-small" color="success" variant="flat">Default</v-chip>
          </div>
        </template>
        <template #item.bankAccountNo="{ item }">
          <div class="text-caption">
            <div class="mi-mono">{{ item.bankAccountNo || '-' }}</div>
            <div class="text-medium-emphasis">{{ item.cityName || '-' }}</div>
          </div>
        </template>
        <template #item.contactCount="{ item }">
          <v-chip size="x-small" color="primary" variant="tonal" class="mi-mono">{{ item.contactCount }}</v-chip>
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
      :title="editingItem ? `Bank Branch — ${editingItem.code}` : 'New Bank Branch / Custodian'"
      subtitle="Switch between BankAccount (Treasury/Deposito) and Custodian mode; manage unlimited contact persons"
      icon="mdi-source-branch"
      max-width="880"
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
        <v-tab value="general" prepend-icon="mdi-bank-outline">Branch Profile</v-tab>
        <v-tab value="contacts" prepend-icon="mdi-card-account-phone-outline">
          Contacts ({{ form.contacts.length }})
        </v-tab>
      </v-tabs>

      <v-window v-model="modalTab">
        <v-window-item value="general">
          <v-row dense>
            <v-col cols="12" sm="4">
              <v-select
                v-model="form.branchType"
                :items="[
                  { title: 'Bank Account (Treasury / Deposito)', value: 'BankAccount' },
                  { title: 'Custodian Bank', value: 'Custodian' },
                ]"
                label="Branch Type *"
                variant="outlined"
                density="compact"
                :disabled="isReadOnly"
              />
            </v-col>
            <v-col cols="12" sm="8">
              <v-autocomplete
                v-model="form.bankId"
                :items="lookups?.banks ?? []"
                :item-title="(b: MiLookupOption) => `${b.code} — ${b.name}`"
                item-value="id"
                label="Parent Bank *"
                variant="outlined"
                density="compact"
                :disabled="isReadOnly"
              />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.code" label="Branch Code *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="8">
              <v-text-field v-model="form.name" label="Branch / Custodian Name *" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="5">
              <v-text-field v-model="form.bankAccountNo" label="Account / Custody No" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="7">
              <v-text-field v-model="form.bankAccountName" label="Account / Custody Name" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <template v-if="!isCustodian">
              <v-col cols="12" sm="4">
                <v-text-field v-model="form.ptpCode" label="PTP Branch Code" variant="outlined" density="compact" :disabled="isReadOnly" />
              </v-col>
              <v-col cols="12" sm="5">
                <v-select
                  v-model="form.interestDaysType"
                  :items="interestDaysOptions"
                  item-title="label"
                  item-value="code"
                  label="Interest Day Basis *"
                  variant="outlined"
                  density="compact"
                  :disabled="isReadOnly"
                />
              </v-col>
              <v-col cols="12" sm="3" class="d-flex align-center">
                <v-switch v-model="form.isDefault" label="Default Branch" color="success" density="compact" hide-details :disabled="isReadOnly" />
              </v-col>
            </template>
            <v-col v-else cols="12">
              <v-alert type="info" variant="tonal" density="compact" class="mb-2">
                Custodian mode hides Treasury-only fields (PTP Code, Interest Day Basis, Default Branch) per ClientCode 00 rules.
              </v-alert>
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.cityName" label="City" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="5">
              <v-text-field v-model="form.contactPerson" label="Primary PIC Summary" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12" sm="3" class="d-flex align-center">
              <v-switch v-model="form.isEnabled" label="Active / Enabled" color="primary" density="compact" hide-details :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12">
              <v-textarea v-model="form.address" label="Branch Address" rows="2" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
            <v-col cols="12">
              <v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" />
            </v-col>
          </v-row>
        </v-window-item>

        <v-window-item value="contacts">
          <div class="d-flex align-center justify-space-between mb-3">
            <div class="text-caption text-medium-emphasis">
              Normalized contact directory (replaces legacy Attn1–3 / Phone1–3 / Fax1–3 / Email1–3 columns).
            </div>
            <v-btn v-if="!isReadOnly" size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="addContactRow">
              Add Contact
            </v-btn>
          </div>

          <v-card v-for="(c, idx) in form.contacts" :key="idx" variant="outlined" class="pa-3 mb-2">
            <v-row dense align="center">
              <v-col cols="12" sm="4">
                <v-text-field v-model="c.contactName" label="Contact Name *" variant="outlined" density="compact" hide-details :disabled="isReadOnly" />
              </v-col>
              <v-col cols="12" sm="4">
                <v-text-field v-model="c.attn" label="Attn / Desk" variant="outlined" density="compact" hide-details :disabled="isReadOnly" />
              </v-col>
              <v-col cols="12" sm="4" class="d-flex align-center justify-space-between">
                <v-checkbox v-model="c.isPrimary" label="Primary" density="compact" hide-details :disabled="isReadOnly" />
                <v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="removeContactRow(idx)" />
              </v-col>
              <v-col cols="12" sm="4" class="mt-2">
                <v-text-field v-model="c.phone" label="Phone" variant="outlined" density="compact" hide-details :disabled="isReadOnly" />
              </v-col>
              <v-col cols="12" sm="4" class="mt-2">
                <v-text-field v-model="c.fax" label="Fax" variant="outlined" density="compact" hide-details :disabled="isReadOnly" />
              </v-col>
              <v-col cols="12" sm="4" class="mt-2">
                <v-text-field v-model="c.email" label="Email" variant="outlined" density="compact" hide-details :disabled="isReadOnly" />
              </v-col>
            </v-row>
          </v-card>

          <v-alert v-if="form.contacts.length === 0" type="info" variant="tonal" density="compact">
            No contacts added yet. Click "Add Contact" to attach PIC details for this branch.
          </v-alert>
        </v-window-item>
      </v-window>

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
      :target-label="promptIsBulk ? `${selectedIds.length} selected branch(es)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
