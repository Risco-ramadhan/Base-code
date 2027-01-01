<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type { ApiResponse, MyPayslipSummary } from '@/types/api'

const snackbar = useSnackbarStore()
const loading = ref(false)
const items = ref<MyPayslipSummary[]>([])

const fmtMoney = (v: number) => `Rp ${Math.round(v || 0).toLocaleString('id-ID')}`

const fetchPayslips = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<MyPayslipSummary[]>>('/hris/payroll/my-payslips')
    items.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load payslips'), 'error')
  } finally {
    loading.value = false
  }
}

const openPrint = async (p: MyPayslipSummary) => {
  try {
    const resp = await api.get(`/hris/payroll/runs/${p.runId}/items/${p.itemId}/payslip-html`, { responseType: 'text' })
    const win = window.open('', '_blank')
    if (win) {
      win.document.write(resp.data)
      win.document.close()
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to open payslip'), 'error')
  }
}

onMounted(fetchPayslips)
</script>

<template>
  <div>
    <PageHeader
      title="My Payslips"
      subtitle="Confidential self-service archive of your finalized and paid monthly payslips."
    />

    <v-card class="eb-surface">
      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />
      <v-table v-if="items.length > 0">
        <thead>
          <tr>
            <th>Period</th>
            <th>Pay Date</th>
            <th class="text-end">Gross Earnings</th>
            <th class="text-end">PPh 21</th>
            <th class="text-end">Deductions</th>
            <th class="text-end">Net Pay</th>
            <th class="text-end">Print / PDF</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="p in items" :key="p.itemId">
            <td class="py-3">
              <div class="text-body-2 font-weight-medium">{{ p.periodName }}</div>
              <div class="eb-mono text-caption text-medium-emphasis">{{ p.periodCode }} · {{ p.runType }}</div>
            </td>
            <td class="eb-mono text-caption">{{ p.payDate }}</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(p.grossEarnings) }}</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(p.pph21Amount) }}</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(p.totalDeductions) }}</td>
            <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold" style="color: rgb(var(--v-theme-primary))">{{ fmtMoney(p.netPay) }}</td>
            <td class="text-end">
              <v-btn size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-printer-outline" @click="openPrint(p)">
                View / Print
              </v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>
      <EmptyState
        v-else-if="!loading"
        icon="mdi-file-account-outline"
        title="No finalized payslips yet"
        description="Once HR locks and finalizes a payroll run, your payslip will appear here securely."
      />
    </v-card>
  </div>
</template>
