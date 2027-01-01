<script setup lang="ts">
import { ref, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from './ApprovalStatusChip.vue'
import type { ApiResponse, ApprovalInstanceDetail, ApprovalInstanceStep } from '@/types/api'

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
    snackbar.notify(err?.response?.data?.message || 'Failed to load approval details', 'error')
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
    snackbar.notify(decision === 'APPROVE' ? 'Step approved.' : 'Document rejected (Final).')
    emit('acted')
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally {
    acting.value = false
  }
}

const stepStateClass = (step: ApprovalInstanceStep) => {
  if (step.stepStatus === 'Approved') return 'eb-step--done'
  if (step.stepStatus === 'Rejected') return 'eb-step--rejected'
  if (detail.value?.status === 'Pending' && detail.value.currentStepOrder === step.stepOrder) {
    return 'eb-step--active'
  }
  return ''
}

const approverText = (step: ApprovalInstanceStep) =>
  step.actionByName || step.approverUserName || step.approverRoleName || 'Unassigned'

const logDotColor = (actionType: string) => {
  if (actionType.includes('APPROVE')) return 'rgb(var(--v-theme-success))'
  if (actionType === 'REJECT') return 'rgb(var(--v-theme-error))'
  if (actionType === 'VOID') return '#71717A'
  return 'rgb(var(--v-theme-warning))'
}

const formatTimestamp = (iso?: string | null) => {
  if (!iso) return ''
  return new Date(iso).toLocaleString('en-GB', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

watch(
  () => [props.modelValue, props.instanceId],
  ([open, id]) => {
    if (open && id) loadDetail()
  },
)
</script>

<template>
  <v-navigation-drawer
    :model-value="modelValue"
    location="right"
    temporary
    width="540"
    color="surface"
    class="eb-review-drawer"
    @update:model-value="emit('update:modelValue', $event)"
  >
    <div class="d-flex flex-column h-100">
      <!-- Sticky Drawer Header -->
      <div
        class="px-5 py-4 d-flex align-start justify-space-between ga-3 flex-shrink-0"
        style="border-bottom: var(--eb-border)"
      >
        <div style="min-width: 0">
          <div class="d-flex align-center flex-wrap ga-2">
            <span class="eb-mono font-weight-medium text-body-1">
              {{ detail?.documentNumber || 'Review' }}
            </span>
            <ApprovalStatusChip
              v-if="detail"
              :status="detail.status"
              :current-step="detail.currentStepOrder"
              :total-steps="detail.totalSteps"
              size="x-small"
            />
          </div>
          <div v-if="detail" class="text-body-2 font-weight-medium mt-1">
            {{ detail.documentTitle }}
          </div>
          <div v-if="detail" class="text-caption text-medium-emphasis mt-1">
            {{ detail.menuTitle }} · Requested by {{ detail.requestedByName }} · {{ formatTimestamp(detail.requestedAt) }}
          </div>
        </div>

        <v-btn icon variant="text" size="small" @click="emit('update:modelValue', false)" title="Close panel">
          <v-icon size="18">mdi-close</v-icon>
        </v-btn>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <!-- Scrollable Review Body -->
      <div class="flex-grow-1 overflow-y-auto px-5 py-5">
        <div v-if="loading && !detail">
          <v-skeleton-loader type="heading, text, paragraph, list-item-two-line" />
        </div>

        <template v-else-if="detail">
          <!-- Finalized Notice -->
          <div
            v-if="detail.status === 'Rejected' || detail.status === 'Void'"
            class="px-4 py-3 mb-5 text-body-2"
            :style="{
              border: 'var(--eb-border)',
              borderLeft: `3px solid ${detail.status === 'Rejected' ? 'rgb(var(--v-theme-error))' : '#71717A'}`,
              borderRadius: '6px',
              background: 'rgba(var(--v-theme-on-surface), 0.025)',
            }"
          >
            <div class="font-weight-semibold mb-1">{{ detail.status }} (Final)</div>
            <div class="text-caption text-medium-emphasis">
              {{ detail.finalRemarks || 'This document is locked and cannot be edited or resubmitted.' }}
            </div>
          </div>

          <!-- Summary Context -->
          <div
            v-if="detail.documentSummary"
            class="px-4 py-3 mb-5"
            style="border: var(--eb-border); border-radius: 6px; background: rgba(var(--v-theme-on-surface), 0.02)"
          >
            <div class="text-caption text-medium-emphasis mb-1">Summary</div>
            <div class="text-body-2 eb-tabular">{{ detail.documentSummary }}</div>
          </div>

          <!-- Horizontal Approval Stepper -->
          <div class="mb-6">
            <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-3" style="letter-spacing: 0.05em">
              Approval Path
            </div>

            <div v-if="detail.steps.length > 0">
              <div class="eb-stepper mb-3">
                <div class="eb-step eb-step--done">
                  <div class="eb-step-circle">
                    <v-icon size="13" color="white">mdi-check</v-icon>
                  </div>
                  <div class="eb-step-label">Submitted</div>
                  <div class="eb-step-sub">{{ detail.requestedByName }}</div>
                </div>

                <div
                  v-for="step in detail.steps"
                  :key="step.id"
                  class="eb-step"
                  :class="stepStateClass(step)"
                >
                  <div class="eb-step-circle">
                    <v-icon v-if="step.stepStatus === 'Approved'" size="13" color="white">mdi-check</v-icon>
                    <v-icon v-else-if="step.stepStatus === 'Rejected'" size="13" color="white">mdi-close</v-icon>
                    <span v-else>{{ step.stepOrder }}</span>
                  </div>
                  <div class="eb-step-label">{{ step.stepName }}</div>
                  <div class="eb-step-sub">{{ approverText(step) }}</div>
                </div>
              </div>

              <!-- Compact Step Details -->
              <div style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
                <div
                  v-for="(step, idx) in detail.steps"
                  :key="step.id"
                  class="px-3 py-3"
                  :style="idx > 0 ? 'border-top: var(--eb-border)' : ''"
                >
                  <div class="d-flex align-center justify-space-between ga-2">
                    <div class="d-flex align-center ga-2" style="min-width: 0">
                      <span class="eb-mono text-caption text-medium-emphasis">#{{ step.stepOrder }}</span>
                      <span class="text-body-2 font-weight-medium text-truncate">{{ step.stepName }}</span>
                    </div>
                    <ApprovalStatusChip :status="step.stepStatus" size="x-small" />
                  </div>
                  <div class="text-caption text-medium-emphasis mt-1">
                    <template v-if="step.actionByName">
                      {{ step.actionByName }} · <span class="eb-mono">{{ formatTimestamp(step.actionAt) }}</span>
                    </template>
                    <template v-else>
                      Assigned to {{ step.approverUserName ? step.approverUserName : `Role: ${step.approverRoleName}` }}
                    </template>
                  </div>
                  <div v-if="step.comments" class="text-caption mt-1" style="color: rgba(var(--v-theme-on-surface), 0.78)">
                    “{{ step.comments }}”
                  </div>
                </div>
              </div>
            </div>

            <div v-else class="text-body-2 text-medium-emphasis">
              Auto-approved — no multi-step approval rule was active when this document was submitted.
            </div>
          </div>

          <!-- Compact Decision & Activity History -->
          <div>
            <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-3" style="letter-spacing: 0.05em">
              Activity History
            </div>

            <div v-if="detail.logs.length > 0" style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <div
                v-for="(log, idx) in detail.logs"
                :key="log.id"
                class="px-3 py-3 d-flex align-start ga-3"
                :style="idx > 0 ? 'border-top: var(--eb-border)' : ''"
              >
                <span
                  class="eb-status-dot mt-2 flex-shrink-0"
                  :style="{ backgroundColor: logDotColor(log.actionType) }"
                />
                <div class="flex-grow-1" style="min-width: 0">
                  <div class="d-flex align-baseline justify-space-between ga-2">
                    <span class="text-body-2 font-weight-medium">
                      {{ log.actionType.replace('_', ' ') }}
                    </span>
                    <span class="eb-mono text-caption text-medium-emphasis eb-tabular flex-shrink-0" style="font-size: 11px">
                      {{ formatTimestamp(log.createdAt) }}
                    </span>
                  </div>
                  <div class="text-caption text-medium-emphasis">
                    {{ log.actorName }} · {{ log.fromStatus }} → {{ log.toStatus }}
                  </div>
                  <div v-if="log.comments" class="text-caption mt-1" style="color: rgba(var(--v-theme-on-surface), 0.8)">
                    {{ log.comments }}
                  </div>
                </div>
              </div>
            </div>

            <div v-else class="text-caption text-medium-emphasis">
              No workflow actions logged yet.
            </div>
          </div>
        </template>
      </div>

      <!-- Sticky Bottom Action Footer (inline approve/reject) -->
      <div
        v-if="detail && detail.canCurrentUserAct && detail.status === 'Pending'"
        v-can="'Workflow.Approvals.Act'"
        class="px-5 py-4 flex-shrink-0"
        style="border-top: var(--eb-border); background: rgb(var(--v-theme-background))"
      >
        <div class="text-caption font-weight-semibold mb-2">
          Your decision · Step {{ detail.currentStepOrder }} of {{ detail.totalSteps }}
        </div>
        <v-textarea
          v-model="actionComments"
          placeholder="Add remarks (required when rejecting)..."
          rows="2"
          bg-color="surface"
          hide-details
          class="mb-3"
        />
        <div class="d-flex justify-end ga-2">
          <v-btn
            variant="outlined"
            color="error"
            size="small"
            prepend-icon="mdi-close"
            :loading="acting"
            @click="submitDecision('REJECT')"
          >
            Reject
          </v-btn>
          <v-btn
            color="success"
            variant="flat"
            size="small"
            prepend-icon="mdi-check"
            :loading="acting"
            @click="submitDecision('APPROVE')"
          >
            Approve Step
          </v-btn>
        </div>
      </div>

      <div
        v-else
        class="px-5 py-3 flex-shrink-0 d-flex justify-end"
        style="border-top: var(--eb-border)"
      >
        <v-btn variant="outlined" color="secondary" size="small" @click="emit('update:modelValue', false)">
          Close
        </v-btn>
      </div>
    </div>
  </v-navigation-drawer>
</template>
