<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  PayrollRunItem,
  ReimbursementClaimDetail,
  ReimbursementClaimItem,
  ReimbursementQuotaItem,
  ReimbursementTypeItem,
  StoredFileItem,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const canSubmit = computed(() => authStore.hasPermission('Hris.Reimbursement.Submit'))
const canDisburse = computed(() => authStore.hasPermission('Hris.Reimbursement.Disburse'))
const canAct = computed(() => authStore.hasPermission('Workflow.Approvals.Act'))

const activeTab = ref<'claims' | 'types'>('claims')
const loading = ref(false)
const acting = ref(false)

const quotas = ref<ReimbursementQuotaItem[]>([])
const types = ref<ReimbursementTypeItem[]>([])
const claims = ref<ReimbursementClaimItem[]>([])
const payrollRuns = ref<PayrollRunItem[]>([])

// New Claim Dialog
const claimDialog = ref(false)
const todayIso = new Date().toISOString().slice(0, 10)
const claimForm = ref({
  reimbursementTypeId: '',
  claimDate: todayIso,
  notes: '',
  items: [
    {
      transactionDate: todayIso,
      merchantName: '',
      receiptNumber: '',
      description: '',
      claimedAmount: 0,
      receiptFileId: null as string | null,
      receiptFileName: '' as string,
      uploading: false,
    },
  ],
})

// Slide-Over Claim Detail & Partial Approval Drawer
const drawerOpen = ref(false)
const activeDetail = ref<ReimbursementClaimDetail | null>(null)
const approvalAmounts = ref<Record<string, number>>({})
const reviewComments = ref('')
const selectedPayrollRunId = ref('')
const paidReference = ref('')

const fmtMoney = (v: number) => `Rp ${Math.round(v || 0).toLocaleString('id-ID')}`
const statusDot = (s: string) => ({ Pending: '#B45309', Approved: '#15803D', Rejected: '#DC2626', Void: '#64748B' }[s] ?? '#71717A')

const fetchAll = async () => {
  loading.value = true
  try {
    const [qRes, tRes, cRes, pRes] = await Promise.all([
      api.get<ApiResponse<ReimbursementQuotaItem[]>>('/hris/reimbursements/quotas').catch(() => null),
      api.get<ApiResponse<ReimbursementTypeItem[]>>('/hris/reimbursements/types'),
      api.get<ApiResponse<ReimbursementClaimItem[]>>('/hris/reimbursements/claims'),
      api.get<ApiResponse<PayrollRunItem[]>>('/hris/payroll/runs').catch(() => null),
    ])
    if (qRes) quotas.value = qRes.data.data
    types.value = tRes.data.data
    claims.value = cRes.data.data
    if (pRes) {
      payrollRuns.value = pRes.data.data.filter((r) => !['Locked', 'Void'].includes(r.runStatus))
      if (!selectedPayrollRunId.value && payrollRuns.value.length > 0) {
        selectedPayrollRunId.value = payrollRuns.value[0].id
      }
    }
    if (!claimForm.value.reimbursementTypeId && types.value.length > 0) {
      claimForm.value.reimbursementTypeId = types.value[0].id
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load reimbursements'), 'error')
  } finally {
    loading.value = false
  }
}

const addItemRow = () => {
  claimForm.value.items.push({
    transactionDate: todayIso,
    merchantName: '',
    receiptNumber: '',
    description: '',
    claimedAmount: 0,
    receiptFileId: null,
    receiptFileName: '',
    uploading: false,
  })
}

const removeItemRow = (idx: number) => {
  if (claimForm.value.items.length > 1) claimForm.value.items.splice(idx, 1)
}

const handleFileSelect = async (idx: number, event: Event) => {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const item = claimForm.value.items[idx]
  item.uploading = true
  try {
    const fd = new FormData()
    fd.append('file', file)
    fd.append('entityType', 'ReimbursementReceipt')
    const { data } = await api.post<ApiResponse<StoredFileItem>>('/hris/files/upload', fd, {
      headers: { 'Content-Type': 'multipart/form-data' },
    })
    item.receiptFileId = data.data.id
    item.receiptFileName = data.data.originalFileName
    snackbar.notify(`Uploaded ${data.data.originalFileName}`)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'File upload failed'), 'error')
  } finally {
    item.uploading = false
  }
}

const submitClaim = async () => {
  acting.value = true
  try {
    await api.post('/hris/reimbursements/claims', {
      employeeId: null,
      reimbursementTypeId: claimForm.value.reimbursementTypeId,
      claimDate: claimForm.value.claimDate,
      notes: claimForm.value.notes.trim() || null,
      submitImmediately: true,
      items: claimForm.value.items.map((i) => ({
        transactionDate: i.transactionDate,
        merchantName: i.merchantName,
        receiptNumber: i.receiptNumber || null,
        description: i.description,
        claimedAmount: Number(i.claimedAmount) || 0,
        receiptFileId: i.receiptFileId,
      })),
    })
    snackbar.notify('Reimbursement claim submitted.')
    claimDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to submit claim'), 'error')
  } finally {
    acting.value = false
  }
}

const openDetail = async (id: string) => {
  drawerOpen.value = true
  try {
    const { data } = await api.get<ApiResponse<ReimbursementClaimDetail>>(`/hris/reimbursements/claims/${id}`)
    activeDetail.value = data.data
    approvalAmounts.value = {}
    for (const it of data.data.items) approvalAmounts.value[it.id] = it.approvedAmount
    reviewComments.value = ''
    paidReference.value = ''
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load claim detail'), 'error')
  }
}

const downloadReceipt = async (fileId: string) => {
  try {
    const resp = await api.get(`/hris/files/${fileId}`, { responseType: 'blob' })
    const url = URL.createObjectURL(resp.data)
    window.open(url, '_blank')
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to open receipt'), 'error')
  }
}

const actOnClaim = async (decision: 'Approve' | 'Reject') => {
  if (!activeDetail.value) return
  acting.value = true
  try {
    const itemApprovals = decision === 'Approve'
      ? activeDetail.value.items.map((i) => ({
          itemId: i.id,
          approvedAmount: Number(approvalAmounts.value[i.id] ?? i.claimedAmount),
          remarks: null,
        }))
      : null
    await api.post(`/hris/reimbursements/claims/${activeDetail.value.claim.id}/act`, {
      decision,
      comments: reviewComments.value.trim() || null,
      itemApprovals,
    })
    snackbar.notify(`Claim ${decision.toLowerCase()}d.`)
    await openDetail(activeDetail.value.claim.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Action failed'), 'error')
  } finally {
    acting.value = false
  }
}

const queueToPayroll = async () => {
  if (!activeDetail.value || !selectedPayrollRunId.value) return
  acting.value = true
  try {
    await api.post(`/hris/reimbursements/claims/${activeDetail.value.claim.id}/queue-payroll`, {
      payrollRunId: selectedPayrollRunId.value,
    })
    snackbar.notify('Claim queued to payroll run.')
    await openDetail(activeDetail.value.claim.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to queue claim'), 'error')
  } finally {
    acting.value = false
  }
}

const markPaid = async () => {
  if (!activeDetail.value || !paidReference.value.trim()) {
    snackbar.notify('Enter transfer reference number.', 'warning')
    return
  }
  acting.value = true
  try {
    await api.post('/hris/reimbursements/claims/mark-paid', {
      claimIds: [activeDetail.value.claim.id],
      paidReference: paidReference.value.trim(),
    })
    snackbar.notify('Claim marked as Paid.')
    await openDetail(activeDetail.value.claim.id)
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to mark paid'), 'error')
  } finally {
    acting.value = false
  }
}

const exportBankCsv = async () => {
  try {
    const resp = await api.get('/hris/reimbursements/claims/export-bank-csv', { responseType: 'blob' })
    const url = URL.createObjectURL(resp.data)
    const a = document.createElement('a')
    a.href = url
    a.download = `Reimbursement_BankTransfer.csv`
    a.click()
    URL.revokeObjectURL(url)
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Export failed'), 'error')
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Reimbursements"
      subtitle="Multi-item expense claims with grade quota enforcement, duplicate receipt detection, partial approval, and payroll settlement."
    >
      <template #actions>
        <v-btn v-if="canDisburse" variant="outlined" color="secondary" size="small" prepend-icon="mdi-download" @click="exportBankCsv">
          Export Bank CSV
        </v-btn>
        <v-btn v-if="canSubmit" color="primary" size="small" prepend-icon="mdi-plus" @click="claimDialog = true">
          New Claim
        </v-btn>
      </template>
    </PageHeader>

    <!-- Quota Summary Strip -->
    <v-card v-if="quotas.length > 0" class="eb-surface mb-4">
      <div class="d-flex flex-wrap">
        <div
          v-for="(q, idx) in quotas"
          :key="q.reimbursementTypeId"
          class="flex-grow-1 pa-4"
          :class="{ 'border-e': idx < quotas.length - 1 }"
          style="min-width: 180px"
        >
          <div class="text-caption text-medium-emphasis">{{ q.typeName }} ({{ q.limitPeriod }})</div>
          <div class="text-h6 font-weight-semibold eb-mono eb-tabular mt-1">
            {{ q.limitPeriod === 'Unlimited' ? 'Unlimited' : fmtMoney(q.remainingAmount) }}
          </div>
          <div class="text-caption text-medium-emphasis eb-tabular">
            Limit {{ fmtMoney(q.quotaLimit) }} · Used {{ fmtMoney(q.usedAmount) }}
          </div>
        </div>
      </div>
    </v-card>

    <v-card class="eb-surface">
      <div class="pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="claims">Claims ({{ claims.length }})</v-tab>
          <v-tab value="types">Claim Types ({{ types.length }})</v-tab>
        </v-tabs>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <template v-if="activeTab === 'claims'">
        <v-table v-if="claims.length > 0">
          <thead>
            <tr>
              <th>Document</th>
              <th>Employee</th>
              <th>Category</th>
              <th class="text-end">Claimed</th>
              <th class="text-end">Approved</th>
              <th>Approval</th>
              <th>Payment</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="c in claims" :key="c.id" style="cursor: pointer" @click="openDetail(c.id)">
              <td class="eb-mono text-caption">{{ c.documentNumber }}</td>
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ c.employeeName }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ c.employeeNumber }} · {{ c.claimDate }}</div>
              </td>
              <td class="text-caption">{{ c.typeName }}</td>
              <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(c.totalClaimedAmount) }}</td>
              <td class="text-end eb-mono eb-tabular text-caption font-weight-semibold">{{ fmtMoney(c.totalApprovedAmount) }}</td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">
                  <span class="eb-status-dot" :style="{ backgroundColor: statusDot(c.approvalStatus) }" />
                  <span>{{ c.approvalStatus }}</span>
                </span>
              </td>
              <td><span class="eb-status-badge eb-status-badge--sm">{{ c.paymentStatus }}</span></td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState v-else-if="!loading" icon="mdi-receipt-text-outline" title="No reimbursement claims" description="Submit medical, travel, or operational expense claims with receipt uploads." action-label="New Claim" @action="claimDialog = true" />
      </template>

      <v-table v-else>
        <thead><tr><th>Category</th><th>Period</th><th class="text-end">Default Limit</th><th>Max Backdate</th><th>Disbursement</th><th>Taxable</th></tr></thead>
        <tbody>
          <tr v-for="t in types" :key="t.id">
            <td class="py-3"><div class="text-body-2 font-weight-medium">{{ t.name }}</div><div class="eb-mono text-caption text-medium-emphasis">{{ t.code }}</div></td>
            <td class="text-caption">{{ t.limitPeriod }}</td>
            <td class="text-end eb-mono eb-tabular text-caption">{{ fmtMoney(t.defaultLimitAmount) }}</td>
            <td class="text-caption">{{ t.maxBackdateDays }} days</td>
            <td><span class="eb-status-badge eb-status-badge--sm">{{ t.disbursementMode }}</span></td>
            <td class="text-caption">{{ t.isTaxablePph21 ? 'Taxable' : 'Non-Taxable' }}</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Slide-Over Review Drawer -->
    <v-navigation-drawer v-model="drawerOpen" location="right" temporary width="560">
      <div v-if="activeDetail" class="pa-5">
        <div class="d-flex justify-space-between align-start mb-4 pb-3 border-b">
          <div>
            <div class="eb-mono text-subtitle-1 font-weight-semibold">{{ activeDetail.claim.documentNumber }}</div>
            <div class="text-caption text-medium-emphasis">
              {{ activeDetail.claim.employeeName }} · {{ activeDetail.claim.typeName }} · {{ activeDetail.claim.paymentStatus }}
            </div>
          </div>
          <v-btn icon variant="text" size="x-small" @click="drawerOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>

        <div class="d-flex flex-column ga-2 mb-4">
          <div v-for="it in activeDetail.items" :key="it.id" class="eb-surface pa-3 rounded">
            <div class="d-flex justify-space-between align-center">
              <span class="text-body-2 font-weight-medium">{{ it.merchantName }}</span>
              <span class="eb-mono text-caption">{{ it.transactionDate }}</span>
            </div>
            <div class="text-caption text-medium-emphasis">{{ it.description }} <span v-if="it.receiptNumber">· #{{ it.receiptNumber }}</span></div>
            <div class="d-flex justify-space-between align-center mt-2">
              <span class="eb-mono text-caption">Claimed: {{ fmtMoney(it.claimedAmount) }}</span>
              <v-btn v-if="it.receiptFileId" size="x-small" variant="text" color="primary" prepend-icon="mdi-paperclip" @click="downloadReceipt(it.receiptFileId)">View Receipt</v-btn>
            </div>
            <v-text-field
              v-if="canAct && activeDetail.claim.canCurrentUserApprove && activeDetail.claim.approvalStatus === 'Pending'"
              v-model.number="approvalAmounts[it.id]"
              type="number"
              label="Approved Amount (Partial Allowed)"
              density="compact"
              hide-details
              class="mt-2"
            />
          </div>
        </div>

        <template v-if="canAct && activeDetail.claim.canCurrentUserApprove && activeDetail.claim.approvalStatus === 'Pending'">
          <v-textarea v-model="reviewComments" label="Review Comments" rows="2" class="mb-3" />
          <div class="d-flex ga-2 mb-4">
            <v-btn color="primary" size="small" :loading="acting" @click="actOnClaim('Approve')">Approve Claim</v-btn>
            <v-btn variant="outlined" color="error" size="small" :loading="acting" @click="actOnClaim('Reject')">Reject</v-btn>
          </div>
        </template>

        <template v-if="canDisburse && activeDetail.claim.approvalStatus === 'Approved' && activeDetail.claim.paymentStatus === 'Unpaid'">
          <div class="eb-surface pa-4 rounded">
            <div class="text-caption font-weight-semibold mb-2">Disbursement / Settlement</div>
            <div v-if="activeDetail.claim.disbursementMode === 'ViaPayroll'" class="d-flex ga-2 align-center">
              <v-select v-model="selectedPayrollRunId" :items="payrollRuns" item-title="documentNumber" item-value="id" label="Target Payroll Run" density="compact" hide-details />
              <v-btn color="primary" size="small" :loading="acting" @click="queueToPayroll">Queue to Payroll</v-btn>
            </div>
            <div v-else class="d-flex ga-2 align-center">
              <v-text-field v-model="paidReference" label="Bank Transfer Ref" density="compact" hide-details />
              <v-btn color="primary" size="small" :loading="acting" @click="markPaid">Mark Paid</v-btn>
            </div>
          </div>
        </template>
      </div>
    </v-navigation-drawer>

    <!-- New Claim Dialog -->
    <v-dialog v-model="claimDialog" max-width="640" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex justify-space-between align-center mb-4">
          <div class="text-subtitle-1 font-weight-semibold">New Reimbursement Claim</div>
          <v-btn icon variant="text" size="x-small" @click="claimDialog = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>
        <v-form @submit.prevent="submitClaim">
          <v-row dense class="mb-3">
            <v-col cols="7"><v-select v-model="claimForm.reimbursementTypeId" :items="types" item-title="name" item-value="id" label="Category" required /></v-col>
            <v-col cols="5"><v-text-field v-model="claimForm.claimDate" type="date" label="Claim Date" required /></v-col>
          </v-row>
          <div v-for="(it, idx) in claimForm.items" :key="idx" class="eb-surface pa-3 rounded mb-2">
            <div class="d-flex justify-space-between align-center mb-2">
              <span class="text-caption font-weight-semibold">Receipt #{{ idx + 1 }}</span>
              <v-btn v-if="claimForm.items.length > 1" icon size="x-small" variant="text" color="error" @click="removeItemRow(idx)"><v-icon size="15">mdi-close</v-icon></v-btn>
            </div>
            <v-row dense>
              <v-col cols="4"><v-text-field v-model="it.transactionDate" type="date" label="Date" density="compact" required /></v-col>
              <v-col cols="4"><v-text-field v-model="it.merchantName" label="Merchant" density="compact" required /></v-col>
              <v-col cols="4"><v-text-field v-model="it.receiptNumber" label="Receipt No." density="compact" /></v-col>
              <v-col cols="8"><v-text-field v-model="it.description" label="Description" density="compact" required /></v-col>
              <v-col cols="4"><v-text-field v-model.number="it.claimedAmount" type="number" label="Amount (IDR)" density="compact" required /></v-col>
              <v-col cols="12">
                <div class="d-flex align-center ga-2">
                  <input type="file" accept=".pdf,.jpg,.jpeg,.png,.webp" @change="handleFileSelect(idx, $event)" />
                  <span v-if="it.uploading" class="text-caption">Uploading...</span>
                  <span v-else-if="it.receiptFileName" class="text-caption eb-mono" style="color: #15803D">{{ it.receiptFileName }}</span>
                </div>
              </v-col>
            </v-row>
          </div>
          <v-btn size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-plus" class="mb-3" @click="addItemRow">Add Another Receipt</v-btn>
          <v-textarea v-model="claimForm.notes" label="Notes (optional)" rows="2" class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="claimDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="acting">Submit Claim</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
