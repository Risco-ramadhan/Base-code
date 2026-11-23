<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type { DocumentsOverview, EmployeeDocumentItem } from '@/types/hrisTalent'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const companyFilter = ref<string | null>(null)
const onlyExpiringSoon = ref(false)
const search = ref('')

const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const data = ref<DocumentsOverview>({
  documentTypes: [],
  documents: [],
  totalCount: 0,
  verifiedCount: 0,
  expiringSoonCount: 0,
  expiredCount: 0,
})

const createDialog = ref(false)
const docForm = ref({
  employeeId: '',
  documentTypeId: '',
  documentNo: '',
  title: '',
  fileName: '',
  issueDate: new Date().toISOString().slice(0, 10),
  expiryDate: '' as string,
  notes: '',
})

const fetchOverview = async () => {
  loading.value = true
  try {
    const res = await api.get<ApiResponse<DocumentsOverview>>('/hris/documents', {
      params: {
        companyId: companyFilter.value || undefined,
        onlyExpiringSoon: onlyExpiringSoon.value || undefined,
        search: search.value || undefined,
      },
    })
    data.value = res.data.data
    if (data.value.documentTypes.length && !docForm.value.documentTypeId) {
      docForm.value.documentTypeId = data.value.documentTypes[0].id
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load documents', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, empRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
    ])
    org.value = orgRes.data.data
    employees.value = empRes.data.data.items
    if (employees.value.length) docForm.value.employeeId = employees.value[0].id
  } catch {
    // ignore
  }
}

const saveDocument = async () => {
  saving.value = true
  try {
    await api.post('/hris/documents', {
      ...docForm.value,
      expiryDate: docForm.value.expiryDate || null,
    })
    snackbar.notify('Document registered in digital vault.')
    createDialog.value = false
    docForm.value.documentNo = ''
    docForm.value.title = ''
    docForm.value.fileName = ''
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to register document', 'error')
  } finally {
    saving.value = false
  }
}

const toggleVerify = async (doc: EmployeeDocumentItem) => {
  try {
    await api.put(`/hris/documents/${doc.id}/verify`, { isVerified: !doc.isVerified })
    snackbar.notify(!doc.isVerified ? 'Document verified.' : 'Verification removed.')
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Verification failed', 'error')
  }
}

const deleteDoc = async (id: string) => {
  try {
    await api.delete(`/hris/documents/${id}`)
    snackbar.notify('Document removed.')
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const expiryChipColor = (status: string) => {
  if (status === 'Expired') return 'error'
  if (status === 'ExpiringSoon') return 'warning'
  if (status === 'Valid') return 'success'
  return 'secondary'
}

watch([companyFilter, onlyExpiringSoon], fetchOverview)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchOverview()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Employee Document Vault</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Centralized HR repository for PKWT/PKWTT contracts, legal IDs, certifications, and automated 60-day expiry alerts.
        </p>
      </div>
      <div class="d-flex align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          style="min-width: 220px"
        />
        <v-btn
          v-if="authStore.hasPermission('Hris.Documents.Manage')"
          color="primary"
          prepend-icon="mdi-file-upload-outline"
          @click="createDialog = true"
        >
          Register Document
        </v-btn>
      </div>
    </div>

    <!-- 4 Vault KPI Cards -->
    <v-row class="mb-5">
      <v-col cols="6" md="3">
        <v-card class="cursor-pointer" @click="onlyExpiringSoon = false">
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Total Documents</div>
              <div class="text-h5 font-weight-bold mt-1">{{ data.totalCount }}</div>
            </div>
            <v-avatar color="primary" variant="tonal" rounded><v-icon icon="mdi-file-cabinet" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">HR Verified</div>
              <div class="text-h5 font-weight-bold text-success mt-1">{{ data.verifiedCount }}</div>
            </div>
            <v-avatar color="success" variant="tonal" rounded><v-icon icon="mdi-check-decagram-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card
          :variant="onlyExpiringSoon ? 'tonal' : 'elevated'"
          :color="onlyExpiringSoon ? 'warning' : undefined"
          class="cursor-pointer"
          @click="onlyExpiringSoon = !onlyExpiringSoon"
        >
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Expiring ≤ 60 Days</div>
              <div class="text-h5 font-weight-bold text-warning mt-1">{{ data.expiringSoonCount }}</div>
            </div>
            <v-avatar color="warning" variant="tonal" rounded><v-icon icon="mdi-alert-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="cursor-pointer" @click="onlyExpiringSoon = true">
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Expired</div>
              <div class="text-h5 font-weight-bold text-error mt-1">{{ data.expiredCount }}</div>
            </div>
            <v-avatar color="error" variant="tonal" rounded><v-icon icon="mdi-clock-alert-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-card>
      <v-progress-linear v-if="loading" indeterminate color="primary" />
      <v-table hover>
        <thead>
          <tr>
            <th>Document &amp; File</th>
            <th>Employee &amp; Company</th>
            <th>Type</th>
            <th>Issue &amp; Expiry</th>
            <th>Verification</th>
            <th class="text-right">Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="d in data.documents" :key="d.id">
            <td class="py-2">
              <div class="font-weight-bold">{{ d.title }}</div>
              <div class="text-caption text-medium-emphasis">{{ d.documentNo }} • {{ d.fileName }}</div>
            </td>
            <td>
              <div class="font-weight-medium">{{ d.employeeName }} ({{ d.employeeNo }})</div>
              <div class="text-caption text-medium-emphasis">{{ d.companyName }}</div>
            </td>
            <td>
              <v-chip size="x-small" color="info" variant="tonal">{{ d.documentTypeName }}</v-chip>
            </td>
            <td>
              <div class="text-caption">Issued: {{ d.issueDate.slice(0, 10) }}</div>
              <v-chip :color="expiryChipColor(d.expiryStatus)" size="x-small" variant="tonal" class="mt-1">
                <span v-if="d.expiryDate">
                  Exp {{ d.expiryDate.slice(0, 10) }} ({{ d.daysUntilExpiry }}d)
                </span>
                <span v-else>No Expiry</span>
              </v-chip>
            </td>
            <td>
              <v-chip :color="d.isVerified ? 'success' : 'secondary'" size="small" variant="tonal">
                {{ d.isVerified ? 'Verified' : 'Unverified' }}
              </v-chip>
            </td>
            <td class="text-right">
              <div class="d-flex justify-end ga-1">
                <v-btn
                  v-if="authStore.hasPermission('Hris.Documents.Manage')"
                  :icon="d.isVerified ? 'mdi-shield-off-outline' : 'mdi-shield-check-outline'"
                  size="small"
                  variant="text"
                  :color="d.isVerified ? 'secondary' : 'success'"
                  :title="d.isVerified ? 'Unverify' : 'Verify'"
                  @click="toggleVerify(d)"
                />
                <v-btn
                  v-if="authStore.hasPermission('Hris.Documents.Manage')"
                  icon="mdi-delete-outline"
                  size="small"
                  variant="text"
                  color="error"
                  @click="deleteDoc(d.id)"
                />
              </div>
            </td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Register Document Dialog -->
    <v-dialog v-model="createDialog" max-width="540">
      <v-card>
        <v-card-title class="pa-5 pb-2">Register Employee Document</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="docForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
          <v-select v-model="docForm.documentTypeId" :items="data.documentTypes" item-title="name" item-value="id" label="Document Type" class="mb-3" />
          <v-row>
            <v-col cols="6"><v-text-field v-model="docForm.documentNo" label="Document No" /></v-col>
            <v-col cols="6"><v-text-field v-model="docForm.fileName" label="File Name (e.g. contract.pdf)" /></v-col>
            <v-col cols="12"><v-text-field v-model="docForm.title" label="Document Title" /></v-col>
            <v-col cols="6"><v-text-field v-model="docForm.issueDate" label="Issue Date" type="date" /></v-col>
            <v-col cols="6"><v-text-field v-model="docForm.expiryDate" label="Expiry Date (Optional)" type="date" /></v-col>
            <v-col cols="12"><v-textarea v-model="docForm.notes" label="Notes" rows="2" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveDocument">Save to Vault</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
