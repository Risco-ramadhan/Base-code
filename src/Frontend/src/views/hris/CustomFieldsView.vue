<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type { ApiResponse, CustomFieldDefinition } from '@/types/api'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const items = ref<CustomFieldDefinition[]>([])

const dialogOpen = ref(false)
const editing = ref<CustomFieldDefinition | null>(null)
const form = ref({
  entityType: 'Employee',
  fieldKey: '',
  label: '',
  sectionName: 'Additional Information',
  dataType: 'Text',
  optionsText: '',
  isRequired: false,
  isVisibleInList: false,
  sortOrder: 10,
  isActive: true,
})

const dataTypes = ['Text', 'Number', 'Date', 'Select', 'Boolean']

const fetchFields = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<CustomFieldDefinition[]>>('/hris/custom-fields', {
      params: { entityType: 'Employee', includeInactive: true },
    })
    items.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load custom fields'), 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editing.value = null
  form.value = {
    entityType: 'Employee',
    fieldKey: '',
    label: '',
    sectionName: 'Additional Information',
    dataType: 'Text',
    optionsText: '',
    isRequired: false,
    isVisibleInList: false,
    sortOrder: (items.value.length + 1) * 10,
    isActive: true,
  }
  dialogOpen.value = true
}

const openEdit = (item: CustomFieldDefinition) => {
  editing.value = item
  form.value = {
    entityType: item.entityType,
    fieldKey: item.fieldKey,
    label: item.label,
    sectionName: item.sectionName,
    dataType: item.dataType,
    optionsText: item.options.join(', '),
    isRequired: item.isRequired,
    isVisibleInList: item.isVisibleInList,
    sortOrder: item.sortOrder,
    isActive: item.isActive,
  }
  dialogOpen.value = true
}

const save = async () => {
  saving.value = true
  const options =
    form.value.dataType === 'Select'
      ? form.value.optionsText
          .split(',')
          .map((s) => s.trim())
          .filter(Boolean)
      : []

  try {
    if (editing.value) {
      await api.put(`/hris/custom-fields/${editing.value.id}`, {
        label: form.value.label,
        sectionName: form.value.sectionName,
        dataType: form.value.dataType,
        options,
        isRequired: form.value.isRequired,
        isVisibleInList: form.value.isVisibleInList,
        sortOrder: Number(form.value.sortOrder) || 10,
        isActive: form.value.isActive,
      })
      snackbar.notify('Custom field updated.')
    } else {
      await api.post('/hris/custom-fields', {
        entityType: form.value.entityType,
        fieldKey: form.value.fieldKey,
        label: form.value.label,
        sectionName: form.value.sectionName,
        dataType: form.value.dataType,
        options,
        isRequired: form.value.isRequired,
        isVisibleInList: form.value.isVisibleInList,
        sortOrder: Number(form.value.sortOrder) || 10,
        isActive: form.value.isActive,
      })
      snackbar.notify('Custom field created.')
    }
    dialogOpen.value = false
    await fetchFields()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save custom field'), 'error')
  } finally {
    saving.value = false
  }
}

const remove = async (item: CustomFieldDefinition) => {
  if (!confirm(`Delete custom field "${item.label}" (${item.fieldKey})?`)) return
  try {
    await api.delete(`/hris/custom-fields/${item.id}`)
    snackbar.notify('Custom field deleted.')
    await fetchFields()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to delete custom field'), 'error')
  }
}

onMounted(fetchFields)
</script>

<template>
  <div>
    <PageHeader
      title="Custom Fields"
      subtitle="Define client-specific employee attributes without modifying database columns or deploying code."
    >
      <template #actions>
        <v-btn color="primary" size="small" prepend-icon="mdi-plus" @click="openCreate">
          New Field
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface">
      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <v-table v-if="items.length > 0">
        <thead>
          <tr>
            <th>Field Key &amp; Label</th>
            <th>Section</th>
            <th>Data Type</th>
            <th>Options / Constraints</th>
            <th>Status</th>
            <th class="text-end">Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="item in items" :key="item.id">
            <td class="py-3">
              <div class="text-body-2 font-weight-medium">{{ item.label }}</div>
              <div class="eb-mono text-caption text-medium-emphasis">{{ item.fieldKey }}</div>
            </td>
            <td class="text-body-2">{{ item.sectionName }}</td>
            <td>
              <span class="eb-status-badge eb-status-badge--sm">{{ item.dataType }}</span>
            </td>
            <td class="text-caption text-medium-emphasis">
              <div v-if="item.options.length > 0">{{ item.options.join(', ') }}</div>
              <div>
                <span v-if="item.isRequired" class="font-weight-medium text-error">Required</span>
                <span v-else>Optional</span>
                <span v-if="item.isVisibleInList"> · Shown in list</span>
              </div>
            </td>
            <td>
              <span class="eb-status-badge eb-status-badge--sm">
                <span
                  class="eb-status-dot"
                  :style="{ backgroundColor: item.isActive ? 'rgb(var(--v-theme-success))' : '#71717A' }"
                />
                <span>{{ item.isActive ? 'Active' : 'Inactive' }}</span>
              </span>
            </td>
            <td class="text-end text-no-wrap">
              <v-btn icon size="small" variant="text" @click="openEdit(item)" title="Edit">
                <v-icon size="17">mdi-pencil-outline</v-icon>
              </v-btn>
              <v-btn icon size="small" variant="text" color="error" @click="remove(item)" title="Delete">
                <v-icon size="17">mdi-delete-outline</v-icon>
              </v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>

      <EmptyState
        v-else-if="!loading"
        icon="mdi-form-textbox"
        title="No custom fields configured"
        description="Add custom fields to capture industry-specific employee data such as uniform sizes, licenses, or safety certifications."
        action-label="New Field"
        @action="openCreate"
      />
    </v-card>

    <v-dialog v-model="dialogOpen" max-width="520" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">
            {{ editing ? 'Edit Custom Field' : 'New Custom Field' }}
          </div>
          <v-btn icon variant="text" size="x-small" @click="dialogOpen = false">
            <v-icon size="18">mdi-close</v-icon>
          </v-btn>
        </div>

        <v-form @submit.prevent="save">
          <v-row dense>
            <v-col cols="12" sm="6">
              <v-text-field
                v-model="form.fieldKey"
                label="Field Key (snake_case)"
                placeholder="e.g. forklift_license_no"
                :disabled="Boolean(editing)"
                required
              />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.label" label="Display Label" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.sectionName" label="Form Section" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.dataType" :items="dataTypes" label="Data Type" required />
            </v-col>
            <v-col v-if="form.dataType === 'Select'" cols="12">
              <v-text-field
                v-model="form.optionsText"
                label="Allowed Options (comma separated)"
                placeholder="S, M, L, XL, XXL"
              />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="form.sortOrder" label="Sort Order" type="number" />
            </v-col>
            <v-col cols="12" sm="6" class="d-flex align-center">
              <v-switch v-model="form.isActive" label="Active" color="primary" hide-details />
            </v-col>
            <v-col cols="12" sm="6">
              <v-switch v-model="form.isRequired" label="Required field" color="primary" hide-details />
            </v-col>
            <v-col cols="12" sm="6">
              <v-switch v-model="form.isVisibleInList" label="Show in directory" color="primary" hide-details />
            </v-col>
          </v-row>

          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="dialogOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Field</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
