<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type {
  MiUnitClientPosition, MiUnitFeeSummary, MiUnitReconcileBatch, MiFund, MiFundClientListItem
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('fcp')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const positions = ref<MiUnitClientPosition[]>([])
const feeSummaries = ref<MiUnitFeeSummary[]>([])
const reconcileBatches = ref<MiUnitReconcileBatch[]>([])
const funds = ref<MiFund[]>([])
const clients = ref<MiFundClientListItem[]>([])

const fcpScope = ref<string | null>(null)
const fcpFundId = ref<string | null>(null)

// Generate FCP Dialog
const genFcpDialog = ref(false)
const genFcpForm = ref({ asOfDate: today, fundId: null as string | null, defaultNavPerUnit: null as number | null })

// Generate Fee Summary Dialog
const genFeeDialog = ref(false)
const genFeeForm = ref({ periodFrom: today, periodTo: today, fundId: null as string | null, fundClientId: null as string | null })

// New Unit Reconcile Batch Dialog
const recDialog = ref(false)
const recForm = ref({
  asOfDate: today,
  sourceType: 'IFUA' as 'IFUA' | 'SA_APERD',
  notes: '',
  rows: [{ fundId: '', fundClientId: '', externalAccountRef: 'PMI010000000123', externalUnits: 54906.15 }]
})

// Adjust Variance Item Dialog
const adjDialog = ref(false)
const adjItemId = ref<string | null>(null)
const adjRemarks = ref('')

const loadAll = async () => {
  loading.value = true
  try {
    const fcpParams: Record<string, string> = {}
    if (fcpScope.value) fcpParams.scope = fcpScope.value
    if (fcpFundId.value) fcpParams.fundId = fcpFundId.value

    const [p, fe, rc, f, c] = await Promise.all([
      api.get<ApiResponse<MiUnitClientPosition[]>>('/mi/positions/fcp', { params: fcpParams }),
      api.get<ApiResponse<MiUnitFeeSummary[]>>('/mi/positions/unit-fees'),
      api.get<ApiResponse<MiUnitReconcileBatch[]>>('/mi/positions/reconcile'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
      api.get<ApiResponse<MiFundClientListItem[]>>('/mi/clients'),
    ])
    positions.value = p.data.data
    feeSummaries.value = fe.data.data
    reconcileBatches.value = rc.data.data
    funds.value = f.data.data
    clients.value = c.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load positions & reconcile data', 'error')
  } finally {
    loading.value = false
  }
}

const runGenerateFcp = async () => {
  try {
    const { data } = await api.post<ApiResponse<{ generatedRows: number; batchTag: string }>>('/mi/positions/fcp/generate', genFcpForm.value)
    genFcpDialog.value = false
    snackbar.notify(`Generated ${data.data.generatedRows} FCP & Avg NAV row(s) [${data.data.batchTag}].`)
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'FCP generation failed', 'error') }
}

const runGenerateFee = async () => {
  try {
    const { data } = await api.post<ApiResponse<MiUnitFeeSummary[]>>('/mi/positions/unit-fees/generate', genFeeForm.value)
    genFeeDialog.value = false
    snackbar.notify(`Generated ${data.data.length} Unit Fee Summary row(s).`)
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Unit fee generation failed', 'error') }
}

const openRecDialog = () => {
  recForm.value.rows = [{ fundId: funds.value[0]?.id ?? '', fundClientId: clients.value[0]?.id ?? '', externalAccountRef: clients.value[0]?.ifuaNumber ?? '', externalUnits: 54906.15 }]
  recDialog.value = true
}

const submitReconcile = async () => {
  try {
    await api.post('/mi/positions/reconcile', recForm.value)
    recDialog.value = false
    snackbar.notify('Unit Reconcile batch processed.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Reconcile failed', 'error') }
}

const openAdjust = (itemId: string) => { adjItemId.value = itemId; adjRemarks.value = ''; adjDialog.value = true }

const submitAdjust = async () => {
  if (!adjItemId.value) return
  try {
    await api.post(`/mi/positions/reconcile/items/${adjItemId.value}/adjust`, { remarks: adjRemarks.value })
    adjDialog.value = false
    snackbar.notify('Unit reconcile adjustment sent.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Adjustment failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">FCP, Unit Fee Summary &amp; Unit Reconcile</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Daily Fund Client Position (Direct &amp; APERD) with Weighted Avg NAV, Management/Sharing Fee Accrual, and KSEI/SA Unit Reconciliation.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="fcp" prepend-icon="mdi-chart-areaspline">Fund Client Position ({{ positions.length }})</v-tab>
        <v-tab value="fees" prepend-icon="mdi-percent-outline">Unit Fee Summary ({{ feeSummaries.length }})</v-tab>
        <v-tab value="reconcile" prepend-icon="mdi-scale-balance">Unit Reconcile ({{ reconcileBatches.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <!-- FCP Tab -->
        <v-window-item value="fcp">
          <div class="d-flex flex-wrap align-center ga-3 mb-4">
            <v-select v-model="fcpScope" :items="['Direct','APERD']" label="Scope" clearable density="compact" variant="outlined" hide-details style="max-width: 160px" @update:model-value="loadAll" />
            <v-select v-model="fcpFundId" :items="funds" item-title="fundCode" item-value="id" label="Fund" clearable density="compact" variant="outlined" hide-details style="max-width: 200px" @update:model-value="loadAll" />
            <v-spacer />
            <v-btn color="primary" prepend-icon="mdi-cog-play-outline" @click="genFcpDialog = true">Generate FCP &amp; Avg NAV</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>Date / Scope</th><th>Fund</th><th>Client</th>
                <th class="text-right">Opening Units</th><th class="text-right">Subs / SwIn / Div</th><th class="text-right">Red / SwOut</th>
                <th class="text-right">Closing Units</th><th class="text-right">NAV / Avg NAV</th><th class="text-right">Market Value</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="p in positions" :key="p.id">
                <td>
                  <div class="font-weight-bold">{{ p.positionDate }}</div>
                  <v-chip size="x-small" :color="p.positionScope === 'APERD' ? 'warning' : 'success'" variant="tonal">{{ p.positionScope }}</v-chip>
                </td>
                <td class="font-weight-bold text-primary">{{ p.fundCode }}</td>
                <td>
                  <div class="font-weight-medium">{{ p.clientName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ p.clientCode }}</div>
                </td>
                <td class="text-right text-caption">{{ Number(p.openingUnits).toFixed(4) }}</td>
                <td class="text-right text-caption text-success">+{{ (Number(p.subscriptionUnits) + Number(p.switchInUnits) + Number(p.dividendUnits)).toFixed(4) }}</td>
                <td class="text-right text-caption text-error">-{{ (Number(p.redemptionUnits) + Number(p.switchOutUnits)).toFixed(4) }}</td>
                <td class="text-right font-weight-bold">{{ Number(p.closingUnits).toFixed(6) }}</td>
                <td class="text-right text-caption">
                  <div>NAV: <strong>{{ Number(p.navPerUnit).toFixed(4) }}</strong></div>
                  <div>Avg: {{ Number(p.averageUnitCostNav).toFixed(4) }}</div>
                </td>
                <td class="text-right font-weight-bold text-primary">{{ Number(p.marketValue).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Unit Fee Summary Tab -->
        <v-window-item value="fees">
          <div class="d-flex justify-end mb-4">
            <v-btn color="primary" prepend-icon="mdi-calculator-variant-outline" @click="genFeeDialog = true">Generate Unit Fee Summary</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Date</th><th>Fund</th><th>Client / Agent</th><th class="text-right">Closing Units</th><th class="text-right">AUM Value</th><th class="text-right">Mgmt Fee (%)</th><th class="text-right">Sharing Fee (%)</th></tr>
            </thead>
            <tbody>
              <tr v-for="f in feeSummaries" :key="f.id">
                <td>{{ f.positionDate }}</td>
                <td class="font-weight-bold">{{ f.fundCode }}</td>
                <td>
                  <div class="font-weight-medium">{{ f.clientName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ f.agentName || 'Direct' }}</div>
                </td>
                <td class="text-right">{{ Number(f.closingUnits).toFixed(4) }}</td>
                <td class="text-right">{{ Number(f.aumValue).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right font-weight-bold">{{ Number(f.managementFeeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }} ({{ f.managementFeePct }}%)</td>
                <td class="text-right">{{ Number(f.sharingFeeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }} ({{ f.sharingFeePct }}%)</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Unit Reconcile Tab -->
        <v-window-item value="reconcile">
          <div class="d-flex justify-end mb-4">
            <v-btn color="primary" prepend-icon="mdi-file-compare" @click="openRecDialog">Run Unit Reconcile (IFUA / SA)</v-btn>
          </div>
          <div v-for="b in reconcileBatches" :key="b.id" class="mb-4 border rounded">
            <div class="d-flex justify-space-between align-center pa-3 bg-surface-variant">
              <div>
                <strong class="text-primary">{{ b.batchNumber }}</strong>
                <v-chip size="x-small" color="info" variant="tonal" class="ms-2">{{ b.sourceType }}</v-chip>
                <span class="text-caption ms-2">As Of: {{ b.asOfDate }}</span>
              </div>
              <div class="text-caption">
                Matched: <strong class="text-success">{{ b.matchedCount }}</strong> &middot;
                Variance: <strong class="text-error">{{ b.varianceCount }}</strong> &middot;
                Adjusted: <strong class="text-primary">{{ b.adjustedCount }}</strong>
              </div>
            </div>
            <v-table density="compact">
              <thead>
                <tr><th>Fund</th><th>Client / Ref</th><th class="text-right">Internal Units</th><th class="text-right">External Units</th><th class="text-right">Variance</th><th>Status</th><th>Action</th></tr>
              </thead>
              <tbody>
                <tr v-for="i in b.items" :key="i.id">
                  <td class="font-weight-bold">{{ i.fundCode }}</td>
                  <td>{{ i.clientName }} <span class="text-caption text-medium-emphasis">({{ i.externalAccountRef || '-' }})</span></td>
                  <td class="text-right">{{ Number(i.internalUnits).toFixed(6) }}</td>
                  <td class="text-right">{{ Number(i.externalUnits).toFixed(6) }}</td>
                  <td class="text-right font-weight-bold" :class="i.varianceUnits !== 0 ? 'text-error' : 'text-success'">{{ Number(i.varianceUnits).toFixed(6) }}</td>
                  <td>
                    <v-chip size="x-small" :color="i.matchStatus === 'Matched' ? 'success' : i.matchStatus === 'Adjusted' ? 'primary' : 'error'" variant="tonal">{{ i.matchStatus }}</v-chip>
                    <div v-if="i.adjustmentRemarks" class="text-caption text-medium-emphasis">{{ i.adjustmentRemarks }}</div>
                  </td>
                  <td>
                    <v-btn v-if="i.matchStatus === 'Variance'" size="x-small" color="warning" variant="tonal" prepend-icon="mdi-send-check-outline" @click="openAdjust(i.id)">Send Adjustment</v-btn>
                  </td>
                </tr>
              </tbody>
            </v-table>
          </div>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Dialogs -->
    <v-dialog v-model="genFcpDialog" max-width="460">
      <v-card title="Generate FCP & Weighted Avg NAV">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="genFcpForm.asOfDate" type="date" label="As Of Position Date *" variant="outlined" density="comfortable" />
          <v-select v-model="genFcpForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = All Funds)" clearable variant="outlined" density="comfortable" />
          <v-text-field v-model.number="genFcpForm.defaultNavPerUnit" type="number" step="0.0001" label="Override NAV / Unit (Optional)" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="genFcpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="runGenerateFcp">Generate</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="genFeeDialog" max-width="460">
      <v-card title="Generate Unit Fee Summary">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="genFeeForm.periodFrom" type="date" label="Date From *" variant="outlined" density="comfortable" />
          <v-text-field v-model="genFeeForm.periodTo" type="date" label="Date To *" variant="outlined" density="comfortable" />
          <v-select v-model="genFeeForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="genFeeDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="runGenerateFee">Generate Data</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="recDialog" max-width="680">
      <v-card title="Run Unit Reconcile (Import IFUA / SA Balance)">
        <v-card-text>
          <v-row dense class="mb-3">
            <v-col cols="6"><v-text-field v-model="recForm.asOfDate" type="date" label="As Of Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="recForm.sourceType" :items="['IFUA','SA_APERD']" label="Source *" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-row v-for="(r, idx) in recForm.rows" :key="idx" dense class="mb-2">
            <v-col cols="3"><v-select v-model="r.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="4"><v-select v-model="r.fundClientId" :items="clients" item-title="displayName" item-value="id" label="Client" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="2"><v-text-field v-model="r.externalAccountRef" label="IFUA/SA" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="3"><v-text-field v-model.number="r.externalUnits" type="number" step="0.0001" label="External Units" density="compact" variant="outlined" hide-details /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="recDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="submitReconcile">Compare Units</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="adjDialog" max-width="440">
      <v-card title="Send Unit Reconcile Adjustment">
        <v-card-text>
          <v-textarea v-model="adjRemarks" label="Adjustment Reason / Ticket Reference *" rows="3" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="adjDialog = false">Cancel</v-btn><v-btn color="warning" variant="flat" @click="submitAdjust">Send Adjustment</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
