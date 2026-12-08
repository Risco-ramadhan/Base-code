<script setup lang="ts">
import { ref, watch } from 'vue'

export type WorkflowPromptAction = 'SUBMIT' | 'APPROVE' | 'REJECT' | 'VOID'

const props = withDefaults(
  defineProps<{
    modelValue: boolean
    action: WorkflowPromptAction
    targetLabel: string
    count?: number
    loading?: boolean
  }>(),
  {
    count: 1,
    loading: false,
  },
)

const emit = defineEmits<{
  (e: 'update:modelValue', val: boolean): void
  (e: 'confirm', remarks: string): void
}>()

const remarks = ref('')
const errorMsg = ref('')

watch(
  () => props.modelValue,
  (open) => {
    if (open) {
      remarks.value = ''
      errorMsg.value = ''
    }
  },
)

const isMandatory = () => props.action === 'REJECT' || props.action === 'VOID'

const meta = () => {
  switch (props.action) {
    case 'SUBMIT':
      return { title: 'Submit for Approval', color: 'primary', icon: 'mdi-send-check-outline', btn: 'Submit' }
    case 'APPROVE':
      return { title: 'Approve Record', color: 'success', icon: 'mdi-check-decagram-outline', btn: 'Approve' }
    case 'REJECT':
      return { title: 'Reject Record (Final)', color: 'error', icon: 'mdi-close-octagon-outline', btn: 'Reject (Final)' }
    case 'VOID':
      return { title: 'Void Approved Record (Final)', color: 'deep-purple', icon: 'mdi-cancel', btn: 'Void (Final)' }
  }
}

const onConfirm = () => {
  if (isMandatory() && !remarks.value.trim()) {
    errorMsg.value = props.action === 'REJECT' ? 'Rejection remarks is mandatory.' : 'Void reason is mandatory.'
    return
  }
  errorMsg.value = ''
  emit('confirm', remarks.value.trim())
}
</script>

<template>
  <v-dialog :model-value="modelValue" max-width="480" @update:model-value="emit('update:modelValue', $event)">
    <v-card class="materio-card">
      <div class="pa-5 pb-3 d-flex align-center ga-3">
        <v-avatar :color="meta().color" variant="tonal" size="40" rounded="lg">
          <v-icon :icon="meta().icon" />
        </v-avatar>
        <div>
          <div class="text-subtitle-1 font-weight-bold">
            {{ count > 1 ? `Bulk ${meta().title} (${count} items)` : meta().title }}
          </div>
          <div class="text-caption text-medium-emphasis">{{ targetLabel }}</div>
        </div>
      </div>

      <v-divider />

      <div class="pa-5">
        <v-alert
          v-if="action === 'REJECT' || action === 'VOID'"
          :type="action === 'REJECT' ? 'error' : 'warning'"
          variant="tonal"
          density="compact"
          class="mb-4 text-caption"
        >
          This action is <strong>FINAL</strong>. The record will be locked and cannot be edited or re-submitted.
        </v-alert>

        <v-textarea
          v-model="remarks"
          :label="isMandatory() ? 'Reason / Remarks *' : 'Remarks (Optional)'"
          :error-messages="errorMsg"
          rows="3"
          variant="outlined"
          density="comfortable"
          autofocus
        />
      </div>

      <v-divider />

      <div class="pa-4 d-flex justify-end ga-2">
        <v-btn variant="tonal" color="secondary" :disabled="loading" @click="emit('update:modelValue', false)">
          Cancel
        </v-btn>
        <v-btn :color="meta().color" variant="flat" :loading="loading" :prepend-icon="meta().icon" @click="onConfirm">
          {{ meta().btn }}
        </v-btn>
      </div>
    </v-card>
  </v-dialog>
</template>
