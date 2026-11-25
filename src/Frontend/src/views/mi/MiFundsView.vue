<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiFund, MiFundCashAccount, MiFundMultiShareClass, MiAgent, MiAgentFeeRule, MiCurrency, MiBank
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('funds')
const loading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const funds = ref<MiFund[]>([])
const cashAccounts = ref<MiFundCashAccount[]>([])
const multiShares = ref<MiFundMultiShareClass[]>([])
const agents = ref<MiAgent[]>([])
const agentFees = ref<MiAgentFeeRule[]>([])
const currencies = ref<MiCurrency[]>([])
const banks = ref<MiBank[]>([])

const fundDialog = ref(false)
const fundForm = ref({
  fundCode: '', fundName: '', fundType: 'Equity', currencyId: '', custodianBankId: null as string | null,
  safekeepingAccountNo: '', sinvestCode: '', launchDate: new Date().toISOString().slice(0, 10),
  isDormant: false, isMultishareParent: false, isSyariah: false,
  managementFeePct: 1.5, custodyFeePct: 0.2, maxSubscriptionFeePct: 2.0, maxRedemptionFeePct: 1.0, maxSwitchingFeePct: 1.0,
  navDecimalPrecision: 4, description: '', submitImmediately: true
})

const cashDialog = ref(false)
const cashForm = ref({ fundId: '', bankId: '', bankBranchId: null as string | null, currencyId: '', accountNumber: '', accountName: '', purpose: 'Subscription', isPublic: true, isDefaultInvestment: false, submitImmediately: true })

const msDialog = ref(false)
const msForm = ref({ effectiveDate: new Date().toISOString().slice(0, 10), parentFundId: '', childFundId: '', shareClassCode: 'CLASS-B', allocationRatioPct: 50, submitImmediately: true })

const agentDialog = ref(false)
const agentForm = ref({ agentCode: '', name: '', agentType: 'APERD', email: '', phone: '', fax: '', address: '', npwp: '', bankId: null as string | null, bankAccountNo: '', isActive: true, submitImmediately: true })

const feeDialog = ref(false)
const feeForm = ref({ agentId: '', fundId: null as string | null, effectiveFrom: new Date().toISOString().slice(0, 10), sharingFeeType: 'ManagementFee', sharePct: 40, isDirect: false, submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const [f, c, m, a, af, cur, b] = await Promise.all([
      api.get<ApiResponse<MiFund[]>>('/mi/funds', { params: { includeDormant: true } }),
      api.get<ApiResponse<MiFundCashAccount[]>>('/mi/funds/cash-accounts'),
      api.get<ApiResponse<MiFundMultiShareClass[]>>('/mi/funds/multi-share-classes'),
      api.get<ApiResponse<MiAgent[]>>('/mi/funds/agents'),
      api.get<ApiResponse<MiAgentFeeRule[]>>('/mi/funds/agent-fee-rules'),
      api.get<ApiResponse<MiCurrency[]>>('/mi/reference/currencies'),
      api.get<ApiResponse<MiBank[]>>('/mi/reference/banks'),
    ])
    funds.value = f.data.data
    cashAccounts.value = c.data.data
    multiShares.value = m.data.data
    agents.value = a.data.data
    agentFees.value = af.data.data
    currencies.value = cur.data.data
    banks.value = b.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load funds & agents', 'error')
  } finally {
    loading.value = false
  }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

const saveFund = async () => {
  try { await api.post('/mi/funds', fundForm.value); fundDialog.value = false; snackbar.notify('Fund saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveCash = async () => {
  try { await api.post('/mi/funds/cash-accounts', cashForm.value); cashDialog.value = false; snackbar.notify('Fund cash account saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveMultiShare = async () => {
  try { await api.post('/mi/funds/multi-share-classes', msForm.value); msDialog.value = false; snackbar.notify('Multi-share mapping saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveAgent = async () => {
  try { await api.post('/mi/funds/agents', agentForm.value); agentDialog.value = false; snackbar.notify('Agent saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}
const saveAgentFee = async () => {
  try { await api.post('/mi/funds/agent-fee-rules', feeForm.value); feeDialog.value = false; snackbar.notify('Agent fee rule saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Funds, Cash Accounts &amp; Selling Agents</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Mutual Fund setup (Multishare &amp; Non-Multishare), Fund Cash Ref, Share Class Mappings, and APERD / Direct Agents.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="funds" prepend-icon="mdi-briefcase-variant-outline">Mutual Funds ({{ funds.length }})</v-tab>
        <v-tab value="cash" prepend-icon="mdi-bank-transfer">Fund Cash Ref ({{ cashAccounts.length }})</v-tab>
        <v-tab value="multishare" prepend-icon="mdi-sitemap-outline">Multi-Share Class ({{ multiShares.length }})</v-tab>
        <v-tab value="agents" prepend-icon="mdi-account-tie-voice-outline">Agents &amp; Fee Rules ({{ agents.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="funds">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="fundDialog = true">New Mutual Fund</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Fund Code</th><th>Fund Name</th><th>Type</th><th>Custodian / S-INVEST</th><th>Fees (Mgmt / Cust)</th><th>Flags</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="f in funds" :key="f.id">
                <td class="font-weight-bold text-primary">{{ f.fundCode }}</td>
                <td>
                  <div class="font-weight-medium">{{ f.fundName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ f.currencyCode }} &middot; Launch {{ f.launchDate }}</div>
                </td>
                <td><v-chip size="x-small" color="info" variant="tonal">{{ f.fundType }}</v-chip></td>
                <td class="text-caption">
                  <div>{{ f.custodianBankName || '-' }}</div>
                  <div class="text-medium-emphasis">{{ f.sinvestCode || '-' }}</div>
                </td>
                <td class="text-caption">{{ f.managementFeePct }}% / {{ f.custodyFeePct }}%</td>
                <td>
                  <v-chip v-if="f.isMultishareParent" size="x-small" color="primary" variant="tonal" class="me-1">Multishare</v-chip>
                  <v-chip v-if="f.isSyariah" size="x-small" color="success" variant="tonal" class="me-1">Syariah</v-chip>
                  <v-chip v-if="f.isDormant" size="x-small" color="error" variant="tonal">Dormant</v-chip>
                </td>
                <td><ApprovalStatusChip :status="f.workflow.approvalStatus" :current-step="f.workflow.currentStepOrder" :total-steps="f.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="f.workflow" :endpoint-base="`/mi/funds/${f.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="cash">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="cashDialog = true">Add Fund Cash Account</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Fund</th><th>Bank</th><th>Account Number</th><th>Account Name</th><th>Purpose</th><th>Flags</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="c in cashAccounts" :key="c.id">
                <td class="font-weight-bold">{{ c.fundCode }}</td>
                <td>{{ c.bankName }}</td>
                <td class="font-weight-medium">{{ c.accountNumber }}</td>
                <td>{{ c.accountName }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ c.purpose }}</v-chip></td>
                <td>
                  <v-chip v-if="c.isPublic" size="x-small" color="info" variant="tonal" class="me-1">Public</v-chip>
                  <v-chip v-if="c.isDefaultInvestment" size="x-small" color="success" variant="tonal">Default Inv</v-chip>
                </td>
                <td><ApprovalStatusChip :status="c.workflow.approvalStatus" :current-step="c.workflow.currentStepOrder" :total-steps="c.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="c.workflow" :endpoint-base="`/mi/funds/cash-accounts/${c.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="multishare">
          <div class="d-flex justify-end mb-3">
            <v-btn color="primary" prepend-icon="mdi-plus" @click="msDialog = true">Add Share Class Mapping</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Effective Date</th><th>Parent Fund</th><th>Child Share Class Fund</th><th>Class Code</th><th>Ratio %</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="m in multiShares" :key="m.id">
                <td>{{ m.effectiveDate }}</td>
                <td class="font-weight-bold text-primary">{{ m.parentFundCode }}</td>
                <td class="font-weight-bold">{{ m.childFundCode }}</td>
                <td><v-chip size="x-small" color="primary" variant="tonal">{{ m.shareClassCode }}</v-chip></td>
                <td>{{ m.allocationRatioPct ?? '-' }}%</td>
                <td><ApprovalStatusChip :status="m.workflow.approvalStatus" :current-step="m.workflow.currentStepOrder" :total-steps="m.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="m.workflow" :endpoint-base="`/mi/funds/multi-share-classes/${m.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="agents">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Selling Agents &amp; Direct Sales ({{ agents.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="agentDialog = true">Add Agent</v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded">
            <thead><tr><th>Code</th><th>Name</th><th>Type</th><th>Contact</th><th>Bank Account</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              <tr v-for="a in agents" :key="a.id">
                <td class="font-weight-bold">{{ a.agentCode }}</td>
                <td>{{ a.name }}</td>
                <td><v-chip size="x-small" :color="a.agentType === 'APERD' ? 'warning' : 'success'" variant="tonal">{{ a.agentType }}</v-chip></td>
                <td class="text-caption">{{ a.email || '-' }} / {{ a.phone || '-' }}</td>
                <td class="text-caption">{{ a.bankName || '-' }} {{ a.bankAccountNo || '' }}</td>
                <td><ApprovalStatusChip :status="a.workflow.approvalStatus" :current-step="a.workflow.currentStepOrder" :total-steps="a.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="a.workflow" :endpoint-base="`/mi/funds/agents/${a.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Agent Sharing Fee Rules ({{ agentFees.length }})</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="feeDialog = true">Add Agent Fee Rule</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Effective</th><th>Agent</th><th>Fund</th><th>Fee Type</th><th>Share %</th><th>Channel</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="af in agentFees" :key="af.id">
                <td>{{ af.effectiveFrom }}</td>
                <td>{{ af.agentCode }} - {{ af.agentName }}</td>
                <td>{{ af.fundCode || 'ALL' }}</td>
                <td>{{ af.sharingFeeType }}</td>
                <td class="font-weight-bold">{{ af.sharePct }}%</td>
                <td>{{ af.isDirect ? 'Direct' : 'Indirect' }}</td>
                <td><ApprovalStatusChip :status="af.workflow.approvalStatus" :current-step="af.workflow.currentStepOrder" :total-steps="af.workflow.totalSteps" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Dialogs -->
    <v-dialog v-model="fundDialog" max-width="680">
      <v-card title="New Mutual Fund">
        <v-card-text>
          <v-row dense>
            <v-col cols="4"><v-text-field v-model="fundForm.fundCode" label="Fund Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="8"><v-text-field v-model="fundForm.fundName" label="Fund Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="fundForm.fundType" :items="['Equity','FixedIncome','MoneyMarket','Balanced','Protected','Syariah','ETF','KPD']" label="Fund Type *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-select v-model="fundForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model="fundForm.launchDate" type="date" label="Launch Date *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-select v-model="fundForm.custodianBankId" :items="banks" item-title="name" item-value="id" label="Custodian Bank" clearable variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="fundForm.sinvestCode" label="S-INVEST Fund Code" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="fundForm.safekeepingAccountNo" label="Safe Keeping Account No" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="fundForm.managementFeePct" type="number" step="0.01" label="Mgmt Fee %" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="3"><v-text-field v-model.number="fundForm.custodyFeePct" type="number" step="0.01" label="Custody Fee %" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <div class="d-flex flex-wrap ga-4 mt-2">
            <v-switch v-model="fundForm.isMultishareParent" label="Multishare Parent" color="primary" hide-details />
            <v-switch v-model="fundForm.isSyariah" label="Syariah Fund" color="success" hide-details />
            <v-switch v-model="fundForm.isDormant" label="Dormant" color="error" hide-details />
            <v-switch v-model="fundForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
          </div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="fundDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveFund">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="cashDialog" max-width="520">
      <v-card title="New Fund Cash Reference">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="cashForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" />
          <v-select v-model="cashForm.bankId" :items="banks" item-title="name" item-value="id" label="Bank *" variant="outlined" density="comfortable" />
          <v-select v-model="cashForm.currencyId" :items="currencies" item-title="code" item-value="id" label="Currency *" variant="outlined" density="comfortable" />
          <v-text-field v-model="cashForm.accountNumber" label="Account Number *" variant="outlined" density="comfortable" />
          <v-text-field v-model="cashForm.accountName" label="Account Name *" variant="outlined" density="comfortable" />
          <v-select v-model="cashForm.purpose" :items="['Subscription','Redemption','Investment','Operational']" label="Purpose *" variant="outlined" density="comfortable" />
          <div class="d-flex ga-4">
            <v-switch v-model="cashForm.isPublic" label="Is Public" color="primary" hide-details />
            <v-switch v-model="cashForm.isDefaultInvestment" label="Default Investment" color="primary" hide-details />
          </div>
          <v-switch v-model="cashForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="cashDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveCash">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="msDialog" max-width="480">
      <v-card title="New Multi-Share Class Mapping">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="msForm.effectiveDate" type="date" label="Effective Date *" variant="outlined" density="comfortable" />
          <v-select v-model="msForm.parentFundId" :items="funds" item-title="fundCode" item-value="id" label="Parent Fund *" variant="outlined" density="comfortable" />
          <v-select v-model="msForm.childFundId" :items="funds" item-title="fundCode" item-value="id" label="Child Fund *" variant="outlined" density="comfortable" />
          <v-text-field v-model="msForm.shareClassCode" label="Share Class Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="msForm.allocationRatioPct" type="number" label="Allocation Ratio %" variant="outlined" density="comfortable" />
          <v-switch v-model="msForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="msDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveMultiShare">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="agentDialog" max-width="520">
      <v-card title="New Agent / APERD">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="agentForm.agentCode" label="Agent Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.name" label="Agent Name *" variant="outlined" density="comfortable" />
          <v-select v-model="agentForm.agentType" :items="['DirectSales','APERD','InstitutionalDesk']" label="Agent Type *" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.email" label="Email" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.phone" label="Phone" variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.npwp" label="NPWP" variant="outlined" density="comfortable" />
          <v-select v-model="agentForm.bankId" :items="banks" item-title="name" item-value="id" label="Bank" clearable variant="outlined" density="comfortable" />
          <v-text-field v-model="agentForm.bankAccountNo" label="Bank Account No" variant="outlined" density="comfortable" />
          <v-switch v-model="agentForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="agentDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveAgent">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="feeDialog" max-width="480">
      <v-card title="New Agent Sharing Fee Rule">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="feeForm.agentId" :items="agents" item-title="name" item-value="id" label="Agent *" variant="outlined" density="comfortable" />
          <v-select v-model="feeForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund (Blank = ALL)" clearable variant="outlined" density="comfortable" />
          <v-text-field v-model="feeForm.effectiveFrom" type="date" label="Effective From *" variant="outlined" density="comfortable" />
          <v-select v-model="feeForm.sharingFeeType" :items="['Subscription','Redemption','ManagementFee']" label="Fee Type *" variant="outlined" density="comfortable" />
          <v-text-field v-model.number="feeForm.sharePct" type="number" step="0.01" label="Share %" variant="outlined" density="comfortable" />
          <v-switch v-model="feeForm.isDirect" label="Direct Fee" color="primary" hide-details />
          <v-switch v-model="feeForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="feeDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveAgentFee">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
