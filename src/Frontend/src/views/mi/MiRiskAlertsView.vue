<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import type { ApiResponse } from '@/types/api'
import type { MiFundExposureLimit, MiHighRiskAlert, MiAmlTransactionAlert, MiFund } from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('limits')
const loading = ref(false)
const today = new Date().toISOString().slice(0, 10)

const limits = ref<MiFundExposureLimit[]>([])
const highRiskAlerts = ref<MiHighRiskAlert[]>([])
const amlAlerts = ref<MiAmlTransactionAlert[]>([])
const funds = ref<MiFund[]>([])

const limDialog = ref(false)
const limForm = ref({
  fundId: null as string | null, ruleCategory: 'SingleIssuer', targetCode: 'ISSUER_CAP_10',
  minRating: '', minPct: null as number | null, maxPct: 10 as number | null, isHardBlock: false,
  effectiveFrom: today, effectiveTo: null as string | null, notes: '', submitImmediately: true
})

const resolveDialog = ref(false)
const resolveType = ref<'high-risk' | 'aml'>('high-risk')
const resolveTargetId = ref<string | null>(null)
const resolveForm = ref({ resolutionStatus: 'Cleared' as 'Cleared' | 'Suspended' | 'ReportedPPATK', resolutionNotes: '' })

const loadAll = async () => {
  loading.value = true
  try {
    const [l, hr, aml, f] = await Promise.all([
      api.get<ApiResponse<MiFundExposureLimit[]>>('/mi/risk-alerts/exposure-limits'),
      api.get<ApiResponse<MiHighRiskAlert[]>>('/mi/risk-alerts/high-risk'),
      api.get<ApiResponse<MiAmlTransactionAlert[]>>('/mi/risk-alerts/aml'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
    ])
    limits.value = l.data.data
    highRiskAlerts.value = hr.data.data
    amlAlerts.value = aml.data.data
    funds.value = f.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load exposure & alerts', 'error')
  } finally {
    loading.value = false
  }
}

const saveLimit = async () => {
  try { await api.post('/mi/risk-alerts/exposure-limits', limForm.value); limDialog.value = false; snackbar.notify('Exposure limit rule saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const openResolve = (type: 'high-risk' | 'aml', id: string) => {
  resolveType.value = type
  resolveTargetId.value = id
  resolveForm.value = { resolutionStatus: 'Cleared', resolutionNotes: '' }
  resolveDialog.value = true
}

const submitResolve = async () => {
  if (!resolveTargetId.value) return
  try {
    await api.post(`/mi/risk-alerts/${resolveType.value}/${resolveTargetId.value}/resolve`, resolveForm.value)
    resolveDialog.value = false
    snackbar.notify('Alert resolved cleanly.')
    await loadAll()
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Resolution failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Fund Exposure Limits &amp; Risk Alerts</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Pre-Trade OMS Exposure Rules (POJK limits / Hard Block vs Soft Breach), High-Risk Monitoring Queue &amp; AML Transaction Monitoring.
        </p>
      </div>
      <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="limits" prepend-icon="mdi-shield-check-outline">Fund Exposure Limits ({{ limits.length }})</v-tab>
        <v-tab value="highrisk" prepend-icon="mdi-alert-octagon-outline">High Risk Queue ({{ highRiskAlerts.length }})</v-tab>
        <v-tab value="aml" prepend-icon="mdi-cash-lock">AML Transaction Monitoring ({{ amlAlerts.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="limits">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="limDialog = true">Add Exposure Limit Rule</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Fund</th><th>Category</th><th>Target Code</th><th>Min / Max %</th><th>Min Rating</th><th>Enforcement</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="l in limits" :key="l.id">
                <td class="font-weight-bold">{{ l.fundCode || 'ALL FUNDS' }}</td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ l.ruleCategory }}</v-chip></td>
                <td class="font-weight-medium">{{ l.targetCode }}</td>
                <td>{{ l.minPct ?? '-' }}% / <strong>{{ l.maxPct ?? '-' }}%</strong></td>
                <td>{{ l.minRating || '-' }}</td>
                <td><v-chip size="x-small" :color="l.isHardBlock ? 'error' : 'warning'" variant="flat">{{ l.isHardBlock ? 'HARD BLOCK' : 'SOFT BREACH ALERT' }}</v-chip></td>
                <td><ApprovalStatusChip :status="l.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="highrisk">
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Date</th><th>Source / Category</th><th>Reference / Fund</th><th>Trigger Reason</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              <tr v-for="a in highRiskAlerts" :key="a.id">
                <td class="text-caption">{{ a.alertDate.slice(0, 16).replace('T', ' ') }}</td>
                <td>
                  <v-chip size="x-small" color="warning" variant="tonal" class="me-1">{{ a.alertSource }}</v-chip>
                  <span class="text-caption font-weight-bold">{{ a.alertCategory }}</span>
                </td>
                <td class="text-caption"><strong>{{ a.referenceDocNo || '-' }}</strong> &middot; {{ a.fundCode || a.clientName || '-' }}</td>
                <td class="text-caption">{{ a.triggerReason }}</td>
                <td>
                  <v-chip size="x-small" :color="a.resolutionStatus === 'Open' ? 'error' : 'success'" variant="tonal">{{ a.resolutionStatus }}</v-chip>
                  <div v-if="a.resolutionNotes" class="text-caption text-medium-emphasis">{{ a.resolutionNotes }}</div>
                </td>
                <td>
                  <v-btn v-if="a.resolutionStatus === 'Open'" size="x-small" color="primary" variant="tonal" @click="openResolve('high-risk', a.id)">Resolve</v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="aml">
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Date</th><th>Rule Code</th><th>Fund / Client</th><th class="text-right">Amount</th><th>Trigger Summary</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              <tr v-for="a in amlAlerts" :key="a.id">
                <td class="text-caption">{{ a.alertDate.slice(0, 16).replace('T', ' ') }}</td>
                <td><v-chip size="x-small" color="deep-purple" variant="tonal">{{ a.amlRuleCode }}</v-chip></td>
                <td class="text-caption"><strong>{{ a.fundCode || '-' }}</strong> &middot; {{ a.clientName || '-' }}</td>
                <td class="text-right font-weight-bold">{{ Number(a.transactionAmount).toLocaleString() }}</td>
                <td class="text-caption">{{ a.triggerSummary }}</td>
                <td>
                  <v-chip size="x-small" :color="a.resolutionStatus === 'Open' ? 'error' : 'success'" variant="tonal">{{ a.resolutionStatus }}</v-chip>
                  <div v-if="a.resolutionNotes" class="text-caption text-medium-emphasis">{{ a.resolutionNotes }}</div>
                </td>
                <td>
                  <v-btn v-if="a.resolutionStatus === 'Open'" size="x-small" color="primary" variant="tonal" @click="openResolve('aml', a.id)">Resolve</v-btn>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <v-dialog v-model="limDialog" max-width="520">
      <v-card title="New Pre-Trade Fund Exposure Limit">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="limForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="comfortable" />
          <v-select v-model="limForm.ruleCategory" :items="['SingleIssuer','Sector','InstrumentGroup','MinBondRating','Syariah','CashFloor']" label="Rule Category *" variant="outlined" density="comfortable" />
          <v-text-field v-model="limForm.targetCode" label="Target Code *" variant="outlined" density="comfortable" />
          <v-row dense>
            <v-col cols="4"><v-text-field v-model.number="limForm.minPct" type="number" label="Min %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="limForm.maxPct" type="number" label="Max %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="limForm.minRating" label="Min Rating" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-text-field v-model="limForm.notes" label="Notes" variant="outlined" density="comfortable" />
          <v-switch v-model="limForm.isHardBlock" label="Hard Block Order on Breach (Uncheck = Soft Alert)" color="error" hide-details />
          <v-switch v-model="limForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="limDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveLimit">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="resolveDialog" max-width="460">
      <v-card title="Resolve Compliance / Risk Alert">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="resolveForm.resolutionStatus" :items="['Cleared','Suspended','ReportedPPATK']" label="Resolution Decision *" variant="outlined" density="comfortable" />
          <v-textarea v-model="resolveForm.resolutionNotes" label="Mandatory Resolution Notes *" rows="3" variant="outlined" density="comfortable" />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="resolveDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="submitResolve">Save Resolution</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
