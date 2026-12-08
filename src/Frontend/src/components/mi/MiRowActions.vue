<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import type { MiWorkflowBase } from '@/types/miCoreMaster'
import type { WorkflowPromptAction } from './MiWorkflowPromptDialog.vue'

const props = withDefaults(defineProps<{
  item: MiWorkflowBase
  permissionPrefix?: string
}>(), {
  permissionPrefix: 'MI.CoreMaster',
})

const emit = defineEmits<{
  (e: 'edit'): void
  (e: 'delete'): void
  (e: 'workflow', action: WorkflowPromptAction): void
  (e: 'timeline'): void
}>()

const auth = useAuthStore()
</script>

<template>
  <div class="d-flex align-center justify-end ga-1 flex-nowrap">
    <v-btn
      icon
      size="x-small"
      variant="text"
      :color="item.approvalStatus === 'Draft' ? 'primary' : 'secondary'"
      :title="item.approvalStatus === 'Draft' ? 'Edit Draft' : 'View Detail'"
      @click="emit('edit')"
    >
      <v-icon size="18">{{ item.approvalStatus === 'Draft' ? 'mdi-pencil-outline' : 'mdi-eye-outline' }}</v-icon>
    </v-btn>

    <v-btn
      v-if="item.approvalStatus === 'Draft' && auth.hasPermission(`${props.permissionPrefix}.Submit`)"
      icon
      size="x-small"
      variant="tonal"
      color="primary"
      title="Submit for Approval"
      @click="emit('workflow', 'SUBMIT')"
    >
      <v-icon size="16">mdi-send-outline</v-icon>
    </v-btn>

    <v-btn
      v-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove && auth.hasPermission('Workflow.Approvals.Act')"
      icon
      size="x-small"
      variant="tonal"
      color="success"
      title="Approve"
      @click="emit('workflow', 'APPROVE')"
    >
      <v-icon size="16">mdi-check</v-icon>
    </v-btn>

    <v-btn
      v-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove && auth.hasPermission('Workflow.Approvals.Act')"
      icon
      size="x-small"
      variant="tonal"
      color="error"
      title="Reject (Final)"
      @click="emit('workflow', 'REJECT')"
    >
      <v-icon size="16">mdi-close</v-icon>
    </v-btn>

    <v-btn
      v-if="item.approvalStatus === 'Approved' && auth.hasPermission(`${props.permissionPrefix}.Void`)"
      icon
      size="x-small"
      variant="tonal"
      color="deep-purple"
      title="Void (Final)"
      @click="emit('workflow', 'VOID')"
    >
      <v-icon size="16">mdi-cancel</v-icon>
    </v-btn>

    <v-btn
      v-if="item.approvalInstanceId"
      icon
      size="x-small"
      variant="text"
      color="info"
      title="Approval Timeline"
      @click="emit('timeline')"
    >
      <v-icon size="17">mdi-timeline-clock-outline</v-icon>
    </v-btn>

    <v-btn
      v-if="item.approvalStatus === 'Draft' && auth.hasPermission(`${props.permissionPrefix}.Delete`)"
      icon
      size="x-small"
      variant="text"
      color="error"
      title="Delete Draft"
      @click="emit('delete')"
    >
      <v-icon size="17">mdi-delete-outline</v-icon>
    </v-btn>
  </div>
</template>
