<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiDistributedIncome, MiRegularInstructionProject, MiRegularInstruction, MiFund, MiFundClientListItem
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('income')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const incomes = ref<MiDistributedIncome[]>([])
const regProjects = ref<MiRegularInstructionProject[]>([])
const regInstructions = ref<MiRegularInstruction[]>([])
const funds = ref<MiFund[]>([])
const clients = ref<MiFundClientListItem[]>([])

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)
const allocDialog = ref(false)
const selectedIncome = ref<MiDistributedIncome | null>(null)

const diDialog = ref(false)
const diForm = ref({
  fundId: '', cumDate: today, exDate: today, paymentDate: today,
  distributionPolicyType: 'Cash', navDate: today, navPerUnit: 1280.75,
  incomePerUnit: 10.0, cashThresholdAmount: null as number | null, notes: '', submitImmediately: true
})

const regDialog = ref(false)
const regForm = ref({
  fundClientId: '', fundId: '', fundCashAccountId: null as string | null, projectId: null as string | null,
  transactionType: 'Subscription', startDate: today, expirationDate: today, debitDayOfMonth: 25,
  grossAmount: 2500000, feeType: 'Percent', feeValue: 1.0, isActive: true, notes: '', submitImmediately: true
})

const loadAll = async () => {
  loading.value = true
  try {
    const [di, rp, ri, f, c] = await Promise.all([
      api.get<ApiResponse<MiDistributedIncome[]>>('/mi/distributed-income'),
      api.get<ApiResponse<MiRegularInstructionProject[]>>('/mi/distributed-income/regular-projects'),
      api.get<ApiResponse<MiRegularInstruction[]>>('/mi/distributed-income/regular-instructions'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
      api.get<ApiResponse<MiFundClientListItem[]>>('/mi/clients'),
    ])
    incomes.value = di.data.data
    regProjects.value = rp.data.data
    regInstructions.value = ri.data.data
    funds.value = f.data.data
    clients.value = c.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load distributed income & regular instructions', 'error')
  } finally {
    loading.value = false
  }
}

const createIncome = async () => {
  try { await api.post('/mi/distributed-income', diForm.value); diDialog.value = false; snackbar.notify('Distributed income saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const postOrRevise = async (id: string, isRevise: boolean) => {
  try {
    await api.post(`/mi/distributed-income/${id}/${isRevise ? 'revise' : 'post'}`)
    snackbar.notify(isRevise ? 'Allocations revised cleanly.' : 'Distributed income posted to investor allocations.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Posting failed', 'error') }
}

const createRegularInstruction = async () => {
  try { await api.post('/mi/distributed-income/regular-instructions', regForm.value); regDialog.value = false; snackbar.notify('Regular instruction saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const openAllocations = (di: MiDistributedIncome) => { selectedIncome.value = di; allocDialog.value = true }
const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Distributed Income &amp; Regular Instructions</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Fund Dividend Distribution (Cash / Reinvest / Threshold Policy, Post &amp; Revise) and Recurring Autodebit Investment Instructions.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="income" prepend-icon="mdi-cash-multiple">Distributed Income ({{ incomes.length }})</v-tab>
        <v-tab value="regular" prepend-icon="mdi-calendar-sync">Regular Instructions ({{ regInstructions.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="income">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="diForm.fundId = funds[0]?.id ?? ''; diDialog = true">New Distributed Income</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>Doc No / Fund</th><th>Cum / Ex / Pay</th><th>Policy</th><th class="text-right">DI / Unit &amp; NAV</th>
                <th class="text-right">Total Cash &amp; Allocs</th><th>Posting</th><th>Approval</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="d in incomes" :key="d.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ d.fundCode }}</div>
                  <div class="text-caption text-medium-emphasis">{{ d.workflow.documentNumber }}</div>
                </td>
                <td class="text-caption">{{ d.cumDate }} / {{ d.exDate }} / {{ d.paymentDate }}</td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ d.distributionPolicyType }}</v-chip></td>
                <td class="text-right text-caption">
                  <div>DI/Unit: <strong>{{ Number(d.incomePerUnit).toFixed(4) }}</strong></div>
                  <div>NAV: {{ Number(d.navPerUnit).toFixed(4) }}</div>
                </td>
                <td class="text-right">
                  <div class="font-weight-bold">{{ Number(d.totalCashAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div>
                  <v-btn size="x-small" variant="text" color="primary" @click="openAllocations(d)">{{ d.allocationCount }} investor(s)</v-btn>
                </td>
                <td><v-chip size="x-small" :color="d.postingStatus === 'Posted' || d.postingStatus === 'Revised' ? 'success' : 'secondary'" variant="tonal">{{ d.postingStatus }}</v-chip></td>
                <td><ApprovalStatusChip :status="d.workflow.approvalStatus" :current-step="d.workflow.currentStepOrder" :total-steps="d.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-tooltip v-if="d.workflow.approvalStatus === 'Approved' && d.postingStatus === 'Draft'" text="Post Allocations">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-publish" size="x-small" color="success" variant="tonal" @click="postOrRevise(d.id, false)" /></template>
                    </v-tooltip>
                    <v-tooltip v-if="d.workflow.approvalStatus === 'Approved' && (d.postingStatus === 'Posted' || d.postingStatus === 'Revised')" text="Revise Allocations">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-refresh-auto" size="x-small" color="warning" variant="tonal" @click="postOrRevise(d.id, true)" /></template>
                    </v-tooltip>
                    <MiWorkflowActions :workflow="d.workflow" :endpoint-base="`/mi/distributed-income/${d.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="regular">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Active Regular Instructions</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="regForm.fundId = funds[0]?.id ?? ''; regForm.fundClientId = clients[0]?.id ?? ''; regForm.projectId = regProjects[0]?.id ?? null; regDialog = true">New Regular Instruction</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded mb-6">
            <thead><tr><th>Doc No</th><th>Client</th><th>Fund</th><th>Project</th><th>Schedule</th><th class="text-right">Amount &amp; Fee</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="r in regInstructions" :key="r.id">
                <td class="font-weight-bold text-primary">{{ r.workflow.documentNumber }}</td>
                <td>{{ r.clientName }} ({{ r.clientCode }})</td>
                <td class="font-weight-bold">{{ r.fundCode }}</td>
                <td class="text-caption">{{ r.projectName || '-' }}</td>
                <td class="text-caption">{{ r.startDate }} to {{ r.expirationDate }} (Day {{ r.debitDayOfMonth }})</td>
                <td class="text-right"><strong>{{ Number(r.grossAmount).toLocaleString() }}</strong> <span class="text-caption">({{ r.feeValue }} {{ r.feeType }})</span></td>
                <td><ApprovalStatusChip :status="r.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-1 font-weight-bold mb-2">Regular Instruction Projects ({{ regProjects.length }})</div>
          <v-table density="compact" class="border rounded">
            <thead><tr><th>Project Code</th><th>Name</th><th>Description</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="p in regProjects" :key="p.id">
                <td class="font-weight-bold">{{ p.projectCode }}</td><td>{{ p.name }}</td><td class="text-caption">{{ p.description || '-' }}</td><td><ApprovalStatusChip :status="p.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Allocations Modal -->
    <v-dialog v-model="allocDialog" max-width="720">
      <v-card v-if="selectedIncome" :title="`Investor Allocations — ${selectedIncome.fundCode} (${selectedIncome.workflow.documentNumber})`">
        <v-card-text>
          <v-table density="compact" class="border rounded">
            <thead><tr><th>Client</th><th class="text-right">Eligible Units</th><th class="text-right">Net Income</th><th>Mode</th><th class="text-right">Reinvest Units</th></tr></thead>
            <tbody>
              <tr v-for="a in selectedIncome.allocations" :key="a.id">
                <td>{{ a.clientName }} ({{ a.clientCode }})</td>
                <td class="text-right">{{ Number(a.eligibleUnits).toFixed(6) }}</td>
                <td class="text-right font-weight-bold">{{ Number(a.netIncomeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ a.payoutMode }}</v-chip></td>
                <td class="text-right">{{ Number(a.reinvestedUnits).toFixed(6) }}</td>
              </tr>
              <tr v-if="!selectedIncome.allocations.length"><td colspan="5" class="text-center py-4 text-caption">Not posted yet — click Post after Approval.</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="allocDialog = false">Close</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- New Distributed Income Dialog -->
    <v-dialog v-model="diDialog" max-width="540">
      <v-card title="New Distributed Income Schedule">
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-select v-model="diForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="diForm.distributionPolicyType" :items="['Cash','ReinvestUnit','ThresholdCash']" label="Policy Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.cumDate" type="date" label="Cum Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.exDate" type="date" label="Ex Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="diForm.paymentDate" type="date" label="Payment Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="diForm.incomePerUnit" type="number" step="0.0001" label="DI / Unit *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="diForm.navPerUnit" type="number" step="0.0001" label="NAV / Unit *" variant="outlined" density="comfortable" /></v-col>
            <v-col v-if="diForm.distributionPolicyType === 'ThresholdCash'" cols="12"><v-text-field v-model.number="diForm.cashThresholdAmount" type="number" label="If >= Threshold Then Cash (Optional)" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12"><v-text-field v-model="diForm.notes" label="Notes" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="diForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="diDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="createIncome">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- New Regular Instruction Dialog -->
    <v-dialog v-model="regDialog" max-width="540">
      <v-card title="New Regular Instruction">
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-select v-model="regForm.fundClientId" :items="clients" item-title="displayName" item-value="id" label="Fund Client *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="regForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="regForm.projectId" :items="regProjects" item-title="name" item-value="id" label="Project" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="regForm.debitDayOfMonth" type="number" label="Debit Day (1-28)" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="regForm.startDate" type="date" label="Start Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="regForm.expirationDate" type="date" label="Expiration Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="regForm.grossAmount" type="number" label="Gross Amount *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="regForm.feeType" :items="['Percent','Amount']" label="Fee Type" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="regForm.feeValue" type="number" step="0.01" label="Fee Value" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="regForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="regDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="createRegularInstruction">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
