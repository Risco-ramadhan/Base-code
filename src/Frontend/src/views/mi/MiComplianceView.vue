<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import MiWorkflowActions from '@/components/mi/MiWorkflowActions.vue'
import type { ApiResponse } from '@/types/api'
import type {
  MiBlacklistEntry, MiWatchlistScreenResult, MiRiskAppetiteTier,
  MiRiskQuestionnaire, MiFundRiskProfileRule, MiFund
} from '@/types/productMi'

const snackbar = useSnackbarStore()
const activeTab = ref('blacklist')
const loading = ref(false)
const timelineOpen = ref(false)
const timelineInstanceId = ref<string | null>(null)

const blacklist = ref<MiBlacklistEntry[]>([])
const riskTiers = ref<MiRiskAppetiteTier[]>([])
const questionnaires = ref<MiRiskQuestionnaire[]>([])
const fundRiskRules = ref<MiFundRiskProfileRule[]>([])
const funds = ref<MiFund[]>([])

// Instant Watchlist Screening Tester
const screenForm = ref({ name: '', identityNumber: '', accountNumber: '' })
const screenResult = ref<MiWatchlistScreenResult | null>(null)

// Dialogs
const blDialog = ref(false)
const blForm = ref({
  watchlistSource: 'Judol', externalCode: '', fullName: '', aliasName: '',
  ktpNumber: '', passportNumber: '', occupation: '', accountNumber: '', bankName: '', description: '', submitImmediately: true
})

const tierDialog = ref(false)
const tierForm = ref({ code: '', name: '', minScore: 0, maxScore: 10, riskLevelOrder: 1, description: '', submitImmediately: true })

const ruleDialog = ref(false)
const ruleForm = ref({ fundId: '', riskAppetiteTierId: '', notes: '', submitImmediately: true })

const loadAll = async () => {
  loading.value = true
  try {
    const [bl, rt, rq, fr, f] = await Promise.all([
      api.get<ApiResponse<MiBlacklistEntry[]>>('/mi/compliance/blacklist'),
      api.get<ApiResponse<MiRiskAppetiteTier[]>>('/mi/compliance/risk-tiers'),
      api.get<ApiResponse<MiRiskQuestionnaire[]>>('/mi/compliance/questionnaires'),
      api.get<ApiResponse<MiFundRiskProfileRule[]>>('/mi/compliance/fund-risk-rules'),
      api.get<ApiResponse<MiFund[]>>('/mi/funds'),
    ])
    blacklist.value = bl.data.data
    riskTiers.value = rt.data.data
    questionnaires.value = rq.data.data
    fundRiskRules.value = fr.data.data
    funds.value = f.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load compliance data', 'error')
  } finally {
    loading.value = false
  }
}

const runScreen = async () => {
  try {
    const { data } = await api.post<ApiResponse<MiWatchlistScreenResult>>('/mi/compliance/blacklist/screen', screenForm.value)
    screenResult.value = data.data
  } catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Screening failed', 'error') }
}

const saveBlacklist = async () => {
  try { await api.post('/mi/compliance/blacklist', blForm.value); blDialog.value = false; snackbar.notify('Blacklist entry saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveTier = async () => {
  try { await api.post('/mi/compliance/risk-tiers', tierForm.value); tierDialog.value = false; snackbar.notify('Risk appetite tier saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const saveFundRule = async () => {
  try { await api.post('/mi/compliance/fund-risk-rules', ruleForm.value); ruleDialog.value = false; snackbar.notify('Fund risk rule saved.'); await loadAll() }
  catch (err: any) { snackbar.notify(err?.response?.data?.message || 'Save failed', 'error') }
}

const openTimeline = (id: string) => { timelineInstanceId.value = id; timelineOpen.value = true }

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <h1 class="text-h5 font-weight-bold">Compliance, Watchlist &amp; Risk Matrix</h1>
        <p class="text-body-2 text-medium-emphasis mb-0">
          AML/CFT Blacklist Name (OFAC SDN/ALT, DTTOT, Judol), Instant Screening Engine, Risk Appetite Tiers, and Fund Risk Mapping.
        </p>
      </div>
      <v-btn prepend-icon="mdi-refresh" variant="tonal" :loading="loading" @click="loadAll">Refresh</v-btn>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="blacklist" prepend-icon="mdi-shield-alert-outline">Blacklist Name &amp; Screening ({{ blacklist.length }})</v-tab>
        <v-tab value="tiers" prepend-icon="mdi-speedometer">Risk Appetite Tiers ({{ riskTiers.length }})</v-tab>
        <v-tab value="questions" prepend-icon="mdi-help-box-multiple-outline">KYC Risk Questionnaire ({{ questionnaires.length }})</v-tab>
        <v-tab value="fundrules" prepend-icon="mdi-scale-balance">Fund Risk Profile ({{ fundRiskRules.length }})</v-tab>
      </v-tabs>

      <v-window v-model="activeTab" class="pa-5">
        <v-window-item value="blacklist">
          <!-- Instant Screening Panel -->
          <v-card variant="tonal" color="primary" class="pa-4 mb-5">
            <div class="text-subtitle-2 font-weight-bold mb-2">Instant Watchlist Screening (Approved DTTOT / OFAC / Judol)</div>
            <v-row dense align="center">
              <v-col cols="12" md="3"><v-text-field v-model="screenForm.name" label="Full Name / Alias" bg-color="surface" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model="screenForm.identityNumber" label="NIK / Passport" bg-color="surface" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="12" md="3"><v-text-field v-model="screenForm.accountNumber" label="Bank Account No" bg-color="surface" density="compact" variant="outlined" hide-details /></v-col>
              <v-col cols="12" md="3"><v-btn color="primary" block prepend-icon="mdi-radar" @click="runScreen">Run Screening</v-btn></v-col>
            </v-row>
            <v-alert v-if="screenResult" :type="screenResult.isHit ? 'error' : 'success'" variant="flat" density="compact" class="mt-3">
              <span v-if="!screenResult.isHit">CLEAR — No approved watchlist match found.</span>
              <span v-else>
                HIT ({{ screenResult.matches.length }} match):
                <span v-for="m in screenResult.matches" :key="m.entryId" class="ms-2 font-weight-bold">[{{ m.watchlistSource }}:{{ m.externalCode }}] {{ m.fullName }} ({{ m.matchedField }})</span>
              </span>
            </v-alert>
          </v-card>

          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-1 font-weight-bold">Blacklist Entries</div>
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="blDialog = true">Add Blacklist Entry</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead>
              <tr><th>Source</th><th>Code</th><th>Full Name / Alias</th><th>KTP / Passport</th><th>Account / Bank</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              <tr v-for="b in blacklist" :key="b.id">
                <td><v-chip size="x-small" :color="b.watchlistSource === 'Judol' ? 'error' : b.watchlistSource === 'DTTOT' ? 'deep-purple' : 'warning'" variant="tonal">{{ b.watchlistSource }}</v-chip></td>
                <td class="font-weight-bold">{{ b.externalCode }}</td>
                <td>
                  <div class="font-weight-medium">{{ b.fullName }}</div>
                  <div v-if="b.aliasName" class="text-caption text-medium-emphasis">Alias: {{ b.aliasName }}</div>
                </td>
                <td class="text-caption">{{ b.ktpNumber || '-' }} / {{ b.passportNumber || '-' }}</td>
                <td class="text-caption">{{ b.accountNumber || '-' }} <span v-if="b.bankName">({{ b.bankName }})</span></td>
                <td><ApprovalStatusChip :status="b.workflow.approvalStatus" :current-step="b.workflow.currentStepOrder" :total-steps="b.workflow.totalSteps" /></td>
                <td><MiWorkflowActions :workflow="b.workflow" :endpoint-base="`/mi/compliance/blacklist/${b.id}/workflow`" @done="loadAll" @timeline="openTimeline" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="tiers">
          <div class="d-flex justify-end mb-3">
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="tierDialog = true">Add Risk Tier</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Level</th><th>Code</th><th>Name</th><th>Score Range</th><th>Description</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="t in riskTiers" :key="t.id">
                <td class="font-weight-bold">#{{ t.riskLevelOrder }}</td>
                <td><v-chip size="small" color="primary" variant="tonal">{{ t.code }}</v-chip></td>
                <td class="font-weight-medium">{{ t.name }}</td>
                <td class="font-weight-bold">{{ t.minScore }} — {{ t.maxScore }}</td>
                <td class="text-caption">{{ t.description || '-' }}</td>
                <td><ApprovalStatusChip :status="t.workflow.approvalStatus" :current-step="t.workflow.currentStepOrder" :total-steps="t.workflow.totalSteps" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="questions">
          <v-row>
            <v-col v-for="q in questionnaires" :key="q.id" cols="12" md="6">
              <v-card variant="outlined" class="pa-4 h-100">
                <div class="d-flex justify-space-between align-center mb-2">
                  <span class="font-weight-bold text-primary">{{ q.questionCode }}</span>
                  <ApprovalStatusChip :status="q.workflow.approvalStatus" />
                </div>
                <div class="font-weight-medium mb-3">{{ q.questionText }}</div>
                <div v-for="opt in q.options" :key="opt.id" class="d-flex justify-space-between text-body-2 py-1 border-t">
                  <span><strong>{{ opt.optionCode }}.</strong> {{ opt.optionText }}</span>
                  <v-chip size="x-small" color="info" variant="tonal">Score {{ opt.scoreWeight }}</v-chip>
                </div>
              </v-card>
            </v-col>
          </v-row>
        </v-window-item>

        <v-window-item value="fundrules">
          <div class="d-flex justify-end mb-3">
            <v-btn size="small" color="primary" prepend-icon="mdi-plus" @click="ruleDialog = true">Map Fund Risk Profile</v-btn>
          </div>
          <v-table density="comfortable" class="border rounded">
            <thead><tr><th>Fund</th><th>Required Risk Appetite Tier</th><th>Notes</th><th>Status</th></tr></thead>
            <tbody>
              <tr v-for="r in fundRiskRules" :key="r.id">
                <td><strong>{{ r.fundCode }}</strong> — {{ r.fundName }}</td>
                <td><v-chip size="small" color="warning" variant="tonal">{{ r.riskTierCode }} ({{ r.riskTierName }})</v-chip></td>
                <td class="text-caption">{{ r.notes || '-' }}</td>
                <td><ApprovalStatusChip :status="r.workflow.approvalStatus" /></td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Dialogs -->
    <v-dialog v-model="blDialog" max-width="560">
      <v-card title="New Blacklist Watchlist Entry">
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-select v-model="blForm.watchlistSource" :items="['DTTOT','OFAC_SDN','OFAC_ALT','Judol','Internal']" label="Source *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.externalCode" label="External Code *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.fullName" label="Full Name *" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.aliasName" label="Alias Name" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.ktpNumber" label="KTP / NIK" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.passportNumber" label="Passport Number" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.occupation" label="Occupation" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="6"><v-text-field v-model="blForm.accountNumber" label="Account Number (Judol/AML)" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12"><v-text-field v-model="blForm.bankName" label="Bank Name" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="12"><v-textarea v-model="blForm.description" label="Description" rows="2" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-switch v-model="blForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="blDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveBlacklist">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="tierDialog" max-width="460">
      <v-card title="New Risk Appetite Tier">
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="tierForm.code" label="Tier Code *" variant="outlined" density="comfortable" />
          <v-text-field v-model="tierForm.name" label="Tier Name *" variant="outlined" density="comfortable" />
          <v-row dense>
            <v-col cols="4"><v-text-field v-model.number="tierForm.minScore" type="number" label="Min Score" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="tierForm.maxScore" type="number" label="Max Score" variant="outlined" density="comfortable" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="tierForm.riskLevelOrder" type="number" label="Order" variant="outlined" density="comfortable" /></v-col>
          </v-row>
          <v-text-field v-model="tierForm.description" label="Description" variant="outlined" density="comfortable" />
          <v-switch v-model="tierForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="tierDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveTier">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="ruleDialog" max-width="460">
      <v-card title="Map Fund Risk Profile">
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="ruleForm.fundId" :items="funds" item-title="fundCode" item-value="id" label="Fund *" variant="outlined" density="comfortable" />
          <v-select v-model="ruleForm.riskAppetiteTierId" :items="riskTiers" item-title="name" item-value="id" label="Risk Appetite Tier *" variant="outlined" density="comfortable" />
          <v-text-field v-model="ruleForm.notes" label="Notes" variant="outlined" density="comfortable" />
          <v-switch v-model="ruleForm.submitImmediately" label="Submit immediately" color="primary" hide-details />
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="ruleDialog = false">Cancel</v-btn><v-btn color="primary" variant="flat" @click="saveFundRule">Save</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="timelineInstanceId" @acted="loadAll" />
  </div>
</template>
