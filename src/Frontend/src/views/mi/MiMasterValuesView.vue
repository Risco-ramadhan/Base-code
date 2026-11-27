<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type { MiMasterValue } from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const items = ref<MiMasterValue[]>([])
const types = ref<string[]>([])

const selectedType = ref<string | null>(null)
const selectedStatus = ref<string | null>(null)
const search = ref('')

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const dialog = ref(false)
const editingId = ref<string | null>(null)
const formRef = ref<any>(null)
const formError = ref('')

const defaultForm = () => ({
  typeCode: selectedType.value || 'COUNTRY',
  code: '',
  descOne: '',
  descTwo: '',
  priority: 1,
  score: null as number | null,
  isHighRisk: false,
  isActive: true,
  submitImmediately: true
})

const form = ref(defaultForm())

const reqRule = (label: string) => (v: any) =>
  (v !== null && v !== undefined && String(v).trim() !== '') || `${label} is required`
const nonNegRule = (v: any) => (v === null || v === '' || Number(v) >= 0) || 'Cannot be negative'

const approvedCount = computed(() => items.value.filter(x => x.workflow.approvalStatus === 'Approved' && x.isActive).length)
const highRiskCount = computed(() => items.value.filter(x => x.isHighRisk).length)

const loadAll = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (selectedType.value) params.typeCode = selectedType.value
    if (selectedStatus.value) params.status = selectedStatus.value
    if (search.value.trim()) params.search = search.value.trim()

    const [resItems, resTypes] = await Promise.all([
      api.get<ApiResponse<MiMasterValue[]>>('/mi/reference/master-values', { params }),
      api.get<ApiResponse<string[]>>('/mi/reference/master-values/types')
    ])
    items.value = resItems.data.data
    types.value = resTypes.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Master Values', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingId.value = null
  formError.value = ''
  form.value = defaultForm()
  dialog.value = true
}

const openEdit = (item: MiMasterValue) => {
  editingId.value = item.id
  formError.value = ''
  form.value = {
    typeCode: item.typeCode,
    code: item.code,
    descOne: item.descOne,
    descTwo: item.descTwo ?? '',
    priority: item.priority,
    score: item.score ?? null,
    isHighRisk: item.isHighRisk,
    isActive: item.isActive,
    submitImmediately: false
  }
  dialog.value = true
}

const saveItem = async () => {
  formError.value = ''
  if (formRef.value) {
    const { valid } = await formRef.value.validate()
    if (!valid) return
  }

  saving.value = true
  try {
    const payload = {
      ...form.value,
      score: form.value.score === ('' as any) ? null : form.value.score
    }
    if (editingId.value) {
      await api.put(`/mi/reference/master-values/${editingId.value}`, payload)
      snackbar.notify('Master Value updated.')
    } else {
      await api.post('/mi/reference/master-values', payload)
      snackbar.notify('Master Value created.')
    }
    dialog.value = false
    await loadAll()
  } catch (err: any) {
    formError.value = err?.response?.data?.message || 'Save failed'
    snackbar.notify(formError.value, 'error')
  } finally {
    saving.value = false
  }
}

const selectCategory = (t: string | null) => {
  selectedType.value = t
  loadAll()
}

const openTimeline = (id: string) => {
  timelineInstanceId.value = id
  timelineOpen.value = true
}

onMounted(loadAll)
</script>

<template>
  <div>
    <!-- Page Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Master Value Catalog</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Central dynamic lookup repository (Country, Bond Rating, KYC Risk, Occupation, Source of Fund, Industry &amp; Scoring) with Maker-Checker approval.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreate">New Master Value</v-btn>
      </div>
    </div>

    <!-- KPI Cards -->
    <v-row dense class="mb-5">
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Visible Entries</div>
              <div class="text-h5 font-weight-bold mt-1">{{ items.length }}</div>
            </div>
            <v-avatar color="primary" variant="tonal" rounded="lg" size="42"><v-icon>mdi-tag-multiple-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Lookup Categories</div>
              <div class="text-h5 font-weight-bold text-info mt-1">{{ types.length }}</div>
            </div>
            <v-avatar color="info" variant="tonal" rounded="lg" size="42"><v-icon>mdi-shape-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">Approved &amp; Active</div>
              <div class="text-h5 font-weight-bold text-success mt-1">{{ approvedCount }}</div>
            </div>
            <v-avatar color="success" variant="tonal" rounded="lg" size="42"><v-icon>mdi-check-decagram-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div>
              <div class="mi-kv-label">High-Risk Flagged</div>
              <div class="text-h5 font-weight-bold text-error mt-1">{{ highRiskCount }}</div>
            </div>
            <v-avatar color="error" variant="tonal" rounded="lg" size="42"><v-icon>mdi-shield-alert-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Main Catalog Card -->
    <v-card class="materio-card pa-5">
      <!-- Category Quick Chips -->
      <div class="d-flex flex-wrap align-center ga-2 mb-4">
        <v-chip
          size="small"
          :color="!selectedType ? 'primary' : undefined"
          :variant="!selectedType ? 'flat' : 'tonal'"
          @click="selectCategory(null)"
        >
          All Categories
        </v-chip>
        <v-chip
          v-for="t in types"
          :key="t"
          size="small"
          :color="selectedType === t ? 'primary' : undefined"
          :variant="selectedType === t ? 'flat' : 'tonal'"
          @click="selectCategory(t)"
        >
          {{ t }}
        </v-chip>
      </div>

      <!-- Filter Bar -->
      <div class="d-flex flex-wrap align-center ga-3 mb-4">
        <v-select
          v-model="selectedType"
          :items="types"
          label="Type Category"
          clearable
          density="compact"
          variant="outlined"
          hide-details
          style="max-width: 240px"
          @update:model-value="loadAll"
        />
        <v-select
          v-model="selectedStatus"
          :items="['Draft', 'Submitted', 'InReview', 'Approved', 'Rejected']"
          label="Workflow Status"
          clearable
          density="compact"
          variant="outlined"
          hide-details
          style="max-width: 190px"
          @update:model-value="loadAll"
        />
        <v-text-field
          v-model="search"
          label="Search Code / DescOne / DescTwo"
          prepend-inner-icon="mdi-magnify"
          density="compact"
          variant="outlined"
          hide-details
          style="max-width: 300px"
          @keyup.enter="loadAll"
        />
        <v-btn variant="tonal" color="primary" size="small" @click="loadAll">Filter</v-btn>
      </div>

      <!-- Freedcamp [65520382] Column Order: ID | Type | Code | DescOne | DescTwo | Priority | Score | HighRisk | Status | Actions -->
      <v-table density="comfortable" class="mi-data-table border rounded-lg">
        <thead>
          <tr>
            <th>ID</th>
            <th>Type</th>
            <th>Code</th>
            <th>DescOne</th>
            <th>DescTwo</th>
            <th class="text-right">Priority</th>
            <th class="text-right">Score</th>
            <th>HighRisk</th>
            <th>Status</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="item in items" :key="item.id">
            <td class="text-caption font-weight-medium text-medium-emphasis">{{ item.workflow.documentNumber }}</td>
            <td><v-chip size="x-small" color="info" variant="tonal" class="font-weight-semibold">{{ item.typeCode }}</v-chip></td>
            <td class="font-weight-bold text-primary">{{ item.code }}</td>
            <td class="font-weight-medium">{{ item.descOne }}</td>
            <td class="text-caption text-medium-emphasis">{{ item.descTwo || '-' }}</td>
            <td class="text-right font-weight-medium">{{ item.priority }}</td>
            <td class="text-right font-weight-semibold">{{ item.score !== null && item.score !== undefined ? Number(item.score).toFixed(2) : '-' }}</td>
            <td>
              <v-chip v-if="item.isHighRisk" size="x-small" color="error" variant="flat">High Risk</v-chip>
              <v-chip v-else size="x-small" color="success" variant="tonal">Normal</v-chip>
            </td>
            <td>
              <div class="d-flex align-center ga-1">
                <ApprovalStatusChip :status="item.workflow.approvalStatus" :current-step="item.workflow.currentStepOrder" :total-steps="item.workflow.totalSteps" />
                <v-chip v-if="!item.isActive" size="x-small" color="secondary" variant="outlined">Inactive</v-chip>
              </div>
            </td>
            <td>
              <div class="d-flex align-center ga-1">
                <v-tooltip v-if="item.workflow.isEditable" text="Edit Draft Master Value">
                  <template #activator="{ props: tp }">
                    <v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEdit(item)" />
                  </template>
                </v-tooltip>
                <MiWorkflowActions :workflow="item.workflow" :endpoint-base="`/mi/reference/master-values/${item.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
              </div>
            </td>
          </tr>
          <tr v-if="!loading && items.length === 0">
            <td colspan="10" class="text-center py-6 text-medium-emphasis">No master value entries matched your filter.</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Create / Edit Master Value Dialog -->
    <v-dialog v-model="dialog" max-width="640" persistent>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex align-center justify-space-between">
          <div class="d-flex align-center ga-3">
            <v-avatar color="primary" variant="tonal" rounded="lg" size="40"><v-icon>mdi-tag-multiple-outline</v-icon></v-avatar>
            <div>
              <div class="text-h6 font-weight-bold" style="line-height: 1.2">
                {{ editingId ? 'Edit Draft Master Value' : 'New Master Value Entry' }}
              </div>
              <div class="text-caption text-medium-emphasis">Standardized lookup entry with Priority, Risk Score &amp; HighRisk flag</div>
            </div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="dialog = false" />
        </div>

        <v-card-text class="mi-dialog-body">
          <v-alert v-if="formError" type="error" variant="tonal" density="compact" class="mb-4" closable @click:close="formError = ''">
            {{ formError }}
          </v-alert>
          <v-form ref="formRef">
            <div class="mi-section-card">
              <div class="mi-section-title">
                <div class="mi-section-title-left">
                  <span class="mi-section-icon"><v-icon size="16">mdi-key-outline</v-icon></span>
                  <span>Lookup Key &amp; Descriptions</span>
                </div>
              </div>
              <v-row>
                <v-col cols="12" md="6">
                  <v-combobox
                    v-model="form.typeCode"
                    :items="types"
                    label="Type Category *"
                    :rules="[reqRule('Type')]"
                    hint="Select existing or enter a new category (e.g. COUNTRY, BOND_RATING)"
                    persistent-hint
                    variant="outlined"
                    density="compact"
                  />
                </v-col>
                <v-col cols="12" md="6">
                  <v-text-field v-model="form.code" label="Code *" :rules="[reqRule('Code')]" variant="outlined" density="compact" />
                </v-col>
                <v-col cols="12">
                  <v-text-field v-model="form.descOne" label="DescOne (Primary Label) *" :rules="[reqRule('DescOne')]" variant="outlined" density="compact" />
                </v-col>
                <v-col cols="12">
                  <v-text-field v-model="form.descTwo" label="DescTwo (Secondary / English / ISO-3)" variant="outlined" density="compact" />
                </v-col>
              </v-row>
            </div>

            <div class="mi-section-card">
              <div class="mi-section-title">
                <div class="mi-section-title-left">
                  <span class="mi-section-icon"><v-icon size="16">mdi-shield-check-outline</v-icon></span>
                  <span>Ordering, AML/Risk Score &amp; Flags</span>
                </div>
              </div>
              <v-row>
                <v-col cols="12" md="6">
                  <v-text-field v-model.number="form.priority" type="number" label="Priority (Sort Rank) *" :rules="[nonNegRule]" variant="outlined" density="compact" />
                </v-col>
                <v-col cols="12" md="6">
                  <v-text-field v-model.number="form.score" type="number" step="0.01" label="Score (AML / Rating Weight)" :rules="[nonNegRule]" variant="outlined" density="compact" />
                </v-col>
                <v-col cols="12" md="6">
                  <div class="mi-flag-tile">
                    <div>
                      <div class="text-body-2 font-weight-semibold text-error">High Risk</div>
                      <div class="text-caption text-medium-emphasis">Flags EDD / Compliance warning</div>
                    </div>
                    <v-switch v-model="form.isHighRisk" color="error" density="compact" hide-details />
                  </div>
                </v-col>
                <v-col cols="12" md="6">
                  <div class="mi-flag-tile">
                    <div>
                      <div class="text-body-2 font-weight-semibold">Active Status</div>
                      <div class="text-caption text-medium-emphasis">Available in lookup dropdowns</div>
                    </div>
                    <v-switch v-model="form.isActive" color="success" density="compact" hide-details />
                  </div>
                </v-col>
              </v-row>
              <v-switch v-model="form.submitImmediately" label="Submit immediately for Maker-Checker approval" color="primary" hide-details class="mt-2" />
            </div>
          </v-form>
        </v-card-text>

        <v-card-actions class="mi-dialog-footer justify-end ga-2">
          <v-btn variant="text" @click="dialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-content-save-outline" :loading="saving" @click="saveItem">
            {{ editingId ? 'Update Draft' : 'Save Master Value' }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
