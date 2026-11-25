<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiUnitTransaction, MiUnitTransactionPreviewContext, MiFund, MiFundCashAccount, MiFundClientListItem, MiAgent
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const loading = ref(false)
const transactions = ref<MiUnitTransaction[]>([])
const funds = ref<MiFund[]>([])
const allFundCashAccounts = ref<MiFundCashAccount[]>([])
const clients = ref<MiFundClientListItem[]>([])
const agents = ref<MiAgent[]>([])

const filterType = ref<string | null>(null)
const filterChannel = ref<string | null>(null)
const filterStatus = ref<string | null>(null)
const search = ref('')

const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

// Create Transaction Dialog
const createDialog = ref(false)
const saving = ref(false)
const trxFormRef = ref<any>(null)
const trxFormError = ref('')
const previewContext = ref<MiUnitTransactionPreviewContext | null>(null)
const loadingPreview = ref(false)

const today = new Date().toISOString().slice(0, 10)
const createDefaultForm = () => ({
  entryDate: today,
  navDate: today,
  paymentDate: null as string | null,
  transactionType: 'Subscription' as 'Subscription' | 'Redemption' | 'SwitchingOut' | 'UnitTransfer',
  transactionChannel: 'Direct' as 'Direct' | 'APERD' | 'RegularInstruction',
  fundId: '',
  fundCashAccountId: null as string | null,
  counterpartFundId: null as string | null,
  counterpartCashAccountId: null as string | null,
  fundClientId: '',
  clientBankAccountId: null as string | null,
  agentId: null as string | null,
  inputMode: 'Amount' as 'Amount' | 'Unit' | 'AllUnit',
  inputValue: 10000000,
  feeType: 'Percent' as 'Percent' | 'Amount',
  feeCalculationType: 'Include' as 'Include' | 'Exclude',
  feeInputValue: 1.0,
  overrideNavPerUnit: null as number | null,
  counterpartNavPerUnit: null as number | null,
  paymentMethod: 'BankTransfer' as string | null,
  transferType: 'RTGS',
  sinvestReference: '',
  description: '',
  submitImmediately: true,
  transferRecipients: [] as Array<{ recipientClientId: string; units: number; remarks: string }>
})

const form = ref(createDefaultForm())

// Filtered Cash Accounts & Recipients
const sourceFundCashAccounts = computed(() =>
  previewContext.value?.fundCashAccounts?.length
    ? previewContext.value.fundCashAccounts
    : allFundCashAccounts.value.filter(c => c.fundId === form.value.fundId)
)
const targetFundCashAccounts = computed(() =>
  allFundCashAccounts.value.filter(c => c.fundId === form.value.counterpartFundId)
)
const eligibleRecipients = computed(() =>
  clients.value.filter(c => c.id !== form.value.fundClientId && !c.isSuspended)
)
const totalTransferUnits = computed(() =>
  form.value.transferRecipients.reduce((acc, r) => acc + Number(r.units || 0), 0)
)

// Fetch Preview Context whenever Fund / Client / NavDate / CounterpartFund changes
const loadPreviewContext = async () => {
  if (!createDialog.value || !form.value.fundId || !form.value.fundClientId || !form.value.navDate) {
    previewContext.value = null
    return
  }
  loadingPreview.value = true
  try {
    const params: Record<string, string> = {
      fundId: form.value.fundId,
      clientId: form.value.fundClientId,
      navDate: form.value.navDate
    }
    if (form.value.transactionType === 'SwitchingOut' && form.value.counterpartFundId) {
      params.counterpartFundId = form.value.counterpartFundId
    }
    const { data } = await api.get<ApiResponse<MiUnitTransactionPreviewContext>>('/mi/unit-transactions/preview-context', { params })
    const ctx = data.data
    previewContext.value = ctx

    // Auto-populate defaults smoothly
    if (!form.value.overrideNavPerUnit || form.value.overrideNavPerUnit <= 0) {
      form.value.overrideNavPerUnit = ctx.navPerUnit
    }
    if (ctx.counterpartNavPerUnit && (!form.value.counterpartNavPerUnit || form.value.counterpartNavPerUnit <= 0)) {
      form.value.counterpartNavPerUnit = ctx.counterpartNavPerUnit
    }
    if (form.value.transactionType === 'Redemption' || form.value.transactionType === 'SwitchingOut') {
      form.value.paymentDate = ctx.defaultPaymentDate
    }
    if (ctx.defaultClientBankAccountId && !form.value.clientBankAccountId) {
      form.value.clientBankAccountId = ctx.defaultClientBankAccountId
    }
    if (ctx.defaultAgentId && !form.value.agentId) {
      form.value.agentId = ctx.defaultAgentId
    }
    if (!form.value.fundCashAccountId && ctx.fundCashAccounts.length) {
      form.value.fundCashAccountId = ctx.fundCashAccounts[0].id
    }
  } catch {
    previewContext.value = null
  } finally {
    loadingPreview.value = false
  }
}

watch(
  () => [form.value.fundId, form.value.fundClientId, form.value.navDate, form.value.counterpartFundId, form.value.transactionType],
  async ([newFund, newClient, , , newType], [oldFund, oldClient, , , oldType]) => {
    if (newFund !== oldFund) {
      form.value.overrideNavPerUnit = null
      form.value.fundCashAccountId = null
    }
    if (newClient !== oldClient) {
      form.value.clientBankAccountId = null
      form.value.agentId = null
    }
    if (newType !== oldType) {
      if (newType === 'UnitTransfer') {
        form.value.inputMode = 'Unit'
        form.value.feeInputValue = 0
        if (!form.value.transferRecipients.length) {
          form.value.transferRecipients.push({ recipientClientId: eligibleRecipients.value[0]?.id ?? '', units: 0, remarks: '' })
        }
      } else if (newType === 'Subscription' && form.value.inputMode === 'AllUnit') {
        form.value.inputMode = 'Amount'
      }
      if (previewContext.value) {
        if (newType === 'Subscription') form.value.feeInputValue = previewContext.value.defaultSubscriptionFeePct
        else if (newType === 'Redemption') form.value.feeInputValue = previewContext.value.defaultRedemptionFeePct
        else if (newType === 'SwitchingOut') form.value.feeInputValue = previewContext.value.defaultSwitchingFeePct
      }
    }
    await loadPreviewContext()
  }
)

// Live Fee, Unit & Compliance Projection
const projection = computed(() => {
  const ctx = previewContext.value
  const nav = form.value.overrideNavPerUnit && form.value.overrideNavPerUnit > 0
    ? form.value.overrideNavPerUnit
    : (ctx?.navPerUnit ?? 1000)

  if (form.value.transactionType === 'UnitTransfer') {
    const units = totalTransferUnits.value
    const gross = units * nav
    return {
      gross, fee: 0, net: gross, totalCash: 0, units,
      remainingUnits: Math.max(0, (ctx?.clientCurrentUnits ?? 0) - units)
    }
  }

  const val = form.value.inputMode === 'AllUnit'
    ? (ctx?.clientCurrentUnits ?? 0)
    : Number(form.value.inputValue || 0)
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
    const units = nav > 0 ? net / nav : 0
    const remainingUnits = form.value.transactionType === 'Subscription'
      ? (ctx?.clientCurrentUnits ?? 0) + units
      : Math.max(0, (ctx?.clientCurrentUnits ?? 0) - units)
    return { gross: val, fee, net, totalCash: cash, units, remainingUnits }
  }

  const gross = val * nav
  const fee = form.value.feeType === 'Percent' ? gross * (feeIn / 100) : feeIn
  const net = Math.max(0, gross - fee)
  const remainingUnits = form.value.transactionType === 'Subscription'
    ? (ctx?.clientCurrentUnits ?? 0) + val
    : Math.max(0, (ctx?.clientCurrentUnits ?? 0) - val)
  return { gross, fee, net, totalCash: net, units: val, remainingUnits }
})

// Live Blocking & Breach Pre-Checks
const hardBlockMessages = computed(() => {
  const ctx = previewContext.value
  const msgs: string[] = []
  if (!ctx) return msgs
  if (ctx.fundIsDormant) msgs.push(`Fund ${ctx.fundCode} is DORMANT.`)
  if (ctx.clientIsSuspended) msgs.push('Selected Client is SUSPENDED.')
  if (form.value.transactionType === 'Subscription' && ctx.clientCantSubscribe) msgs.push('Client has CantSubscribe restriction active.')
  if (form.value.transactionType === 'Redemption' && ctx.clientCantRedeem) msgs.push('Client has CantRedeem restriction active.')
  if (form.value.transactionType === 'SwitchingOut' && ctx.clientCantSwitch) msgs.push('Client has CantSwitch restriction active.')
  if (form.value.transactionType === 'SwitchingOut' && !ctx.fundAllowSwitching) msgs.push(`Fund ${ctx.fundCode} does not allow Switching.`)
  if (
    (form.value.transactionType === 'Redemption' || form.value.transactionType === 'SwitchingOut' || form.value.transactionType === 'UnitTransfer') &&
    projection.value.units > ctx.clientCurrentUnits + 0.000001
  ) {
    msgs.push(`Insufficient unit balance: requested ${projection.value.units.toFixed(4)} > available ${ctx.clientCurrentUnits.toFixed(4)} units.`)
  }
  if (form.value.transactionType === 'Redemption' && !form.value.clientBankAccountId && ctx.clientBankAccounts.length === 0) {
    msgs.push('Client has no registered Redemption Bank Account.')
  }
  return msgs
})

const softBreachWarnings = computed(() => {
  const ctx = previewContext.value
  const warns: string[] = []
  if (!ctx) return warns
  if (ctx.clientIsWatchlistFlagged) warns.push('Client is Watchlist Flagged (High-Risk Breach).')
  if (form.value.transactionType === 'Subscription') {
    if (ctx.isInitialSubscription && ctx.minInitialSubscription > 0 && projection.value.gross < ctx.minInitialSubscription)
      warns.push(`Below Min Initial Subscription (${ctx.minInitialSubscription.toLocaleString()}). Will be flagged as Breach.`)
    else if (!ctx.isInitialSubscription && ctx.minSubsequentSubscription > 0 && projection.value.gross < ctx.minSubsequentSubscription)
      warns.push(`Below Min Subsequent Subscription (${ctx.minSubsequentSubscription.toLocaleString()}). Will be flagged as Breach.`)
  } else if (form.value.transactionType === 'Redemption') {
    if (form.value.inputMode !== 'AllUnit' && ctx.minRedemptionAmount > 0 && projection.value.gross < ctx.minRedemptionAmount)
      warns.push(`Below Min Redemption Amount (${ctx.minRedemptionAmount.toLocaleString()}).`)
    if (form.value.inputMode !== 'AllUnit' && projection.value.remainingUnits > 0 && ctx.minRemainingBalanceUnits > 0 && projection.value.remainingUnits < ctx.minRemainingBalanceUnits)
      warns.push(`Remaining balance (${projection.value.remainingUnits.toFixed(4)} units) below Fund min (${ctx.minRemainingBalanceUnits} units).`)
  } else if (form.value.transactionType === 'SwitchingOut') {
    if (form.value.inputMode !== 'AllUnit' && ctx.minSwitchOutAmount > 0 && projection.value.gross < ctx.minSwitchOutAmount)
      warns.push(`Below Min Switch-Out Amount (${ctx.minSwitchOutAmount.toLocaleString()}).`)
  }
  return warns
})

// Validation Rules
const reqRule = (label: string) => (v: any) => (v !== null && v !== undefined && String(v).trim() !== '') || `${label} is required`
const paymentDateRule = (v: string | null) => {
  if (!v || !form.value.navDate) return true
  return v >= form.value.navDate || 'Payment Date cannot be earlier than NAV Date'
}
const feeCapRule = (v: any) => {
  const n = Number(v || 0)
  if (n < 0) return 'Fee cannot be negative'
  const ctx = previewContext.value
  if (form.value.feeType === 'Percent' && ctx) {
    const cap = form.value.transactionType === 'Subscription' ? ctx.maxSubscriptionFeePct
      : form.value.transactionType === 'Redemption' ? ctx.maxRedemptionFeePct
        : form.value.transactionType === 'SwitchingOut' ? ctx.maxSwitchingFeePct : 100
    if (cap > 0 && n > cap) return `Exceeds Fund max cap (${cap}%)`
  }
  return true
}

const loadAll = async () => {
  loading.value = true
  try {
    const params: Record<string, string> = {}
    if (filterType.value) params.type = filterType.value
    if (filterChannel.value) params.channel = filterChannel.value
    if (filterStatus.value) params.status = filterStatus.value
    if (search.value.trim()) params.search = search.value.trim()

    const [trx, f, fc, c, a] = await Promise.all([
      api.get<ApiResponse<MiUnitTransaction[]>>('/mi/unit-transactions', { params }),
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: false } }),
      api.get<ApiResponse<MiFundCashAccount[]>>('/mi/funds/cash-accounts'),
      api.get<ApiResponse<MiFundClientListItem[]>>('/mi/clients'),
      api.get<ApiResponse<MiAgent[]>>('/mi/funds/agents'),
    ])
    transactions.value = trx.data.data
    funds.value = f.data.data
    allFundCashAccounts.value = fc.data.data
    clients.value = c.data.data
    agents.value = a.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load unit transactions', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = async () => {
  trxFormError.value = ''
  form.value = createDefaultForm()
  form.value.fundId = funds.value[0]?.id ?? ''
  form.value.fundClientId = clients.value.find(c => c.workflow.approvalStatus === 'Approved')?.id ?? clients.value[0]?.id ?? ''
  createDialog.value = true
  await loadPreviewContext()
}

const submitCreate = async () => {
  trxFormError.value = ''
  if (trxFormRef.value) {
    const { valid } = await trxFormRef.value.validate()
    if (!valid) {
      trxFormError.value = 'Please fix the highlighted validation errors.'
      return
    }
  }
  if (hardBlockMessages.value.length > 0) {
    trxFormError.value = hardBlockMessages.value.join(' | ')
    return
  }

  saving.value = true
  try {
    const payload = {
      ...form.value,
      paymentDate: form.value.paymentDate || null,
      sinvestReference: form.value.sinvestReference || null,
      transferRecipients: form.value.transactionType === 'UnitTransfer'
        ? form.value.transferRecipients.filter(r => r.recipientClientId && r.units > 0)
        : null
    }
    const { data } = await api.post<ApiResponse<MiUnitTransaction[]>>('/mi/unit-transactions', payload)
    createDialog.value = false
    const breached = data.data.some(x => x.isHighRiskBreached)
    snackbar.notify(
      breached
        ? `Created ${data.data.length} transaction(s) — HIGH RISK / THRESHOLD BREACH FLAGGED for Compliance review!`
        : `Created ${data.data.length} unit transaction(s) cleanly.`,
      breached ? 'warning' : 'success'
    )
    await loadAll()
  } catch (err: any) {
    trxFormError.value = err?.response?.data?.message || 'Failed to create unit transaction'
    snackbar.notify(trxFormError.value, 'error')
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
          Subscription, Redemption (T+N Business Days &amp; Mandatory Recipient Bank), Switching (Linked Out/In Pair) &amp; Multi-Recipient Unit Transfer with Live Compliance Checks.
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
          <v-text-field v-model="search" label="Search Doc No / Fund / Client / S-INVEST Ref" prepend-inner-icon="mdi-magnify" density="compact" variant="outlined" hide-details @keyup.enter="loadAll" />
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
            <th>Doc No / Dates</th>
            <th>Type &amp; Channel</th>
            <th>Fund &amp; Client / Bank</th>
            <th class="text-right">Gross / Fee / Net</th>
            <th class="text-right">NAV &amp; Units</th>
            <th>Compliance</th>
            <th>Status</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="t in transactions" :key="t.id">
            <td>
              <div class="font-weight-bold text-primary">{{ t.workflow.documentNumber }}</div>
              <div class="text-caption text-medium-emphasis">NAV: {{ t.navDate }} &middot; Pay: {{ t.paymentDate || '-' }}</div>
              <div v-if="t.sinvestReference" class="text-caption text-medium-emphasis">Ref: {{ t.sinvestReference }}</div>
            </td>
            <td>
              <v-chip size="x-small" :color="typeColor(t.transactionType)" variant="tonal" class="me-1 font-weight-bold">
                {{ t.transactionType }}<span v-if="t.transferDirection"> ({{ t.transferDirection }})</span>
              </v-chip>
              <v-chip size="x-small" :color="t.transactionChannel === 'APERD' ? 'warning' : 'secondary'" variant="outlined">{{ t.transactionChannel }}</v-chip>
              <div v-if="t.counterpartFundCode" class="text-caption text-medium-emphasis mt-1">Pair Fund: {{ t.counterpartFundCode }}</div>
              <div v-if="t.counterpartClientName" class="text-caption text-medium-emphasis mt-1">Counterpart: {{ t.counterpartClientName }}</div>
            </td>
            <td>
              <div class="font-weight-bold">{{ t.fundCode }} <span v-if="t.fundCashAccountSummary" class="text-caption font-weight-regular text-medium-emphasis">({{ t.fundCashAccountSummary }})</span></div>
              <div class="text-caption">{{ t.clientName }} ({{ t.clientCode }})</div>
              <div v-if="t.clientBankSummary" class="text-caption text-info">Bank: {{ t.clientBankSummary }}</div>
            </td>
            <td class="text-right text-caption">
              <div>Gross: <strong>{{ t.currencyCode }} {{ Number(t.grossAmount).toLocaleString() }}</strong></div>
              <div>Fee: {{ Number(t.feeAmount).toLocaleString() }} ({{ t.feePct }}% {{ t.feeCalculationType }})</div>
              <div class="text-primary font-weight-bold">Net: {{ Number(t.netAmount).toLocaleString() }}</div>
            </td>
            <td class="text-right text-caption">
              <div>NAV: {{ Number(t.navPerUnit).toFixed(4) }}</div>
              <div class="font-weight-bold text-success">{{ Number(t.settledUnits).toFixed(4) }} units</div>
            </td>
            <td>
              <v-tooltip v-if="t.isHighRiskBreached" :text="t.breachReason || 'High Risk / Threshold Breach'">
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

    <!-- Complex Create Unit Transaction Dialog -->
    <v-dialog v-model="createDialog" max-width="980" scrollable persistent>
      <v-card>
        <v-card-title class="d-flex justify-space-between align-center pt-4 px-5">
          <span class="text-h6 font-weight-bold">New Unit Registry Transaction</span>
          <v-btn icon="mdi-close" size="small" variant="text" @click="createDialog = false" />
        </v-card-title>
        <v-card-text class="px-5 pt-2">
          <!-- Live Context Strip -->
          <v-card v-if="previewContext" variant="tonal" color="primary" class="pa-3 mb-3">
            <div class="d-flex flex-wrap justify-space-between align-center ga-2 text-caption">
              <div><strong>Available Units:</strong> {{ Number(previewContext.clientCurrentUnits).toLocaleString(undefined, { maximumFractionDigits: 4 }) }} units <v-chip size="x-small" class="ms-1" variant="flat" :color="previewContext.isInitialSubscription ? 'info' : 'success'">{{ previewContext.isInitialSubscription ? 'Initial Subs' : 'Existing Holder' }}</v-chip></div>
              <div><strong>NAV Source:</strong> {{ previewContext.navPerUnit.toFixed(4) }} ({{ previewContext.navSource }})</div>
              <div><strong>Auto Settlement (T+{{ previewContext.defaultRedemptionPaymentDays }}):</strong> {{ previewContext.defaultPaymentDate }}</div>
              <div><strong>Risk Match:</strong> Client {{ previewContext.clientEffectiveRiskCode || 'N/A' }} vs Fund {{ previewContext.fundRequiredRiskCode || 'Any' }}</div>
            </div>
          </v-card>

          <!-- Hard Block Alerts -->
          <v-alert v-if="hardBlockMessages.length" type="error" variant="tonal" density="compact" class="mb-3">
            <div v-for="(m, i) in hardBlockMessages" :key="i">&bull; {{ m }}</div>
          </v-alert>

          <!-- Soft Breach Warnings -->
          <v-alert v-if="softBreachWarnings.length" type="warning" variant="tonal" density="compact" class="mb-3">
            <div class="font-weight-bold mb-1">Compliance / Threshold Pre-Check (Will Save with BREACH Flag):</div>
            <div v-for="(w, i) in softBreachWarnings" :key="i">&bull; {{ w }}</div>
          </v-alert>

          <v-alert v-if="trxFormError" type="error" variant="flat" density="compact" class="mb-3" closable @click:close="trxFormError = ''">
            {{ trxFormError }}
          </v-alert>

          <v-form ref="trxFormRef">
            <v-row dense>
              <v-col cols="12" md="3"><v-select v-model="form.transactionType" :items="['Subscription','Redemption','SwitchingOut','UnitTransfer']" label="Transaction Type *" :rules="[reqRule('Transaction Type')]" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="3"><v-select v-model="form.transactionChannel" :items="['Direct','APERD','RegularInstruction']" label="Channel *" :rules="[reqRule('Channel')]" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model="form.entryDate" type="date" label="Entry Date *" :rules="[reqRule('Entry Date')]" variant="outlined" density="compact" /></v-col>
              <v-col cols="6" md="2"><v-text-field v-model="form.navDate" type="date" label="NAV Date *" :rules="[reqRule('NAV Date')]" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="2"><v-text-field v-model="form.paymentDate" type="date" label="Payment Date (T+N)" :rules="[paymentDateRule]" variant="outlined" density="compact" /></v-col>

              <v-col cols="12" md="4"><v-select v-model="form.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (From) *" :rules="[reqRule('Fund')]" variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="form.fundCashAccountId" :items="sourceFundCashAccounts" :item-title="(c: any) => `${c.bankName} - ${c.accountNumber} (${c.purpose})`" item-value="id" label="Fund Cash Account" clearable variant="outlined" density="compact" /></v-col>
              <v-col cols="12" md="4"><v-select v-model="form.fundClientId" :items="clients" :item-title="(c: any) => `${c.clientCode} - ${c.displayName}`" item-value="id" label="Fund Client (Source) *" :rules="[reqRule('Fund Client')]" variant="outlined" density="compact" /></v-col>

              <!-- Switching Counterpart Fund & Cash Account -->
              <template v-if="form.transactionType === 'SwitchingOut'">
                <v-col cols="12" md="4"><v-select v-model="form.counterpartFundId" :items="funds.filter(f => f.id !== form.fundId)" item-title="fundCode" item-value="id" label="Target Fund (To) *" :rules="[reqRule('Target Fund')]" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="4"><v-select v-model="form.counterpartCashAccountId" :items="targetFundCashAccounts" :item-title="(c: any) => `${c.bankName} - ${c.accountNumber}`" item-value="id" label="Target Fund Cash Account" clearable variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="4"><v-text-field v-model.number="form.counterpartNavPerUnit" type="number" step="0.0001" label="Target Fund NAV / Unit" variant="outlined" density="compact" /></v-col>
              </template>

              <!-- Redemption Bank Recipient (MANDATORY) & Agent -->
              <v-col v-if="form.transactionType === 'Redemption'" cols="12" md="6">
                <v-select
                  v-model="form.clientBankAccountId"
                  :items="previewContext?.clientBankAccounts ?? []"
                  :item-title="(b: any) => `${b.bankName} ${b.accountNumber} - ${b.accountHolderName}${b.isDefaultRedemption ? ' [DEFAULT]' : ''}`"
                  item-value="id"
                  label="Client Recipient Bank Account * (Mandatory)"
                  :rules="[reqRule('Recipient Bank Account')]"
                  variant="outlined"
                  density="compact"
                />
              </v-col>
              <v-col :cols="12" :md="form.transactionType === 'Redemption' ? 3 : 4">
                <v-select v-model="form.agentId" :items="agents" item-title="name" item-value="id" label="Selling Agent / RM" clearable variant="outlined" density="compact" />
              </v-col>
              <v-col :cols="12" :md="form.transactionType === 'Redemption' ? 3 : 4">
                <v-text-field v-model="form.sinvestReference" label="S-INVEST / SA Reference (Unique/Date)" variant="outlined" density="compact" />
              </v-col>
              <v-col v-if="form.transactionType !== 'Redemption'" cols="12" md="4">
                <v-select v-model="form.paymentMethod" :items="['BankTransfer','VirtualAccount','Autodebit','InternalSwitch']" label="Payment Method (Optional)" clearable variant="outlined" density="compact" />
              </v-col>

              <!-- Standard Amount/Unit & Fee Controls (Hidden for UnitTransfer) -->
              <template v-if="form.transactionType !== 'UnitTransfer'">
                <v-col cols="12" md="3"><v-select v-model="form.inputMode" :items="form.transactionType === 'Subscription' ? ['Amount','Unit'] : ['Amount','Unit','AllUnit']" label="Input Mode *" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="3"><v-text-field v-model.number="form.inputValue" :disabled="form.inputMode === 'AllUnit'" type="number" :label="form.inputMode === 'Amount' ? 'Gross Amount *' : 'Unit Quantity *'" :rules="form.inputMode === 'AllUnit' ? [] : [(v:any) => Number(v) > 0 || 'Must be > 0']" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="3"><v-text-field v-model.number="form.overrideNavPerUnit" type="number" step="0.0001" label="NAV / Unit *" :rules="[(v:any) => !v || Number(v) > 0 || 'NAV must be > 0']" variant="outlined" density="compact" /></v-col>
                <v-col v-if="form.transactionType === 'Redemption'" cols="12" md="3"><v-select v-model="form.paymentMethod" :items="['BankTransfer','VirtualAccount','RTGS','BI-FAST']" label="Payment Method (Optional)" clearable variant="outlined" density="compact" /></v-col>
                <v-col v-else cols="12" md="3"><v-select v-model="form.transferType" :items="['RTGS','SKN','BI-FAST','Overbooking','S-INVEST']" label="Transfer Type" clearable variant="outlined" density="compact" /></v-col>

                <v-col cols="4"><v-select v-model="form.feeType" :items="['Percent','Amount']" label="Fee Type" variant="outlined" density="compact" /></v-col>
                <v-col cols="4"><v-select v-model="form.feeCalculationType" :items="['Include','Exclude']" label="Fee Calc" variant="outlined" density="compact" /></v-col>
                <v-col cols="4"><v-text-field v-model.number="form.feeInputValue" type="number" step="0.01" label="Fee Value (% / Amt)" :rules="[feeCapRule]" variant="outlined" density="compact" /></v-col>
              </template>

              <!-- Unit Transfer 1-to-N Recipient Split Grid -->
              <template v-else>
                <v-col cols="12">
                  <v-divider class="my-2" />
                  <div class="d-flex justify-space-between align-center mb-2">
                    <div class="text-subtitle-2 font-weight-bold text-primary">
                      Transfer Recipients (1-to-N Split Allocation)
                      <v-chip size="x-small" :color="totalTransferUnits > (previewContext?.clientCurrentUnits ?? 0) ? 'error' : 'success'" variant="tonal" class="ms-2">
                        Allocated: {{ totalTransferUnits.toFixed(4) }} / {{ (previewContext?.clientCurrentUnits ?? 0).toFixed(4) }} units
                      </v-chip>
                    </div>
                    <v-btn size="x-small" variant="tonal" prepend-icon="mdi-plus" @click="form.transferRecipients.push({ recipientClientId: '', units: 0, remarks: '' })">Add Recipient</v-btn>
                  </div>
                  <v-row v-for="(rec, idx) in form.transferRecipients" :key="idx" dense class="mb-1">
                    <v-col cols="5">
                      <v-select v-model="rec.recipientClientId" :items="eligibleRecipients" :item-title="(c: any) => `${c.clientCode} - ${c.displayName}`" item-value="id" label="Recipient Client *" :rules="[reqRule('Recipient')]" density="compact" variant="outlined" hide-details />
                    </v-col>
                    <v-col cols="3">
                      <v-text-field v-model.number="rec.units" type="number" step="0.0001" label="Transfer Units *" :rules="[(v:any) => Number(v) > 0 || '> 0']" density="compact" variant="outlined" hide-details />
                    </v-col>
                    <v-col cols="3">
                      <v-text-field v-model="rec.remarks" label="Remarks (e.g. Waris 50%)" density="compact" variant="outlined" hide-details />
                    </v-col>
                    <v-col cols="1" class="d-flex align-center justify-end">
                      <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" :disabled="form.transferRecipients.length <= 1" @click="form.transferRecipients.splice(idx, 1)" />
                    </v-col>
                  </v-row>
                </v-col>
              </template>

              <v-col cols="12"><v-text-field v-model="form.description" label="Transaction Description / Remarks" variant="outlined" density="compact" /></v-col>
            </v-row>
          </v-form>

          <!-- Live Calculation Projection Card -->
          <v-card variant="outlined" class="pa-3 mt-2 bg-surface-light">
            <div class="text-caption font-weight-bold text-primary mb-2">Live Settlement &amp; Unit Projection</div>
            <v-row dense class="text-body-2">
              <v-col cols="6" md="2"><div class="text-caption text-medium-emphasis">Gross Amount</div><strong>{{ projection.gross.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="6" md="2"><div class="text-caption text-medium-emphasis">Fee Amount</div><strong>{{ projection.fee.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="6" md="2"><div class="text-caption text-medium-emphasis">Net Amount</div><strong class="text-primary">{{ projection.net.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="6" md="2"><div class="text-caption text-medium-emphasis">Est. Cash Flow</div><strong>{{ projection.totalCash.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</strong></v-col>
              <v-col cols="6" md="2"><div class="text-caption text-medium-emphasis">Settled Units</div><strong class="text-success">{{ projection.units.toFixed(4) }}</strong></v-col>
              <v-col cols="6" md="2"><div class="text-caption text-medium-emphasis">Post-Trx Balance</div><strong>{{ projection.remainingUnits.toFixed(4) }} u</strong></v-col>
            </v-row>
          </v-card>

          <v-switch v-model="form.submitImmediately" label="Submit immediately into Unit Registry Approval Workflow" color="primary" hide-details class="mt-2" />
        </v-card-text>
        <v-card-actions class="px-5 pb-4">
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" :loading="saving" :disabled="hardBlockMessages.length > 0" @click="submitCreate">Create Transaction</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" />
  </div>
</template>
