<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import type { ApiResponse } from '@/types/api'
import type { MiCorporateAction, MiExercise, MiAssetMovement, MiFund, MiInstrument } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('ca')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const corporateActions = ref<MiCorporateAction[]>([])
const exercises = ref<MiExercise[]>([])
const assetMovements = ref<MiAssetMovement[]>([])
const funds = ref<MiFund[]>([])
const instruments = ref<MiInstrument[]>([])

const caDialog = ref(false)
const caForm = ref({
  instrumentId: '', actionType: 'CashDividend', cumDate: today, exDate: today, recordingDate: today, paymentDate: today,
  ratioNumerator: null as number | null, ratioDenominator: null as number | null, amountPerUnit: 150, taxRatePct: 0,
  notes: '', sampleFundId: null as string | null, sampleEligibleQuantity: 10000 as number | null, submitImmediately: true
})

const amvDialog = ref(false)
const amvForm = ref({
  movementDate: today, fromFundId: '', toFundId: '', instrumentId: '',
  currentBalanceUnits: 1000000000, movePercentage: 50, valuationPrice: 99.8425, reason: '', submitImmediately: true
})

const loadAll = async () => {
  loading.value = true
  try {
    const [ca, ex, amv, f, ins] = await Promise.all([
      api.get<ApiResponse<MiCorporateAction[]>>('/mi/corporate-actions'),
      api.get<ApiResponse<MiExercise[]>>('/mi/corporate-actions/exercises'),
      api.get<ApiResponse<MiAssetMovement[]>>('/mi/corporate-actions/asset-movements'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
      api.get<ApiResponse<MiInstrument[]>>('/mi/instruments'),
    ])
    corporateActions.value = ca.data.data
    exercises.value = ex.data.data
    assetMovements.value = amv.data.data
    funds.value = f.data.data
    instruments.value = ins.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load corporate actions & movements', 'error')
  } finally {
    loading.value = false
  }
}

const saveCa = async () => {
  try { await api.post('/mi/corporate-actions', caForm.value); caDialog.value = false; snackbar.notify('Corporate action saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveMovement = async () => {
  try { await api.post('/mi/corporate-actions/asset-movements', amvForm.value); amvDialog.value = false; snackbar.notify('Asset movement saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Corporate Actions, Exercise &amp; Asset Movement</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Dividend/Coupon/Split Entitlements, Rights/Warrant Exercise, and Partial/Full Portfolio Asset Movement between Funds.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="ca" prepend-icon="mdi-calendar-star">Corporate Actions ({{ corporateActions.length }})</v-tab>
        <v-tab value="movement" prepend-icon="mdi-swap-horizontal">Asset Movement ({{ assetMovements.length }})</v-tab>
        <v-tab value="exercise" prepend-icon="mdi-file-sign">Exercise ({{ exercises.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="ca">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="caForm.instrumentId = instruments[0]?.id ?? ''; caForm.sampleFundId = funds[0]?.id ?? null; caDialog = true">New Corporate Action</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Doc No / Instrument</th><th>Action Type</th><th>Cum / Ex / Pay</th><th class="text-right">Amt / Unit</th><th>Fund Entitlements</th><th>Status</th></tr>
            </thead>
            <tbody>
              <tr v-for="c in corporateActions" :key="c.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ c.instrumentCode }}</div>
                  <div class="text-caption text-medium-emphasis">{{ c.workflow.documentNumber }}</div>
                </td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ c.actionType }}</v-chip></td>
                <td class="text-caption">{{ c.cumDate }} / {{ c.exDate }} / {{ c.paymentDate }}</td>
                <td class="text-right font-weight-bold">{{ Number(c.amountPerUnit).toFixed(4) }}</td>
                <td class="text-caption">
                  <div v-for="e in c.entitlements" :key="e.id">
                    <strong>{{ e.fundCode }}</strong>: {{ Number(e.eligibleQuantity).toLocaleString() }} qty &rarr; <strong>{{ Number(e.netEntitlementAmount).toLocaleString() }}</strong>
                  </div>
                </td>
                <td><ApprovalStatusChip :status="c.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="movement">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="amvForm.fromFundId = funds[0]?.id ?? ''; amvForm.toFundId = funds[1]?.id ?? ''; amvForm.instrumentId = instruments[0]?.id ?? ''; amvDialog = true">New Asset Movement</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Doc No / Date</th><th>From &rarr; To Fund</th><th>Instrument</th><th class="text-right">Balance &amp; Move %</th><th class="text-right">Move Units &amp; Value</th><th>Reason</th><th>Status</th></tr>
            </thead>
            <tbody>
              <tr v-for="m in assetMovements" :key="m.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ m.workflow.documentNumber }}</div>
                  <div class="text-caption text-medium-emphasis">{{ m.movementDate }}</div>
                </td>
                <td><strong>{{ m.fromFundCode }}</strong> &rarr; <strong>{{ m.toFundCode }}</strong></td>
                <td>{{ m.instrumentCode }} <v-chip size="x-small" variant="outlined">{{ m.instrumentGroup }}</v-chip></td>
                <td class="text-right text-caption">
                  <div>Bal: {{ Number(m.currentBalanceUnits).toLocaleString() }}</div>
                  <v-chip size="x-small" color="warning" variant="tonal">{{ m.movePercentage }}%</v-chip>
                </td>
                <td class="text-right text-caption">
                  <div>{{ Number(m.moveUnits).toLocaleString() }} units</div>
                  <div class="font-weight-bold text-primary">{{ Number(m.moveValue).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div>
                </td>
                <td class="text-caption">{{ m.reason || '-' }}</td>
                <td><ApprovalStatusChip :status="m.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="exercise">
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Doc No</th><th>Date</th><th>Fund</th><th>Source &rarr; Target</th><th class="text-right">Qty @ Price</th><th class="text-right">Total</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="x in exercises" :key="x.id">
                <td class="font-weight-bold">{{ x.workflow.documentNumber }}</td><td>{{ x.exerciseDate }}</td><td>{{ x.fundCode }}</td>
                <td>{{ x.sourceInstrumentCode }} &rarr; {{ x.targetInstrumentCode }}</td>
                <td class="text-right">{{ Number(x.exerciseQuantity).toLocaleString() }} @ {{ x.exercisePrice }}</td>
                <td class="text-right font-weight-bold">{{ Number(x.totalExerciseAmount).toLocaleString() }}</td>
                <td><ApprovalStatusChip :status="x.workflow.approvalStatus" /></td>
              </tr>
              <tr v-if="!exercises.length"><td colspan="7" class="text-center py-6 text-caption text-medium-emphasis">No rights/warrant exercises recorded yet.</td></tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <v-dialog v-model="caDialog" max-width="580">
      <v-card title="New Corporate Action">
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-select v-model="caForm.instrumentId" :items="instruments" item-title="code" item-value="id" label="Instrument *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="caForm.actionType" :items="['CashDividend','StockDividend','BonusShare','StockSplit','ReverseSplit','Coupon','RedemptionMaturity','RightsIssue']" label="Action Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="3"><v-text-field v-model="caForm.cumDate" type="date" label="Cum Date" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="3"><v-text-field v-model="caForm.exDate" type="date" label="Ex Date" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="3"><v-text-field v-model="caForm.recordingDate" type="date" label="Rec Date" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="3"><v-text-field v-model="caForm.paymentDate" type="date" label="Pay Date" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="caForm.amountPerUnit" type="number" step="0.01" label="Amount / Unit *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="caForm.taxRatePct" type="number" step="0.01" label="Tax Rate %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="caForm.sampleFundId" :items="funds" item-title="fundCode" item-value="id" label="Entitled Fund" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="caForm.sampleEligibleQuantity" type="number" label="Eligible Qty" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="caForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="caDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCa">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="amvDialog" max-width="560">
      <v-card title="New Partial / Full Asset Movement">
        <v-card-text>
          <v-row dense>
            <v-col cols="4"><v-text-field v-model="amvForm.movementDate" type="date" label="Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="amvForm.fromFundId" :items="funds" item-title="fundCode" item-value="id" label="From Fund *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="amvForm.toFundId" :items="funds" item-title="fundCode" item-value="id" label="To Fund *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="amvForm.instrumentId" :items="instruments" item-title="code" item-value="id" label="Instrument *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="amvForm.currentBalanceUnits" type="number" label="Current Balance *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="amvForm.movePercentage" type="number" label="Move % (1-100) *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="amvForm.valuationPrice" type="number" step="0.0001" label="Valuation Price *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12"><v-text-field v-model="amvForm.reason" label="Reason / Rebalancing Notes" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="amvForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="amvDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveMovement">Save Movement</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
