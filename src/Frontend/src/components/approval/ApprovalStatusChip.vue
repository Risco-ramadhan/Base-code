<script setup lang="ts">
import { computed } from 'vue'
import type { ApprovalStatus } from '@/types/api'

const props = withDefaults(
  defineProps<{
    status: ApprovalStatus
    currentStep?: number
    totalSteps?: number
    size?: 'x-small' | 'small' | 'default'
  }>(),
  {
    currentStep: 0,
    totalSteps: 0,
    size: 'small',
  },
)

const meta = computed(() => {
  switch (props.status) {
    case 'Draft':
      return { color: 'secondary', icon: 'mdi-file-edit-outline', label: 'Draft' }
    case 'Pending':
      return {
        color: 'warning',
        icon: 'mdi-clock-outline',
        label: props.totalSteps > 0 ? `Pending (${props.currentStep}/${props.totalSteps})` : 'Pending',
      }
    case 'Approved':
      return { color: 'success', icon: 'mdi-check-circle-outline', label: 'Approved' }
    case 'Rejected':
      return { color: 'error', icon: 'mdi-close-circle-outline', label: 'Rejected' }
    case 'Void':
      return { color: 'deep-purple-lighten-1', icon: 'mdi-cancel', label: 'Void' }
    default:
      return { color: 'secondary', icon: 'mdi-help-circle-outline', label: props.status }
  }
})
</script>

<template>
  <v-chip
    :size="size"
    :color="meta.color"
    variant="tonal"
    :prepend-icon="meta.icon"
    class="font-weight-semibold"
  >
    {{ meta.label }}
  </v-chip>
</template>
