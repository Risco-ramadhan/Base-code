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
import type { MiBulkActionResult, MiCompany, MiListResult, MiLookupOption, MiStatusCounts } from '@/types/miCoreMaster'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiCompany[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])
const currencyOptions = ref<MiLookupOption[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiCompany | null>(null)
const form = ref({
  code: '',
  name: '',
  npwp: '',
  noIDPJK: '',
  contactPerson: '',
  emailCP: '',
  phone: '',
  fax: '',
  address: '',
  directorOne: '',
  directorTwo: '',
  directorThree: '',
  mkbdCode: '',
  sinvestFundCode: '',
  ppeMinimalMKBD: 0,
  miMinimalMKBD: 0,
  defaultCurrencyId: null as string | null,
  isPrimary: false,
})

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiCompany | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const npwpError = computed(() => {
  if (!form.value.npwp.trim()) return ''
  const digits = form.value.npwp.replace(/\D/g, '')
  return digits.length === 15 || digits.length === 16 ? '' : 'NPWP must contain 15 or 16 numeric digits'
})
const emailError = computed(() => {
  if (!form.value.emailCP.trim()) return ''
  return /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(form.value.emailCP.trim()) ? '' : 'Invalid email format'
})
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim() && !npwpError.value && !emailError.value)

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '150px' },
  { title: 'Code & Company Name', key: 'name' },
  { title: 'NPWP / OJK License', key: 'npwp' },
  { title: 'MKBD / S-INVEST', key: 'mkbdCode' },
  { title: 'Default CCY', key: 'defaultCurrencyCode', width: '115px' },
  { title: 'Status', key: 'approvalStatus', width: '150px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const loadCurrencies = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiLookupOption[]>>('/mi/core/currencies/lookup')
    currencyOptions.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiCompany>>>('/mi/core/companies', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load companies', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingItem.value = null
  const idr = currencyOptions.value.find((c) => c.code === 'IDR')
  form.value = {
    code: '',
    name: '',
    npwp: '',
    noIDPJK: '',
    contactPerson: '',
    emailCP: '',
    phone: '',
    fax: '',
    address: '',
    directorOne: '',
    directorTwo: '',
    directorThree: '',
    mkbdCode: '',
    sinvestFundCode: '',
    ppeMinimalMKBD: 0,
    miMinimalMKBD: 0,
    defaultCurrencyId: idr?.id ?? null,
    isPrimary: false,
  }
  dialogOpen.value = true
}

const openEdit = (item: MiCompany) => {
  editingItem.value = item
  form.value = {
    code: item.code,
    name: item.name,
    npwp: item.npwp ?? '',
    noIDPJK: item.noIDPJK ?? '',
    contactPerson: item.contactPerson ?? '',
    emailCP: item.emailCP ?? '',
    phone: item.phone ?? '',
    fax: item.fax ?? '',
    address: item.address ?? '',
    directorOne: item.directorOne ?? '',
    directorTwo: item.directorTwo ?? '',
    directorThree: item.directorThree ?? '',
    mkbdCode: item.mkbdCode ?? '',
    sinvestFundCode: item.sinvestFundCode ?? '',
    ppeMinimalMKBD: item.ppeMinimalMKBD,
    miMinimalMKBD: item.miMinimalMKBD,
    defaultCurrencyId: item.defaultCurrencyId ?? null,
    isPrimary: item.isPrimary,
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      ppeMinimalMKBD: Number(form.value.ppeMinimalMKBD) || 0,
      miMinimalMKBD: Number(form.value.miMinimalMKBD) || 0,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/core/companies/${editingItem.value.id}`, payload)
      if (submitImmediately) {
        await api.post(`/mi/core/companies/${editingItem.value.id}/submit`, { remarks: null })
      }
      snackbar.notify(submitImmediately ? 'Company updated and submitted!' : 'Draft company updated.')
    } else {
      await api.post('/mi/core/companies', payload)
      snackbar.notify(submitImmediately ? 'Company created and submitted!' : 'Company saved as Draft.')
    }
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save company', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiCompany) => {
  if (!confirm(`Delete draft company ${item.code} — ${item.name}?`)) return
  try {
    await api.delete(`/mi/core/companies/${item.id}`)
    snackbar.notify('Draft company deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiCompany, action: WorkflowPromptAction) => {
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
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/core/companies/bulk', {
        ids: selectedIds.value,
        action: promptAction.value,
        remarks: remarks || null,
      })
      const r = data.data
      snackbar.notify(`Bulk ${promptAction.value}: ${r.succeededCount}/${r.totalRequested} succeeded.`, r.failedCount > 0 ? 'warning' : 'success')
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/core/companies/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Company ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

const openTimeline = (item: MiCompany) => {
  if (!item.approvalInstanceId) return
  timelineInstanceId.value = item.approvalInstanceId
  timelineOpen.value = true
}

watch([activeStatus, search], () => {
  page.value = 1
  fetchList()
})

onMounted(() => {
  loadCurrencies()
  fetchList()
})
</script>

<template>
  <div>
    <MiMasterHeader
      title="Company"
      subtitle="Asset Management (Manajer Investasi) legal profile, directors, OJK / MKBD & S-INVEST identity"
      icon="mdi-domain"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.CoreMaster.Create')"
      :can-submit="auth.hasPermission('MI.CoreMaster.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.CoreMaster.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    />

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

        <template #item.name="{ item }">
          <div class="d-flex align-center ga-2 py-2">
            <div>
              <div class="d-flex align-center ga-2">
                <span class="font-weight-semibold">{{ item.name }}</span>
                <v-chip v-if="item.isPrimary" size="x-small" color="primary" variant="flat">PRIMARY</v-chip>
              </div>
              <div class="text-caption text-medium-emphasis">
                Code: <strong class="mi-mono">{{ item.code }}</strong>
                <span v-if="item.contactPerson"> • CP: {{ item.contactPerson }}</span>
              </div>
            </div>
          </div>
        </template>

        <template #item.npwp="{ item }">
          <div class="text-body-2 mi-mono">{{ item.npwp || '—' }}</div>
          <div class="text-caption text-medium-emphasis">{{ item.noIDPJK || 'No OJK license' }}</div>
        </template>

        <template #item.mkbdCode="{ item }">
          <div class="text-body-2">MKBD: <strong>{{ item.mkbdCode || '—' }}</strong></div>
          <div class="text-caption text-medium-emphasis">S-INVEST: {{ item.sinvestFundCode || '—' }}</div>
        </template>

        <template #item.defaultCurrencyCode="{ item }">
          <v-chip size="x-small" color="info" variant="tonal" class="mi-mono font-weight-bold">
            {{ item.defaultCurrencyCode || '—' }}
          </v-chip>
        </template>

        <template #item.approvalStatus="{ item }">
          <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
        </template>

        <template #item.actions="{ item }">
          <MiRowActions
            :item="item"
            @edit="openEdit(item)"
            @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="openTimeline(item)"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Sticky Header & Footer Modal -->
    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Company — ${editingItem.code}` : 'New Company Profile'"
      subtitle="Legal entity, contacts, directors, and OJK / MKBD / S-INVEST regulatory codes"
      icon="mdi-domain"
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
      <div class="mi-section-box mb-4">
        <div class="text-caption font-weight-bold text-uppercase text-primary mb-3">
          1. Identity & Contact Information
        </div>
        <v-row dense>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.code" label="Company Code *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="8">
            <v-text-field v-model="form.name" label="Company Name *" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field
              v-model="form.npwp"
              label="NPWP (15–16 Digits)"
              :error-messages="npwpError"
              variant="outlined"
              density="comfortable"
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.noIDPJK" label="No ID PJK / OJK License" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-select
              v-model="form.defaultCurrencyId"
              :items="currencyOptions"
              item-title="code"
              item-value="id"
              label="Default Base Currency"
              variant="outlined"
              density="comfortable"
              clearable
              :disabled="isReadOnly"
            />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.contactPerson" label="Contact Person" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.emailCP" label="Email Contact Person" :error-messages="emailError" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="2">
            <v-text-field v-model="form.phone" label="Phone" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="2">
            <v-text-field v-model="form.fax" label="Fax" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12">
            <v-textarea v-model="form.address" label="Registered Address" rows="2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
        </v-row>
      </div>

      <div class="mi-section-box">
        <div class="text-caption font-weight-bold text-uppercase text-primary mb-3">
          2. Directors & Regulatory (MKBD / S-INVEST)
        </div>
        <v-row dense>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.directorOne" label="Director 1 (President Director)" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.directorTwo" label="Director 2" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="4">
            <v-text-field v-model="form.directorThree" label="Director 3" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field v-model="form.mkbdCode" label="MKBD Code" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field v-model="form.sinvestFundCode" label="S-INVEST MI Code" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field v-model.number="form.ppeMinimalMKBD" type="number" label="PPE Minimal MKBD" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12" sm="3">
            <v-text-field v-model.number="form.miMinimalMKBD" type="number" label="MI Minimal MKBD" variant="outlined" density="comfortable" :disabled="isReadOnly" />
          </v-col>
          <v-col cols="12">
            <v-switch
              v-model="form.isPrimary"
              color="primary"
              label="Set as Active Primary Company (displayed in global application footer; max 1 Approved primary)"
              hide-details
              :disabled="isReadOnly"
            />
          </v-col>
        </v-row>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">
          Save Draft
        </v-btn>
        <v-btn
          v-if="!isReadOnly && auth.hasPermission('MI.CoreMaster.Submit')"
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
      :target-label="promptIsBulk ? `${selectedIds.length} selected company record(s)` : `${promptTarget?.documentNumber} (${promptTarget?.code})`"
      :loading="promptLoading"
      @confirm="executeWorkflow"
    />

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
