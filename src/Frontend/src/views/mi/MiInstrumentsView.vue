<script setup lang="ts">
import { ref, watch, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiInstrument, MiClosePrice, MiInternalClosePrice, MiHolding, MiIssuer,
  MiSector, MiSubSector, MiInstrumentUniverse, MiInstrumentSyariah, MiBenchmarkIndex,
  MiAumMarket, MiCurrency, MiFund, MiMasterValue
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
const countries = ref<MiMasterValue[]>([])

// Instrument Create / Edit Dialog (Adaptive by InstrumentGroup — Freedcamp #68931503 & #69034328)
const insDialog = ref(false)
const editingInsId = ref<string | null>(null)
const defaultInsForm = () => ({
  code: '', name: '', shortName: '', isinCode: '', bloombergIsin: '', bloombergCode: '',
  sedol: '', countryCode: 'ID', instrumentGroup: 'Equity', subType: 'Stock',
  issuerId: null as string | null, subSectorId: null as string | null, instrumentUniverseId: null as string | null,
  currencyId: currencies.value[0]?.id ?? null as string | null, marketCode: 'IDX', lotSize: 100, lotInShare: 100,
  couponRatePct: null as number | null, issueDate: null as string | null, maturityDate: null as string | null,
  couponFrequencyPerYear: null as number | null, interestDaysBasis: null as string | null,
  isAffiliated: false, isOffshore: false, isActive: true, submitImmediately: true
})
const insForm = ref(defaultInsForm())

watch(() => insForm.value.instrumentGroup, (grp) => {
  if (!editingInsId.value) {
    if (grp === 'Equity') { insForm.value.subType = 'Stock'; insForm.value.lotSize = 100; insForm.value.lotInShare = 100 }
    else if (grp === 'Bond') { insForm.value.subType = 'GovBond'; insForm.value.lotSize = 1; insForm.value.lotInShare = 1 }
    else if (grp === 'TimeDeposit') { insForm.value.subType = 'Deposit'; insForm.value.lotSize = 1; insForm.value.lotInShare = 1 }
    else if (grp === 'MutualFund') { insForm.value.subType = 'MutualFundUnit'; insForm.value.lotSize = 1; insForm.value.lotInShare = 1 }
  }
})

const openCreateInstrument = () => { editingInsId.value = null; insForm.value = defaultInsForm(); insDialog.value = true }
const openEditInstrument = (i: MiInstrument) => {
  editingInsId.value = i.id
  insForm.value = {
    code: i.code, name: i.name, shortName: i.shortName ?? '', isinCode: i.isinCode ?? '',
    bloombergIsin: i.bloombergIsin ?? '', bloombergCode: i.bloombergCode ?? '',
    sedol: i.sedol ?? '', countryCode: i.countryCode || 'ID',
    instrumentGroup: i.instrumentGroup, subType: i.subType,
    issuerId: i.issuerId ?? null, subSectorId: i.subSectorId ?? null, instrumentUniverseId: i.instrumentUniverseId ?? null,
    currencyId: i.currencyId, marketCode: i.marketCode, lotSize: i.lotSize, lotInShare: i.lotInShare ?? 100,
    couponRatePct: i.couponRatePct ?? null, issueDate: i.issueDate ?? null, maturityDate: i.maturityDate ?? null,
    couponFrequencyPerYear: i.couponFrequencyPerYear ?? null, interestDaysBasis: i.interestDaysBasis ?? null,
    isAffiliated: i.isAffiliated, isOffshore: i.isOffshore, isActive: i.isActive, submitImmediately: false
  }
  insDialog.value = true
}

// Close Price Create / Edit Dialog (+LowPrice / +HighPrice #64251444)
const cpDialog = ref(false)
const editingCpId = ref<string | null>(null)
const defaultCpForm = () => ({
  priceDate: new Date().toISOString().slice(0, 10),
  instrumentId: null as string | null,
  priceSource: 'IDX',
  closePrice: 0,
  lowPrice: null as number | null,
  highPrice: null as number | null,
  bidPrice: null as number | null,
  askPrice: null as number | null,
  dirtyPrice: null as number | null,
  accruedInterest: null as number | null,
  submitImmediately: true
})
const cpForm = ref(defaultCpForm())

const openCreateClosePrice = () => { editingCpId.value = null; cpForm.value = defaultCpForm(); cpDialog.value = true }
const openEditClosePrice = (p: MiClosePrice) => {
  editingCpId.value = p.id
  cpForm.value = {
    priceDate: p.priceDate, instrumentId: p.instrumentId, priceSource: p.priceSource,
    closePrice: p.closePrice, lowPrice: p.lowPrice ?? null, highPrice: p.highPrice ?? null,
    bidPrice: p.bidPrice ?? null, askPrice: p.askPrice ?? null,
    dirtyPrice: p.dirtyPrice ?? null, accruedInterest: p.accruedInterest ?? null, submitImmediately: false
  }
  cpDialog.value = true
}

const icpDialog = ref(false)
const icpForm = ref({ priceDate: new Date().toISOString().slice(0, 10), fundId: null as string | null, instrumentId: null as string | null, closePrice: 0, remarks: '', submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (filterGroup.value) params.group = filterGroup.value
    if (search.value.trim()) params.search = search.value.trim()

    const [ins, cp, icp, h, iss, s, ss, u, syr, bm, aum, cur, fnd, mvCountry] = await Promise.all([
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
      api.get<ApiResponse<MiMasterValue[]>>('/mi/reference/master-values', { params: { typeCode: 'COUNTRY', onlyActive: true } })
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
    countries.value = mvCountry.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load instruments & market data', 'error')
  } finally {
    loading.value = false
  }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

const saveInstrument = async () => {
  try {
    const payload = {
      ...insForm.value,
      couponRatePct: insForm.value.couponRatePct === ('' as any) ? null : insForm.value.couponRatePct,
      couponFrequencyPerYear: insForm.value.couponFrequencyPerYear === ('' as any) ? null : insForm.value.couponFrequencyPerYear,
      issueDate: insForm.value.issueDate || null,
      maturityDate: insForm.value.maturityDate || null
    }
    if (editingInsId.value) await api.put(`/mi/instruments/${editingInsId.value}`, payload)
    else await api.post('/mi/instruments', payload)
    insDialog.value = false
    snackbar.notify(editingInsId.value ? 'Instrument updated.' : 'Instrument saved.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveClosePrice = async () => {
  if (cpForm.value.lowPrice != null && cpForm.value.highPrice != null && Number(cpForm.value.lowPrice) > Number(cpForm.value.highPrice)) {
    snackbar.notify('Low Price cannot exceed High Price.', 'error')
    return
  }
  if (cpForm.value.lowPrice != null && Number(cpForm.value.closePrice) < Number(cpForm.value.lowPrice)) {
    snackbar.notify('Close Price cannot be lower than Low Price.', 'error')
    return
  }
  if (cpForm.value.highPrice != null && Number(cpForm.value.closePrice) > Number(cpForm.value.highPrice)) {
    snackbar.notify('Close Price cannot exceed High Price.', 'error')
    return
  }
  try {
    const cleanNum = (v: any) => (v === '' || v === undefined ? null : v)
    const payload = {
      ...cpForm.value,
      lowPrice: cleanNum(cpForm.value.lowPrice),
      highPrice: cleanNum(cpForm.value.highPrice),
      bidPrice: cleanNum(cpForm.value.bidPrice),
      askPrice: cleanNum(cpForm.value.askPrice),
      dirtyPrice: cleanNum(cpForm.value.dirtyPrice),
      accruedInterest: cleanNum(cpForm.value.accruedInterest)
    }
    if (editingCpId.value) await api.put(`/mi/instruments/close-prices/${editingCpId.value}`, payload)
    else await api.post('/mi/instruments/close-prices', payload)
    cpDialog.value = false
    snackbar.notify(editingCpId.value ? 'Close price updated.' : 'Close price saved.')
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
          Equities (SEDOL/LotInShare), Bonds &amp; SRBI, Time Deposits, Mutual Funds, 10-Decimal Close/Low/High Prices &amp; Taxonomy.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card class="materio-card overflow-hidden">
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
            <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreateInstrument">Add Instrument</v-btn>
          </div>

          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr>
                <th>Code / Short</th><th>Name &amp; Issuer</th><th>Group / SubType</th><th>ISIN / BBG / SEDOL</th><th>Country / Ccy / Market</th><th>Lot / Share</th><th>Coupon / Maturity</th><th>Status</th><th>Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="i in instruments" :key="i.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ i.code }}</div>
                  <div v-if="i.shortName" class="text-caption text-medium-emphasis">{{ i.shortName }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ i.name }}</div>
                  <div class="text-caption text-medium-emphasis">
                    {{ i.issuerName || '-' }} &middot; {{ i.subSectorName || '-' }}
                    <v-chip v-if="i.isAffiliated" size="x-small" color="warning" variant="tonal" class="ms-1">Affiliated</v-chip>
                  </div>
                </td>
                <td>
                  <v-chip size="x-small" color="primary" variant="tonal" class="me-1">{{ i.instrumentGroup }}</v-chip>
                  <v-chip size="x-small" :color="i.subType === 'SRBI' ? 'warning' : 'info'" variant="outlined">{{ i.subType }}</v-chip>
                </td>
                <td class="text-caption">
                  <div>{{ i.isinCode || '-' }}</div>
                  <div v-if="i.bloombergCode || i.sedol" class="text-medium-emphasis">{{ i.bloombergCode || '' }} {{ i.sedol ? `· SEDOL: ${i.sedol}` : '' }}</div>
                </td>
                <td class="text-caption">{{ i.countryCode || 'ID' }} / {{ i.currencyCode }} / {{ i.marketCode }}</td>
                <td class="text-caption">{{ i.lotSize }} / <strong>{{ i.lotInShare }}</strong></td>
                <td class="text-caption">
                  <span v-if="i.couponRatePct">{{ i.couponRatePct }}%</span>
                  <span v-if="i.maturityDate"> &middot; Mat: {{ i.maturityDate }}</span>
                  <span v-if="!i.couponRatePct && !i.maturityDate">-</span>
                </td>
                <td><ApprovalStatusChip :status="i.workflow.approvalStatus" :current-step="i.workflow.currentStepOrder" :total-steps="i.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="i.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditInstrument(i)" />
                    <MiWorkflowActions :workflow="i.workflow" :endpoint-base="`/mi/instruments/${i.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="prices">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Market Close Prices — 10-Decimal + Low/High Range ({{ closePrices.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="openCreateClosePrice">Add Close Price</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table mb-6 border rounded-lg">
            <thead>
              <tr><th>Date</th><th>Instrument</th><th>Source</th><th>Close Price</th><th>Low / High</th><th>Dirty / Accrued</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="p in closePrices" :key="p.id">
                <td>{{ p.priceDate }}</td>
                <td><strong>{{ p.instrumentCode }}</strong> — {{ p.instrumentName }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ p.priceSource }}</v-chip></td>
                <td class="font-weight-bold text-primary">{{ Number(p.closePrice).toFixed(6) }}</td>
                <td class="text-caption">
                  {{ p.lowPrice != null ? Number(p.lowPrice).toFixed(4) : '-' }} / {{ p.highPrice != null ? Number(p.highPrice).toFixed(4) : '-' }}
                </td>
                <td class="text-caption">{{ p.dirtyPrice ? Number(p.dirtyPrice).toFixed(6) : '-' }} / {{ p.accruedInterest ? Number(p.accruedInterest).toFixed(6) : '-' }}</td>
                <td><ApprovalStatusChip :status="p.workflow.approvalStatus" :current-step="p.workflow.currentStepOrder" :total-steps="p.workflow.totalSteps" /></td>
                <td>
                  <div class="d-flex align-center ga-1">
                    <v-btn v-if="p.workflow.isEditable" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEditClosePrice(p)" />
                    <MiWorkflowActions :workflow="p.workflow" :endpoint-base="`/mi/instruments/close-prices/${p.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div>
              <div class="text-subtitle-1 font-weight-bold">Internal Close Prices (Active Non-Dormant Funds Only)</div>
              <div class="text-caption text-medium-emphasis">Preserves full 10-decimal precision and strictly excludes Dormant funds (#64462127).</div>
            </div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="icpDialog = true">Add Internal Price</v-btn>
          </div>
          <v-table density="comfortable" class="mi-data-table border rounded-lg">
            <thead>
              <tr><th>Date</th><th>Fund</th><th>Instrument</th><th>Internal Close Price (10-Dec)</th><th>Remarks</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="ip in internalPrices" :key="ip.id">
                <td>{{ ip.priceDate }}</td>
                <td class="font-weight-bold text-primary">{{ ip.fundCode }}</td>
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
              <v-table density="compact" class="mi-data-table border rounded-lg mb-4">
                <thead><tr><th>Code</th><th>Name</th><th>Holding</th><th>Rating</th></tr></thead>
                <tbody><tr v-for="x in issuers" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td><td>{{ x.holdingName || '-' }}</td><td><v-chip size="x-small" color="success" variant="tonal">{{ x.rating || 'NR' }}</v-chip></td></tr></tbody>
              </v-table>
              <div class="text-subtitle-1 font-weight-bold mb-2">Holdings ({{ holdings.length }})</div>
              <v-table density="compact" class="mi-data-table border rounded-lg">
                <thead><tr><th>Code</th><th>Name</th></tr></thead>
                <tbody><tr v-for="x in holdings" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td></tr></tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Sub-Sectors ({{ subSectors.length }})</div>
              <v-table density="compact" class="mi-data-table border rounded-lg mb-4">
                <thead><tr><th>Code</th><th>Name</th><th>Sector</th></tr></thead>
                <tbody><tr v-for="x in subSectors" :key="x.id"><td class="font-weight-bold">{{ x.code }}</td><td>{{ x.name }}</td><td>{{ x.sectorName }}</td></tr></tbody>
              </v-table>
              <div class="text-subtitle-1 font-weight-bold mb-2">Instrument Universes ({{ universes.length }})</div>
              <v-table density="compact" class="mi-data-table border rounded-lg">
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
              <v-table density="compact" class="mi-data-table border rounded-lg mb-4">
                <thead><tr><th>Date</th><th>Code</th><th>Name</th><th>Value</th></tr></thead>
                <tbody><tr v-for="b in benchmarks" :key="b.id"><td>{{ b.indexDate }}</td><td class="font-weight-bold">{{ b.indexCode }}</td><td>{{ b.indexName }}</td><td class="font-weight-bold">{{ Number(b.indexValue).toFixed(4) }}</td></tr></tbody>
              </v-table>
              <div class="text-subtitle-1 font-weight-bold mb-2">Instrument Syariah DES ({{ syariahList.length }})</div>
              <v-table density="compact" class="mi-data-table border rounded-lg">
                <thead><tr><th>Date</th><th>Instrument</th><th>Period</th><th>Compliant</th></tr></thead>
                <tbody><tr v-for="s in syariahList" :key="s.id"><td>{{ s.effectiveDate }}</td><td>{{ s.instrumentCode }}</td><td>{{ s.periodLabel }}</td><td><v-chip size="x-small" :color="s.isSyariahCompliant ? 'success' : 'error'" variant="tonal">{{ s.isSyariahCompliant ? 'Syariah' : 'Non-Syariah' }}</v-chip></td></tr></tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-1 font-weight-bold mb-2">Market AUM Registry ({{ aumMarkets.length }})</div>
              <v-table density="compact" class="mi-data-table border rounded-lg">
                <thead><tr><th>Date</th><th>Manager</th><th>Category</th><th>Total AUM</th></tr></thead>
                <tbody><tr v-for="a in aumMarkets" :key="a.id"><td>{{ a.reportDate }}</td><td>{{ a.fundManagerName }}</td><td>{{ a.fundCategory || '-' }}</td><td class="font-weight-bold">{{ a.currencyCode }} {{ Number(a.totalAumAmount).toLocaleString() }}</td></tr></tbody>
              </v-table>
            </v-col>
          </v-row>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Adaptive Instrument Create / Edit Dialog -->
    <v-dialog v-model="insDialog" max-width="860" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">{{ editingInsId ? 'Edit Draft Instrument' : 'New Investment Instrument' }}</div>
            <div class="text-caption text-medium-emphasis">Adaptive form — displays Equity (SEDOL/LotInShare) or Fixed Income (Coupon/Maturity/DayBasis) panels automatically</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="insDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body" style="max-height: 70vh">
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-finance</v-icon></span><span>Core Identity &amp; Global Codes</span></div></div>
            <v-row>
              <v-col cols="12" md="3"><v-text-field v-model="insForm.code" label="Ticker / Series Code *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-text-field v-model="insForm.name" label="Instrument Official Name *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model="insForm.shortName" label="Short Name" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="insForm.instrumentGroup" :items="['Equity','Bond','TimeDeposit','MutualFund']" label="Instrument Group *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="insForm.subType" :items="['Stock','Rights','CorpBond','GovBond','SRBI','Sukuk','Deposit','RDPT','OffshoreEquity','MutualFundUnit']" label="Sub Type *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4">
                <v-select
                  v-model="insForm.countryCode"
                  :items="countries"
                  :item-title="(x: any) => (x && x.code ? `${x.code} — ${x.descOne}` : '')"
                  item-value="code"
                  label="Country (Master Value) *"
                  variant="outlined"
                  density="compact"
                />
              </v-col>
              <v-col cols="12" md="4"><v-text-field v-model="insForm.isinCode" label="ISIN Code" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="insForm.bloombergIsin" label="Bloomberg ISIN" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="insForm.bloombergCode" label="Bloomberg Code" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="insForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-text-field v-model="insForm.marketCode" label="Market (IDX/BI/OTC/SGX)" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="insForm.instrumentUniverseId" :items="universes" item-title="name" item-value="id" label="Universe" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="insForm.issuerId" :items="issuers" item-title="name" item-value="id" label="Issuer" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="insForm.subSectorId" :items="subSectors" item-title="name" item-value="id" label="Sub Sector" clearable variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <!-- Adaptive Equity Section -->
          <div v-if="insForm.instrumentGroup === 'Equity'" class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-chart-line</v-icon></span><span>Equity Specific Parameters (SEDOL &amp; LotInShare)</span></div></div>
            <v-row>
              <v-col cols="12" md="4"><v-text-field v-model="insForm.sedol" label="SEDOL Code (#69034328)" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model.number="insForm.lotSize" type="number" min="1" label="Lot Size *" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model.number="insForm.lotInShare" type="number" min="1" label="Lot In Share (Default 100) *" variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <!-- Adaptive Bond / Fixed Income / SRBI Section -->
          <div v-if="insForm.instrumentGroup === 'Bond' || insForm.instrumentGroup === 'TimeDeposit'" class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-file-percent-outline</v-icon></span><span>Fixed Income / Deposit Coupon &amp; Maturity Terms</span></div></div>
            <v-row>
              <v-col cols="6" md="4"><v-text-field v-model.number="insForm.couponRatePct" type="number" step="0.01" suffix="%" label="Coupon / Rate %" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model="insForm.issueDate" type="date" label="Issue Date" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="4"><v-text-field v-model="insForm.maturityDate" type="date" label="Maturity Date" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="6"><v-text-field v-model.number="insForm.couponFrequencyPerYear" type="number" label="Coupon Frequency / Year" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="6"><v-select v-model="insForm.interestDaysBasis" :items="['Actual360','Actual365','ActualActual','Thirty360']" label="Interest Days Basis" clearable variant="outlined" density="compact" /></v-col>
            </v-row>
          </div>

          <div class="mi-section-card">
            <div class="d-flex flex-wrap ga-6">
              <v-switch v-model="insForm.isAffiliated" label="Affiliated Party Instrument" color="warning" hide-details />
              <v-switch v-model="insForm.isOffshore" label="Offshore Instrument" color="primary" hide-details />
              <v-switch v-model="insForm.isActive" label="Active" color="success" hide-details />
              <v-switch v-model="insForm.submitImmediately" label="Submit immediately for approval" color="primary" hide-details />
            </div>
          </div>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="insDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveInstrument">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Close Price Create / Edit Dialog (+LowPrice / +HighPrice #64251444) -->
    <v-dialog v-model="cpDialog" max-width="620">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">{{ editingCpId ? 'Edit Draft Close Price' : 'New Market Close Price' }}</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="cpDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body">
          <v-row>
            <v-col cols="12" md="4"><v-text-field v-model="cpForm.priceDate" type="date" label="Price Date *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="4"><v-select v-model="cpForm.instrumentId" :items="instruments" :item-title="(x: any) => (x && x.code ? `${x.code} — ${x.name}` : '')" item-value="id" label="Instrument *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="4"><v-select v-model="cpForm.priceSource" :items="['IDX','PHEI','Bloomberg','Sinvest','Manual']" label="Price Source *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model.number="cpForm.lowPrice" type="number" step="0.00000001" label="Low Price (#64251444)" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model.number="cpForm.closePrice" type="number" step="0.00000001" label="Close Price *" variant="outlined" density="compact" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model.number="cpForm.highPrice" type="number" step="0.00000001" label="High Price (#64251444)" variant="outlined" density="compact" /></v-col>
            <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.bidPrice" type="number" step="0.0001" label="Bid Price" variant="outlined" density="compact" /></v-col>
            <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.askPrice" type="number" step="0.0001" label="Ask Price" variant="outlined" density="compact" /></v-col>
            <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.dirtyPrice" type="number" step="0.0001" label="Dirty Price" variant="outlined" density="compact" /></v-col>
            <v-col cols="6" md="3"><v-text-field v-model.number="cpForm.accruedInterest" type="number" step="0.0001" label="Accrued Int." variant="outlined" density="compact" /></v-col>
          </v-row>
          <v-switch v-model="cpForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="cpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveClosePrice">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Add Internal Close Price Dialog (Active Non-Dormant Funds Only) -->
    <v-dialog v-model="icpDialog" max-width="480">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">New Internal Close Price</div></div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-text-field v-model="icpForm.priceDate" type="date" label="Price Date *" variant="outlined" density="compact" />
          <v-select v-model="icpForm.fundId" :items="activeFunds" :item-title="(f: any) => (f && f.fundCode ? `${f.fundCode} — ${f.fundName}` : '')" item-value="id" label="Active Fund (Non-Dormant Only) *" variant="outlined" density="compact" />
          <v-select v-model="icpForm.instrumentId" :items="instruments" :item-title="(x: any) => (x && x.code ? `${x.code} — ${x.name}` : '')" item-value="id" label="Instrument *" variant="outlined" density="compact" />
          <v-text-field v-model.number="icpForm.closePrice" type="number" step="0.0000000001" label="Internal Close Price (10-Decimal) *" variant="outlined" density="compact" />
          <v-text-field v-model="icpForm.remarks" label="Remarks" variant="outlined" density="compact" />
          <v-switch v-model="icpForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer"><v-spacer /><v-btn variant="text" @click="icpDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveInternalPrice">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
