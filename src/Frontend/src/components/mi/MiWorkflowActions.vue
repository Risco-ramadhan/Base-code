<script setup lang="ts">
import { ref } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { MiApprovableMeta } from '@/types/productMi'

const props = defineProps<{
  workflow: MiApprovableMeta
  endpointBase: string // e.g. '/mi/funds/{id}/workflow'
  canManage?: boolean
  canApprove?: boolean
}>()

const emit = defineEmits<{
  (e: 'done'): void
  (e: 'timeline', instanceId: string): void
}>()

const snackbar = useSnackbarStore()
const busy = ref(false)
const remarksDialog = ref(false)
const pendingAction = ref<'APPROVE' | 'REJECT' | 'VOID' | 'SUBMIT'>('SUBMIT')
const remarks = ref('')

const runAction = async (action: 'SUBMIT' | 'APPROVE' | 'REJECT' | 'VOID', needsRemarks: boolean) => {
  if (needsRemarks) {
    pendingAction.value = action
    remarks.value = ''
    remarksDialog.value = true
    return
  }
  await executeAction(action, '')
}

const executeAction = async (action: string, note: string) => {
  if ((action === 'REJECT' || action === 'VOID') && !note.trim()) {
    snackbar.notify(`Reason is mandatory to ${action.toLowerCase()} this record.`, 'warning')
    return
  }
  busy.value = true
  try {
    await api.post(`${props.endpointBase}/${action.toLowerCase()}`, { remarks: note.trim() || null })
    snackbar.notify(`Action ${action} completed successfully.`)
    remarksDialog.value = false
    emit('done')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || `Workflow action '${action}' failed.`, 'error')
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="d-flex align-center ga-1">
    <v-tooltip v-if="workflow.approvalStatus === 'Draft' && canManage !== false" text="Submit for Approval">
      <template #activator="{ props: tp }">
        <v-btn v-bind="tp" icon="mdi-send-outline" size="x-small" color="primary" variant="tonal" :loading="busy" @click="runAction('SUBMIT', false)" />
      </template>
    </v-tooltip>

    <v-tooltip v-if="workflow.approvalStatus === 'Pending' && canApprove !== false" text="Approve Step">
      <template #activator="{ props: tp }">
        <v-btn v-bind="tp" icon="mdi-check-bold" size="x-small" color="success" variant="tonal" :loading="busy" @click="runAction('APPROVE', false)" />
      </template>
    </v-tooltip>

    <v-tooltip v-if="workflow.approvalStatus === 'Pending' && canApprove !== false" text="Reject (Final)">
      <template #activator="{ props: tp }">
        <v-btn v-bind="tp" icon="mdi-close-thick" size="x-small" color="error" variant="tonal" :loading="busy" @click="runAction('REJECT', true)" />
      </template>
    </v-tooltip>

    <v-tooltip v-if="workflow.approvalStatus === 'Approved' && canApprove !== false" text="Void Record">
      <template #activator="{ props: tp }">
        <v-btn v-bind="tp" icon="mdi-cancel" size="x-small" color="deep-purple" variant="tonal" :loading="busy" @click="runAction('VOID', true)" />
      </template>
    </v-tooltip>

    <v-tooltip v-if="workflow.approvalInstanceId" text="Approval Timeline">
      <template #activator="{ props: tp }">
        <v-btn v-bind="tp" icon="mdi-timeline-text-outline" size="x-small" color="info" variant="text" @click="emit('timeline', workflow.approvalInstanceId!)" />
      </template>
    </v-tooltip>

    <v-dialog v-model="remarksDialog" max-width="440">
      <v-card>
        <v-card-title class="text-subtitle-1 font-weight-bold pt-4 px-5">
          Confirm {{ pendingAction }} — {{ workflow.documentNumber }}
        </v-card-title>
        <v-card-text class="px-5">
          <v-textarea
            v-model="remarks"
            label="Mandatory Reason / Remarks *"
            rows="3"
            variant="outlined"
            density="comfortable"
            autofocus
          />
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer />
          <v-btn variant="text" @click="remarksDialog = false">Cancel</v-btn>
          <v-btn :color="pendingAction === 'REJECT' ? 'error' : 'deep-purple'" variant="flat" :loading="busy" @click="executeAction(pendingAction, remarks)">
            Confirm {{ pendingAction }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
