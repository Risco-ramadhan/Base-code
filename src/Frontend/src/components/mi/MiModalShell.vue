<script setup lang="ts">
import { computed } from 'vue'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import type { ApprovalStatus } from '@/types/api'

const props = withDefaults(
  defineProps<{
    modelValue: boolean
    title: string
    subtitle?: string
    icon?: string
    maxWidth?: number | string
    documentNumber?: string | null
    status?: ApprovalStatus | null
    currentStep?: number
    totalSteps?: number
    createdBy?: string | null
    createdAt?: string | null
    updatedBy?: string | null
    updatedAt?: string | null
    loading?: boolean
    readOnly?: boolean
  }>(),
  {
    icon: 'mdi-file-document-outline',
    maxWidth: 780,
    currentStep: 0,
    totalSteps: 0,
    loading: false,
    readOnly: false,
  },
)

const emit = defineEmits<{
  (e: 'update:modelValue', val: boolean): void
}>()

const auditText = computed(() => {
  if (!props.createdAt) return 'New draft record • Mandatory fields marked with *'
  const created = new Date(props.createdAt).toLocaleString()
  if (props.updatedAt) {
    return `Created by ${props.createdBy || 'system'} (${created}) • Updated by ${props.updatedBy || 'system'}`
  }
  return `Created by ${props.createdBy || 'system'} on ${created}`
})
</script>

<template>
  <v-dialog
    :model-value="modelValue"
    :max-width="maxWidth"
    persistent
    @update:model-value="emit('update:modelValue', $event)"
  >
    <v-card class="materio-card mi-modal-card">
      <!-- Sticky Header -->
      <div class="mi-modal-header d-flex align-center justify-space-between ga-3">
        <div class="d-flex align-center ga-3 min-w-0">
          <v-avatar color="primary" variant="tonal" size="40" rounded="lg">
            <v-icon :icon="icon" size="22" />
          </v-avatar>
          <div class="min-w-0">
            <div class="d-flex align-center flex-wrap ga-2">
              <span class="text-h6 font-weight-bold text-truncate">{{ title }}</span>
              <v-chip v-if="documentNumber" size="x-small" variant="outlined" class="mi-mono">
                {{ documentNumber }}
              </v-chip>
              <ApprovalStatusChip
                v-if="status"
                :status="status"
                :current-step="currentStep"
                :total-steps="totalSteps"
                size="x-small"
              />
            </div>
            <div v-if="subtitle" class="text-caption text-medium-emphasis text-truncate">
              {{ subtitle }}
            </div>
          </div>
        </div>
        <v-btn icon variant="text" size="small" :disabled="loading" @click="emit('update:modelValue', false)">
          <v-icon>mdi-close</v-icon>
        </v-btn>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <!-- Scrollable Body -->
      <div class="mi-modal-body">
        <v-alert
          v-if="readOnly && status && status !== 'Draft'"
          type="info"
          variant="tonal"
          density="compact"
          class="mb-4"
        >
          This record is in <strong>{{ status }}</strong> status and is read-only. Only <strong>Draft</strong> records can be modified.
        </v-alert>
        <slot />
      </div>

      <!-- Sticky Footer -->
      <div class="mi-modal-footer d-flex flex-wrap align-center justify-space-between ga-3">
        <div class="text-caption text-medium-emphasis">
          <v-icon size="14" class="me-1">mdi-shield-check-outline</v-icon>
          {{ auditText }}
        </div>
        <div class="d-flex align-center ga-2">
          <slot name="actions" />
        </div>
      </div>
    </v-card>
  </v-dialog>
</template>
