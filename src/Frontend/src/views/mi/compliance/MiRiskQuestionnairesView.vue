<script setup lang="ts">
import { ref, watch, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiMasterHeader from '@/components/mi/MiMasterHeader.vue'
import MiModalShell from '@/components/mi/MiModalShell.vue'
import MiRowActions from '@/components/mi/MiRowActions.vue'
import MiWorkflowPromptDialog, { type WorkflowPromptAction } from '@/components/mi/MiWorkflowPromptDialog.vue'
import type { ApiResponse, ApprovalStatus } from '@/types/api'
import type { MiBulkActionResult, MiListResult, MiStatusCounts } from '@/types/miCoreMaster'
import type { MiRiskQuestionnaire, MiRiskQuestionnaireAnswer } from '@/types/miClientCompliance'

const auth = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<MiRiskQuestionnaire[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(20)
const activeStatus = ref<ApprovalStatus | 'ALL'>('ALL')
const search = ref('')
const counts = ref<MiStatusCounts>({ draft: 0, pending: 0, approved: 0, rejected: 0, void: 0, total: 0 })
const stepCount = ref(1)
const selectedIds = ref<string[]>([])

const dialogOpen = ref(false)
const editingItem = ref<MiRiskQuestionnaire | null>(null)
const defaultForm = () => ({
  investorType: 1, priorityNo: 1, questionIdText: '', questionEnText: '',
  description: '', isEnabled: true, remarks: '',
})
const form = ref(defaultForm())

const newAnswer = ref({ prefixAnswer: 'A', answerIdText: '', answerEnText: '', score: 1 })
const addingAnswer = ref(false)

const promptOpen = ref(false)
const promptAction = ref<WorkflowPromptAction>('SUBMIT')
const promptTarget = ref<MiRiskQuestionnaire | null>(null)
const promptIsBulk = ref(false)
const promptLoading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const isReadOnly = computed(() => !!editingItem.value && editingItem.value.approvalStatus !== 'Draft')
const formValid = computed(() => !!form.value.questionIdText.trim())

const headers = [
  { title: 'Doc No', key: 'documentNumber', width: '140px' },
  { title: 'Type / Order', key: 'investorType', width: '130px' },
  { title: 'Question (ID / EN)', key: 'questionIdText', width: '320px' },
  { title: 'Options', key: 'answers', sortable: false, width: '105px' },
  { title: 'Enabled', key: 'isEnabled', width: '90px' },
  { title: 'Status', key: 'approvalStatus', width: '130px' },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const, width: '175px' },
]

const fetchList = async () => {
  loading.value = true
  try {
    const params: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (activeStatus.value !== 'ALL') params.status = activeStatus.value
    if (search.value.trim()) params.search = search.value.trim()
    const { data } = await api.get<ApiResponse<MiListResult<MiRiskQuestionnaire>>>('/mi/compliance/risk-questionnaires', { params })
    items.value = data.data.page.items
    totalCount.value = data.data.page.totalCount
    counts.value = data.data.counts
    stepCount.value = data.data.approvalStepCount || 1
    selectedIds.value = []
    if (editingItem.value) {
      const refreshed = items.value.find(x => x.id === editingItem.value!.id)
      if (refreshed) editingItem.value = refreshed
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load Risk Questionnaires', 'error')
  } finally { loading.value = false }
}

const openCreate = () => { editingItem.value = null; form.value = defaultForm(); dialogOpen.value = true }
const openEdit = (item: MiRiskQuestionnaire) => {
  editingItem.value = item
  form.value = {
    investorType: item.investorType, priorityNo: item.priorityNo,
    questionIdText: item.questionIdText, questionEnText: item.questionEnText ?? '',
    description: item.description ?? '', isEnabled: item.isEnabled, remarks: item.remarks ?? '',
  }
  dialogOpen.value = true
}

const saveRecord = async (submitImmediately: boolean) => {
  if (!formValid.value) return
  saving.value = true
  try {
    const payload = { ...form.value, submitImmediately }
    if (editingItem.value) {
      await api.put(`/mi/compliance/risk-questionnaires/${editingItem.value.id}`, payload)
      if (submitImmediately) await api.post(`/mi/compliance/risk-questionnaires/${editingItem.value.id}/submit`, { remarks: null })
      snackbar.notify(submitImmediately ? 'Questionnaire submitted.' : 'Draft updated.')
      dialogOpen.value = false
    } else {
      const { data } = await api.post<ApiResponse<MiRiskQuestionnaire>>('/mi/compliance/risk-questionnaires', payload)
      snackbar.notify(submitImmediately ? 'Questionnaire created & submitted.' : 'Draft saved. You can now add answer options below.')
      if (submitImmediately) dialogOpen.value = false
      else editingItem.value = data.data
    }
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally { saving.value = false }
}

const addAnswer = async () => {
  if (!editingItem.value || !newAnswer.value.prefixAnswer.trim() || !newAnswer.value.answerIdText.trim()) return
  addingAnswer.value = true
  try {
    await api.post<ApiResponse<MiRiskQuestionnaireAnswer>>(
      `/mi/compliance/risk-questionnaires/${editingItem.value.id}/answers`,
      newAnswer.value,
    )
    newAnswer.value = { prefixAnswer: String.fromCharCode(65 + ((editingItem.value.answers.length + 1) % 26)), answerIdText: '', answerEnText: '', score: 1 }
    snackbar.notify('Answer option added.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add answer', 'error')
  } finally { addingAnswer.value = false }
}

const deleteAnswer = async (ans: MiRiskQuestionnaireAnswer) => {
  if (!editingItem.value) return
  try {
    await api.delete(`/mi/compliance/risk-questionnaires/${editingItem.value.id}/answers/${ans.id}`)
    snackbar.notify('Answer option removed.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to remove answer', 'error')
  }
}

const deleteDraft = async (item: MiRiskQuestionnaire) => {
  if (!confirm(`Delete draft Questionnaire #${item.priorityNo}?`)) return
  try {
    await api.delete(`/mi/compliance/risk-questionnaires/${item.id}`)
    snackbar.notify('Draft deleted.')
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

const openWorkflowPrompt = (item: MiRiskQuestionnaire, action: WorkflowPromptAction) => {
  promptIsBulk.value = false; promptTarget.value = item; promptAction.value = action; promptOpen.value = true
}
const openBulkPrompt = (action: WorkflowPromptAction) => {
  promptIsBulk.value = true; promptTarget.value = null; promptAction.value = action; promptOpen.value = true
}
const executeWorkflow = async (remarks: string) => {
  promptLoading.value = true
  try {
    if (promptIsBulk.value) {
      const { data } = await api.post<ApiResponse<MiBulkActionResult>>('/mi/compliance/risk-questionnaires/bulk', {
        ids: selectedIds.value, action: promptAction.value, remarks: remarks || null,
      })
      snackbar.notify(`Bulk ${promptAction.value}: ${data.data.succeededCount}/${data.data.totalRequested} succeeded.`)
    } else if (promptTarget.value) {
      const ep = promptAction.value.toLowerCase()
      await api.post(`/mi/compliance/risk-questionnaires/${promptTarget.value.id}/${ep}`, { remarks: remarks || null })
      snackbar.notify(`Questionnaire ${ep} completed.`)
    }
    promptOpen.value = false
    await fetchList()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Workflow action failed', 'error')
  } finally { promptLoading.value = false }
}

watch([activeStatus, search], () => { page.value = 1; fetchList() })
onMounted(fetchList)
</script>

<template>
  <div>
    <MiMasterHeader
      title="Risk Questionnaire"
      subtitle="Bilingual KYC suitability questions & weighted answer options powering automatic Investor Risk Appetite scoring"
      icon="mdi-comment-question-outline"
      :counts="counts"
      :active-status="activeStatus"
      :search="search"
      :selected-count="selectedIds.length"
      :approval-step-count="stepCount"
      :can-create="auth.hasPermission('MI.ClientCompliance.Create')"
      :can-submit="auth.hasPermission('MI.ClientCompliance.Submit')"
      :can-approve="auth.hasPermission('Workflow.Approvals.Act')"
      :can-void="auth.hasPermission('MI.ClientCompliance.Void')"
      @update:active-status="activeStatus = $event"
      @update:search="search = $event"
      @create="openCreate"
      @refresh="fetchList"
      @bulk="openBulkPrompt"
      @clear-selection="selectedIds = []"
    />

    <v-card class="materio-card">
      <v-data-table-server
        v-model="selectedIds" v-model:page="page" v-model:items-per-page="pageSize"
        :headers="headers" :items="items" :items-length="totalCount" :loading="loading"
        item-value="id" show-select hover @update:options="fetchList"
      >
        <template #item.documentNumber="{ item }"><span class="mi-mono text-caption font-weight-semibold">{{ item.documentNumber }}</span></template>
        <template #item.investorType="{ item }">
          <v-chip size="x-small" :color="item.investorType === 1 ? 'info' : 'secondary'" variant="tonal" class="mr-1">{{ item.investorType === 1 ? 'Indiv' : 'Inst' }}</v-chip>
          <span class="mi-mono text-caption">#{{ item.priorityNo }}</span>
        </template>
        <template #item.questionIdText="{ item }">
          <div class="text-caption font-weight-medium">{{ item.questionIdText }}</div>
          <div v-if="item.questionEnText" class="text-caption text-medium-emphasis">{{ item.questionEnText }}</div>
        </template>
        <template #item.answers="{ item }"><v-chip size="x-small" color="primary" variant="tonal">{{ item.answers.length }} option(s)</v-chip></template>
        <template #item.isEnabled="{ item }"><v-icon size="small" :color="item.isEnabled ? 'success' : 'error'">{{ item.isEnabled ? 'mdi-check-circle' : 'mdi-close-circle' }}</v-icon></template>
        <template #item.approvalStatus="{ item }"><ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" /></template>
        <template #item.actions="{ item }">
          <MiRowActions :item="item" permission-prefix="MI.ClientCompliance" @edit="openEdit(item)" @delete="deleteDraft(item)" @workflow="openWorkflowPrompt(item, $event)" @timeline="() => { timelineInstanceId = item.approvalInstanceId ?? null; timelineOpen = !!item.approvalInstanceId }" />
        </template>
      </v-data-table-server>
    </v-card>

    <MiModalShell
      v-model="dialogOpen"
      :title="editingItem ? `Questionnaire #${editingItem.priorityNo}` : 'New Risk Questionnaire'"
      icon="mdi-comment-question-outline" max-width="860"
      :document-number="editingItem?.documentNumber" :status="editingItem?.approvalStatus"
      :loading="saving" :read-only="isReadOnly"
    >
      <v-row dense>
        <v-col cols="12" sm="4"><v-select v-model="form.investorType" :items="[{ title: 'Individual', value: 1 }, { title: 'Institution', value: 2 }]" label="Investor Type *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="4"><v-text-field v-model.number="form.priorityNo" type="number" min="1" label="Priority Order *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="6" sm="4"><v-switch v-model="form.isEnabled" label="Enabled" color="success" density="compact" hide-details :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.questionIdText" label="Question (Bahasa Indonesia) *" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.questionEnText" label="Question (English)" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
        <v-col cols="12"><v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="compact" :disabled="isReadOnly" /></v-col>
      </v-row>

      <v-divider class="my-3" />
      <div class="text-subtitle-2 font-weight-semibold mb-2">Answer Choices & Scores</div>
      <v-alert v-if="!editingItem" type="info" variant="tonal" density="compact">
        Save the questionnaire as Draft first, then add answer options (A / B / C / D) with their respective scores.
      </v-alert>
      <div v-else>
        <v-table density="compact" class="mb-3">
          <thead>
            <tr><th style="width:70px">Prefix</th><th>Answer (ID)</th><th>Answer (EN)</th><th class="text-end" style="width:75px">Score</th><th style="width:55px" /></tr>
          </thead>
          <tbody>
            <tr v-for="ans in editingItem.answers" :key="ans.id">
              <td class="mi-mono font-weight-bold">{{ ans.prefixAnswer }}</td>
              <td class="text-caption">{{ ans.answerIdText }}</td>
              <td class="text-caption text-medium-emphasis">{{ ans.answerEnText || '—' }}</td>
              <td class="text-end mi-mono font-weight-bold text-primary">{{ ans.score }}</td>
              <td>
                <v-btn v-if="!isReadOnly" icon="mdi-delete-outline" size="x-small" variant="text" color="error" @click="deleteAnswer(ans)" />
              </td>
            </tr>
            <tr v-if="editingItem.answers.length === 0">
              <td colspan="5" class="text-center text-caption text-medium-emphasis py-3">No answer options yet.</td>
            </tr>
          </tbody>
        </v-table>
        <v-row v-if="!isReadOnly" dense class="align-center">
          <v-col cols="3" sm="2"><v-text-field v-model="newAnswer.prefixAnswer" label="Prefix" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="9" sm="4"><v-text-field v-model="newAnswer.answerIdText" label="Answer (ID) *" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="7" sm="3"><v-text-field v-model="newAnswer.answerEnText" label="Answer (EN)" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="5" sm="1"><v-text-field v-model.number="newAnswer.score" type="number" label="Score" variant="outlined" density="compact" hide-details /></v-col>
          <v-col cols="12" sm="2"><v-btn block color="primary" variant="tonal" size="small" :loading="addingAnswer" @click="addAnswer">+ Add</v-btn></v-col>
        </v-row>
      </div>

      <template #actions>
        <v-btn variant="tonal" color="secondary" :disabled="saving" @click="dialogOpen = false">Close</v-btn>
        <v-btn v-if="!isReadOnly" variant="tonal" color="primary" :loading="saving" :disabled="!formValid" @click="saveRecord(false)">Save Draft</v-btn>
        <v-btn v-if="!isReadOnly && auth.hasPermission('MI.ClientCompliance.Submit')" variant="flat" color="primary" prepend-icon="mdi-send-check-outline" :loading="saving" :disabled="!formValid" @click="saveRecord(true)">Save & Submit</v-btn>
      </template>
    </MiModalShell>

    <MiWorkflowPromptDialog
      v-model="promptOpen" :action="promptAction" :count="promptIsBulk ? selectedIds.length : 1"
      :target-label="promptIsBulk ? `${selectedIds.length} selected questionnaire(s)` : `Q#${promptTarget?.priorityNo}`"
      :loading="promptLoading" @confirm="executeWorkflow"
    />
    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="fetchList" />
  </div>
</template>
