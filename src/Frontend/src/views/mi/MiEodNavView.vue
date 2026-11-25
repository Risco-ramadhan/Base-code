<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type { MiEodBatchRun, MiPortfolioValuation, MiCloseNav, MiFund } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('eod')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const batches = ref<MiEodBatchRun[]>([])
const valuations = ref<MiPortfolioValuation[]>([])
const closeNavs = ref<MiCloseNav[]>([])
const funds = ref<MiFund[]>([])

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const runDialog = ref(false)
const runForm = ref({ valuationDate: today, fundId: null as string | null, batchScope: 'FullEod' })

const voidDialog = ref(false)
const voidTargetId = ref<string | null>(null)
const voidReason = ref('')

const navDialog = ref(false)
const navForm = ref({ navDate: today, fundId: '', totalAssets: 85250000000, totalLiabilities: 250000000, outstandingUnits: 55721916.4328, navSource: 'Calculated', notes: '', submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const [b, v, n, f] = await Promise.all([
      api.get<ApiResponse<MiEodBatchRun[]>>('/mi/eod-nav/batches'),
      api.get<ApiResponse<MiPortfolioValuation[]>>('/mi/eod-nav/valuations'),
      api.get<ApiResponse<MiCloseNav[]>>('/mi/eod-nav/close-navs'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: false } }),
    ])
    batches.value = b.data.data
    valuations.value = v.data.data
    closeNavs.value = n.data.data
    funds.value = f.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load EOD & Close NAV data', 'error')
  } finally {
    loading.value = false
  }
}

const runEod = async () => {
  try {
    const { data } = await api.post<ApiResponse<MiEodBatchRun>>('/mi/eod-nav/run', runForm.value)
    runDialog.value = false
    snackbar.notify(`EOD Batch ${data.data.batchNumber} completed cleanly.`)
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'EOD run failed', 'error') }
}

const openVoid = (id: string) => { voidTargetId.value = id; voidReason.value = ''; voidDialog.value = true }
const submitVoid = async () => {
  if (!voidTargetId.value) return
  try {
    await api.post(`/mi/eod-nav/batches/${voidTargetId.value}/void`, { reason: voidReason.value })
    voidDialog.value = false
    snackbar.notify('EOD batch voided & balanced reversal journals posted.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Void failed', 'error') }
}

const saveManualNav = async () => {
  try { await api.post('/mi/eod-nav/close-navs', navForm.value); navDialog.value = false; snackbar.notify('Close NAV saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">End Day Trails &amp; Close NAV</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Versioned EOD Batch Runs (Portfolio Valuation, FCP, Dynamic Journals &amp; Auto-Reversal on Void) and 10-Decimal Close NAV with Auto-Sync to ClosePrice.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-play-circle-outline" @click="runDialog = true">Run End Day Trails</v-btn>
      </div>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="eod" prepend-icon="mdi-history">EOD Batch Runs ({{ batches.length }})</v-tab>
        <v-tab value="nav" prepend-icon="mdi-calculator">Close NAV ({{ closeNavs.length }})</v-tab>
        <v-tab value="val" prepend-icon="mdi-chart-pie">Portfolio Valuation ({{ valuations.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="eod">
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Batch No / Date</th><th>Scope &amp; Fund</th><th>Run Status</th><th>Execution Log &amp; Summary</th><th>Action</th></tr>
            </thead>
            <tbody>
              <tr v-for="b in batches" :key="b.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ b.batchNumber }}</div>
                  <div class="text-caption text-medium-emphasis">Val Date: {{ b.valuationDate }}</div>
                </td>
                <td>
                  <v-chip size="x-small" color="info" variant="tonal" class="me-1">{{ b.batchScope }}</v-chip>
                  <span class="font-weight-medium">{{ b.fundCode || 'ALL FUNDS' }}</span>
                </td>
                <td>
                  <v-chip size="x-small" :color="b.runStatus === 'Completed' ? 'success' : b.runStatus === 'Voided' ? 'error' : 'warning'" variant="tonal">{{ b.runStatus }}</v-chip>
                  <div v-if="b.voidReason" class="text-caption text-error mt-1">{{ b.voidReason }}</div>
                </td>
                <td class="text-caption">{{ b.logMessages || b.stepSummaryJson }}</td>
                <td>
                  <v-btn v-if="b.runStatus === 'Completed'" size="x-small" color="error" variant="tonal" prepend-icon="mdi-undo-variant" @click="openVoid(b.id)">Void &amp; Reverse</v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="nav">
          <div class="d-flex justify-end mb-3">
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="navForm.fundId = funds[0]?.id ?? ''; navDialog = true">Add Manual Close NAV</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Date / Doc No</th><th>Fund</th><th class="text-right">AUM (NAV)</th><th class="text-right">Outstanding Units</th><th class="text-right">NAV / Unit (10-Dec)</th><th>ClosePrice Sync</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="n in closeNavs" :key="n.id">
                <td>
                  <div class="font-weight-bold">{{ n.navDate }}</div>
                  <div class="text-caption text-medium-emphasis">{{ n.workflow.documentNumber }}</div>
                </td>
                <td><strong>{{ n.fundCode }}</strong><div class="text-caption text-medium-emphasis">{{ n.fundName }}</div></td>
                <td class="text-right font-weight-bold">{{ Number(n.netAssetValue).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right text-caption">{{ Number(n.outstandingUnits).toLocaleString(undefined, { maximumFractionDigits: 4 }) }}</td>
                <td class="text-right font-weight-bold text-primary">{{ Number(n.navPerUnit).toFixed(6) }}</td>
                <td><v-chip size="x-small" :color="n.isSyncedToClosePrice ? 'success' : 'secondary'" variant="tonal">{{ n.isSyncedToClosePrice ? 'Synced' : 'Pending' }}</v-chip></td>
                <td><ApprovalStatusChip :status="n.workflow.approvalStatus" :current-step="n.workflow.currentStepOrder" :total-steps="n.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="n.workflow" :endpoint-base="`/mi/eod-nav/close-navs/${n.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="val">
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Date</th><th>Fund / Instrument</th><th class="text-right">Holding Units</th><th class="text-right">Avg Cost / Close Price</th><th class="text-right">Market Value</th><th class="text-right">Unrealized PnL</th></tr>
            </thead>
            <tbody>
              <tr v-for="v in valuations" :key="v.id">
                <td>{{ v.valuationDate }}</td>
                <td><strong>{{ v.fundCode }}</strong> &rarr; {{ v.instrumentCode }} <v-chip size="x-small" variant="outlined" class="ms-1">{{ v.instrumentGroup }}</v-chip></td>
                <td class="text-right">{{ Number(v.holdingUnits).toLocaleString() }}</td>
                <td class="text-right text-caption">Cost: {{ Number(v.avgCostPrice).toFixed(4) }} &middot; Mkt: <strong>{{ Number(v.marketClosePrice).toFixed(6) }}</strong></td>
                <td class="text-right font-weight-bold text-primary">{{ Number(v.marketValueBase).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right font-weight-bold" :class="v.unrealizedGainLoss >= 0 ? 'text-success' : 'text-error'">{{ Number(v.unrealizedGainLoss).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <v-dialog v-model="runDialog" max-width="460">
      <v-card title="Run End Day Trails Engine">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="runForm.valuationDate" type="date" label="Valuation Date *" variant="outlined" density="comfortable" />
          <v-select v-model="runForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL Active Funds)" clearable variant="outlined" density="comfortable" />
          <v-select v-model="runForm.batchScope" :items="['FullEod','Portfolio','UnitRegistry','FundJournal']" label="Batch Scope *" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="runDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="runEod">Execute EOD</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="voidDialog" max-width="440">
      <v-card title="Void EOD Batch &amp; Auto-Reverse Journals">
        <v-card-text>
          <v-textarea v-model="voidReason" label="Mandatory Void / Revise Reason *" rows="3" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="voidDialog = false">Cancel</v-btn><v-btn color="error" variant="flat" @click="submitVoid">Confirm Void</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="navDialog" max-width="520">
      <v-card title="Manual Close NAV Entry">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="navForm.navDate" type="date" label="NAV Date *" variant="outlined" density="comfortable" />
          <v-select v-model="navForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="navForm.totalAssets" type="number" label="Total Assets *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="navForm.totalLiabilities" type="number" label="Total Liabilities *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="navForm.outstandingUnits" type="number" step="0.0001" label="Outstanding Units *" variant="outlined" density="comfortable" />
          <v-select v-model="navForm.navSource" :items="['Calculated','SinvestImport','Adjusted']" label="Source" variant="outlined" density="comfortable" />
          <v-switch v-model="navForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="navDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveManualNav">Save NAV</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
