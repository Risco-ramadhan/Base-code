<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type { MiRiskProfileMonitoringRow, MiPvrReportRow, MiTrialBalanceRow } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('risk')
const loading = ref(false)

const riskRows = ref<MiRiskProfileMonitoringRow[]>([])
const pvrRows = ref<MiPvrReportRow[]>([])
const tbRows = ref<MiTrialBalanceRow[]>([])

const loadAll = async () => {
  loading.value = true
  try {
    const [r, p, tb] = await Promise.all([
      api.get<ApiResponse<MiRiskProfileMonitoringRow[]>>('/mi/reports/risk-profile-monitoring'),
      api.get<ApiResponse<MiPvrReportRow[]>>('/mi/reports/pvr'),
      api.get<ApiResponse<MiTrialBalanceRow[]>>('/mi/reports/trial-balance'),
    ])
    riskRows.value = r.data.data
    pvrRows.value = p.data.data
    tbRows.value = tb.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load MI reports', 'error')
  } finally {
    loading.value = false
  }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">ProductMI Regulatory &amp; Executive Reports</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Unit Registry Risk Profile Monitoring, Fund Admin Portfolio Valuation Report (PVR), and Accounting Trial Balance Summary.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh Reports</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="risk" prepend-icon="mdi-account-alert-outline">Risk Profile Monitoring ({{ riskRows.length }})</v-tab>
        <v-tab value="pvr" prepend-icon="mdi-chart-donut">Portfolio Valuation Report / PVR ({{ pvrRows.length }})</v-tab>
        <v-tab value="tb" prepend-icon="mdi-scale-balance">Accounting Trial Balance ({{ tbRows.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="risk">
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>SID</th><th>IFUA</th><th>Client Name</th><th>Fund ID</th>
                <th>Investor Risk Profile</th><th>Fund Risk Profile</th>
                <th class="text-right">Unit Position</th><th class="text-right">Cash Position</th><th>Compliance</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(r, i) in riskRows" :key="i">
                <td class="text-caption font-weight-bold">{{ r.sidNumber || '-' }}</td>
                <td class="text-caption">{{ r.ifuaNumber || '-' }}</td>
                <td class="font-weight-medium">{{ r.clientName }}</td>
                <td class="font-weight-bold text-primary">{{ r.fundCode }}</td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ r.investorRiskProfile || 'N/A' }}</v-chip></td>
                <td><v-chip size="x-small" color="warning" variant="tonal">{{ r.fundRiskProfile || 'N/A' }}</v-chip></td>
                <td class="text-right">{{ Number(r.unitPosition).toFixed(6) }}</td>
                <td class="text-right font-weight-bold">{{ Number(r.cashPosition).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td>
                  <v-chip size="x-small" :color="r.isRiskMismatch ? 'error' : 'success'" variant="flat">
                    {{ r.isRiskMismatch ? 'MISMATCH' : 'ALIGNED' }}
                  </v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="pvr">
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr>
                <th>Date</th><th>Fund</th><th>Instrument</th><th class="text-right">Holdings</th>
                <th class="text-right">Avg Cost</th><th class="text-right">Close Price</th>
                <th class="text-right">Market Value</th><th class="text-right">Unrealized PnL</th><th class="text-right">Weight %</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(p, i) in pvrRows" :key="i">
                <td>{{ p.valuationDate }}</td>
                <td class="font-weight-bold text-primary">{{ p.fundCode }}</td>
                <td><strong>{{ p.instrumentCode }}</strong> — {{ p.instrumentName }} <v-chip size="x-small" variant="outlined">{{ p.instrumentGroup }}</v-chip></td>
                <td class="text-right">{{ Number(p.holdingUnits).toLocaleString() }}</td>
                <td class="text-right text-caption">{{ Number(p.avgCostPrice).toFixed(4) }}</td>
                <td class="text-right font-weight-medium">{{ Number(p.marketClosePrice).toFixed(6) }}</td>
                <td class="text-right font-weight-bold">{{ Number(p.marketValueBase).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right font-weight-bold" :class="p.unrealizedGainLoss >= 0 ? 'text-success' : 'text-error'">{{ Number(p.unrealizedGainLoss).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right font-weight-bold text-primary">{{ Number(p.weightPct).toFixed(2) }}%</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="tb">
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Fund</th><th>Internal GL Account</th><th>Account Name</th><th class="text-right">Total Debit</th><th class="text-right">Total Credit</th><th class="text-right">Net Balance</th></tr></thead>
            <tbody>
              <tr v-for="(tb, i) in tbRows" :key="i">
                <td class="font-weight-bold text-primary">{{ tb.fundCode }}</td>
                <td class="font-weight-bold">{{ tb.internalAccountCode }}</td>
                <td>{{ tb.accountName }}</td>
                <td class="text-right">{{ Number(tb.totalDebit).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right">{{ Number(tb.totalCredit).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                <td class="text-right font-weight-bold">{{ Number(tb.netBalance).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>
  </div>
</template>
