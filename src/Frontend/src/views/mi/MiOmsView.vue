<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type { MiInvestmentOrder, MiFund, MiInstrument, MiBank, MiCounterpart } from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const activeGroupTab = ref('ALL')
const filterFundId = ref<string | null>(null)
const search = ref('')
const today = new Date().toISOString().slice(0, 10)

const orders = ref<MiInvestmentOrder[]>([])
const funds = ref<MiFund[]>([])
const instruments = ref<MiInstrument[]>([])
const banks = ref<MiBank[]>([])
const brokers = ref<MiCounterpart[]>([])

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const orderDialog = ref(false)
const saving = ref(false)
const form = ref({
  orderDate: today, valueDate: today, fundId: '', fundCashAccountId: null as string | null,
  instrumentId: '', orderAction: 'Buy' as 'Buy' | 'Sell' | 'Placement' | 'Rollover' | 'Liquidate',
  inputMethod: 'Lot' as 'Amount' | 'Unit' | 'Lot',
  orderQuantity: 10000, targetPrice: 10250, cashAvailableSnapshot: 12000000000, aumNettSnapshot: 85000000000, remarks: '',
  orderLots: 100 as number | null, boardType: 'RG' as string | null, isOffshore: false, indicativeBrokerId: null as string | null,
  nominalAmount: 1000000000 as number | null, cleanPrice: 99.5 as number | null, yieldPct: 6.75 as number | null, accruedDays: 0 as number | null, accruedInterest: 0 as number | null, isNettMode: true, isCrossFund: false, counterpartFundId: null as string | null,
  bankId: null as string | null, bankBranchId: null as string | null, parentDepositOrderId: null as string | null, interestRatePct: 5.5 as number | null, interestDaysBasis: 'Actual365' as string | null,
  placementDate: today as string | null, maturityDate: today as string | null, interestPaymentType: 'Maturity' as string | null, amountToTransfer: 1000000000 as number | null,
  feePct: 0 as number | null, submitImmediately: true
})

const selectedInstrument = computed(() => instruments.value.find(i => i.id === form.value.instrumentId) ?? null)

const actionOptions = computed(() => {
  if (selectedInstrument.value?.instrumentGroup === 'TimeDeposit') {
    return ['Placement', 'Rollover', 'Liquidate']
  }
  return ['Buy', 'Sell']
})

const loadAll = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (activeGroupTab.value !== 'ALL') params.group = activeGroupTab.value
    if (filterFundId.value) params.fundId = filterFundId.value
    if (search.value.trim()) params.search = search.value.trim()

    const [o, f, ins, b, cp] = await Promise.all([
      api.get<ApiResponse<MiInvestmentOrder[]>>('/mi/oms/orders', { params }),
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: false } }),
      api.get<ApiResponse<MiInstrument[]>>('/mi/instruments'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
      api.get<ApiResponse<MiCounterpart[]>>('/mi/reference/counterparts'),
    ])
    orders.value = o.data.data
    funds.value = f.data.data
    instruments.value = ins.data.data
    banks.value = b.data.data
    brokers.value = cp.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load OMS orders', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  form.value.fundId = funds.value[0]?.id ?? ''
  form.value.instrumentId = instruments.value[0]?.id ?? ''
  form.value.bankId = banks.value[0]?.id ?? null
  orderDialog.value = true
}

const submitOrder = async () => {
  saving.value = true
  try {
    const { data } = await api.post<ApiResponse<MiInvestmentOrder>>('/mi/oms/orders', form.value)
    orderDialog.value = false
    snackbar.notify(
      data.data.isExposureBreached
        ? `Order ${data.data.workflow.documentNumber} saved — SOFT EXPOSURE BREACH alerted to Compliance!`
        : `OMS Order ${data.data.workflow.documentNumber} created.`,
      data.data.isExposureBreached ? 'warning' : 'success'
    )
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to place OMS order', 'error')
  } finally {
    saving.value = false
  }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Order Management System (OMS)</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Normalized Front Office OMS — Equity, Bond (incl. SRBI &amp; Cross-Fund), Time Deposit (Placement/Rollover/Liquidate) &amp; Mutual Fund with Pre-Trade Exposure Check.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreate">New OMS Order</v-btn>
      </div>
    </div>

    <v-card>
      <v-tabs v-model="activeGroupTab" color="primary" class="px-4 pt-2 border-b" @update:model-value="loadAll">
        <v-tab value="ALL">All Orders</v-tab>
        <v-tab value="Equity" prepend-icon="mdi-chart-line">OMS Equity</v-tab>
        <v-tab value="Bond" prepend-icon="mdi-certificate-outline">OMS Bond &amp; SRBI</v-tab>
        <v-tab value="TimeDeposit" prepend-icon="mdi-bank-outline">OMS Time Deposit</v-tab>
        <v-tab value="MutualFund" prepend-icon="mdi-briefcase-outline">OMS Mutual Fund</v-tab>
      </v-tabs>

      <div class="d-flex flex-wrap align-center ga-3 pa-4 border-b">
        <v-select v-model="filterFundId" :items="funds" item-title="fundCode" item-value="id" label="Fund" clearable density="compact" variant="outlined" hide-details style="max-width: 200px" @update:model-value="loadAll" />
        <v-text-field v-model="search" label="Search Order No / Instrument" prepend-inner-icon="mdi-magnify" density="compact" variant="outlined" hide-details style="max-width: 280px" @keyup.enter="loadAll" />
      </div>

      <v-table density="comfortable">
        <thead>
          <tr>
            <th>Order No / Dates</th>
            <th>Fund &amp; Instrument</th>
            <th>Action &amp; Specifics</th>
            <th class="text-right">Qty / Price / Gross</th>
            <th>Dealing / Settlement</th>
            <th>Pre-Trade</th>
            <th>Approval</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="o in orders" :key="o.id">
            <td>
              <div class="font-weight-bold text-primary">{{ o.workflow.documentNumber }}</div>
              <div class="text-caption text-medium-emphasis">Ord: {{ o.orderDate }} &middot; Val: {{ o.valueDate }}</div>
            </td>
            <td>
              <div class="font-weight-bold">{{ o.fundCode }} &rarr; {{ o.instrumentCode }}</div>
              <div class="text-caption text-medium-emphasis">{{ o.instrumentGroup }} / {{ o.instrumentSubType }}</div>
            </td>
            <td class="text-caption">
              <v-chip size="x-small" :color="o.orderAction === 'Buy' || o.orderAction === 'Placement' ? 'success' : o.orderAction === 'Rollover' ? 'info' : 'error'" variant="tonal" class="font-weight-bold mb-1">{{ o.orderAction }}</v-chip>
              <div v-if="o.equityDetail">Board {{ o.equityDetail.boardType }} &middot; {{ o.equityDetail.orderLots }} lots</div>
              <div v-if="o.bondDetail">{{ o.bondDetail.bondSubType }} &middot; Yield {{ o.bondDetail.yieldPct ?? '-' }}% &middot; {{ o.bondDetail.isNettMode ? 'Nett' : 'Gross' }}</div>
              <div v-if="o.timeDepositDetail">{{ o.timeDepositDetail.bankName }} &middot; {{ o.timeDepositDetail.interestRatePct }}% ({{ o.timeDepositDetail.tenorDays }}d) &middot; Transfer: {{ Number(o.timeDepositDetail.amountToTransfer).toLocaleString() }}</div>
            </td>
            <td class="text-right text-caption">
              <div>Qty: <strong>{{ Number(o.orderQuantity).toLocaleString() }}</strong> @ {{ Number(o.targetPrice).toFixed(4) }}</div>
              <div class="font-weight-bold text-primary">{{ o.currencyCode }} {{ Number(o.orderGrossAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div>
            </td>
            <td>
              <v-chip size="x-small" :color="o.dealingStatus === 'Dealt' ? 'success' : 'warning'" variant="tonal" class="me-1">{{ o.dealingStatus }}</v-chip>
              <v-chip size="x-small" :color="o.settlementStatus === 'Settled' ? 'primary' : 'secondary'" variant="outlined">{{ o.settlementStatus }}</v-chip>
            </td>
            <td>
              <v-tooltip v-if="o.isExposureBreached" :text="o.breachNotes || 'Exposure Breach'">
                <template #activator="{ props: tp }"><v-chip v-bind="tp" size="x-small" color="error" prepend-icon="mdi-alert" variant="flat">BREACH</v-chip></template>
              </v-tooltip>
              <v-chip v-else size="x-small" color="success" variant="tonal">Pass</v-chip>
            </td>
            <td><ApprovalStatusChip :status="o.workflow.approvalStatus" :current-step="o.workflow.currentStepOrder" :total-steps="o.workflow.totalSteps" /></td>
            <td><MiWorkflowActions :workflow="o.workflow" :endpoint-base="`/mi/oms/orders/${o.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Create OMS Order Dialog -->
    <v-dialog v-model="orderDialog" max-width="760" scrollable>
      <v-card title="Place New OMS Investment Order">
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-select v-model="form.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="form.instrumentId" :items="instruments" item-title="code" item-value="id" label="Instrument (Equity / Bond / SRBI / TD) *" variant="outlined" density="comfortable" @update:model-value="form.orderAction = actionOptions[0] as any" /></v-col>
            <v-col cols="4"><v-select v-model="form.orderAction" :items="actionOptions" label="Order Action *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="form.orderDate" type="date" label="Order Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="form.valueDate" type="date" label="Value Date *" variant="outlined" density="comfortable" /></v-col>
          </v-row>

          <v-divider class="my-3" />

          <!-- Instrument-Specific Extension Fields -->
          <div v-if="selectedInstrument?.instrumentGroup === 'Equity'">
            <div class="text-subtitle-2 font-weight-bold text-primary mb-2">Equity Order Detail</div>
            <v-row dense>
              <v-col cols="4"><v-text-field v-model.number="form.orderLots" type="number" label="Order Lots *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-text-field v-model.number="form.targetPrice" type="number" label="Target Price *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-select v-model="form.boardType" :items="['RG','NG','TN']" label="Board Type" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="6"><v-select v-model="form.indicativeBrokerId" :items="brokers" item-title="name" item-value="id" label="Indicative Broker" clearable variant="outlined" density="comfortable" /></v-col>
              <v-col cols="6"><v-switch v-model="form.isOffshore" label="Offshore Equity" color="primary" hide-details /></v-col>
            </v-row>
          </div>

          <div v-else-if="selectedInstrument?.instrumentGroup === 'Bond'">
            <div class="text-subtitle-2 font-weight-bold text-primary mb-2">Bond / SRBI Order Detail ({{ selectedInstrument.subType }})</div>
            <v-row dense>
              <v-col cols="4"><v-text-field v-model.number="form.nominalAmount" type="number" label="Nominal Amount *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-text-field v-model.number="form.cleanPrice" type="number" step="0.0001" label="Clean Price (%) *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-text-field v-model.number="form.yieldPct" type="number" step="0.01" label="Yield %" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="6"><v-switch v-model="form.isNettMode" label="Nett Calculation Mode" color="primary" hide-details /></v-col>
              <v-col cols="6"><v-switch v-model="form.isCrossFund" label="Cross-Fund Bond Trade" color="warning" hide-details /></v-col>
            </v-row>
          </div>

          <div v-else-if="selectedInstrument?.instrumentGroup === 'TimeDeposit'">
            <div class="text-subtitle-2 font-weight-bold text-primary mb-2">Time Deposit Detail ({{ form.orderAction }})</div>
            <v-row dense>
              <v-col cols="6"><v-select v-model="form.bankId" :items="banks" item-title="name" item-value="id" label="Placement Bank *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="6"><v-text-field v-model.number="form.orderQuantity" type="number" label="Principal Amount *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-text-field v-model.number="form.interestRatePct" type="number" step="0.05" label="Interest Rate %" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-text-field v-model="form.placementDate" type="date" label="Placement Date" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="4"><v-text-field v-model="form.maturityDate" type="date" label="Maturity Date" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="12" v-if="form.orderAction === 'Liquidate'">
                <v-alert type="info" variant="tonal" density="compact">Amount to Transfer is automatically locked to <strong>0</strong> for Liquidate orders.</v-alert>
              </v-col>
            </v-row>
          </div>

          <div v-else>
            <v-row dense>
              <v-col cols="6"><v-text-field v-model.number="form.orderQuantity" type="number" label="Order Amount / Units *" variant="outlined" density="comfortable" /></v-col>
              <v-col cols="6"><v-text-field v-model.number="form.targetPrice" type="number" step="0.0001" label="Estimated NAV *" variant="outlined" density="comfortable" /></v-col>
            </v-row>
          </div>

          <v-text-field v-model="form.remarks" label="Remarks" variant="outlined" density="comfortable" class="mt-3" />
          <v-switch v-model="form.submitImmediately" label="Submit immediately for Investment Manager Approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer /><v-btn variant="text" @click="orderDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" :loading="saving" @click="submitOrder">Place Order</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
