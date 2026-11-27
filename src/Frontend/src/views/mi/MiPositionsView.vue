<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type {
  MiUnitClientPosition, MiUnitFeeSummary, MiUnitReconcileBatch, MiUnitReconcileItem, MiFund, MiFundClientListItem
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

// FCP Filters
const fcpDateFrom = ref<string | null>(null)
const fcpDateTo = ref<string | null>(null)
const fcpScope = ref<string | null>(null)
const fcpFundId = ref<string | null>(null)

// Unit Fee Filters
const feeDateFrom = ref<string | null>(null)
const feeDateTo = ref<string | null>(null)
const feeFundId = ref<string | null>(null)
const feeScopeFilter = ref<string>('ALL')

// Generate FCP Dialog
const genFcpDialog = ref(false)
const genFcpForm = ref({ asOfDate: today, fundId: null as string | null, defaultNavPerUnit: null as number | null })

// Generate Fee Summary Dialog (Direct vs InDirect + Use DSC)
const genFeeDialog = ref(false)
const genFeeForm = ref({
  periodFrom: today,
  periodTo: today,
  fundId: null as string | null,
  fundClientId: null as string | null,
  feeScope: 'Direct' as 'Direct' | 'InDirect',
  useDsc: false
})

// Manual Unit Reconcile Batch Dialog
const recDialog = ref(false)
const recForm = ref({
  asOfDate: today,
  sourceType: 'IFUA' as 'IFUA' | 'SA_APERD',
  notes: '',
  rows: [{ fundId: '', fundClientId: '', externalAccountRef: '', externalUnits: 0 }]
})

// Import File Unit Reconcile Dialog
const recFileDialog = ref(false)
const recFileForm = ref({
  asOfDate: today,
  sourceType: 'IFUA' as 'IFUA' | 'SA_APERD',
  notes: '',
  rawText: ''
})

// Adjust Variance Item Dialog
const adjDialog = ref(false)
const adjItem = ref<MiUnitReconcileItem | null>(null)
const adjUnits = ref<number>(0)
const adjRemarks = ref('')

const loadAll = async () => {
  loading.value = true
  try {
    const fcpParams: Record<string, string> = {}
    if (fcpDateFrom.value) fcpParams.dateFrom = fcpDateFrom.value
    if (fcpDateTo.value) fcpParams.dateTo = fcpDateTo.value
    if (fcpScope.value) fcpParams.scope = fcpScope.value
    if (fcpFundId.value) fcpParams.fundId = fcpFundId.value

    const feeParams: Record<string, string> = {}
    if (feeDateFrom.value) feeParams.dateFrom = feeDateFrom.value
    if (feeDateTo.value) feeParams.dateTo = feeDateTo.value
    if (feeFundId.value) feeParams.fundId = feeFundId.value
    if (feeScopeFilter.value && feeScopeFilter.value !== 'ALL') feeParams.feeScope = feeScopeFilter.value

    const [p, fe, rc, f, c] = await Promise.all([
      api.get<ApiResponse<MiUnitClientPosition[]>>('/mi/positions/fcp', { params: fcpParams }),
      api.get<ApiResponse<MiUnitFeeSummary[]>>('/mi/positions/unit-fees', { params: feeParams }),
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

const openGenerateFee = (scope: 'Direct' | 'InDirect') => {
  genFeeForm.value = {
    periodFrom: feeDateFrom.value || today,
    periodTo: feeDateTo.value || today,
    fundId: feeFundId.value,
    fundClientId: null,
    feeScope: scope,
    useDsc: false
  }
  genFeeDialog.value = true
}

const runGenerateFee = async () => {
  try {
    const { data } = await api.post<ApiResponse<MiUnitFeeSummary[]>>('/mi/positions/unit-fees/generate', genFeeForm.value)
    genFeeDialog.value = false
    snackbar.notify(`Generated ${data.data.length} ${genFeeForm.value.feeScope} Unit Fee Summary row(s).`)
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Unit fee generation failed', 'error') }
}

const openRecDialog = () => {
  recForm.value = {
    asOfDate: today,
    sourceType: 'IFUA',
    notes: '',
    rows: [{ fundId: funds.value[0]?.id ?? '', fundClientId: clients.value[0]?.id ?? '', externalAccountRef: clients.value[0]?.ifuaNumber ?? '', externalUnits: 0 }]
  }
  recDialog.value = true
}

const addRecRow = () => {
  recForm.value.rows.push({ fundId: funds.value[0]?.id ?? '', fundClientId: clients.value[0]?.id ?? '', externalAccountRef: '', externalUnits: 0 })
}

const submitReconcile = async () => {
  try {
    await api.post('/mi/positions/reconcile', recForm.value)
    recDialog.value = false
    snackbar.notify('Unit Reconcile batch processed (Direct + APERD combined).')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Reconcile failed', 'error') }
}

const onRecFileSelected = (ev: Event) => {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const reader = new FileReader()
  reader.onload = () => { recFileForm.value.rawText = String(reader.result || '') }
  reader.readAsText(file)
}

const submitReconcileFile = async () => {
  if (!recFileForm.value.rawText.trim()) { snackbar.notify('Please upload or paste reconcile text content.', 'warning'); return }
  try {
    await api.post('/mi/positions/reconcile/import-text', recFileForm.value)
    recFileDialog.value = false
    snackbar.notify('Unit Reconcile file imported & matched cleanly.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'File import reconcile failed', 'error') }
}

const openAdjust = (item: MiUnitReconcileItem) => {
  adjItem.value = item
  adjUnits.value = Number((-item.varianceUnits).toFixed(6))
  adjRemarks.value = ''
  adjDialog.value = true
}

const submitAdjust = async () => {
  if (!adjItem.value) return
  try {
    await api.post(`/mi/positions/reconcile/items/${adjItem.value.id}/adjust`, {
      remarks: adjRemarks.value,
      adjustmentUnits: Number(adjUnits.value)
    })
    adjDialog.value = false
    snackbar.notify('Unit reconcile adjustment saved.')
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
          Daily Fund Client Position (Direct &amp; APERD) with Weighted Avg NAV, Direct/In-Direct &amp; DSC Fee Summary, and Combined Unit Reconcile.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card class="materio-card overflow-hidden">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="fcp" prepend-icon="mdi-chart-areaspline">Fund Client Position ({{ positions.length }})</v-tab>
        <v-tab value="fees" prepend-icon="mdi-percent-outline">Unit Fee Summary ({{ feeSummaries.length }})</v-tab>
        <v-tab value="reconcile" prepend-icon="mdi-scale-balance">Unit Reconcile ({{ reconcileBatches.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <!-- FCP Tab -->
        <v-window-item value="fcp">
          <div class="d-flex flex-wrap align-center ga-3 mb-4">
            <v-text-field v-model="fcpDateFrom" type="date" label="Date From" clearable density="compact" variant="outlined" hide-details style="max-width: 165px" @update:model-value="loadAll" />
            <v-text-field v-model="fcpDateTo" type="date" label="Date To" clearable density="compact" variant="outlined" hide-details style="max-width: 165px" @update:model-value="loadAll" />
            <v-select v-model="fcpScope" :items="['Direct','APERD']" label="Scope" clearable density="compact" variant="outlined" hide-details style="max-width: 150px" @update:model-value="loadAll" />
            <v-select v-model="fcpFundId" :items="funds" item-title="fundCode" item-value="id" label="Fund" clearable density="compact" variant="outlined" hide-details style="max-width: 190px" @update:model-value="loadAll" />
            <v-spacer />
            <v-btn color="primary" prepend-icon="mdi-cog-play-outline" @click="genFcpDialog = true">Generate FCP &amp; Avg NAV</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr>
                <th>Date / Scope</th><th>Fund</th><th>Client (SID / IFUA)</th>
                <th class="text-right">Opening</th><th class="text-right">Subs / SwIn / Div</th><th class="text-right">Red / SwOut</th>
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
                <td class="text-caption">
                  <div class="font-weight-semibold text-body-2">{{ p.clientName }}</div>
                  <div class="text-medium-emphasis">{{ p.clientCode }} &middot; SID: {{ p.clientSid || '-' }}</div>
                  <div v-if="p.clientIfua" class="text-medium-emphasis">IFUA: {{ p.clientIfua }}</div>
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
              <tr v-if="!positions.length"><td colspan="9" class="text-center py-6 text-medium-emphasis">No FCP positions found.</td></tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Unit Fee Summary Tab -->
        <v-window-item value="fees">
          <div class="d-flex flex-wrap align-center ga-3 mb-4">
            <v-text-field v-model="feeDateFrom" type="date" label="Date From" clearable density="compact" variant="outlined" hide-details style="max-width: 165px" @update:model-value="loadAll" />
            <v-text-field v-model="feeDateTo" type="date" label="Date To" clearable density="compact" variant="outlined" hide-details style="max-width: 165px" @update:model-value="loadAll" />
            <v-select v-model="feeFundId" :items="funds" item-title="fundCode" item-value="id" label="Fund" clearable density="compact" variant="outlined" hide-details style="max-width: 180px" @update:model-value="loadAll" />
            <v-btn-toggle v-model="feeScopeFilter" color="primary" density="compact" variant="outlined" mandatory @update:model-value="loadAll">
              <v-btn value="ALL" size="small">All</v-btn>
              <v-btn value="Direct" size="small">Direct</v-btn>
              <v-btn value="InDirect" size="small">In-Direct (APERD)</v-btn>
            </v-btn-toggle>
            <v-spacer />
            <v-btn color="primary" variant="flat" prepend-icon="mdi-calculator-variant-outline" @click="openGenerateFee('Direct')">Generate Direct</v-btn>
            <v-btn color="warning" variant="tonal" prepend-icon="mdi-account-network-outline" @click="openGenerateFee('InDirect')">Generate In-Direct (APERD)</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr>
                <th>Date / Scope</th><th>Fund</th><th>Client (SID / IFUA) &amp; Agent</th>
                <th class="text-right">Closing Units</th><th class="text-right">AUM Value</th>
                <th class="text-right">Mgmt Fee (%)</th><th class="text-right">Sharing Fee (%)</th>
                <th class="text-right">DSC Fee</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="f in feeSummaries" :key="f.id">
                <td>
                  <div class="font-weight-bold">{{ f.positionDate }}</div>
                  <v-chip size="x-small" :color="f.feeScope === 'InDirect' ? 'warning' : 'success'" variant="tonal">{{ f.feeScope }}</v-chip>
                </td>
                <td class="font-weight-bold text-primary">{{ f.fundCode }}</td>
                <td class="text-caption">
                  <div class="font-weight-semibold text-body-2">{{ f.clientName }}</div>
                  <div class="text-medium-emphasis">{{ f.clientCode }} &middot; SID: {{ f.clientSid || '-' }} &middot; IFUA: {{ f.clientIfua || '-' }}</div>
                  <div class="text-info">{{ f.agentName || 'Direct Channel' }}</div>
                </td>
                <td class="text-right">{{ Number(f.closingUnits).toFixed(4) }}</td>
                <td class="text-right">{{ Number(f.aumValue).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right font-weight-bold">{{ Number(f.managementFeeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }} ({{ f.managementFeePct }}%)</td>
                <td class="text-right">{{ Number(f.sharingFeeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }} ({{ f.sharingFeePct }}%)</td>
                <td class="text-right text-caption">
                  <template v-if="f.useDsc">
                    <div class="font-weight-bold text-warning">{{ Number(f.dscFeeAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }} ({{ f.dscFeePct }}%)</div>
                    <div class="text-medium-emphasis">{{ f.dscHoldingDays ?? 0 }} days</div>
                  </template>
                  <span v-else class="text-medium-emphasis">-</span>
                </td>
              </tr>
              <tr v-if="!feeSummaries.length"><td colspan="8" class="text-center py-6 text-medium-emphasis">No unit fee summaries found.</td></tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Unit Reconcile Tab -->
        <v-window-item value="reconcile">
          <div class="d-flex flex-wrap justify-end ga-2 mb-4">
            <v-btn variant="outlined" color="info" prepend-icon="mdi-file-upload-outline" @click="recFileDialog = true">Import File (IFUA / SA)</v-btn>
            <v-btn color="primary" prepend-icon="mdi-file-compare" @click="openRecDialog">Run Manual Reconcile</v-btn>
          </div>
          <div v-for="b in reconcileBatches" :key="b.id" class="mb-4 border rounded-lg overflow-hidden">
            <div class="d-flex flex-wrap justify-space-between align-center pa-3 bg-surface-variant ga-2">
              <div>
                <strong class="text-primary">{{ b.batchNumber }}</strong>
                <v-chip size="x-small" color="info" variant="tonal" class="ms-2">{{ b.sourceType }}</v-chip>
                <span class="text-caption ms-2">As Of: <strong>{{ b.asOfDate }}</strong></span>
              </div>
              <div class="text-caption">
                Matched: <strong class="text-success">{{ b.matchedCount }}</strong> &middot;
                Variance: <strong class="text-error">{{ b.varianceCount }}</strong> &middot;
                Adjusted: <strong class="text-primary">{{ b.adjustedCount }}</strong>
              </div>
            </div>
            <v-table density="compact" class="mi-data-table">
              <thead>
                <tr>
                  <th>Fund</th><th>Client / Ref</th>
                  <th class="text-right">Internal Units (Dir+APERD)</th><th class="text-right">External Units</th>
                  <th class="text-right">Variance</th><th class="text-right">Adjustment</th>
                  <th>Status</th><th>Action</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="i in b.items" :key="i.id">
                  <td class="font-weight-bold">{{ i.fundCode }}</td>
                  <td>{{ i.clientName }} <span class="text-caption text-medium-emphasis">({{ i.externalAccountRef || '-' }})</span></td>
                  <td class="text-right">{{ Number(i.internalUnits).toFixed(6) }}</td>
                  <td class="text-right">{{ Number(i.externalUnits).toFixed(6) }}</td>
                  <td class="text-right font-weight-bold" :class="i.varianceUnits !== 0 ? 'text-error' : 'text-success'">{{ Number(i.varianceUnits).toFixed(6) }}</td>
                  <td class="text-right font-weight-semibold text-primary">{{ i.adjustmentUnits ? Number(i.adjustmentUnits).toFixed(6) : '-' }}</td>
                  <td>
                    <v-chip size="x-small" :color="i.matchStatus === 'Matched' ? 'success' : i.matchStatus === 'Adjusted' ? 'primary' : 'error'" variant="tonal">{{ i.matchStatus }}</v-chip>
                    <div v-if="i.adjustmentRemarks" class="text-caption text-medium-emphasis">{{ i.adjustmentRemarks }}</div>
                  </td>
                  <td>
                    <v-btn v-if="i.matchStatus === 'Variance'" size="x-small" color="warning" variant="tonal" prepend-icon="mdi-send-check-outline" @click="openAdjust(i)">Send Adjustment</v-btn>
                  </td>
                </tr>
              </tbody>
            </v-table>
          </div>
          <div v-if="!reconcileBatches.length" class="mi-empty-box">No unit reconcile batches run yet.</div>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Generate FCP Dialog -->
    <v-dialog v-model="genFcpDialog" max-width="460">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">Generate FCP &amp; Weighted Avg NAV</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="genFcpForm.asOfDate" type="date" label="As Of Position Date *" variant="outlined" density="compact" />
          <v-select v-model="genFcpForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = All Funds)" clearable variant="outlined" density="compact" />
          <v-text-field v-model.number="genFcpForm.defaultNavPerUnit" type="number" step="0.0001" label="Override NAV / Unit (Optional)" variant="outlined" density="compact" />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="genFcpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="runGenerateFcp">Generate</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Generate Unit Fee Summary Dialog -->
    <v-dialog v-model="genFeeDialog" max-width="520">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header">
          <div class="text-h6 font-weight-bold">Generate Unit Fee Summary ({{ genFeeForm.feeScope }})</div>
          <div class="text-caption text-medium-emphasis">Accrues Management Fee, Sharing Fee &amp; optional holding-period DSC Fee</div>
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-select v-model="genFeeForm.feeScope" :items="[{ title: 'Direct Channel', value: 'Direct' }, { title: 'In-Direct (APERD Channel)', value: 'InDirect' }]" label="Fee Scope *" variant="outlined" density="compact" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="genFeeForm.periodFrom" type="date" label="Date From *" variant="outlined" density="compact" /></v-col>
            <v-col cols="6"><v-text-field v-model="genFeeForm.periodTo" type="date" label="Date To *" variant="outlined" density="compact" /></v-col>
          </v-row>
          <v-select v-model="genFeeForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="compact" />
          <v-select v-model="genFeeForm.fundClientId" :items="clients" :item-title="(c: any) => (c && c.clientCode ? `${c.clientCode} - ${c.displayName}` : '')" item-value="id" label="Client (Blank = ALL)" clearable variant="outlined" density="compact" />
          <v-switch v-model="genFeeForm.useDsc" label="Use DSC (Deferred Sales Charge based on Client Holding Period)" color="warning" density="compact" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="genFeeDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="runGenerateFee">Generate Data</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Manual Reconcile Dialog (Multi-Row) -->
    <v-dialog v-model="recDialog" max-width="820" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">Run Unit Reconcile (Combined Direct + APERD)</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="recDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row dense class="mb-3">
            <v-col cols="6"><v-text-field v-model="recForm.asOfDate" type="date" label="As Of Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="6"><v-select v-model="recForm.sourceType" :items="['IFUA','SA_APERD']" label="Source *" variant="outlined" density="compact" /></v-col>
          </v-row>
          <div class="d-flex justify-space-between align-center mb-2">
            <span class="text-subtitle-2 font-weight-bold">External Balance Rows ({{ recForm.rows.length }})</span>
            <v-btn size="x-small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="addRecRow">Add Row</v-btn>
          </div>
          <div v-for="(r, idx) in recForm.rows" :key="idx" class="mi-repeater-item">
            <v-row dense align="center">
              <v-col cols="12" md="3"><v-select v-model="r.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="12" md="4"><v-select v-model="r.fundClientId" :items="clients" :item-title="(c: any) => (c && c.clientCode ? `${c.clientCode} - ${c.displayName}` : '')" item-value="id" label="Client *" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="5" md="2"><v-text-field v-model="r.externalAccountRef" label="IFUA / SA Ref" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="5" md="2"><v-text-field v-model.number="r.externalUnits" type="number" step="0.0001" label="Ext Units" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="2" md="1" class="text-right"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" :disabled="recForm.rows.length <= 1" @click="recForm.rows.splice(idx, 1)" /></v-col>
            </v-row>
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="recDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="submitReconcile">Compare Units</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Import File Reconcile Dialog -->
    <v-dialog v-model="recFileDialog" max-width="640">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Import KSEI IFUA / SA APERD Reconcile File</div>
            <div class="text-caption text-medium-emphasis">Format: FundCode | IFUA_or_SID_or_ClientCode | ExternalUnits [| ExternalRef]</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="recFileDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="recFileForm.asOfDate" type="date" label="As Of Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="6"><v-select v-model="recFileForm.sourceType" :items="['IFUA','SA_APERD']" label="Source *" variant="outlined" density="compact" /></v-col>
          </v-row>
          <input type="file" accept=".txt,.csv" @change="onRecFileSelected" />
          <v-textarea v-model="recFileForm.rawText" label="Paste External Balance Rows" rows="6" variant="outlined" placeholder="MI-EQ01|PMI010000000123|54906.15|KSEI-IFUA" />
          <v-text-field v-model="recFileForm.notes" label="Notes" variant="outlined" density="compact" />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="recFileDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="submitReconcileFile">Import &amp; Match</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Send Adjustment Dialog (with Editable Adjustment Units) -->
    <v-dialog v-model="adjDialog" max-width="480">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">Send Unit Reconcile Adjustment</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-alert v-if="adjItem" type="info" variant="tonal" density="compact">
            <strong>{{ adjItem.fundCode }}</strong> &mdash; {{ adjItem.clientName }}<br />
            Internal: {{ Number(adjItem.internalUnits).toFixed(6) }} &middot; External: {{ Number(adjItem.externalUnits).toFixed(6) }} &middot; Variance: <strong>{{ Number(adjItem.varianceUnits).toFixed(6) }}</strong>
          </v-alert>
          <v-text-field v-model.number="adjUnits" type="number" step="0.000001" label="Adjustment Units *" variant="outlined" density="compact" />
          <v-textarea v-model="adjRemarks" label="Adjustment Reason / Ticket Reference *" rows="3" variant="outlined" density="compact" />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="adjDialog = false">Cancel</v-btn><v-btn color="warning" variant="flat" @click="submitAdjust">Send Adjustment</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
