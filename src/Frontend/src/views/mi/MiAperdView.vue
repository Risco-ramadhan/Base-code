<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type { MiAperdImportBatch } from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const promotingId = ref<string | null>(null)
const batches = ref<MiAperdImportBatch[]>([])

const importDialog = ref(false)
const today = new Date().toISOString().slice(0, 10)
const importForm = ref({
  valueDate: today,
  sellingAgentCode: 'APERD-BMRI',
  fileName: `SINVEST_APERD_${today.replaceAll('-', '')}.txt`,
  notes: '',
  rows: [
    { saReferenceNo: `SA-BMRI-${Date.now().toString().slice(-5)}`, fundCode: 'MI-EQ01', clientSid: 'IDD123456789012', ifuaNo: 'PMI010000000123', transactionType: 'Subscription', grossAmount: 15000000, feeAmount: 150000, unitAmount: null as number | null, paymentStatus: 'PAID' }
  ]
})

const loadBatches = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<MiAperdImportBatch[]>>('/mi/aperd/batches')
    batches.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load APERD batches', 'error')
  } finally {
    loading.value = false
  }
}

const submitImport = async () => {
  try {
    await api.post('/mi/aperd/batches', importForm.value)
    importDialog.value = false
    snackbar.notify('APERD staging batch imported & validated.')
    await loadBatches()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Import failed', 'error') }
}

const promoteBatch = async (batchId: string) => {
  promotingId.value = batchId
  try {
    const { data } = await api.post<ApiResponse<{ promotedCount: number; skippedCount: number; createdDocumentNumbers: string[] }>>(`/mi/aperd/batches/${batchId}/promote?submitImmediately=true`)
    snackbar.notify(`Promoted ${data.data.promotedCount} row(s): ${data.data.createdDocumentNumbers.join(', ')}`)
    await loadBatches()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Promote failed', 'error')
  } finally {
    promotingId.value = null
  }
}

const statusColor = (s: string) => {
  if (s === 'Promoted') return 'success'
  if (s === 'Validated') return 'primary'
  if (s === 'Failed') return 'error'
  return 'warning'
}

onMounted(loadBatches)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Transaction From APERD (S-INVEST Staging)</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Stage external Selling Agent / APERD transactions, auto-validate Fund &amp; SID/IFUA, and promote cleanly into unified Unit Transactions.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadBatches">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-cloud-upload-outline" @click="importDialog = true">Stage New APERD Batch</v-btn>
      </div>
    </div>

    <div v-for="b in batches" :key="b.id" class="mb-5">
      <v-card>
        <div class="d-flex flex-wrap align-center justify-space-between pa-4 border-b ga-3">
          <div>
            <div class="d-flex align-center ga-2">
              <span class="text-subtitle-1 font-weight-bold text-primary">{{ b.batchNumber }}</span>
              <v-chip size="x-small" color="warning" variant="tonal">{{ b.sellingAgentCode }}</v-chip>
              <span class="text-caption text-medium-emphasis">Value Date: {{ b.valueDate }} &middot; {{ b.fileName }}</span>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">
              Total: <strong>{{ b.totalRows }}</strong> &middot;
              Valid: <strong class="text-primary">{{ b.validRows }}</strong> &middot;
              Promoted: <strong class="text-success">{{ b.promotedRows }}</strong> &middot;
              Failed: <strong class="text-error">{{ b.failedRows }}</strong>
            </div>
          </div>
          <v-btn
            v-if="b.rows.some(r => r.processingStatus === 'Validated')"
            color="success"
            size="small"
            prepend-icon="mdi-arrow-right-bold-circle-outline"
            :loading="promotingId === b.id"
            @click="promoteBatch(b.id)"
          >
            Move Validated to Unit Transaction
          </v-btn>
        </div>

        <v-table density="comfortable">
          <thead>
            <tr>
              <th>SA Ref No</th><th>Fund</th><th>SID / IFUA (Resolved Client)</th><th>Type</th>
              <th class="text-right">Gross / Fee / Net</th><th>Payment</th><th>Staging Status</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in b.rows" :key="r.id">
              <td class="font-weight-bold">{{ r.saReferenceNo }}</td>
              <td class="font-weight-medium">{{ r.fundCode }}</td>
              <td class="text-caption">
                <div>{{ r.resolvedClientName || 'UNRESOLVED' }}</div>
                <div class="text-medium-emphasis">SID: {{ r.clientSid || '-' }} &middot; IFUA: {{ r.ifuaNo || '-' }}</div>
              </td>
              <td><v-chip size="x-small" color="info" variant="tonal">{{ r.transactionType }}</v-chip></td>
              <td class="text-right text-caption">
                <div>Gross: <strong>{{ Number(r.grossAmount).toLocaleString() }}</strong></div>
                <div>Fee: {{ Number(r.feeAmount).toLocaleString() }} &middot; Net: {{ Number(r.netAmount).toLocaleString() }}</div>
              </td>
              <td><v-chip size="x-small" color="success" variant="outlined">{{ r.paymentStatus }}</v-chip></td>
              <td>
                <v-chip size="x-small" :color="statusColor(r.processingStatus)" variant="tonal" class="font-weight-bold">{{ r.processingStatus }}</v-chip>
                <div v-if="r.validationError" class="text-caption text-error mt-1">{{ r.validationError }}</div>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </div>

    <v-dialog v-model="importDialog" max-width="820" scrollable>
      <v-card title="Stage S-INVEST / APERD Transaction Batch">
        <v-card-text>
          <v-row dense class="mb-3">
            <v-col cols="4"><v-text-field v-model="importForm.valueDate" type="date" label="Value Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="importForm.sellingAgentCode" label="Selling Agent Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="importForm.fileName" label="Source File Name" variant="outlined" density="comfortable" /></v-col>
          </v-row>

          <div class="d-flex justify-space-between align-center mb-2">
            <div class="text-subtitle-2 font-weight-bold">Staging Rows</div>
            <v-btn size="x-small" variant="tonal" prepend-icon="mdi-plus" @click="importForm.rows.push({ saReferenceNo: `SA-${Date.now().toString().slice(-5)}`, fundCode: 'MI-FI01', clientSid: 'IDD123456789012', ifuaNo: 'PMI010000000123', transactionType: 'Subscription', grossAmount: 10000000, feeAmount: 100000, unitAmount: null, paymentStatus: 'PAID' })">Add Row</v-btn>
          </div>
          <v-row v-for="(row, idx) in importForm.rows" :key="idx" dense class="mb-2 pa-2 border rounded">
            <v-col cols="3"><v-text-field v-model="row.saReferenceNo" label="SA Ref *" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="2"><v-text-field v-model="row.fundCode" label="Fund *" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="3"><v-text-field v-model="row.ifuaNo" label="IFUA / SID" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="2"><v-text-field v-model.number="row.grossAmount" type="number" label="Gross" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="2" class="d-flex align-center ga-1">
              <v-text-field v-model.number="row.feeAmount" type="number" label="Fee" density="compact" variant="outlined" hide-details />
              <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="importForm.rows.splice(idx, 1)" />
            </v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer /><v-btn variant="text" @click="importDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="submitImport">Import &amp; Validate</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
