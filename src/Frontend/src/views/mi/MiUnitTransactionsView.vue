<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiUnitTransaction, MiUnitTransactionPreviewContext, MiFund, MiFundCashAccount, MiFundClientListItem, MiAgent,
  MiTextExportFile, ImportUnitTrxResult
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

// Create / Edit Transaction Dialog
const createDialog = ref(false)
const editingId = ref<string | null>(null)
const saving = ref(false)
const trxFormRef = ref<any>(null)
const trxFormError = ref('')
const previewContext = ref<MiUnitTransactionPreviewContext | null>(null)
const loadingPreview = ref(false)

// Export & Import Batch Dialogs
const exportDialog = ref(false)
const exportMode = ref<'SINVEST' | 'BATCH_AMOUNT'>('SINVEST')
const exportType = ref<string | null>(null)
const exportDateFrom = ref<string | null>(null)
const exportDateTo = ref<string | null>(null)
const exporting = ref(false)

const importDialog = ref(false)
const importType = ref<'Subscription' | 'Redemption' | 'SwitchingOut'>('Subscription')
const importChannel = ref<'Direct' | 'APERD' | 'RegularInstruction'>('Direct')
const importSubmitImmediately = ref(false)
const importRawText = ref('')
const importing = ref(false)
const importResult = ref<ImportUnitTrxResult | null>(null)

// Revise Dialog
const reviseDialog = ref(false)
const reviseTarget = ref<MiUnitTransaction | null>(null)
const reviseRemarks = ref('')
const actionLoadingId = ref<string | null>(null)

const today = new Date().toISOString().slice(0, 10)
const createDefaultForm = () => ({
  entryDate: today,
  navDate: today,
  paymentDate: null as string | null,
  transactionType: 'Subscription' as 'Subscription' | 'Redemption' | 'SwitchingOut' | 'UnitTransfer',
  transactionChannel: 'Direct' as 'Direct' | 'APERD' | 'RegularInstruction',
  fundId: null as string | null,
  fundCashAccountId: null as string | null,
  counterpartFundId: null as string | null,
  counterpartCashAccountId: null as string | null,
  fundClientId: null as string | null,
  clientBankAccountId: null as string | null,
  agentId: null as string | null,
  inputMode: 'Amount' as 'Amount' | 'Unit' | 'AllUnit',
  inputValue: 10000000,
  feeType: 'Percent' as 'Percent' | 'Amount',
  feeCalculationType: 'Include' as 'Include' | 'Exclude',
  feeInputValue: 1.0,
  taxAmount: 0,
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
  editingId.value = null
  trxFormError.value = ''
  form.value = createDefaultForm()
  form.value.fundId = funds.value[0]?.id ?? null
  form.value.fundClientId = clients.value.find(c => c.workflow.approvalStatus === 'Approved')?.id ?? clients.value[0]?.id ?? null
  createDialog.value = true
  await loadPreviewContext()
}

const openEdit = async (t: MiUnitTransaction) => {
  editingId.value = t.id
  trxFormError.value = ''
  form.value = {
    entryDate: t.entryDate,
    navDate: t.navDate,
    paymentDate: t.paymentDate ?? null,
    transactionType: (t.transactionType === 'SwitchingIn' ? 'SwitchingOut' : t.transactionType) as any,
    transactionChannel: t.transactionChannel,
    fundId: t.fundId,
    fundCashAccountId: t.fundCashAccountId ?? null,
    counterpartFundId: t.counterpartFundId ?? null,
    counterpartCashAccountId: t.counterpartCashAccountId ?? null,
    fundClientId: t.fundClientId,
    clientBankAccountId: t.clientBankAccountId ?? null,
    agentId: t.agentId ?? null,
    inputMode: t.inputMode,
    inputValue: t.inputMode === 'Amount' ? t.grossAmount : t.settledUnits,
    feeType: t.feeType,
    feeCalculationType: t.feeCalculationType,
    feeInputValue: t.feeType === 'Percent' ? t.feePct : t.feeAmount,
    taxAmount: t.taxAmount ?? 0,
    overrideNavPerUnit: t.navPerUnit,
    counterpartNavPerUnit: null,
    paymentMethod: t.paymentMethod ?? 'BankTransfer',
    transferType: t.transferType ?? 'RTGS',
    sinvestReference: t.sinvestReference ?? '',
    description: t.description ?? '',
    submitImmediately: false,
    transferRecipients: []
  }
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
      taxAmount: Number(form.value.taxAmount || 0),
      paymentDate: form.value.paymentDate || null,
      sinvestReference: form.value.sinvestReference || null,
      transferRecipients: form.value.transactionType === 'UnitTransfer'
        ? form.value.transferRecipients.filter(r => r.recipientClientId && r.units > 0)
        : null
    }
    if (editingId.value) {
      const { data } = await api.put<ApiResponse<MiUnitTransaction>>(`/mi/unit-transactions/${editingId.value}`, payload)
      createDialog.value = false
      snackbar.notify(
        data.data.isHighRiskBreached
          ? 'Draft updated — HIGH RISK / THRESHOLD BREACH FLAGGED!'
          : 'Unit transaction draft updated cleanly.',
        data.data.isHighRiskBreached ? 'warning' : 'success'
      )
    } else {
      const { data } = await api.post<ApiResponse<MiUnitTransaction[]>>('/mi/unit-transactions', payload)
      createDialog.value = false
      const breached = data.data.some(x => x.isHighRiskBreached)
      snackbar.notify(
        breached
          ? `Created ${data.data.length} transaction(s) — HIGH RISK / THRESHOLD BREACH FLAGGED for Compliance review!`
          : `Created ${data.data.length} unit transaction(s) cleanly.`,
        breached ? 'warning' : 'success'
      )
    }
    await loadAll()
  } catch (err: any) {
    trxFormError.value = err?.response?.data?.message || 'Failed to save unit transaction'
    snackbar.notify(trxFormError.value, 'error')
  } finally {
    saving.value = false
  }
}

const postTransaction = async (t: MiUnitTransaction) => {
  actionLoadingId.value = t.id
  try {
    await api.post(`/mi/unit-transactions/${t.id}/post`)
    snackbar.notify(`Transaction ${t.workflow.documentNumber} Posted cleanly.`)
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Post failed', 'error')
  } finally {
    actionLoadingId.value = null
  }
}

const openReviseDialog = (t: MiUnitTransaction) => {
  reviseTarget.value = t
  reviseRemarks.value = ''
  reviseDialog.value = true
}

const confirmRevise = async () => {
  if (!reviseTarget.value) return
  actionLoadingId.value = reviseTarget.value.id
  try {
    await api.post(`/mi/unit-transactions/${reviseTarget.value.id}/revise`, { remarks: reviseRemarks.value || 'Revised by Operations' })
    reviseDialog.value = false
    snackbar.notify(`Transaction ${reviseTarget.value.workflow.documentNumber} revised cleanly.`)
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Revise failed', 'error')
  } finally {
    actionLoadingId.value = null
  }
}

const runExport = async () => {
  exporting.value = true
  try {
    const params: Record<string, string> = { mode: exportMode.value }
    if (exportType.value) params.type = exportType.value
    if (exportDateFrom.value) params.dateFrom = exportDateFrom.value
    if (exportDateTo.value) params.dateTo = exportDateTo.value
    const { data } = await api.get<ApiResponse<MiTextExportFile>>('/mi/unit-transactions/export', { params })
    const file = data.data
    const blob = new Blob([file.content], { type: file.contentType || 'text/plain;charset=utf-8' })
    const url = URL.createObjectURL(blob)
    const a = document.createElement('a')
    a.href = url
    a.download = file.fileName
    document.body.appendChild(a)
    a.click()
    document.body.removeChild(a)
    URL.revokeObjectURL(url)
    snackbar.notify(`Exported ${file.rowCount} transaction(s) to ${file.fileName}.`)
    exportDialog.value = false
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Export failed', 'error')
  } finally {
    exporting.value = false
  }
}

const onImportFileSelected = (ev: Event) => {
  const input = ev.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const reader = new FileReader()
  reader.onload = () => { importRawText.value = String(reader.result || '') }
  reader.readAsText(file)
}

const runImportText = async () => {
  if (!importRawText.value.trim()) { snackbar.notify('Please upload or paste text/CSV content.', 'warning'); return }
  importing.value = true
  try {
    const { data } = await api.post<ApiResponse<ImportUnitTrxResult>>('/mi/unit-transactions/import-text', {
      transactionType: importType.value,
      transactionChannel: importChannel.value,
      rawText: importRawText.value,
      submitImmediately: importSubmitImmediately.value
    })
    importResult.value = data.data
    snackbar.notify(`Import complete: ${data.data.importedCount} imported, ${data.data.skippedCount} skipped.`)
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Import failed', 'error')
  } finally {
    importing.value = false
  }
}

const postingColor = (s: string) => {
  if (s === 'Posted') return 'success'
  if (s === 'Revised') return 'warning'
  if (s === 'Voided') return 'error'
  return 'default'
}

const targetFundObj = computed(() => funds.value.find(f => f.id === form.value.counterpartFundId) || null)
const switchTargetUnits = computed(() => {
  const tNav = form.value.counterpartNavPerUnit || previewContext.value?.counterpartNavPerUnit || 1000
  return tNav > 0 ? projection.value.net / tNav : 0
})

const typeColor = (t: string) => {
  if (t === 'Subscription' || t === 'SwitchingIn') return 'success'
  if (t === 'Redemption' || t === 'SwitchingOut') return 'error'
  return 'info'
}

const subCount = computed(() => transactions.value.filter(t => t.transactionType === 'Subscription').length)
const redCount = computed(() => transactions.value.filter(t => t.transactionType === 'Redemption').length)
const breachCount = computed(() => transactions.value.filter(t => t.isHighRiskBreached).length)

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <!-- Page Header -->
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Unit Registry Transactions</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Subscription, Redemption (T+N Business Days &amp; Mandatory Recipient Bank), Switching (Linked Pair) &amp; Multi-Recipient Unit Transfer.
        </p>
      </div>
      <div class="d-flex flex-wrap ga-2">
        <v-btn variant="outlined" color="secondary" prepend-icon="mdi-file-export-outline" @click="exportDialog = true">Export S-INVEST / CSV</v-btn>
        <v-btn variant="outlined" color="info" prepend-icon="mdi-upload-outline" @click="importResult = null; importDialog = true">Import Batch</v-btn>
        <v-btn variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="loadAll">Refresh</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreate">New Unit Transaction</v-btn>
      </div>
    </div>

    <!-- KPI Summary Row -->
    <v-row dense class="mb-5">
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Total Transactions</div><div class="text-h5 font-weight-bold mt-1">{{ transactions.length }}</div></div>
            <v-avatar color="primary" variant="tonal" rounded="lg" size="42"><v-icon>mdi-swap-horizontal-bold</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Subscriptions</div><div class="text-h5 font-weight-bold text-success mt-1">{{ subCount }}</div></div>
            <v-avatar color="success" variant="tonal" rounded="lg" size="42"><v-icon>mdi-arrow-down-bold-circle-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Redemptions</div><div class="text-h5 font-weight-bold text-error mt-1">{{ redCount }}</div></div>
            <v-avatar color="error" variant="tonal" rounded="lg" size="42"><v-icon>mdi-arrow-up-bold-circle-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
      <v-col cols="6" md="3">
        <v-card class="materio-card pa-4">
          <div class="d-flex align-center justify-space-between">
            <div><div class="mi-kv-label">Compliance Breaches</div><div class="text-h5 font-weight-bold text-warning mt-1">{{ breachCount }}</div></div>
            <v-avatar color="warning" variant="tonal" rounded="lg" size="42"><v-icon>mdi-alert-circle-outline</v-icon></v-avatar>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Filter Bar -->
    <v-card class="materio-card pa-4 mb-4">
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

    <!-- Main Table -->
    <v-card class="materio-card overflow-hidden">
      <v-table density="comfortable" class="mi-data-table">
        <thead>
          <tr>
            <th>Doc / Date</th>
            <th>Type</th>
            <th>Fund &amp; Client</th>
            <th class="text-right">Gross / Net</th>
            <th class="text-right">NAV / Units</th>
            <th>Risk</th>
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
              <div class="d-flex flex-wrap ga-1">
                <v-chip size="x-small" :color="typeColor(t.transactionType)" variant="tonal" class="font-weight-bold">
                  {{ t.transactionType }}<span v-if="t.transferDirection"> ({{ t.transferDirection }})</span>
                </v-chip>
                <v-chip size="x-small" :color="t.transactionChannel === 'APERD' ? 'warning' : 'secondary'" variant="outlined">{{ t.transactionChannel }}</v-chip>
                <v-chip v-if="t.transactionSubType && t.transactionSubType !== 'Ordinary'" size="x-small" color="deep-purple" variant="tonal">{{ t.transactionSubType }}</v-chip>
              </div>
              <div v-if="t.counterpartFundCode" class="text-caption text-medium-emphasis mt-1">Pair Fund: {{ t.counterpartFundCode }}</div>
              <div v-if="t.counterpartClientName" class="text-caption text-medium-emphasis mt-1">Counterpart: {{ t.counterpartClientName }}</div>
            </td>
            <td>
              <div class="font-weight-bold">{{ t.fundCode }} <span v-if="t.fundCashAccountSummary" class="text-caption font-weight-regular text-medium-emphasis">({{ t.fundCashAccountSummary }})</span></div>
              <div class="text-caption">{{ t.clientName }} ({{ t.clientCode }})</div>
              <div v-if="t.clientIfua" class="text-caption text-medium-emphasis">IFUA: {{ t.clientIfua }}</div>
              <div v-if="t.clientBankSummary" class="text-caption text-info">Bank: {{ t.clientBankSummary }}</div>
            </td>
            <td class="text-right text-caption">
              <div>Gross: <strong>{{ t.currencyCode }} {{ Number(t.grossAmount).toLocaleString() }}</strong></div>
              <div>Fee: {{ Number(t.feeAmount).toLocaleString() }} ({{ t.feePct }}% {{ t.feeCalculationType }})<span v-if="t.taxAmount"> &middot; Tax: {{ Number(t.taxAmount).toLocaleString() }}</span></div>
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
            <td>
              <div class="d-flex flex-column ga-1 align-start">
                <ApprovalStatusChip :status="t.workflow.approvalStatus" :current-step="t.workflow.currentStepOrder" :total-steps="t.workflow.totalSteps" />
                <v-chip size="x-small" :color="postingColor(t.postingStatus)" variant="outlined">{{ t.postingStatus }}</v-chip>
              </div>
            </td>
            <td>
              <div class="d-flex align-center ga-1 flex-wrap">
                <v-tooltip v-if="t.workflow.isEditable" text="Edit Draft Transaction">
                  <template #activator="{ props: tp }"><v-btn v-bind="tp" icon="mdi-pencil-outline" size="x-small" variant="text" @click="openEdit(t)" /></template>
                </v-tooltip>
                <v-btn
                  v-if="t.workflow.approvalStatus === 'Approved' && t.postingStatus !== 'Posted' && t.postingStatus !== 'Voided'"
                  size="x-small" color="success" variant="tonal" prepend-icon="mdi-check-decagram-outline"
                  :loading="actionLoadingId === t.id"
                  @click="postTransaction(t)"
                >Post</v-btn>
                <v-btn
                  v-if="t.workflow.approvalStatus === 'Approved' && t.postingStatus === 'Posted' && !(t.transactionType === 'UnitTransfer' && t.transferDirection === 'IN')"
                  size="x-small" color="warning" variant="tonal" prepend-icon="mdi-history"
                  :loading="actionLoadingId === t.id"
                  @click="openReviseDialog(t)"
                >Revise</v-btn>
                <MiWorkflowActions :workflow="t.workflow" :endpoint-base="`/mi/unit-transactions/${t.id}/workflow`" @done="loadAll" @timeline="openTimeline" />
              </div>
            </td>
          </tr>
          <tr v-if="!transactions.length">
            <td colspan="8" class="text-center py-8 text-medium-emphasis">No unit transactions found.</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Polished Create Unit Transaction Dialog -->
    <v-dialog v-model="createDialog" max-width="1020" scrollable persistent>
      <v-card class="rounded-lg overflow-hidden">
        <!-- Sticky Header -->
        <div class="mi-dialog-header d-flex align-center justify-space-between">
          <div class="d-flex align-center ga-3">
            <v-avatar color="primary" variant="tonal" rounded="lg" size="40"><v-icon>mdi-swap-horizontal-bold</v-icon></v-avatar>
            <div>
              <div class="text-h6 font-weight-bold" style="line-height: 1.2">{{ editingId ? 'Edit Draft Unit Transaction' : 'New Unit Registry Transaction' }}</div>
              <div class="text-caption text-medium-emphasis">Real-time NAV lookup, T+N holiday-aware settlement &amp; compliance threshold pre-checks</div>
            </div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="createDialog = false" />
        </div>

        <v-card-text class="mi-dialog-body" style="max-height: 70vh">
          <!-- Live Context Strip -->
          <div v-if="previewContext" class="mi-section-card" style="background: rgba(var(--v-theme-primary), 0.06); border-color: rgba(var(--v-theme-primary), 0.22)">
            <v-row dense class="text-caption">
              <v-col cols="6" md="3">
                <div class="mi-kv-label">Available Units</div>
                <div class="mi-kv-value">{{ Number(previewContext.clientCurrentUnits).toLocaleString(undefined, { maximumFractionDigits: 4 }) }} u</div>
                <v-chip size="x-small" class="mt-1" variant="flat" :color="previewContext.isInitialSubscription ? 'info' : 'success'">{{ previewContext.isInitialSubscription ? 'Initial Subs' : 'Existing Holder' }}</v-chip>
              </v-col>
              <v-col cols="6" md="3">
                <div class="mi-kv-label">Resolved NAV</div>
                <div class="mi-kv-value">{{ previewContext.navPerUnit.toFixed(4) }}</div>
                <div class="text-medium-emphasis">{{ previewContext.navSource }}</div>
              </v-col>
              <v-col cols="6" md="3">
                <div class="mi-kv-label">Auto Settlement (T+{{ previewContext.defaultRedemptionPaymentDays }})</div>
                <div class="mi-kv-value">{{ previewContext.defaultPaymentDate }}</div>
                <div class="text-medium-emphasis">Skips weekends &amp; holidays</div>
              </v-col>
              <v-col cols="6" md="3">
                <div class="mi-kv-label">Risk Suitability</div>
                <div class="mi-kv-value">{{ previewContext.clientEffectiveRiskCode || 'N/A' }} vs {{ previewContext.fundRequiredRiskCode || 'Any' }}</div>
                <div class="text-medium-emphasis">Min Subs: {{ Number(previewContext.isInitialSubscription ? previewContext.minInitialSubscription : previewContext.minSubsequentSubscription).toLocaleString() }}</div>
              </v-col>
            </v-row>
          </div>

          <v-alert v-if="hardBlockMessages.length" type="error" variant="tonal" density="comfortable" class="mb-4 rounded-lg">
            <div class="font-weight-bold mb-1">Transaction Blocked:</div>
            <div v-for="(m, i) in hardBlockMessages" :key="i">&bull; {{ m }}</div>
          </v-alert>

          <v-alert v-if="softBreachWarnings.length" type="warning" variant="tonal" density="comfortable" class="mb-4 rounded-lg">
            <div class="font-weight-bold mb-1">Compliance / Threshold Pre-Check (Will Save with BREACH Flag):</div>
            <div v-for="(w, i) in softBreachWarnings" :key="i">&bull; {{ w }}</div>
          </v-alert>

          <v-alert v-if="trxFormError" type="error" variant="flat" density="compact" class="mb-4 rounded-lg" closable @click:close="trxFormError = ''">
            {{ trxFormError }}
          </v-alert>

          <v-form ref="trxFormRef">
            <!-- Section 1: Instruction & Parties -->
            <div class="mi-section-card">
              <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-calendar-check-outline</v-icon></span><span>Transaction Instruction &amp; Parties</span></div></div>
              <v-row>
                <v-col cols="12" sm="6" md="3"><v-select v-model="form.transactionType" :items="['Subscription','Redemption','SwitchingOut','UnitTransfer']" label="Transaction Type *" :rules="[reqRule('Transaction Type')]" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" sm="6" md="3"><v-select v-model="form.transactionChannel" :items="['Direct','APERD','RegularInstruction']" label="Channel *" :rules="[reqRule('Channel')]" variant="outlined" density="compact" /></v-col>
                <v-col cols="6" md="2"><v-text-field v-model="form.entryDate" type="date" label="Entry Date *" :rules="[reqRule('Entry Date')]" variant="outlined" density="compact" /></v-col>
                <v-col cols="6" md="2"><v-text-field v-model="form.navDate" type="date" label="NAV Date *" :rules="[reqRule('NAV Date')]" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="2"><v-text-field v-model="form.paymentDate" type="date" label="Payment Date" :rules="[paymentDateRule]" variant="outlined" density="compact" /></v-col>

                <v-col cols="12" md="4"><v-select v-model="form.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (From) *" :rules="[reqRule('Fund')]" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="4"><v-select v-model="form.fundCashAccountId" :items="sourceFundCashAccounts" :item-title="(c: any) => (c && c.accountNumber ? `${c.bankName} - ${c.accountNumber} (${c.purpose})` : '')" item-value="id" label="Fund Cash Account" clearable variant="outlined" density="compact" /></v-col>
                <v-col cols="12" md="4"><v-select v-model="form.fundClientId" :items="clients" :item-title="(c: any) => (c && c.clientCode ? `${c.clientCode} - ${c.displayName}` : '')" item-value="id" label="Fund Client (Source) *" :rules="[reqRule('Fund Client')]" variant="outlined" density="compact" /></v-col>

                <template v-if="form.transactionType === 'SwitchingOut'">
                  <v-col cols="12" md="4"><v-select v-model="form.counterpartFundId" :items="funds.filter(f => f.id !== form.fundId)" item-title="fundCode" item-value="id" label="Target Fund (To) *" :rules="[reqRule('Target Fund')]" variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-select v-model="form.counterpartCashAccountId" :items="targetFundCashAccounts" :item-title="(c: any) => (c && c.accountNumber ? `${c.bankName} - ${c.accountNumber}` : '')" item-value="id" label="Target Fund Cash Account" clearable variant="outlined" density="compact" /></v-col>
                  <v-col cols="12" md="4"><v-text-field v-model.number="form.counterpartNavPerUnit" type="number" step="0.0001" label="Target Fund NAV / Unit" variant="outlined" density="compact" /></v-col>
                </template>
              </v-row>
            </div>

            <!-- Section 2: Pricing, Fee & Settlement (or 1-to-N Transfer Recipients) -->
            <div class="mi-section-card">
              <div class="mi-section-title">
                <div class="mi-section-title-left">
                  <span class="mi-section-icon"><v-icon size="16">{{ form.transactionType === 'UnitTransfer' ? 'mdi-account-switch-outline' : 'mdi-calculator-variant-outline' }}</v-icon></span>
                  <span>{{ form.transactionType === 'UnitTransfer' ? 'Unit Transfer 1-to-N Recipient Allocation' : 'Amount / Units, Fee & Settlement Details' }}</span>
                </div>
                <v-btn v-if="form.transactionType === 'UnitTransfer'" size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="form.transferRecipients.push({ recipientClientId: '', units: 0, remarks: '' })">Add Recipient</v-btn>
              </div>

              <v-row v-if="form.transactionType !== 'UnitTransfer'">
                <v-col cols="12" sm="6" md="3"><v-select v-model="form.inputMode" :items="form.transactionType === 'Subscription' ? ['Amount','Unit'] : ['Amount','Unit','AllUnit']" label="Input Mode *" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" sm="6" md="3"><v-text-field v-model.number="form.inputValue" :disabled="form.inputMode === 'AllUnit'" type="number" :label="form.inputMode === 'Amount' ? 'Gross Amount *' : 'Unit Quantity *'" :rules="form.inputMode === 'AllUnit' ? [] : [(v:any) => Number(v) > 0 || 'Must be > 0']" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" sm="6" md="3"><v-text-field v-model.number="form.overrideNavPerUnit" type="number" step="0.0001" label="NAV / Unit *" :rules="[(v:any) => !v || Number(v) > 0 || 'NAV must be > 0']" variant="outlined" density="compact" /></v-col>
                <v-col cols="12" sm="6" md="3"><v-text-field v-model="form.sinvestReference" label="S-INVEST Ref" variant="outlined" density="compact" /></v-col>

                <v-col cols="6" md="3"><v-select v-model="form.feeType" :items="['Percent','Amount']" label="Fee Type" variant="outlined" density="compact" /></v-col>
                <v-col cols="6" md="3"><v-select v-model="form.feeCalculationType" :items="['Include','Exclude']" label="Fee Calc" variant="outlined" density="compact" /></v-col>
                <v-col cols="6" md="3"><v-text-field v-model.number="form.feeInputValue" type="number" step="0.01" label="Fee Value (% / Amt)" :rules="[feeCapRule]" variant="outlined" density="compact" /></v-col>
                <v-col cols="6" md="3"><v-text-field v-model.number="form.taxAmount" type="number" step="0.01" label="Tax Amount" variant="outlined" density="compact" /></v-col>

                <v-col v-if="form.transactionType === 'Redemption'" cols="12" md="6">
                  <v-select
                    v-model="form.clientBankAccountId"
                    :items="previewContext?.clientBankAccounts ?? []"
                    :item-title="(b: any) => (b && b.accountNumber ? `${b.bankName} ${b.accountNumber} - ${b.accountHolderName}${b.isDefaultRedemption ? ' [DEFAULT]' : ''}` : '')"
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
                  <v-select v-model="form.paymentMethod" :items="['BankTransfer','VirtualAccount','RTGS','BI-FAST','Autodebit','InternalSwitch']" label="Payment Method (Optional)" clearable variant="outlined" density="compact" />
                </v-col>
                <v-col v-if="form.transactionType !== 'Redemption'" cols="12" md="4">
                  <v-select v-model="form.transferType" :items="['RTGS','SKN','BI-FAST','Overbooking','S-INVEST']" label="Transfer Channel" clearable variant="outlined" density="compact" />
                </v-col>
                <v-col cols="12"><v-text-field v-model="form.description" label="Transaction Description / Remarks" variant="outlined" density="compact" hide-details /></v-col>
              </v-row>

              <template v-else>
                <div class="mb-3">
                  <v-chip size="small" :color="totalTransferUnits > (previewContext?.clientCurrentUnits ?? 0) ? 'error' : 'success'" variant="tonal" class="font-weight-semibold">
                    Total Allocated: {{ totalTransferUnits.toFixed(4) }} / {{ (previewContext?.clientCurrentUnits ?? 0).toFixed(4) }} available units
                  </v-chip>
                </div>
                <div v-for="(rec, idx) in form.transferRecipients" :key="idx" class="mi-repeater-item">
                  <div class="d-flex justify-space-between align-center mb-2">
                    <span class="text-caption font-weight-bold text-primary">Recipient #{{ idx + 1 }}</span>
                    <v-btn icon="mdi-delete-outline" size="x-small" color="error" variant="text" :disabled="form.transferRecipients.length <= 1" @click="form.transferRecipients.splice(idx, 1)" />
                  </div>
                  <v-row dense>
                    <v-col cols="12" md="5"><v-select v-model="rec.recipientClientId" :items="eligibleRecipients" :item-title="(c: any) => (c && c.clientCode ? `${c.clientCode} - ${c.displayName}` : '')" item-value="id" label="Recipient Client *" :rules="[reqRule('Recipient')]" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="3"><v-text-field v-model.number="rec.units" type="number" step="0.0001" label="Transfer Units *" :rules="[(v:any) => Number(v) > 0 || '> 0']" density="compact" variant="outlined" hide-details /></v-col>
                    <v-col cols="6" md="4"><v-text-field v-model="rec.remarks" label="Remarks (e.g. Waris 50%)" density="compact" variant="outlined" hide-details /></v-col>
                  </v-row>
                </div>
                <v-text-field v-model="form.description" label="Transfer Remarks" variant="outlined" density="compact" class="mt-3" hide-details />
              </template>
            </div>
          </v-form>

          <!-- Side-by-Side Switching Comparison Strip -->
          <div v-if="form.transactionType === 'SwitchingOut' && targetFundObj" class="mi-section-card" style="background: rgba(var(--v-theme-info), 0.06); border-color: rgba(var(--v-theme-info), 0.22)">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-swap-horizontal</v-icon></span><span>Switching Pair Preview (Fund From &rarr; Fund To)</span></div></div>
            <v-row dense class="text-caption">
              <v-col cols="12" md="6">
                <div class="font-weight-bold text-error mb-1">OUT: {{ previewContext?.fundCode || 'Source Fund' }}</div>
                <div>Switch-Out Units: <strong>{{ projection.units.toFixed(4) }} u</strong> &middot; Gross: {{ projection.gross.toLocaleString(undefined, { maximumFractionDigits: 2 }) }} &middot; Fee: {{ projection.fee.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div>
              </v-col>
              <v-col cols="12" md="6">
                <div class="font-weight-bold text-success mb-1">IN: {{ targetFundObj.fundCode }} ({{ targetFundObj.fundName }})</div>
                <div>Est. Switch-In Units: <strong>{{ switchTargetUnits.toFixed(4) }} u</strong> &middot; Net Amount: {{ projection.net.toLocaleString(undefined, { maximumFractionDigits: 2 }) }} &middot; Target NAV: {{ Number(form.counterpartNavPerUnit || previewContext?.counterpartNavPerUnit || 1000).toFixed(4) }}</div>
              </v-col>
            </v-row>
          </div>

          <!-- Live Financial Projection Summary -->
          <div class="mi-section-card">
            <div class="mi-section-title"><div class="mi-section-title-left"><span class="mi-section-icon"><v-icon size="16">mdi-finance</v-icon></span><span>Live Settlement &amp; Unit Projection</span></div></div>
            <v-row>
              <v-col cols="6" sm="4" md="2"><div class="mi-kv-label">Gross Amount</div><div class="mi-kv-value">{{ projection.gross.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div></v-col>
              <v-col cols="6" sm="4" md="2"><div class="mi-kv-label">Fee / Tax</div><div class="mi-kv-value">{{ projection.fee.toLocaleString(undefined, { maximumFractionDigits: 2 }) }} <span v-if="form.taxAmount" class="text-caption">/ {{ Number(form.taxAmount).toLocaleString() }}</span></div></v-col>
              <v-col cols="6" sm="4" md="2"><div class="mi-kv-label">Net Amount</div><div class="mi-kv-value text-primary">{{ projection.net.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div></v-col>
              <v-col cols="6" sm="4" md="2"><div class="mi-kv-label">Est. Cash Flow</div><div class="mi-kv-value">{{ projection.totalCash.toLocaleString(undefined, { maximumFractionDigits: 2 }) }}</div></v-col>
              <v-col cols="6" sm="4" md="2"><div class="mi-kv-label">Settled Units</div><div class="mi-kv-value text-success">{{ projection.units.toFixed(4) }}</div></v-col>
              <v-col cols="6" sm="4" md="2"><div class="mi-kv-label">Post-Trx Balance</div><div class="mi-kv-value">{{ projection.remainingUnits.toFixed(4) }} u</div></v-col>
            </v-row>
            <v-divider class="my-3" />
            <v-switch v-model="form.submitImmediately" label="Submit immediately into Unit Registry Approval Workflow" color="primary" density="compact" hide-details />
          </div>
        </v-card-text>

        <!-- Sticky Footer -->
        <v-card-actions class="mi-dialog-footer">
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-check-circle-outline" :loading="saving" :disabled="hardBlockMessages.length > 0" @click="submitCreate">{{ editingId ? 'Save Draft Changes' : 'Create Transaction' }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Export S-INVEST / Batch Amount Dialog -->
    <v-dialog v-model="exportDialog" max-width="500">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div class="text-h6 font-weight-bold">Export Unit Transactions</div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="exportDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-select v-model="exportMode" :items="[
            { title: 'S-INVEST PTP Pipe-Delimited (.txt)', value: 'SINVEST' },
            { title: 'Batch Amount / Bank Settlement (.csv)', value: 'BATCH_AMOUNT' }
          ]" label="Export Format" variant="outlined" density="compact" />
          <v-select v-model="exportType" :items="['Subscription','Redemption','SwitchingOut','SwitchingIn','UnitTransfer']" label="Transaction Type (All)" clearable variant="outlined" density="compact" />
          <v-row dense>
            <v-col cols="6"><v-text-field v-model="exportDateFrom" type="date" label="NAV Date From" variant="outlined" density="compact" /></v-col>
            <v-col cols="6"><v-text-field v-model="exportDateTo" type="date" label="NAV Date To" variant="outlined" density="compact" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer /><v-btn variant="text" @click="exportDialog = false">Cancel</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-download-outline" :loading="exporting" @click="runExport">Download</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Bulk Import Text/CSV Dialog -->
    <v-dialog v-model="importDialog" max-width="680" scrollable>
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header d-flex justify-space-between align-center">
          <div>
            <div class="text-h6 font-weight-bold">Bulk Import Unit Transactions (.txt / .csv)</div>
            <div class="text-caption text-medium-emphasis">Format: NavDate | FundCode | ClientCode_or_IFUA | AmountOrUnits | FeePct | SinvestRef [| TargetFundCode]</div>
          </div>
          <v-btn icon="mdi-close" size="small" variant="text" @click="importDialog = false" />
        </div>
        <v-card-text class="mi-dialog-body d-flex flex-column ga-3">
          <v-row dense>
            <v-col cols="6"><v-select v-model="importType" :items="['Subscription','Redemption','SwitchingOut']" label="Transaction Type" variant="outlined" density="compact" /></v-col>
            <v-col cols="6"><v-select v-model="importChannel" :items="['Direct','APERD','RegularInstruction']" label="Channel" variant="outlined" density="compact" /></v-col>
          </v-row>
          <input type="file" accept=".txt,.csv" @change="onImportFileSelected" />
          <v-textarea v-model="importRawText" label="Or Paste Delimited Rows (Duplicate S-INVEST Ref + NAV Date auto-skipped)" rows="6" variant="outlined" placeholder="2026-11-26|MI-EQ01|CL-IND-001|5000000|1.0|SINV-REF-001" />
          <v-switch v-model="importSubmitImmediately" label="Auto-submit imported rows to Approval Workflow" color="primary" density="compact" hide-details />
          <v-alert v-if="importResult" :type="importResult.importedCount > 0 ? 'success' : 'warning'" variant="tonal" density="compact">
            <strong>Imported:</strong> {{ importResult.importedCount }} &middot; <strong>Skipped:</strong> {{ importResult.skippedCount }}
            <ul v-if="importResult.messages.length" class="pl-4 mt-1 text-caption">
              <li v-for="(m, i) in importResult.messages.slice(0, 8)" :key="i">{{ m }}</li>
            </ul>
          </v-alert>
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer /><v-btn variant="text" @click="importDialog = false">Close</v-btn>
          <v-btn color="primary" variant="flat" prepend-icon="mdi-upload" :loading="importing" @click="runImportText">Process Import</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Revise Transaction Dialog -->
    <v-dialog v-model="reviseDialog" max-width="480">
      <v-card class="rounded-lg overflow-hidden">
        <div class="mi-dialog-header"><div class="text-h6 font-weight-bold">Revise Posted Unit Transaction</div></div>
        <v-card-text class="mi-dialog-body">
          <v-alert v-if="reviseTarget?.transactionType === 'UnitTransfer'" type="warning" variant="tonal" density="compact" class="mb-3">
            Revising a Transfer Unit OUT will automatically void all linked Transfer Unit IN rows in the same transfer group.
          </v-alert>
          <v-textarea v-model="reviseRemarks" label="Revision Remarks *" rows="3" variant="outlined" />
        </v-card-text>
        <v-card-actions class="mi-dialog-footer">
          <v-spacer /><v-btn variant="text" @click="reviseDialog = false">Cancel</v-btn>
          <v-btn color="warning" variant="flat" @click="confirmRevise">Confirm Revise</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" />
  </div>
</template>
