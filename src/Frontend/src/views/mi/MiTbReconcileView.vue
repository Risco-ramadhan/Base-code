<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import type { ApiResponse } from '@/types/api'
import type { MiTbReconcileBatch, MiTbReconcileLock, MiFund, MiBank } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('reconcile')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const batches = ref<MiTbReconcileBatch[]>([])
const locks = ref<MiTbReconcileLock[]>([])
const funds = ref<MiFund[]>([])
const banks = ref<MiBank[]>([])

const runDialog = ref(false)
const runForm = ref({
  valueDate: today, custodianBankId: '', fundId: '', notes: '', submitImmediately: true,
  bkLines: [
    { custodianAccountCode: '121001', bkBalance: 512078225 },
    { custodianAccountCode: '310001', bkBalance: 99009900.99 }
  ]
})

const loadAll = async () => {
  loading.value = true
  try {
    const [b, l, f, bk] = await Promise.all([
      api.get<ApiResponse<MiTbReconcileBatch[]>>('/mi/tb-reconcile/batches'),
      api.get<ApiResponse<MiTbReconcileLock[]>>('/mi/tb-reconcile/locks'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
    ])
    batches.value = b.data.data
    locks.value = l.data.data
    funds.value = f.data.data
    banks.value = bk.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load TB Reconcile data', 'error')
  } finally {
    loading.value = false
  }
}

const openRun = () => {
  runForm.value.fundId = funds.value[0]?.id ?? ''
  runForm.value.custodianBankId = banks.value.find(b => b.isCustodian)?.id ?? banks.value[0]?.id ?? ''
  runDialog.value = true
}

const submitRun = async () => {
  try { await api.post('/mi/tb-reconcile/run', runForm.value); runDialog.value = false; snackbar.notify('TB Reconcile with BK processed.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'TB Reconcile failed', 'error') }
}

const toggleLock = async (l: MiTbReconcileLock) => {
  try {
    await api.post('/mi/tb-reconcile/locks', {
      valueDate: l.valueDate, fundId: l.fundId, isLocked: !l.isLocked,
      remarks: !l.isLocked ? 'Locked from TB Reconcile Status' : 'Unlocked for TB revision'
    })
    snackbar.notify(!l.isLocked ? 'TB period locked.' : 'TB period unlocked.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Lock toggle failed', 'error') }
}

const matchColor = (s: string) => s === 'Matched' ? 'success' : s === 'WithinTolerance' ? 'info' : 'error'

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">TB Reconcile with Bank Kustodian</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Trial Balance Reconciliation supporting both Multishare Parent aggregation and Non-Multishare Funds, tolerance checks &amp; Lock/Unlock period control.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-file-upload-outline" @click="openRun">Import BK &amp; Reconcile</v-btn>
      </div>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="reconcile" prepend-icon="mdi-file-compare">TB Reconcile Batches ({{ batches.length }})</v-tab>
        <v-tab value="locks" prepend-icon="mdi-lock-check-outline">TB Reconcile Status / Lock ({{ locks.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="reconcile">
          <div v-for="b in batches" :key="b.id" class="mb-5 border rounded">
            <div class="d-flex flex-wrap justify-space-between align-center pa-3 bg-surface-variant ga-2">
              <div>
                <strong class="text-primary">{{ b.workflow.documentNumber }}</strong>
                <span class="ms-2 font-weight-bold">{{ b.fundCode }}</span>
                <v-chip size="x-small" :color="b.isMultishareParent ? 'primary' : 'secondary'" variant="tonal" class="ms-2">
                  {{ b.isMultishareParent ? 'MULTISHARE PARENT' : 'NON-MULTISHARE' }}
                </v-chip>
                <span class="text-caption ms-2">{{ b.valueDate }} &middot; {{ b.custodianBankName }}</span>
              </div>
              <div class="d-flex align-center ga-3 text-caption">
                <span>Matched: <strong class="text-success">{{ b.matchedCount }}</strong></span>
                <span>Tol: <strong class="text-info">{{ b.withinToleranceCount }}</strong></span>
                <span>Mismatch: <strong class="text-error">{{ b.mismatchCount }}</strong></span>
                <ApprovalStatusChip :status="b.workflow.approvalStatus" />
              </div>
            </div>
            <v-table density="compact">
              <thead>
                <tr>
                  <th>Internal GL Acct</th><th>BK Acct</th><th class="text-right">GL Balance</th>
                  <th class="text-right">BK Balance</th><th class="text-right">Variance</th>
                  <th class="text-right">Tolerance</th><th>Status</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="i in b.items" :key="i.id">
                  <td><strong>{{ i.internalAccountCode }}</strong> — {{ i.accountName }}</td>
                  <td class="text-caption">{{ i.custodianAccountCode || '-' }}</td>
                  <td class="text-right">{{ Number(i.glBalance).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                  <td class="text-right">{{ Number(i.bkBalance).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                  <td class="text-right font-weight-bold" :class="i.matchStatus === 'Mismatch' ? 'text-error' : 'text-success'">{{ Number(i.variance).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</td>
                  <td class="text-right text-caption">{{ Number(i.toleranceAmount).toLocaleString() }}</td>
                  <td><v-chip size="x-small" :color="matchColor(i.matchStatus)" variant="tonal">{{ i.matchStatus }}</v-chip></td>
                </tr>
              </tbody>
            </v-table>
          </div>
        </v-window-item>

        <v-window-item value="locks">
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Value Date</th><th>Fund</th><th>Status</th><th>Locked By / Time</th><th>Unlocked By / Time</th><th>Action</th></tr></thead>
            <tbody>
              <tr v-for="l in locks" :key="l.id">
                <td class="font-weight-bold">{{ l.valueDate }}</td>
                <td class="font-weight-bold text-primary">{{ l.fundCode }}</td>
                <td><v-chip size="x-small" :color="l.isLocked ? 'error' : 'success'" variant="tonal">{{ l.isLocked ? 'LOCKED' : 'UNLOCKED' }}</v-chip></td>
                <td class="text-caption">{{ l.lockedBy || '-' }} {{ l.lockedAt ? `(${l.lockedAt.slice(0, 16).replace('T', ' ')})` : '' }}</td>
                <td class="text-caption">{{ l.unlockedBy || '-' }} {{ l.unlockedAt ? `(${l.unlockedAt.slice(0, 16).replace('T', ' ')})` : '' }}</td>
                <td>
                  <v-btn size="x-small" :color="l.isLocked ? 'warning' : 'error'" variant="tonal" :prepend-icon="l.isLocked ? 'mdi-lock-open-outline' : 'mdi-lock-outline'" @click="toggleLock(l)">
                    {{ l.isLocked ? 'Unlock' : 'Lock' }}
                  </v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <v-dialog v-model="runDialog" max-width="640">
      <v-card title="Import Bank Kustodian TB &amp; Run Reconcile">
        <v-card-text>
          <v-row dense class="mb-3">
            <v-col cols="4"><v-text-field v-model="runForm.valueDate" type="date" label="Value Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="runForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="runForm.custodianBankId" :items="banks" item-title="code" item-value="id" label="Custodian Bank *" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <div class="d-flex justify-space-between align-center mb-2">
            <div class="text-subtitle-2 font-weight-bold">BK Account Balances</div>
            <v-btn size="x-small" variant="tonal" prepend-icon="mdi-plus" @click="runForm.bkLines.push({ custodianAccountCode: '', bkBalance: 0 })">Add Line</v-btn>
          </div>
          <v-row v-for="(line, idx) in runForm.bkLines" :key="idx" dense class="mb-2">
            <v-col cols="5"><v-text-field v-model="line.custodianAccountCode" label="BK Account Code *" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="6"><v-text-field v-model.number="line.bkBalance" type="number" label="BK Balance *" density="compact" variant="outlined" hide-details /></v-col>
            <v-col cols="1" class="d-flex align-center"><v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" @click="runForm.bkLines.splice(idx, 1)" /></v-col>
          </v-row>
          <v-switch v-model="runForm.submitImmediately" label="Submit immediately" color="primary" hide-details class="mt-2" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="runDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="submitRun">Run Reconcile</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
