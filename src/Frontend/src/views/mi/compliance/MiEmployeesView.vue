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
import type { ExpiringEmployeeLicense, MiClientComplianceLookups, MiEmployee } from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiEmployee[]>([])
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
const editingItem = ref<MiEmployee | null>(null)
const defaultForm = () => ({
  code: '', name: '', nik: '', npwp: '', genderCode: 'M', birthDate: null as string | null,
  maritalStatusCode: '', childrenCount: 0, addressKtp: '', addressDomicile: '',
  bpjsTkNo: '', bpjsKesNo: '', bankAccountNo: '', positionCode: null as string | null,
  otherPosition: '', chiefCode: null as string | null, departmentId: null as string | null,
  officeId: null as string | null, subRedempCode: '', dateOfWork: null as string | null,
  skNumber: '', skDate: null as string | null, skExpiredDate: null as string | null,
  skFormatCode: null as string | null, licenseName: '', licenseExpiredDate: null as string | null,
  licenseStatusCode: 'ACTIVE' as string | null, bitReportToOjk: true, remarks: '',
})
const form = ref(defaultForm())

const expiringOpen = ref(false)
const expiringLoading = ref(false)
const expiringWithinDays = ref(90)
const expiringList = ref<ExpiringEmployeeLicense[]>([])

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiEmployee | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.code.trim() && !!form.value.name.trim())
const mv = (cat: string) => lookups.value?.masterValues?.[cat] ?? []

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Employee', key: 'code', width: '210px' },
  { title: 'Office / Dept', key: 'officeCode', width: '145px' },
  { title: 'Position / OJK', key: 'positionCode', width: '155px' },
  { title: 'SK & License Expiry', key: 'skExpiredDate', width: '185px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchLookups = async () => {
  try {
    const { data } = await api.get<ApiResponse<MiClientComplianceLookups>>('/mi/compliance/lookups')
    lookups.value = data.data
  } catch { /* ignore */ }
}

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiEmployee>>>('/mi/compliance/employees', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Employees', 'error')
  } finally {
    loading.value = false
  }
}

const checkExpiringLicenses = async () => {
  expiringOpen.value = true
  expiringLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<ExpiringEmployeeLicense[]>>('/mi/compliance/employees/expiring', {
      params: { withinDays: expiringWithinDays.value },
    })
    expiringList.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to check expiring SK/Licenses', 'error')
  } finally {
    expiringLoading.value = false
  }
}

const openCreate = () => { editingItem.value = null; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiEmployee) => {
  editingItem.value = item
  form.value = {
    code: item.code, name: item.name, nik: item.nik ?? '', npwp: item.npwp ?? '',
    genderCode: item.genderCode ?? 'M', birthDate: item.birthDate ?? null,
    maritalStatusCode: item.maritalStatusCode ?? '', childrenCount: item.childrenCount,
    addressKtp: item.addressKtp ?? '', addressDomicile: item.addressDomicile ?? '',
    bpjsTkNo: item.bpjsTkNo ?? '', bpjsKesNo: item.bpjsKesNo ?? '', bankAccountNo: item.bankAccountNo ?? '',
    positionCode: item.positionCode ?? null, otherPosition: item.otherPosition ?? '',
    chiefCode: item.chiefCode ?? null, departmentId: item.departmentId ?? null, officeId: item.officeId ?? null,
    subRedempCode: item.subRedempCode ?? '', dateOfWork: item.dateOfWork ?? null,
    skNumber: item.skNumber ?? '', skDate: item.skDate ?? null, skExpiredDate: item.skExpiredDate ?? null,
    skFormatCode: item.skFormatCode ?? null, licenseName: item.licenseName ?? '',
    licenseExpiredDate: item.licenseExpiredDate ?? null, licenseStatusCode: item.licenseStatusCode ?? 'ACTIVE',
    bitReportToOjk: item.bitReportToOjk, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = {
      ...form.value,
      birthDate: form.value.birthDate || null,
      dateOfWork: form.value.dateOfWork || null,
      skDate: form.value.skDate || null,
      skExpiredDate: form.value.skExpiredDate || null,
      licenseExpiredDate: form.value.licenseExpiredDate || null,
      submitImmediately,
    }
    if (editingItem.value) {
      await api.put(`/mi/compliance/employees/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/employees/${editingItem.value.id}/submit`, { remarks: null })
    } else {
      await api.post('/mi/compliance/employees', payload)
    }
    snackbar.notify(submitImmediately ? 'Employee saved & submitted.' : 'Employee saved as Draft.')
    dialogOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const deleteDraft = async (item: MiEmployee) => {
  if (!confirm(`Delete draft Employee ${item.code}?`)) return
  try {
    await api.delete(`/mi/compliance/employees/${item.id}`)
    snackbar.notify('Draft employee deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiEmployee, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/employees/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/employees/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Employee ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    promptLoading.value = false
  }
}

watch([activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(async () => { await fetchLookups(); await fetchList() })
</script>

<template>
  <div>
    <MiMasterHeader
      title="Employee & Officer"
      subtitle="MI officers, WMI / WAPERD licenses, SK appointment tracking, OJK reporting flags & 90-day expiry alert"
      icon="mdi-badge-account-outline"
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
    >
      <template #extra-actions>
        <v-btn variant="tonal" color="warning" size="small" prepend-icon="mdi-calendar-alert-outline" @click="checkExpiringLicenses">
          Check Expiring SK / License
        </v-btn>
      </template>
    </MiMasterHeader>

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="headers" :items="items" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.code="{ item }">
          <div>
            <span class="mi-mono font-weight-bold text-primary">{{ item.code }}</span>
            <div class="text-caption">{{ item.name }}</div>
          </div>
        </template>
        <template #item.officeCode="{ item }">
          <div class="text-caption">
            <div>{{ item.officeCode || '—' }}</div>
            <div class="text-medium-emphasis">{{ item.departmentCode || '' }}</div>
          </div>
        </template>
        <template #item.positionCode="{ item }">
          <div class="d-flex ga-1 flex-wrap align-center">
            <v-chip v-if="item.positionCode" size="x-small" color="info" variant="tonal">{{ item.positionCode }}</v-chip>
            <v-chip v-if="item.bitReportToOjk" size="x-small" color="primary" variant="outlined">OJK</v-chip>
          </div>
        </template>
        <template #item.skExpiredDate="{ item }">
          <div class="mi-mono text-caption">
            <div>SK: {{ item.skExpiredDate || '—' }}</div>
            <div class="text-medium-emphasis">{{ item.licenseName || 'Lic' }}: {{ item.licenseExpiredDate || '—' }}</div>
          </div>
        </template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions
            :item="item" permission-prefix="MI.ClientCompliance"
            @edit="openEdit(item)" @delete="deleteDraft(item)"
            @workflow="openWorkflowPrompt(item, $event)"
            @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Employee — ${editingItem.code}` : 'New Employee / Officer'"
      icon="mdi-badge-account-outline" max-width="960"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="3"><v-text-field v-model="form.code" label="Employee Code *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="6"><v-text-field v-model="form.name" label="Full Name *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="3"><v-switch v-model="form.bitReportToOjk" label="Report to OJK" color="primary" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.nik" label="NIK (KTP)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.npwp" label="NPWP" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.birthDate" type="date" label="Birth Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-autocomplete v-model="form.officeId" :items="lookups?.offices ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Office / Branch" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-autocomplete v-model="form.departmentId" :items="lookups?.departments ?? []" :item-title="(x: any) => `${x.code} — ${x.name}`" item-value="id" label="Department" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.positionCode" :items="mv('CustomerPosition')" item-title="label" item-value="code" label="Position" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.skNumber" label="SK Number" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.skDate" type="date" label="SK Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.skExpiredDate" type="date" label="SK Expired Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.licenseName" label="OJK License (WMI / WAPERD)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.licenseExpiredDate" type="date" label="License Expired Date" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-select v-model="form.licenseStatusCode" :items="mv('LicenseStatus')" item-title="label" item-value="code" label="License Status" clearable variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.bpjsTkNo" label="BPJS TK No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.bpjsKesNo" label="BPJS Kesehatan No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12" sm="4"><v-text-field v-model="form.bankAccountNo" label="Bank Account No" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>
      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <v-dialog v-model="expiringOpen" max-width="760">
      <v-card class="materio-card">
        <v-card-title class="d-flex align-center justify-space-between pa-4">
          <div class="d-flex align-center ga-2">
            <v-icon color="warning">mdi-calendar-alert-outline</v-icon>
            <span>Expiring SK & OJK Licenses</span>
          </div>
          <div class="d-flex align-center ga-2">
            <v-text-field v-model.number="expiringWithinDays" type="number" min="1" max="365" label="Within Days" density="compact" variant="outlined" hide-details style="max-width: 120px" />
            <v-btn size="small" color="primary" variant="tonal" :loading="expiringLoading" @click="checkExpiringLicenses">Re-Check</v-btn>
          </div>
        </v-card-title>
        <v-divider />
        <v-card-text class="pa-4">
          <v-progress-linear v-if="expiringLoading" indeterminate color="warning" class="mb-3" />
          <v-alert v-else-if="expiringList.length === 0" type="success" variant="tonal" density="compact">
            No Approved employees have SK or OJK licenses expiring within {{ expiringWithinDays }} days.
          </v-alert>
          <v-table v-else density="compact">
            <thead>
              <tr>
                <th>Employee</th>
                <th>SK Number & Expiry</th>
                <th>License & Expiry</th>
                <th class="text-end">Days Left</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="e in expiringList" :key="e.id">
                <td><strong class="mi-mono">{{ e.code }}</strong> — {{ e.name }}</td>
                <td class="mi-mono text-caption">{{ e.skNumber || '—' }} ({{ e.skExpiredDate || '—' }})</td>
                <td class="mi-mono text-caption">{{ e.licenseName || '—' }} ({{ e.licenseExpiredDate || '—' }})</td>
                <td class="text-end">
                  <v-chip size="x-small" :color="e.daysUntilExpiry <= 0 ? 'error' : 'warning'" variant="flat">{{ e.daysUntilExpiry }}d</v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions class="justify-end pa-3">
          <v-btn variant="tonal" @click="expiringOpen = false">Close</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected employee(s)` : `${promptTarget?.code} — ${promptTarget?.name}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
