<script setup lang="ts">
import { ref, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from './ApprovalStatusChip.vue'
import type { ApiResponse, ApprovalInstanceDetail } from '@/types/api'

const props = defineProps<{
  modelValue: boolean
  instanceId: string | null
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', value: boolean): void
  (e: 'acted'): void
}>()

const snackbar = useSnackbarStore()
const loading = ref(false)
const acting = ref(false)
const detail = ref<ApprovalInstanceDetail | null>(null)
const actionComments = ref('')

const loadDetail = async () => {
  if (!props.instanceId) return
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<ApprovalInstanceDetail>>(`/approvals/instances/${props.instanceId}`)
    detail.value = data.data
    actionComments.value = ''
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load approval timeline', 'error')
  } finally {
    loading.value = false
  }
}

const submitDecision = async (decision: 'APPROVE' | 'REJECT') => {
  if (!detail.value) return
  if (decision === 'REJECT' && !actionComments.value.trim()) {
    snackbar.notify('Please enter a reason before rejecting this document.', 'warning')
    return
  }
  acting.value = true
  try {
    const { data } = await api.post<ApiResponse<ApprovalInstanceDetail>>(
      `/approvals/instances/${detail.value.instanceId}/act`,
      { decision, comments: actionComments.value.trim() || null },
    )
    detail.value = data.data
    actionComments.value = ''
    snackbar.notify(decision === 'APPROVE' ? 'Step approved!' : 'Document rejected (Final).')
    emit('acted')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    acting.value = false
  }
}

const logColor = (actionType: string) => {
  if (actionType.includes('APPROVE')) return 'success'
  if (actionType === 'REJECT') return 'error'
  if (actionType === 'VOID') return 'deep-purple-lighten-1'
  return 'warning'
}

watch(
  () => [props.modelValue, props.instanceId],
  ([open, id]) => {
    if (open && id) loadDetail()
  },
)
</script>

<template>
  <v-dialog :model-value="modelValue" max-width="780" scrollable @update:model-value="emit('update:modelValue', $event)">
    <v-card class="materio-card">
      <v-card-title class="pa-6 pb-3 d-flex align-center justify-space-between">
        <div>
          <div class="d-flex align-center ga-2">
            <span class="text-h6 font-weight-bold">{{ detail?.documentNumber || 'Approval Timeline' }}</span>
            <ApprovalStatusChip
              v-if="detail"
              :status="detail.status"
              :current-step="detail.currentStepOrder"
              :total-steps="detail.totalSteps"
            />
          </div>
          <div v-if="detail" class="text-body-2 text-medium-emphasis mt-1">
            {{ detail.documentTitle }} • Menu: <strong>{{ detail.menuTitle }}</strong>
          </div>
        </div>
        <v-btn icon variant="text" size="small" @click="emit('update:modelValue', false)">
          <v-icon>mdi-close</v-icon>
        </v-btn>
      </v-card-title>

      <v-divider />
      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-card-text v-if="detail" class="pa-6" style="max-height: 580px">
        <v-alert
          v-if="detail.status === 'Rejected' || detail.status === 'Void'"
          :type="detail.status === 'Rejected' ? 'error' : 'info'"
          variant="tonal"
          density="compact"
          class="mb-4"
        >
          <strong>{{ detail.status.toUpperCase() }} (FINAL):</strong>
          {{ detail.finalRemarks || 'This document is locked and cannot be edited or resubmitted.' }}
        </v-alert>

        <!-- Multi-Level Approval Steps Progress -->
        <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-3">
          Multi-Level Approval Steps ({{ detail.steps.length }})
        </div>

        <v-row v-if="detail.steps.length > 0" dense class="mb-5">
          <v-col v-for="step in detail.steps" :key="step.id" cols="12" sm="6">
            <v-card
              variant="outlined"
              class="pa-4 rounded-lg h-100"
              :class="{
                'border-primary': detail.status === 'Pending' && detail.currentStepOrder === step.stepOrder,
              }"
            >
              <div class="d-flex align-center justify-space-between mb-2">
                <v-chip size="x-small" color="primary" variant="tonal" class="font-weight-bold">
                  STEP {{ step.stepOrder }}
                </v-chip>
                <ApprovalStatusChip :status="step.stepStatus" size="x-small" />
              </div>
              <div class="text-subtitle-2 font-weight-bold">{{ step.stepName }}</div>
              <div class="text-caption text-medium-emphasis mb-2">
                Approver:
                <strong>{{ step.approverUserName ? `User: ${step.approverUserName}` : `Role: ${step.approverRoleName}` }}</strong>
              </div>
              <div v-if="step.actionByName" class="text-caption mt-2 pt-2 border-t">
                <div><strong>{{ step.actionByName }}</strong> • {{ step.actionAt ? new Date(step.actionAt).toLocaleString() : '' }}</div>
                <div v-if="step.comments" class="text-medium-emphasis fst-italic mt-1">"{{ step.comments }}"</div>
              </div>
            </v-card>
          </v-col>
        </v-row>

        <div v-else class="text-body-2 text-medium-emphasis mb-5">
          Auto-approved (menu approval rule was disabled when submitted).
        </div>

        <!-- Quick Action Box if Current User Can Approve/Reject -->
        <v-card
          v-if="detail.canCurrentUserAct && detail.status === 'Pending'"
          v-can="'Workflow.Approvals.Act'"
          variant="tonal"
          color="primary"
          class="pa-4 rounded-lg mb-5"
        >
          <div class="text-subtitle-2 font-weight-bold mb-2">
            Your Decision Required (Step {{ detail.currentStepOrder }} of {{ detail.totalSteps }})
          </div>
          <v-textarea
            v-model="actionComments"
            label="Approval / Rejection Remarks (mandatory for Reject)"
            rows="2"
            bg-color="surface"
            hide-details
            class="mb-3"
          />
          <div class="d-flex justify-end ga-2">
            <v-btn
              color="error"
              variant="flat"
              size="small"
              prepend-icon="mdi-close-circle-outline"
              :loading="acting"
              @click="submitDecision('REJECT')"
            >
              Reject (Final)
            </v-btn>
            <v-btn
              color="success"
              variant="flat"
              size="small"
              prepend-icon="mdi-check-circle-outline"
              :loading="acting"
              @click="submitDecision('APPROVE')"
            >
              Approve Step
            </v-btn>
          </div>
        </v-card>

        <!-- Chronological Action Log -->
        <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">
          Workflow Activity Log
        </div>
        <v-timeline density="compact" side="end" truncate-line="both">
          <v-timeline-item
            v-for="log in detail.logs"
            :key="log.id"
            :dot-color="logColor(log.actionType)"
            size="x-small"
          >
            <div class="d-flex align-center justify-space-between ga-2">
              <span class="text-body-2 font-weight-semibold">
                {{ log.actionType.replace('_', ' ') }}
                <span class="text-caption text-medium-emphasis">({{ log.fromStatus }} → {{ log.toStatus }})</span>
              </span>
              <span class="text-caption text-medium-emphasis">{{ new Date(log.createdAt).toLocaleString() }}</span>
            </div>
            <div class="text-caption text-medium-emphasis">by <strong>{{ log.actorName }}</strong></div>
            <div v-if="log.comments" class="text-body-2 mt-1">{{ log.comments }}</div>
          </v-timeline-item>
        </v-timeline>
      </v-card-text>

      <v-divider />
      <v-card-actions class="pa-4 justify-end">
        <v-btn variant="tonal" color="secondary" @click="emit('update:modelValue', false)">Close</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
