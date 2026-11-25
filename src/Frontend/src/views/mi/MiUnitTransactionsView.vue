<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type { MiUnitTransaction, MiFund, MiFundClientListItem, MiAgent } from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const transactions = ref<MiUnitTransaction[]>([])
const funds = ref<MiFund[]>([])
const clients = ref<MiFundClientListItem[]>([])
const agents = ref<MiAgent[]>([])

const filterType = ref<string | null>(null)
const filterChannel = ref<string | null>(null)
const filterStatus = ref<string | null>(null)
const search = ref('')

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const createDialog = ref(false)
const saving = ref(false)
const today = new Date().toISOString().slice(0, 10)
const form = ref({
  entryDate: today, navDate: today, paymentDate: today as string | null,
  transactionType: 'Subscription' as 'Subscription' | 'Redemption' | 'SwitchingOut' | 'UnitTransfer',
  transactionChannel: 'Direct' as 'Direct' | 'APERD' | 'RegularInstruction',
  fundId: '', fundCashAccountId: null as string | null,
  counterpartFundId: null as string | null, counterpartCashAccountId: null as string | null,
  fundClientId: '', clientBankAccountId: null as string | null, agentId: null as string | null,
  inputMode: 'Amount' as 'Amount' | 'Unit' | 'AllUnit',
  inputValue: 10000000,
  feeType: 'Percent' as 'Percent' | 'Amount',
  feeCalculationType: 'Include' as 'Include' | 'Exclude',
  feeInputValue: 1.0,
  overrideNavPerUnit: 1525.4321 as number | null,
  counterpartNavPerUnit: 1280.75 as number | null,
  paymentMethod: 'Transfer',
  transferType: 'RTGS',
  sinvestReference: '',
  description: '',
  submitImmediately: true
})

// Live Fee & Unit Projection Preview
const projection = computed(() => {
  const nav = form.value.overrideNavPerUnit && form.value.overrideNavPerUnit > 0 ? form.value.overrideNavPerUnit : 1000
  const val = Number(form.value.inputValue || 0)
  const feeIn = Number(form.value.feeInputValue || 0)
  if (form.value.inputMode === 'Amount') {
    let net = val, fee = 0, cash = val
    if (form.value.feeType === 'Percent') {
      if (form.value.feeCalculationType === 'Include') {
        net = val / (1 + feeIn / 100)
        fee = val - net
        cash = val
      } else {
        fee = val * (feeIn / 100)
        net = val
        cash = val + fee
      }
    } else {
      fee = feeIn
      net = form.value.feeCalculationType === 'Include' ? Math.max(0, val - fee) : val
      cash = form.value.feeCalculationType === 'Include' ? val : val + fee
    }
    return { gross: val, fee, net, totalCash: cash, units: net / nav }
  }
  const gross = val * nav
  const fee = form.value.feeType === 'Percent' ? gross * (feeIn / 100) : feeIn
  const net = Math.max(0, gross - fee)
  return { gross, fee, net, totalCash: net, units: val }
})

const loadAll = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (filterType.value) params.type = filterType.value
    if (filterChannel.value) params.channel = filterChannel.value
    if (filterStatus.value) params.status = filterStatus.value
    if (search.value.trim()) params.search = search.value.trim()

    const [trx, f, c, a] = await Promise.all([
      api.get<ApiResponse<MiUnitTransaction[]>>('/mi/unit-transactions', { params }),
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: false } }),
      api.get<ApiResponse<MiFundClientListItem[]>>('/mi/clients'),
      api.get<ApiResponse<MiAgent[]>>('/mi/funds/agents'),
    ])
    transactions.value = trx.data.data
    funds.value = f.data.data
    clients.value = c.data.data
    agents.value = a.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load unit transactions', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  form.value.fundId = funds.value[0]?.id ?? ''
  form.value.fundClientId = clients.value.find(c => c.workflow.approvalStatus === 'Approved')?.id ?? clients.value[0]?.id ?? ''
  createDialog.value = true
}

const submitCreate = async () => {
  saving.value = true
  try {
    const { data } = await api.post<ApiResponse<MiUnitTransaction[]>>('/mi/unit-transactions', form.value)
    createDialog.value = false
    const breached = data.data.some(x => x.isHighRiskBreached)
    snackbar.notify(
      breached
        ? `Created ${data.data.length} transaction(s) — HIGH RISK / BREACH FLAGGED for Compliance review!`
        : `Created ${data.data.length} unit transaction(s) cleanly.`,
      breached ? 'warning' : 'success'
    )
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create unit transaction', 'error')
  } finally {
    saving.value = false
  }
}

const typeColor = (t: string) => {
  if (t === 'Subscription' || t === 'SwitchingIn') return 'success'
  if (t === 'Redemption' || t === 'SwitchingOut') return 'error'
  return 'info'
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Unit Registry Transactions</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Unified Subscription, Redemption, Switching (auto-linked Out/In pair) &amp; Unit Transfer across Direct and APERD channels.
        </p>
      </div>
      <div class="d-flex ga-2">
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreate">New Unit Transaction</v-btn>
      </div>
    </div>

    <v-card class="pa-4 mb-4">
      <v-row dense align="center">
        <v-col cols="12" md="4">
          <v-text-field v-model="search" label="Search Doc No / Fund / Client" prepend-inner-icon="mdi-magnify" density="compact" variant="outlined" hide-details @keyup.enter="loadAll" />
        </v-col>
        <v-col cols="6" md="3">
          <v-select v-model="filterType" :items="['Subscription','Redemption','SwitchingOut','SwitchingIn','UnitTransfer']" label="Transaction Type" clearable density="compact" variant="outlined" hide-details @update:model-value="loadAll" />
        </v-col>
        <v-col cols="6" md="2">
          <v-select v-model="filterChannel" :items="['Direct','APERD','RegularInstruction']" label="Channel" clearable density="compact" variant="outlined" hide-details @update:model-value="loadAll" />
        </v-col>
        <v-col cols="12" md="3">
          <v-select v-model="filterStatus" :items="['Draft','Pending','Approved','Rejected','Void']" label="Approval Status" clearable density="compact" variant="outlined" hide-details @update:model-value="loadAll" />
        </v-col>
      </v-row>
    </v-card>

    <v-card>
      <v-table density="comfortable">
        <thead>
          <tr>
            <th>Doc No / NAV Date</th>
            <th>Type &amp; Channel</th>
            <th>Fund &amp; Client</th>
            <th class="text-right">Gross / Fee / Net</th>
            <th class="text-right">NAV &amp; Units (10-Dec)</th>
            <th>Compliance</th>
            <th>Status</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="t in transactions" :key="t.id">
            <td>
              <div class="font-weight-bold text-primary">{{ t.workflow.documentNumber }}</div>
              <div class="text-caption text-medium-emphasis">NAV: {{ t.navDate }} &middot; {{ t.paymentMethod || '-' }}</div>
            </td>
            <td>
              <v-chip size="x-small" :color="typeColor(t.transactionType)" variant="tonal" class="me-1 font-weight-bold">{{ t.transactionType }}</v-chip>
              <v-chip size="x-small" :color="t.transactionChannel === 'APERD' ? 'warning' : 'secondary'" variant="outlined">{{ t.transactionChannel }}</v-chip>
              <div v-if="t.counterpartFundCode" class="text-caption text-medium-emphasis mt-1">Pair: {{ t.counterpartFundCode }}</div>
            </td>
            <td>
              <div class="font-weight-bold">{{ t.fundCode }}</div>
              <div class="text-caption">{{ t.clientName }} ({{ t.clientCode }})</div>
            </td>
            <td class="text-right text-caption">
              <div>Gross: <strong>{{ t.currencyCode }} {{ Number(t.grossAmount).toLocaleString() }}</strong></div>
              <div>Fee: {{ Number(t.feeAmount).toLocaleString() }} ({{ t.feePct }}% {{ t.feeCalculationType }})</div>
              <div class="text-primary font-weight-bold">Net: {{ Number(t.netAmount).toLocaleString() }}</div>
            </td>
            <td class="text-right text-caption">
              <div>NAV: {{ Number(t.navPerUnit).toFixed(4) }}</div>
              <div class="font-weight-bold text-success">{{ Number(t.settledUnits).toFixed(6) }} units</div>
            </td>
            <td>
              <v-tooltip v-if="t.isHighRiskBreached" :text="t.breachReason || 'High Risk Breach'">
                <template #activator="{ props: tp }">
                  <v-chip v-bind="tp" size="x-small" color="error" prepend-icon="mdi-alert" variant="flat">BREACH</v-chip>
                </template>
              </v-tooltip>
              <v-chip v-else size="x-small" color="success" variant="tonal">Clear</v-chip>
            </td>
            <td><ApprovalStatusChip :status="t.workflow.approvalStatus" :current-step="t.workflow.currentStepOrder" :total-steps="t.workflow.totalSteps" /></td>
            <td><MiWorkflowActions :workflow="t.workflow" :endpoint-base="`/mi/unit-transactions/${t.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
          </tr>
          <tr v-if="!transactions.length">
            <td colspan="8" class="text-center py-8 text-medium-emphasis">No unit transactions found.</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Create Unit Transaction Dialog -->
    <v-dialog v-model="createDialog" max-width="760" scrollable>
      <v-card title="New Unit Registry Transaction">
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="4"><v-select v-model="form.transactionType" :items="['Subscription','Redemption','SwitchingOut','UnitTransfer']" label="Transaction Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-select v-model="form.transactionChannel" :items="['Direct','APERD','RegularInstruction']" label="Channel *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model="form.navDate" type="date" label="NAV Date *" variant="outlined" density="comfortable" /></v-col>

            <v-col cols="12" md="6"><v-select v-model="form.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (From) *" variant="outlined" density="comfortable" /></v-col>
            <v-col v-if="form.transactionType === 'SwitchingOut'" cols="12" md="6"><v-select v-model="form.counterpartFundId" :items="funds" item-title="fundCode" item-value="id" label="Target Fund (To) *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="form.fundClientId" :items="clients" item-title="displayName" item-value="id" label="Fund Client *" variant="outlined" density="comfortable" /></v-col>

            <v-col cols="12" md="4"><v-select v-model="form.inputMode" :items="['Amount','Unit','AllUnit']" label="Input Mode *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model.number="form.inputValue" :disabled="form.inputMode === 'AllUnit'" type="number" :label="form.inputMode === 'Amount' ? 'Gross Amount *' : 'Unit Quantity *'" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12" md="4"><v-text-field v-model.number="form.overrideNavPerUnit" type="number" step="0.0001" label="NAV / Unit" variant="outlined" density="comfortable" /></v-col>

            <v-col cols="4"><v-select v-model="form.feeType" :items="['Percent','Amount']" label="Fee Type" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="form.feeCalculationType" :items="['Include','Exclude']" label="Fee Calc" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="form.feeInputValue" type="number" step="0.01" label="Fee Value (% / Amt)" variant="outlined" density="comfortable" /></v-col>

            <v-col cols="6"><v-select v-model="form.paymentMethod" :items="['Transfer','VirtualAccount','Autodebit','InternalSwitch']" :label="form.transactionType === 'Redemption' ? 'Payment Method * (Mandatory)' : 'Payment Method'" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.description" label="Description / Remarks" variant="outlined" density="comfortable" /></v-col>
          </v-row>

          <!-- Live Projection Banner -->
          <v-card variant="tonal" color="primary" class="pa-3 mt-2 mb-3">
            <div class="text-caption font-weight-bold mb-1">Live Transaction Projection (10-Decimal Precision)</div>
            <v-row dense class="text-body-2">
              <v-col cols="3">Gross: <strong>{{ projection.gross.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="3">Fee: <strong>{{ projection.fee.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="3">Net: <strong>{{ projection.net.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="3">Est. Units: <strong class="text-success">{{ projection.units.toFixed(6) }}</strong></v-col>
            </v-row>
          </v-card>

          <v-switch v-model="form.submitImmediately" label="Submit immediately for Unit Registry Checker Approval" color="primary" hide-details />
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" :loading="saving" @click="submitCreate">Create Transaction</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
