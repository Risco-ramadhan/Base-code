<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type { MiInvestmentOrder, MiInvestmentExecution, MiInvestmentSettlement, MiCounterpart } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('dealing')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const openOrders = ref<MiInvestmentOrder[]>([])
const executions = ref<MiInvestmentExecution[]>([])
const settlements = ref<MiInvestmentSettlement[]>([])
const counterparts = ref<MiCounterpart[]>([])

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const execDialog = ref(false)
const execForm = ref({
  investmentOrderId: '', counterpartId: '', dealDate: today,
  donePrice: 94.1256789, doneLot: 5000000000, overrideDoneVolume: null as number | null,
  acqDate: null as string | null, acqPrice: null as number | null, acqVolume: null as number | null,
  brokerReference: '', submitImmediately: true
})

const setDialog = ref(false)
const setForm = ref({
  investmentExecutionId: '', scheduledSettlementDate: today, settlementMode: 'DVP',
  fundCashAccountId: null as string | null, isMaturedDeposit: false, settlementReference: '', notes: '', submitImmediately: true
})

const loadAll = async () => {
  loading.value = true
  try {
    const [o, ex, st, cp] = await Promise.all([
      api.get<ApiResponse<MiInvestmentOrder[]>>('/mi/oms/orders', { params: { status: 'Approved' } }),
      api.get<ApiResponse<MiInvestmentExecution[]>>('/mi/dealing/executions'),
      api.get<ApiResponse<MiInvestmentSettlement[]>>('/mi/dealing/settlements'),
      api.get<ApiResponse<MiCounterpart[]>>('/mi/reference/counterparts'),
    ])
    openOrders.value = o.data.data
    executions.value = ex.data.data
    settlements.value = st.data.data
    counterparts.value = cp.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load dealing & settlement data', 'error')
  } finally {
    loading.value = false
  }
}

const openExecDialog = () => {
  const firstOpen = openOrders.value.find(o => o.dealingStatus !== 'Dealt') ?? openOrders.value[0]
  if (firstOpen) {
    execForm.value.investmentOrderId = firstOpen.id
    execForm.value.donePrice = firstOpen.targetPrice
    execForm.value.doneLot = firstOpen.equityDetail?.orderLots ?? firstOpen.orderQuantity
  }
  execForm.value.counterpartId = counterparts.value[0]?.id ?? ''
  execDialog.value = true
}

const saveExecution = async () => {
  try { await api.post('/mi/dealing/executions', execForm.value); execDialog.value = false; snackbar.notify('Dealing execution recorded with auto-computed broker charges.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Execution failed', 'error') }
}

const openSettleDialog = (execId: string) => {
  setForm.value.investmentExecutionId = execId
  setDialog.value = true
}

const saveSettlement = async () => {
  try { await api.post('/mi/dealing/settlements', setForm.value); setDialog.value = false; snackbar.notify('Settlement instruction created.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Settlement creation failed', 'error') }
}

const confirmSettle = async (id: string) => {
  try {
    await api.post(`/mi/dealing/settlements/${id}/confirm`, { actualSettlementDate: today, exportPtp: true })
    snackbar.notify('Settlement confirmed & PTP exported.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Confirm failed', 'error') }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Dealing &amp; Settlement Instructions</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Record broker executions (Done Price/Lot/Volume, Commission/Levy/KPEI/VAT/WHT/Sell Tax &amp; Bond Acq Data) and DVP/PTP Settlements.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="dealing" prepend-icon="mdi-handshake-outline">Dealing Instructions ({{ executions.length }})</v-tab>
        <v-tab value="settlement" prepend-icon="mdi-bank-check">Settlement Instructions ({{ settlements.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="dealing">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="openExecDialog">Record Broker Execution</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>Dealing No / Order</th><th>Fund / Instrument</th><th>Broker</th>
                <th class="text-right">Done Price &amp; Vol</th><th class="text-right">Charges (Comm/Levy/VAT/Tax)</th>
                <th class="text-right">Net Proceeds</th><th>Approval</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="e in executions" :key="e.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ e.workflow.documentNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ e.orderDocNo }} &middot; {{ e.dealDate }}</div>
                </td>
                <td>
                  <div class="font-weight-bold">{{ e.fundCode }} &rarr; {{ e.instrumentCode }}</div>
                  <v-chip size="x-small" color="info" variant="tonal">{{ e.instrumentGroup }} {{ e.orderAction }}</v-chip>
                </td>
                <td class="text-caption">{{ e.counterpartName }}</td>
                <td class="text-right text-caption">
                  <div>Price: <strong>{{ Number(e.donePrice).toFixed(4) }}</strong></div>
                  <div>Lot: {{ Number(e.doneLot).toLocaleString() }} &middot; Vol: {{ Number(e.doneVolume).toLocaleString() }}</div>
                </td>
                <td class="text-right text-caption">
                  <div>Comm: {{ Number(e.commissionAmount).toLocaleString() }} &middot; Levy: {{ Number(e.levyAmount).toLocaleString() }}</div>
                  <div>VAT: {{ Number(e.vatAmount).toLocaleString() }} &middot; Tax: {{ Number(e.capitalGainTaxAmount).toLocaleString() }}</div>
                </td>
                <td class="text-right font-weight-bold text-primary">{{ Number(e.netProceeds).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td><ApprovalStatusChip :status="e.workflow.approvalStatus" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-tooltip v-if="e.workflow.approvalStatus === 'Approved' && e.settlementCount === 0" text="Create Settlement Instruction">
                      <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-bank-transfer-out" size="x-small" color="success" variant="tonal" @click="openSettleDialog(e.id)" /></template>
                    </v-tooltip>
                    <MiWorkflowActions :workflow="e.workflow" :endpoint-base="`/mi/dealing/executions/${e.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="settlement">
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Settlement No / Order</th><th>Fund / Instrument</th><th>Scheduled / Actual</th><th>Mode</th><th class="text-right">Settlement Amount</th><th>Status &amp; PTP</th><th>Action</th></tr>
            </thead>
            <tbody>
              <tr v-for="s in settlements" :key="s.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ s.workflow.documentNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ s.executionDocNo }} / {{ s.orderDocNo }}</div>
                </td>
                <td><strong>{{ s.fundCode }}</strong> &rarr; {{ s.instrumentCode }}</td>
                <td class="text-caption">{{ s.scheduledSettlementDate }} / {{ s.actualSettlementDate || 'Pending' }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ s.settlementMode }}</v-chip></td>
                <td class="text-right font-weight-bold">{{ Number(s.settlementAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td>
                  <v-chip size="x-small" :color="s.settlementStatus === 'Settled' || s.settlementStatus === 'Matured' ? 'success' : 'warning'" variant="tonal" class="me-1">{{ s.settlementStatus }}</v-chip>
                  <v-chip v-if="s.ptpExportedAt" size="x-small" color="info" variant="outlined">PTP Sent</v-chip>
                </td>
                <td>
                  <v-btn v-if="s.settlementStatus === 'Pending'" size="x-small" color="success" variant="tonal" prepend-icon="mdi-check-decagram-outline" @click="confirmSettle(s.id)">Confirm &amp; PTP</v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <v-dialog v-model="execDialog" max-width="600">
      <v-card title="Record Dealing Instruction Execution">
        <v-card-text>
          <v-row dense>
            <v-col cols="12"><v-select v-model="execForm.investmentOrderId" :items="openOrders" item-title="workflow.documentNumber" item-value="id" label="Approved OMS Order *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="execForm.counterpartId" :items="counterparts" item-title="name" item-value="id" label="Executing Broker / Counterpart *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="execForm.dealDate" type="date" label="Deal Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="execForm.donePrice" type="number" step="0.0001" label="Done Price *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="execForm.doneLot" type="number" label="Done Lot / Nominal *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12"><v-text-field v-model="execForm.brokerReference" label="Broker Confirmation Reference" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="execForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="execDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveExecution">Save Execution</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="setDialog" max-width="480">
      <v-card title="Create Settlement Instruction">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="setForm.scheduledSettlementDate" type="date" label="Scheduled Settlement Date *" variant="outlined" density="comfortable" />
          <v-select v-model="setForm.settlementMode" :items="['DVP','FOP','Wire','InternalTransfer']" label="Settlement Mode *" variant="outlined" density="comfortable" />
          <v-text-field v-model="setForm.settlementReference" label="KSEI / Bank Reference" variant="outlined" density="comfortable" />
          <v-switch v-model="setForm.isMaturedDeposit" label="Matured Time Deposit Settlement" color="primary" hide-details />
          <v-switch v-model="setForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="setDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveSettlement">Create Settlement</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
