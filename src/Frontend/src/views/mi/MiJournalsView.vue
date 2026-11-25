<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import type { ApiResponse } from '@/types/api'
import type { MiJournalHeader, MiChartOfAccountMapping, MiBank } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('journals')
const loading = ref(false)

const journals = ref<MiJournalHeader[]>([])
const coaMappings = ref<MiChartOfAccountMapping[]>([])
const banks = ref<MiBank[]>([])

const revDialog = ref(false)
const revTargetId = ref<string | null>(null)
const revReason = ref('')

const coaDialog = ref(false)
const coaForm = ref({
  custodianBankId: null as string | null, custodianAccountCode: '', custodianAccountName: '',
  internalAccountCode: '', internalAccountName: '', normalBalance: 'Debit', toleranceAmount: 1000,
  journalEventCode: 'SUBS' as string | null, isActive: true, submitImmediately: true
})

const loadAll = async () => {
  loading.value = true
  try {
    const [j, c, b] = await Promise.all([
      api.get<ApiResponse<MiJournalHeader[]>>('/mi/journals'),
      api.get<ApiResponse<MiChartOfAccountMapping[]>>('/mi/journals/coa-mappings'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
    ])
    journals.value = j.data.data
    coaMappings.value = c.data.data
    banks.value = b.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load journals & COA mappings', 'error')
  } finally {
    loading.value = false
  }
}

const openReverse = (id: string) => { revTargetId.value = id; revReason.value = ''; revDialog.value = true }
const submitReverse = async () => {
  if (!revTargetId.value) return
  try {
    await api.post(`/mi/journals/${revTargetId.value}/reverse`, { reason: revReason.value })
    revDialog.value = false
    snackbar.notify('Balanced reversal journal posted.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Reversal failed', 'error') }
}

const saveCoa = async () => {
  try { await api.post('/mi/journals/coa-mappings', coaForm.value); coaDialog.value = false; snackbar.notify('COA mapping saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Fund Journal &amp; TB Account Mapping</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Balanced Double-Entry Fund Journal Ledger (atomic sequence, Debit = Credit invariant, audit Reversals) &amp; Dynamic COA Mapping.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="journals" prepend-icon="mdi-book-open-variant">Fund Journals ({{ journals.length }})</v-tab>
        <v-tab value="coa" prepend-icon="mdi-table-merge-cells">TB Mapping Accounts / COA ({{ coaMappings.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="journals">
          <div v-for="j in journals" :key="j.id" class="mb-4 border rounded">
            <div class="d-flex flex-wrap justify-space-between align-center pa-3 bg-surface-variant ga-2">
              <div>
                <strong class="text-primary">{{ j.journalNumber }}</strong>
                <v-chip size="x-small" :color="j.isReversal ? 'error' : 'info'" variant="tonal" class="ms-2">{{ j.journalEventCode }}</v-chip>
                <span class="ms-2 font-weight-bold">{{ j.fundCode }}</span>
                <span class="text-caption ms-2">{{ j.postingDate }} &middot; {{ j.description }}</span>
              </div>
              <div class="d-flex align-center ga-3">
                <span class="text-caption">DR = CR: <strong class="text-success">{{ Number(j.totalDebit).toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></span>
                <v-btn v-if="!j.isReversal" size="x-small" color="warning" variant="tonal" prepend-icon="mdi-undo-variant" @click="openReverse(j.id)">Reverse</v-btn>
              </div>
            </div>
            <v-table density="compact">
              <thead><tr><th>#</th><th>Account Code</th><th>Account Name</th><th>Ccy</th><th class="text-right">Debit</th><th class="text-right">Credit</th></tr></thead>
              <tbody>
                <tr v-for="l in j.lines" :key="l.id">
                  <td>{{ l.lineNo }}</td>
                  <td class="font-weight-bold">{{ l.internalAccountCode }}</td>
                  <td>{{ l.accountName }}</td>
                  <td>{{ l.currencyCode }}</td>
                  <td class="text-right">{{ l.debitAmount > 0 ? Number(l.debitAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) : '-' }}</td>
                  <td class="text-right">{{ l.creditAmount > 0 ? Number(l.creditAmount).toLocaleString(undefined, { maximumFractionDigits: 2 }) : '-' }}</td>
                </tr>
              </tbody>
            </v-table>
          </div>
        </v-window-item>

        <v-window-item value="coa">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="coaDialog = true">Add COA / TB Mapping</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Custodian</th><th>BK Account</th><th>Internal GL Account</th><th>Normal Bal</th><th>Journal Event</th><th class="text-right">Tolerance</th><th>Status</th></tr>
            </thead>
            <tbody>
              <tr v-for="c in coaMappings" :key="c.id">
                <td class="font-weight-bold">{{ c.custodianBankCode || 'ALL' }}</td>
                <td class="text-caption"><strong>{{ c.custodianAccountCode }}</strong> — {{ c.custodianAccountName }}</td>
                <td class="text-caption"><strong>{{ c.internalAccountCode }}</strong> — {{ c.internalAccountName }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ c.normalBalance }}</v-chip></td>
                <td><v-chip v-if="c.journalEventCode" size="x-small" color="primary" variant="tonal">{{ c.journalEventCode }}</v-chip><span v-else>-</span></td>
                <td class="text-right">{{ Number(c.toleranceAmount).toLocaleString() }}</td>
                <td><ApprovalStatusChip :status="c.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <v-dialog v-model="revDialog" max-width="440">
      <v-card title="Post Balanced Reversal Journal">
        <v-card-text>
          <v-textarea v-model="revReason" label="Mandatory Reversal Reason *" rows="3" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="revDialog = false">Cancel</v-btn><v-btn color="warning" variant="flat" @click="submitReverse">Post Reversal</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="coaDialog" max-width="560">
      <v-card title="New TB Account / COA Mapping">
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-select v-model="coaForm.custodianBankId" :items="banks" item-title="code" item-value="id" label="Custodian Bank" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="coaForm.journalEventCode" :items="['SUBS','SUBS_FEE','REDEMP','SWITCH','INVEST_BUY','INVEST_SELL','FEE_MGMT','DIVIDEN']" label="Journal Event" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="coaForm.custodianAccountCode" label="BK Acct Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="8"><v-text-field v-model="coaForm.custodianAccountName" label="BK Acct Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="coaForm.internalAccountCode" label="Internal Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="8"><v-text-field v-model="coaForm.internalAccountName" label="Internal Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="coaForm.normalBalance" :items="['Debit','Credit']" label="Normal Balance" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="coaForm.toleranceAmount" type="number" label="Tolerance Amount" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="coaForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="coaDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCoa">Save Mapping</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
