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
const filterValueDate = ref<string | null>(null)
const selectedRowsByBatch = ref<Record<string, string[]>>({})

const importDialog = ref(false)
const importTab = ref<'manual' | 'file'>('manual')
const importing = ref(false)
const today = new Date().toISOString().slice(0, 10)

const createDefaultRow = () => ({
  saReferenceNo: `SA-${Date.now().toString().slice(-6)}`,
  fundCode: 'MI-EQ01',
  counterpartFundCode: '' as string,
  clientSid: 'IDD123456789012',
  ifuaNo: 'PMI010000000123',
  transactionType: 'Subscription',
  grossAmount: 15000000,
  feePct: 1.0,
  feeAmount: 150000,
  unitAmount: null as number | null,
  paymentDate: today,
  paymentStatus: 'PAID'
})

const importForm = ref({
  valueDate: today,
  sellingAgentCode: 'APERD-BMRI',
  fileName: `SINVEST_APERD_${today.replaceAll('-', '')}.txt`,
  notes: '',
  rows: [createDefaultRow()]
})

const textImportForm = ref({
  valueDate: today,
  sellingAgentCode: '',
  fileName: `SINVEST_APERD_${today.replaceAll('-', '')}.csv`,
  notes: '',
  rawText: ''
})

const loadBatches = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (filterValueDate.value) params.valueDate = filterValueDate.value
    const { data } = await api.get<ApiResponse<MiAperdImportBatch[]>>('/mi/aperd/batches', { params })
    batches.value = data.data
    const map: Record<string, string[]> = {}
    for (const b of data.data) {
      map[b.id] = b.rows.filter(r => r.processingStatus === 'Validated').map(r => r.id)
    }
    selectedRowsByBatch.value = map
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load APERD batches', 'error')
  } finally {
    loading.value = false
  }
}

const onTextFileSelected = (ev: Event) => {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  textImportForm.value.fileName = file.name
  const reader = new FileReader()
  reader.onload = () => { textImportForm.value.rawText = String(reader.result || '') }
  reader.readAsText(file)
}

const submitImport = async () => {
  importing.value = true
  try {
    if (importTab.value === 'file') {
      if (!textImportForm.value.rawText.trim()) {
        snackbar.notify('Please upload or paste APERD CSV/pipe text content.', 'warning')
        return
      }
      await api.post('/mi/aperd/batches/import-text', {
        valueDate: textImportForm.value.valueDate,
        sellingAgentCode: textImportForm.value.sellingAgentCode || null,
        fileName: textImportForm.value.fileName || null,
        rawText: textImportForm.value.rawText,
        notes: textImportForm.value.notes || null
      })
      snackbar.notify('APERD CSV/TXT staging batch imported & validated.')
    } else {
      const payload = {
        ...importForm.value,
        rows: importForm.value.rows.map(r => ({
          ...r,
          counterpartFundCode: r.counterpartFundCode?.trim() || null,
          unitAmount: r.unitAmount ? Number(r.unitAmount) : null,
          feePct: Number(r.feePct || 0),
          feeAmount: Number(r.feeAmount || 0),
          grossAmount: Number(r.grossAmount || 0),
          paymentDate: r.paymentDate || null
        }))
      }
      await api.post('/mi/aperd/batches', payload)
      snackbar.notify('APERD staging batch imported & validated.')
    }
    importDialog.value = false
    await loadBatches()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Import failed', 'error')
  } finally {
    importing.value = false
  }
}

const toggleRowSelect = (batchId: string, rowId: string) => {
  const list = selectedRowsByBatch.value[batchId] ?? []
  const idx = list.indexOf(rowId)
  if (idx >= 0) list.splice(idx, 1)
  else list.push(rowId)
  selectedRowsByBatch.value[batchId] = [...list]
}

const promoteBatch = async (b: MiAperdImportBatch) => {
  promotingId.value = b.id
  try {
    const selected = selectedRowsByBatch.value[b.id] ?? []
    const { data } = await api.post<ApiResponse<{
      promotedCount: number; skippedCount: number; replacedPendingCount: number; createdDocumentNumbers: string[]
    }>>(`/mi/aperd/batches/${b.id}/promote`, {
      valueDate: filterValueDate.value || null,
      rowIds: selected.length ? selected : null,
      submitImmediately: true
    })
    const res = data.data
    snackbar.notify(
      `Moved ${res.promotedCount} row(s) (Replaced Pending: ${res.replacedPendingCount}, Skipped: ${res.skippedCount}): ${res.createdDocumentNumbers.join(', ')}`
    )
    await loadBatches()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Move Transactions failed', 'error')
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
    <!-- Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Transaction From APERD (S-INVEST Staging)</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Stage S-INVEST APERD batches with strict SA Code validation, auto-exclude MI Company Code, and idempotent Move to Unit Transactions.
        </p>
      </div>
      <div class="d-flex flex-wrap ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadBatches">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-cloud-upload-outline" @click="importDialog = true">Stage / Upload APERD Batch</v-btn>
      </div>
    </div>

    <!-- Top Value Date Filter Bar -->
    <v-card class="materio-card pa-4 mb-4">
      <v-row dense align="center">
        <v-col cols="12" sm="4" md="3">
          <v-text-field v-model="filterValueDate" type="date" label="Filter by Value Date" clearable density="compact" variant="outlined" hide-details @update:model-value="loadBatches" />
        </v-col>
        <v-col cols="12" sm="8" md="9" class="text-caption text-medium-emphasis">
          <v-icon size="16" color="info" class="mr-1">mdi-information-outline</v-icon>
          Rows matching MI Company Code are auto-excluded. Unregistered SA Codes reject the batch. Re-moving pending APERD rows performs safe delete-insert without touching Approved records.
        </v-col>
      </v-row>
    </v-card>

    <!-- Staging Batches -->
    <div v-for="b in batches" :key="b.id" class="mb-5">
      <v-card class="materio-card overflow-hidden">
        <div class="d-flex flex-wrap align-center justify-space-between pa-4 border-b ga-3">
          <div>
            <div class="d-flex align-center flex-wrap ga-2">
              <span class="text-subtitle-1 font-weight-bold text-primary">{{ b.batchNumber }}</span>
              <v-chip size="x-small" color="warning" variant="tonal">{{ b.sellingAgentCode }}</v-chip>
              <span class="text-caption text-medium-emphasis">Value Date: <strong>{{ b.valueDate }}</strong> &middot; {{ b.fileName }}</span>
            </div>
            <div class="text-caption text-medium-emphasis mt-1">
              Total: <strong>{{ b.totalRows }}</strong> &middot;
              Valid: <strong class="text-primary">{{ b.validRows }}</strong> &middot;
              Promoted: <strong class="text-success">{{ b.promotedRows }}</strong> &middot;
              Failed: <strong class="text-error">{{ b.failedRows }}</strong>
              <span v-if="selectedRowsByBatch[b.id]?.length"> &middot; Selected: <strong>{{ selectedRowsByBatch[b.id].length }}</strong></span>
            </div>
          </div>
          <v-btn
            v-if="b.rows.some(r => r.processingStatus === 'Validated' || r.processingStatus === 'Promoted')"
            color="success"
            size="small"
            variant="flat"
            prepend-icon="mdi-arrow-right-bold-circle-outline"
            :loading="promotingId === b.id"
            @click="promoteBatch(b)"
          >
            Move Transactions ({{ selectedRowsByBatch[b.id]?.length || b.validRows }})
          </v-btn>
        </div>

        <v-table density="comfortable" class="mi-data-table">
          <thead>
            <tr>
              <th style="width: 36px">Sel</th>
              <th>SA Ref / RefNo</th>
              <th>SA Code &amp; Name</th>
              <th>Value / Pay Date</th>
              <th>Type &amp; Fund</th>
              <th>SID / IFUA (Resolved Client)</th>
              <th class="text-right">Gross / Fee / Net / Units</th>
              <th>Payment</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in b.rows" :key="r.id">
              <td>
                <v-checkbox-btn
                  :model-value="(selectedRowsByBatch[b.id] || []).includes(r.id)"
                  :disabled="r.processingStatus === 'Failed'"
                  density="compact"
                  @update:model-value="toggleRowSelect(b.id, r.id)"
                />
              </td>
              <td class="text-caption">
                <div class="font-weight-bold">{{ r.saReferenceNo }}</div>
                <div v-if="r.referenceNo && r.referenceNo !== r.saReferenceNo" class="text-medium-emphasis">{{ r.referenceNo }}</div>
              </td>
              <td class="text-caption">
                <div class="font-weight-semibold">{{ r.sellingAgentCode }}</div>
                <div class="text-medium-emphasis">{{ r.sellingAgentName || '-' }}</div>
              </td>
              <td class="text-caption">
                <div>Val: {{ r.valueDate }}</div>
                <div class="text-medium-emphasis">Pay: {{ r.paymentDate || '-' }}</div>
              </td>
              <td class="text-caption">
                <v-chip size="x-small" color="info" variant="tonal" class="mb-1">{{ r.transactionType }}</v-chip>
                <div class="font-weight-bold">{{ r.fundCode }}<span v-if="r.counterpartFundCode"> &rarr; {{ r.counterpartFundCode }}</span></div>
              </td>
              <td class="text-caption">
                <div class="font-weight-medium">{{ r.resolvedClientName || 'UNRESOLVED' }}</div>
                <div class="text-medium-emphasis">SID: {{ r.clientSid || '-' }} &middot; IFUA: {{ r.ifuaNo || '-' }}</div>
              </td>
              <td class="text-right text-caption">
                <div>Gross: <strong>{{ Number(r.grossAmount).toLocaleString() }}</strong></div>
                <div>Fee: {{ Number(r.feeAmount).toLocaleString() }} ({{ r.feePct }}%) &middot; Net: {{ Number(r.netAmount).toLocaleString() }}</div>
                <div v-if="r.unitAmount" class="text-success font-weight-semibold">{{ Number(r.unitAmount).toFixed(4) }} units</div>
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

    <v-card v-if="!batches.length && !loading" class="materio-card pa-8 text-center text-medium-emphasis">
      No APERD staging batches found for the selected filter.
    </v-card>

    <!-- Stage / Upload APERD Batch Dialog -->
    <v-dialog v-model="importDialog" max-width="980" scrollable persistent>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Stage S-INVEST / APERD Transaction Batch</div>
            <div class="text-caption text-medium-emphasis">Manual row staging or bulk CSV / Pipe-delimited file upload</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="importDialog = false" />
        </div>

        <v-tabs v-model="importTab" color="primary" class="mi-dialog-tabs">
          <v-tab value="manual" prepend-icon="mdi-table-edit">Manual Rows</v-tab>
          <v-tab value="file" prepend-icon="mdi-file-upload-outline">Upload CSV / Pipe File</v-tab>
        </v-tabs>

        <v-card-text class="mi-dialog-body" style="max-height: 68vh">
          <v-window v-model="importTab">
            <!-- Manual Staging Rows -->
            <v-window-item value="manual">
              <div class="mi-section-card">
                <v-row dense>
                  <v-col cols="12" sm="4"><v-text-field v-model="importForm.valueDate" type="date" label="Value Date *" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" sm="4"><v-text-field v-model="importForm.sellingAgentCode" label="Selling Agent Code *" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" sm="4"><v-text-field v-model="importForm.fileName" label="Source File Name" variant="outlined" density="compact" /></v-col>
                </v-row>
              </div>

              <div class="mi-section-card">
                <div class="mi-section-title">
                  <div class="mi-section-title-left"><span>Staging Rows ({{ importForm.rows.length }})</span></div>
                  <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="importForm.rows.push(createDefaultRow())">Add Row</v-btn>
                </div>
                <div v-for="(row, idx) in importForm.rows" :key="idx" class="mi-repeater-item">
                  <div class="d-flex justify-space-between align-center mb-2">
                    <span class="text-caption font-weight-bold text-primary">Row #{{ idx + 1 }}</span>
                    <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" :disabled="importForm.rows.length <= 1" @click="importForm.rows.splice(idx, 1)" />
                  </div>
                  <v-row dense>
                    <v-col cols="6" md="2"><v-select v-model="row.transactionType" :items="['Subscription','Redemption','SwitchingOut']" label="Trx Type" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model="row.saReferenceNo" label="SA Ref *" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model="row.fundCode" label="Fund Code *" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model="row.counterpartFundCode" :disabled="row.transactionType !== 'SwitchingOut'" label="Target Fund (SW)" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model="row.clientSid" label="Client SID" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model="row.ifuaNo" label="IFUA No" density="compact" variant="outlined" hide-details /></v-col>

                    <v-col cols="6" md="2"><v-text-field v-model.number="row.grossAmount" type="number" label="Gross Amt" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model.number="row.feePct" type="number" step="0.01" label="Fee %" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model.number="row.feeAmount" type="number" label="Fee Amt" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model.number="row.unitAmount" type="number" step="0.0001" label="Units (Red/SW)" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-text-field v-model="row.paymentDate" type="date" label="Pay Date" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="2"><v-select v-model="row.paymentStatus" :items="['PAID','PENDING','UNPAID']" label="Pay Status" density="compact" variant="outlined" hide-details /></v-col>
                  </v-row>
                </div>
              </div>
            </v-window-item>

            <!-- Upload CSV / Pipe Text -->
            <v-window-item value="file">
              <div class="mi-section-card d-flex flex-column ga-3">
                <v-row dense>
                  <v-col cols="12" sm="4"><v-text-field v-model="textImportForm.valueDate" type="date" label="Value Date *" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" sm="4"><v-text-field v-model="textImportForm.sellingAgentCode" label="Default SA Code (Optional)" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" sm="4"><v-text-field v-model="textImportForm.fileName" label="File Name" variant="outlined" density="compact" /></v-col>
                </v-row>
                <input type="file" accept=".txt,.csv" @change="onTextFileSelected" />
                <v-textarea
                  v-model="textImportForm.rawText"
                  label="APERD Pipe / CSV Rows"
                  rows="7"
                  variant="outlined"
                  placeholder="SACode|SaRef|FundCode|IFUA_or_SID|TrxType|GrossAmount|FeePct|FeeAmt|Units|PayStatus|TargetFundCode"
                />
                <div class="text-caption text-medium-emphasis">
                  Columns: <code>SA_CODE|SA_REF|FUND_CODE|IFUA_OR_SID|SUB/RED/SW|GROSS|FEE_PCT|FEE_AMT|UNITS|PAY_STATUS|TARGET_FUND</code>
                </div>
              </div>
            </v-window-item>
          </v-window>
        </v-card-text>

        <v-card-actions class="mi-dialog-footer">
          <v-spacer />
          <v-btn variant="text" @click="importDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-check" :loading="importing" @click="submitImport">Import &amp; Validate</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
