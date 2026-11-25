<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiInstrument, MiClosePrice, MiInternalClosePrice, MiHolding, MiIssuer,
  MiSector, MiSubSector, MiInstrumentUniverse, MiInstrumentSyariah, MiBenchmarkIndex,
  MiAumMarket, MiCurrency, MiFund
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('instruments')
const loading = ref(false)
const filterGroup = ref<string | null>(null)
const search = ref('')
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const instruments = ref<MiInstrument[]>([])
const closePrices = ref<MiClosePrice[]>([])
const internalPrices = ref<MiInternalClosePrice[]>([])
const holdings = ref<MiHolding[]>([])
const issuers = ref<MiIssuer[]>([])
const sectors = ref<MiSector[]>([])
const subSectors = ref<MiSubSector[]>([])
const universes = ref<MiInstrumentUniverse[]>([])
const syariahList = ref<MiInstrumentSyariah[]>([])
const benchmarks = ref<MiBenchmarkIndex[]>([])
const aumMarkets = ref<MiAumMarket[]>([])
const currencies = ref<MiCurrency[]>([])
const activeFunds = ref<MiFund[]>([])

const insDialog = ref(false)
const insForm = ref({
  code: '', name: '', isinCode: '', instrumentGroup: 'Equity', subType: 'Stock',
  issuerId: null as string | null, subSectorId: null as string | null, instrumentUniverseId: null as string | null,
  currencyId: '', marketCode: 'IDX', lotSize: 100, couponRatePct: null as number | null,
  issueDate: null as string | null, maturityDate: null as string | null, couponFrequencyPerYear: null as number | null,
  interestDaysBasis: null as string | null, isOffshore: false, isActive: true, submitImmediately: true
})

const cpDialog = ref(false)
const cpForm = ref({ priceDate: new Date().toISOString().slice(0, 10), instrumentId: '', priceSource: 'IDX', closePrice: 0, bidPrice: null as number | null, askPrice: null as number | null, dirtyPrice: null as number | null, accruedInterest: null as number | null, submitImmediately: true })

const icpDialog = ref(false)
const icpForm = ref({ priceDate: new Date().toISOString().slice(0, 10), fundId: '', instrumentId: '', closePrice: 0, remarks: '', submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (filterGroup.value) params.group = filterGroup.value
    if (search.value.trim()) params.search = search.value.trim()

    const [ins, cp, icp, h, iss, s, ss, u, syr, bm, aum, cur, fnd] = await Promise.all([
      api.get<ApiResponse<MiInstrument[]>>('/mi/instruments', { params }),
      api.get<ApiResponse<MiClosePrice[]>>('/mi/instruments/close-prices'),
      api.get<ApiResponse<MiInternalClosePrice[]>>('/mi/instruments/internal-close-prices'),
      api.get<ApiResponse<MiHolding[]>>('/mi/instruments/holdings'),
      api.get<ApiResponse<MiIssuer[]>>('/mi/instruments/issuers'),
      api.get<ApiResponse<MiSector[]>>('/mi/instruments/sectors'),
      api.get<ApiResponse<MiSubSector[]>>('/mi/instruments/sub-sectors'),
      api.get<ApiResponse<MiInstrumentUniverse[]>>('/mi/instruments/universes'),
      api.get<ApiResponse<MiInstrumentSyariah[]>>('/mi/instruments/syariah'),
      api.get<ApiResponse<MiBenchmarkIndex[]>>('/mi/instruments/benchmarks'),
      api.get<ApiResponse<MiAumMarket[]>>('/mi/instruments/aum-market'),
      api.get<ApiResponse<MiCurrency[]>>('/mi/reference/currencies'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: false } }),
    ])
    instruments.value = ins.data.data
    closePrices.value = cp.data.data
    internalPrices.value = icp.data.data
    holdings.value = h.data.data
    issuers.value = iss.data.data
    sectors.value = s.data.data
    subSectors.value = ss.data.data
    universes.value = u.data.data
    syariahList.value = syr.data.data
    benchmarks.value = bm.data.data
    aumMarkets.value = aum.data.data
    currencies.value = cur.data.data
    activeFunds.value = fnd.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load instruments & market data', 'error')
  } finally {
    loading.value = false
  }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

const saveInstrument = async () => {
  try {
    await api.post('/mi/instruments', insForm.value)
    insDialog.value = false
    snackbar.notify('Instrument saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveClosePrice = async () => {
  try {
    await api.post('/mi/instruments/close-prices', cpForm.value)
    cpDialog.value = false
    snackbar.notify('Close price saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveInternalPrice = async () => {
  try {
    await api.post('/mi/instruments/internal-close-prices', icpForm.value)
    icpDialog.value = false
    snackbar.notify('Internal close price saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Instruments &amp; Market Data</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Equities, Bonds &amp; SRBI, Time Deposits, Mutual Funds, 10-Decimal Close Prices, Issuers, Sectors &amp; Benchmarks.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="instruments" prepend-icon="mdi-finance">Instruments ({{ instruments.length }})</v-tab>
        <v-tab value="prices" prepend-icon="mdi-currency-usd">Close &amp; Internal Prices</v-tab>
        <v-tab value="taxonomy" prepend-icon="mdi-domain">Issuers, Holdings &amp; Sectors</v-tab>
        <v-tab value="market" prepend-icon="mdi-chart-bell-curve-cumulative">Syariah, Benchmarks &amp; AUM</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="instruments">
          <div class="d-flex flex-wrap align-center ga-3 mb-4">
            <v-select
              v-model="filterGroup"
              :items="['Equity', 'Bond', 'TimeDeposit', 'MutualFund']"
              label="Instrument Group"
              clearable
              density="compact"
              variant="outlined"
              hide-details
              style="max-width: 200px"
              @update:model-value="loadAll"
            />
            <v-text-field
              v-model="search"
              label="Search ticker / ISIN / name"
              prepend-inner-icon="mdi-magnify"
              density="compact"
              variant="outlined"
              hide-details
              style="max-width: 280px"
              @keyup.enter="loadAll"
            />
            <v-spacer />
            <v-btn color="primary" prepend-icon="mdi-plus" @click="insDialog = true">Add Instrument</v-btn>
          </div>

          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>Code</th><th>Name</th><th>Group / SubType</th><th>ISIN</th><th>Ccy / Market</th><th>Lot</th><th>Coupon / Maturity</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="i in instruments" :key="i.id">
                <td class="font-weight-bold text-primary">{{ i.code }}</td>
                <td>
                  <div class="font-weight-medium">{{ i.name }}</div>
                  <div class="text-caption text-medium-emphasis">{{ i.issuerName || '-' }} &middot; {{ i.subSectorName || '-' }}</div>
                </td>
                <td>
                  <v-chip size="x-small" color="primary" variant="tonal" class="me-1">{{ i.instrumentGroup }}</v-chip>
                  <v-chip size="x-small" :color="i.subType === 'SRBI' ? 'warning' : 'info'" variant="outlined">{{ i.subType }}</v-chip>
                </td>
                <td class="text-caption">{{ i.isinCode || '-' }}</td>
                <td>{{ i.currencyCode }} / {{ i.marketCode }}</td>
                <td>{{ i.lotSize }}</td>
                <td class="text-caption">
                  <span v-if="i.couponRatePct">{{ i.couponRatePct }}%</span>
                  <span v-if="i.maturityDate"> &middot; Mat: {{ i.maturityDate }}</span>
                  <span v-if="!i.couponRatePct && !i.maturityDate">-</span>
                </td>
                <td><ApprovalStatusChip :status="i.workflow.approvalStatus" :current-step="i.workflow.currentStepOrder" :total-steps="i.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="i.workflow" :endpoint-base="`/mi/instruments/${i.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="prices">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Market Close Prices (10-Decimal Precision)</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="cpDialog = true">Add Close Price</v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded">
            <thead>
              <tr><th>Date</th><th>Instrument</th><th>Source</th><th>Close Price</th><th>Dirty / Accrued</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="p in closePrices" :key="p.id">
                <td>{{ p.priceDate }}</td>
                <td><strong>{{ p.instrumentCode }}</strong> — {{ p.instrumentName }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ p.priceSource }}</v-chip></td>
                <td class="font-weight-bold text-primary">{{ Number(p.closePrice).toFixed(8) }}</td>
                <td class="text-caption">{{ p.dirtyPrice ? Number(p.dirtyPrice).toFixed(6) : '-' }} / {{ p.accruedInterest ? Number(p.accruedInterest).toFixed(6) : '-' }}</td>
                <td><ApprovalStatusChip :status="p.workflow.approvalStatus" :current-step="p.workflow.currentStepOrder" :total-steps="p.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="p.workflow" :endpoint-base="`/mi/instruments/close-prices/${p.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div>
              <div class="text-subtitle-1 font-weight-bold">Internal Close Prices (Active Non-Dormant Funds Only)</div>
              <div class="text-caption text-medium-emphasis">Preserves full 10-decimal precision (resolves legacy 2-decimal rounding bug #64462127).</div>
            </div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="icpDialog = true">Add Internal Price</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Date</th><th>Fund</th><th>Instrument</th><th>Internal Close Price (10-Dec)</th><th>Remarks</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="ip in internalPrices" :key="ip.id">
                <td>{{ ip.priceDate }}</td>
                <td class="font-weight-bold">{{ ip.fundCode }}</td>
                <td>{{ ip.instrumentCode }} — {{ ip.instrumentName }}</td>
                <td class="font-weight-bold text-success">{{ Number(ip.closePrice).toFixed(10) }}</td>
                <td class="text-caption">{{ ip.remarks || '-' }}</td>
                <td><ApprovalStatusChip :status="ip.workflow.approvalStatus" :current-step="ip.workflow.currentStepOrder" :total-steps="ip.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="ip.workflow" :endpoint-base="`/mi/instruments/internal-close-prices/${ip.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="taxonomy">
          <v-row>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Issuers ({{ issuers.length }})</div>
              <v-table density="compact" class="border rounded mb-4">
                <thead><tr><th>Code</th><th>Name</th><th>Holding</th><th>Rating</th></tr></thead>
                <tbody><tr v-for="x in issuers" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td><td>{{ x.holdingName || '-' }}</td><td><v-chip size="x-small" color="success" variant="tonal">{{ x.rating || 'NR' }}</v-chip></td></tr></tbody>
              </v-table>
              <div class="text-subtitle-1 font-weight-bold mb-2">Holdings ({{ holdings.length }})</div>
              <v-table density="compact" class="border rounded">
                <thead><tr><th>Code</th><th>Name</th></tr></thead>
                <tbody><tr v-for="x in holdings" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td></tr></tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Sub-Sectors ({{ subSectors.length }})</div>
              <v-table density="compact" class="border rounded mb-4">
                <thead><tr><th>Code</th><th>Name</th><th>Sector</th></tr></thead>
                <tbody><tr v-for="x in subSectors" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td><td>{{ x.sectorName }}</td></tr></tbody>
              </v-table>
              <div class="text-subtitle-1 font-weight-bold mb-2">Instrument Universes ({{ universes.length }})</div>
              <v-table density="compact" class="border rounded">
                <thead><tr><th>Code</th><th>Name</th><th>Description</th></tr></thead>
                <tbody><tr v-for="x in universes" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td><td class="text-caption">{{ x.description || '-' }}</td></tr></tbody>
              </v-table>
            </v-col>
          </v-row>
        </v-window-item>

        <v-window-item value="market">
          <v-row>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Benchmark Indices ({{ benchmarks.length }})</div>
              <v-table density="compact" class="border rounded mb-4">
                <thead><tr><th>Date</th><th>Code</th><th>Name</th><th>Value</th></tr></thead>
                <tbody><tr v-for="b in benchmarks" :key="b.id"><td>{{ b.indexDate }}</td><td class="font-weight-bold">{{ b.indexCode }}</td><td>{{ b.indexName }}</td><td class="font-weight-bold">{{ Number(b.indexValue).toFixed(4) }}</td></tr></tbody>
              </v-table>
              <div class="text-subtitle-1 font-weight-bold mb-2">Instrument Syariah DES ({{ syariahList.length }})</div>
              <v-table density="compact" class="border rounded">
                <thead><tr><th>Date</th><th>Instrument</th><th>Period</th><th>Compliant</th></tr></thead>
                <tbody><tr v-for="s in syariahList" :key="s.id"><td>{{ s.effectiveDate }}</td><td>{{ s.instrumentCode }}</td><td>{{ s.periodLabel }}</td><td><v-chip size="x-small" :color="s.isSyariahCompliant ? 'success' : 'error'" variant="tonal">{{ s.isSyariahCompliant ? 'Syariah' : 'Non-Syariah' }}</v-chip></td></tr></tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Market AUM Registry ({{ aumMarkets.length }})</div>
              <v-table density="compact" class="border rounded">
                <thead><tr><th>Date</th><th>Manager</th><th>Category</th><th>Total AUM</th></tr></thead>
                <tbody><tr v-for="a in aumMarkets" :key="a.id"><td>{{ a.reportDate }}</td><td>{{ a.fundManagerName }}</td><td>{{ a.fundCategory || '-' }}</td><td class="font-weight-bold">{{ a.currencyCode }} {{ Number(a.totalAumAmount).toLocaleString() }}</td></tr></tbody>
              </v-table>
            </v-col>
          </v-row>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Add Instrument Dialog -->
    <v-dialog v-model="insDialog" max-width="640">
      <v-card title="New Investment Instrument">
        <v-card-text>
          <v-row dense>
            <v-col cols="4"><v-text-field v-model="insForm.code" label="Ticker / Series Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="8"><v-text-field v-model="insForm.name" label="Instrument Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="insForm.instrumentGroup" :items="['Equity','Bond','TimeDeposit','MutualFund']" label="Group *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="insForm.subType" :items="['Stock','Rights','CorpBond','GovBond','SRBI','Sukuk','Deposit','RDPT','OffshoreEquity','MutualFundUnit']" label="Sub Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="insForm.isinCode" label="ISIN Code" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="insForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="insForm.lotSize" type="number" label="Lot Size *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="insForm.issuerId" :items="issuers" item-title="name" item-value="id" label="Issuer" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="insForm.subSectorId" :items="subSectors" item-title="name" item-value="id" label="Sub Sector" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="insForm.marketCode" label="Market (IDX/BI/OTC)" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="insForm.couponRatePct" type="number" step="0.01" label="Coupon / Rate %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="insForm.maturityDate" type="date" label="Maturity Date" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <div class="d-flex ga-4 mt-2">
            <v-switch v-model="insForm.isOffshore" label="Offshore Instrument" color="primary" hide-details />
            <v-switch v-model="insForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
          </div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="insDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveInstrument">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Add Close Price Dialog -->
    <v-dialog v-model="cpDialog" max-width="480">
      <v-card title="New Market Close Price">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="cpForm.priceDate" type="date" label="Price Date *" variant="outlined" density="comfortable" />
          <v-select v-model="cpForm.instrumentId" :items="instruments" item-title="code" item-value="id" label="Instrument *" variant="outlined" density="comfortable" />
          <v-select v-model="cpForm.priceSource" :items="['IDX','PHEI','Bloomberg','Sinvest','Manual']" label="Price Source *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="cpForm.closePrice" type="number" step="0.00000001" label="Close Price (up to 10 dec) *" variant="outlined" density="comfortable" />
          <v-switch v-model="cpForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="cpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveClosePrice">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Add Internal Close Price Dialog -->
    <v-dialog v-model="icpDialog" max-width="480">
      <v-card title="New Internal Close Price">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="icpForm.priceDate" type="date" label="Price Date *" variant="outlined" density="comfortable" />
          <v-select v-model="icpForm.fundId" :items="activeFunds" item-title="fundCode" item-value="id" label="Active Fund *" variant="outlined" density="comfortable" />
          <v-select v-model="icpForm.instrumentId" :items="instruments" item-title="code" item-value="id" label="Instrument *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="icpForm.closePrice" type="number" step="0.0000000001" label="Internal Close Price (10-Decimal) *" variant="outlined" density="comfortable" />
          <v-text-field v-model="icpForm.remarks" label="Remarks" variant="outlined" density="comfortable" />
          <v-switch v-model="icpForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="icpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveInternalPrice">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
