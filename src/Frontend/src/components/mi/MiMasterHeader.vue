<script setup lang="ts">
import type { ApprovalStatus } from '@/types/api'
import type { MiStatusCounts } from '@/types/miCoreMaster'
import type { WorkflowPromptAction } from './MiWorkflowPromptDialog.vue'

const props = withDefaults(
  defineProps<{
    title: string
    subtitle: string
    icon: string
    counts: MiStatusCounts
    activeStatus: ApprovalStatus | 'ALL'
    search: string
    selectedCount: number
    approvalStepCount?: number
    canCreate?: boolean
    canSubmit?: boolean
    canApprove?: boolean
    canVoid?: boolean
  }>(),
  {
    approvalStepCount: 1,
    canCreate: true,
    canSubmit: true,
    canApprove: true,
    canVoid: true,
  },
)

const emit = defineEmits<{
  (e: 'update:activeStatus', val: ApprovalStatus | 'ALL'): void
  (e: 'update:search', val: string): void
  (e: 'create'): void
  (e: 'refresh'): void
  (e: 'bulk', action: WorkflowPromptAction): void
  (e: 'clearSelection'): void
}>()

const tabs: { key: ApprovalStatus | 'ALL'; label: string; color: string }[] = [
  { key: 'ALL', label: 'All', color: 'primary' },
  { key: 'Approved', label: 'Approved', color: 'success' },
  { key: 'Pending', label: 'Pending', color: 'warning' },
  { key: 'Draft', label: 'Draft', color: 'secondary' },
  { key: 'Rejected', label: 'Rejected', color: 'error' },
  { key: 'Void', label: 'Void', color: 'deep-purple-lighten-1' },
]

const getCount = (key: ApprovalStatus | 'ALL') => {
  switch (key) {
    case 'ALL': return props.counts.total
    case 'Approved': return props.counts.approved
    case 'Pending': return props.counts.pending
    case 'Draft': return props.counts.draft
    case 'Rejected': return props.counts.rejected
    case 'Void': return props.counts.void
  }
}
</script>

<template>
  <div class="mb-5">
    <!-- Top Title & Primary Actions -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-4">
      <div class="d-flex align-center ga-3">
        <v-avatar color="primary" variant="tonal" size="46" rounded="lg">
          <v-icon :icon="icon" size="24" />
        </v-avatar>
        <div>
          <div class="d-flex align-center flex-wrap ga-2">
            <h1 class="text-h5 font-weight-bold">{{ title }}</h1>
            <v-chip size="x-small" color="primary" variant="tonal" prepend-icon="mdi-shield-check-outline">
              Full Approval ({{ approvalStepCount }}-Step)
            </v-chip>
          </div>
          <div class="text-body-2 text-medium-emphasis">{{ subtitle }}</div>
        </div>
      </div>

      <div class="d-flex flex-wrap align-center ga-2">
        <slot name="header-actions" />
        <v-btn icon variant="tonal" color="secondary" size="small" title="Refresh" @click="emit('refresh')">
          <v-icon size="18">mdi-refresh</v-icon>
        </v-btn>
        <v-btn
          v-if="canCreate"
          color="primary"
          variant="flat"
          prepend-icon="mdi-plus"
          @click="emit('create')"
        >
          New Record
        </v-btn>
      </div>
    </div>

    <!-- Status Filter Tabs + Search + Extra Filters -->
    <v-card class="materio-card pa-4">
      <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-3">
        <div class="d-flex flex-wrap ga-2">
          <v-btn
            v-for="t in tabs"
            :key="t.key"
            size="small"
            :variant="activeStatus === t.key ? 'flat' : 'tonal'"
            :color="activeStatus === t.key ? t.color : 'secondary'"
            class="text-none"
            @click="emit('update:activeStatus', t.key)"
          >
            {{ t.label }}
            <v-chip
              size="x-small"
              class="ms-2 font-weight-bold"
              :color="activeStatus === t.key ? 'white' : t.color"
              :variant="activeStatus === t.key ? 'flat' : 'tonal'"
            >
              {{ getCount(t.key) }}
            </v-chip>
          </v-btn>
        </div>

        <div class="d-flex flex-wrap align-center ga-2" style="min-width: 260px">
          <slot name="filters" />
          <v-text-field
            :model-value="search"
            prepend-inner-icon="mdi-magnify"
            placeholder="Search code, name, doc no..."
            density="compact"
            variant="outlined"
            hide-details
            clearable
            style="min-width: 240px"
            @update:model-value="emit('update:search', $event || '')"
          />
        </div>
      </div>

      <!-- Contextual Bulk Action Bar -->
      <v-expand-transition>
        <div v-if="selectedCount > 0" class="mi-bulk-bar d-flex flex-wrap align-center justify-space-between ga-3 mt-2">
          <div class="d-flex align-center ga-2">
            <v-chip color="primary" size="small" variant="flat" class="font-weight-bold">
              {{ selectedCount }} selected
            </v-chip>
            <span class="text-caption text-medium-emphasis">Apply bulk workflow action to selected rows:</span>
          </div>
          <div class="d-flex flex-wrap align-center ga-2">
            <v-btn v-if="canSubmit" size="small" color="primary" variant="tonal" prepend-icon="mdi-send-outline" @click="emit('bulk', 'SUBMIT')">
              Bulk Submit
            </v-btn>
            <v-btn v-if="canApprove" size="small" color="success" variant="flat" prepend-icon="mdi-check-all" @click="emit('bulk', 'APPROVE')">
              Bulk Approve
            </v-btn>
            <v-btn v-if="canApprove" size="small" color="error" variant="tonal" prepend-icon="mdi-close-circle-outline" @click="emit('bulk', 'REJECT')">
              Bulk Reject
            </v-btn>
            <v-btn v-if="canVoid" size="small" color="deep-purple" variant="tonal" prepend-icon="mdi-cancel" @click="emit('bulk', 'VOID')">
              Bulk Void
            </v-btn>
            <v-btn size="small" variant="text" color="secondary" @click="emit('clearSelection')">
              Clear
            </v-btn>
          </div>
        </div>
      </v-expand-transition>
    </v-card>
  </div>
</template>
