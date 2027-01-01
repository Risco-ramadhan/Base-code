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
      return { dot: 'rgb(var(--v-theme-secondary))', label: 'Draft' }
    case 'Pending':
      return {
        dot: 'rgb(var(--v-theme-warning))',
        label: props.totalSteps > 0 ? `Pending · ${props.currentStep}/${props.totalSteps}` : 'Pending',
      }
    case 'Approved':
      return { dot: 'rgb(var(--v-theme-success))', label: 'Approved' }
    case 'Rejected':
      return { dot: 'rgb(var(--v-theme-error))', label: 'Rejected' }
    case 'Void':
      return { dot: '#71717A', label: 'Void' }
    default:
      return { dot: 'rgb(var(--v-theme-secondary))', label: props.status }
  }
})
</script>

<template>
  <span class="eb-status-badge eb-tabular" :class="{ 'eb-status-badge--sm': size === 'x-small' }">
    <span class="eb-status-dot" :style="{ backgroundColor: meta.dot }" />
    <span>{{ meta.label }}</span>
  </span>
</template>
