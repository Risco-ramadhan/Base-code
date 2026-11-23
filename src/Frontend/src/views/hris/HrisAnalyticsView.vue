<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type { OrganizationOverview } from '@/types/hris'
import type { HrisAnalytics } from '@/types/hrisPhase5'

const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(false)
const companyFilter = ref<string | null>(null)
const org = ref<OrganizationOverview | null>(null)
const analytics = ref<HrisAnalytics | null>(null)

const formatIdr = (val: number) =>
  new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val || 0)

const formatCompactIdr = (val: number) => {
  if (!val) return 'Rp 0'
  if (val >= 1_000_000_000) return `Rp ${(val / 1_000_000_000).toFixed(2)}B`
  if (val >= 1_000_000) return `Rp ${(val / 1_000_000).toFixed(1)}M`
  return formatIdr(val)
}

const fetchAnalytics = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<HrisAnalytics>>('/hris/analytics', {
      params: { companyId: companyFilter.value || undefined },
    })
    analytics.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load HRIS analytics', 'error')
  } finally {
    loading.value = false
  }
}

const fetchOrg = async () => {
  try {
    const { data } = await api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview')
    org.value = data.data
  } catch {
    // ignore
  }
}

const palette = ['primary', 'info', 'success', 'warning', 'error', 'secondary']

watch(companyFilter, fetchAnalytics)

onMounted(async () => {
  await Promise.all([fetchOrg(), fetchAnalytics()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">HRIS Executive Analytics &amp; BI</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Real-time multi-company workforce, Indonesia payroll &amp; PPh 21 TER, benefits spend, talent pipeline, and compliance insights.
        </p>
      </div>
      <div class="d-flex align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Scope: All Companies"
          clearable
          hide-details
          style="min-width: 240px"
        />
        <v-btn color="primary" variant="tonal" prepend-icon="mdi-refresh" :loading="loading" @click="fetchAnalytics">
          Refresh
        </v-btn>
      </div>
    </div>

    <v-progress-linear v-if="loading && !analytics" indeterminate color="primary" class="mb-4" />

    <template v-if="analytics">
      <!-- Top 6 Executive KPI Cards -->
      <v-row class="mb-5">
        <v-col cols="12" sm="6" md="4" lg="2">
          <v-card class="h-100 cursor-pointer" @click="router.push('/hris/employees')">
            <v-card-text class="pa-4">
              <div class="d-flex align-center justify-space-between mb-2">
                <v-avatar color="primary" variant="tonal" rounded size="38"><v-icon icon="mdi-account-group-outline" /></v-avatar>
                <v-chip size="x-small" color="primary" variant="tonal">{{ analytics.totalCompanies }} Entities</v-chip>
              </div>
              <div class="text-h5 font-weight-bold">{{ analytics.totalActiveEmployees }}</div>
              <div class="text-caption text-medium-emphasis">Active Headcount</div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" sm="6" md="4" lg="2">
          <v-card class="h-100 cursor-pointer" @click="router.push('/hris/payroll-runs')">
            <v-card-text class="pa-4">
              <div class="d-flex align-center justify-space-between mb-2">
                <v-avatar color="success" variant="tonal" rounded size="38"><v-icon icon="mdi-cash-multiple" /></v-avatar>
                <v-chip size="x-small" color="success" variant="tonal">MONTHLY</v-chip>
              </div>
              <div class="text-h5 font-weight-bold text-success">{{ formatCompactIdr(analytics.totalMonthlyFixedPayroll) }}</div>
              <div class="text-caption text-medium-emphasis">Fixed Payroll Base</div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" sm="6" md="4" lg="2">
          <v-card class="h-100 cursor-pointer" @click="router.push('/hris/payroll-runs')">
            <v-card-text class="pa-4">
              <div class="d-flex align-center justify-space-between mb-2">
                <v-avatar color="error" variant="tonal" rounded size="38"><v-icon icon="mdi-bank-outline" /></v-avatar>
                <v-chip size="x-small" color="error" variant="tonal">PPh 21 TER</v-chip>
              </div>
              <div class="text-h5 font-weight-bold text-error">{{ formatCompactIdr(analytics.latestPayrollPph21) }}</div>
              <div class="text-caption text-medium-emphasis">Latest Batch Tax</div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" sm="6" md="4" lg="2">
          <v-card class="h-100 cursor-pointer" @click="router.push('/hris/benefits')">
            <v-card-text class="pa-4">
              <div class="d-flex align-center justify-space-between mb-2">
                <v-avatar color="info" variant="tonal" rounded size="38"><v-icon icon="mdi-heart-pulse" /></v-avatar>
                <v-chip size="x-small" color="info" variant="tonal">{{ analytics.activeBenefitEnrollments }} Plans</v-chip>
              </div>
              <div class="text-h5 font-weight-bold text-info">{{ formatCompactIdr(analytics.monthlyBenefitsEmployerCost) }}</div>
              <div class="text-caption text-medium-emphasis">Benefits Co. Spend/mo</div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" sm="6" md="4" lg="2">
          <v-card class="h-100 cursor-pointer" @click="router.push('/hris/performance')">
            <v-card-text class="pa-4">
              <div class="d-flex align-center justify-space-between mb-2">
                <v-avatar color="warning" variant="tonal" rounded size="38"><v-icon icon="mdi-star-circle-outline" /></v-avatar>
                <v-chip size="x-small" color="warning" variant="tonal">KPI AVG</v-chip>
              </div>
              <div class="text-h5 font-weight-bold">{{ analytics.averageAppraisalScore }} / 100</div>
              <div class="text-caption text-medium-emphasis">Avg Appraisal Score</div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" sm="6" md="4" lg="2">
          <v-card class="h-100 cursor-pointer" @click="router.push('/hris/documents')">
            <v-card-text class="pa-4">
              <div class="d-flex align-center justify-space-between mb-2">
                <v-avatar :color="analytics.expiringSoonDocumentsCount + analytics.expiredDocumentsCount > 0 ? 'warning' : 'success'" variant="tonal" rounded size="38">
                  <v-icon icon="mdi-shield-alert-outline" />
                </v-avatar>
                <v-chip size="x-small" color="warning" variant="tonal">ALERTS</v-chip>
              </div>
              <div class="text-h5 font-weight-bold text-warning">{{ analytics.expiringSoonDocumentsCount + analytics.expiredDocumentsCount }}</div>
              <div class="text-caption text-medium-emphasis">Expiring Contracts/IDs</div>
            </v-card-text>
          </v-card>
        </v-col>
      </v-row>

      <!-- Row 2: Multi-Company Distribution & Compliance / Financial Health -->
      <v-row class="mb-5">
        <v-col cols="12" md="7">
          <v-card class="h-100">
            <v-card-item class="border-b">
              <v-card-title>Multi-Company Headcount &amp; Monthly Payroll Cost</v-card-title>
              <v-card-subtitle>Active legal entities breakdown inside client server</v-card-subtitle>
            </v-card-item>
            <v-table>
              <thead>
                <tr>
                  <th>Company Entity</th>
                  <th class="text-center">Active Staff</th>
                  <th class="text-right">Monthly Fixed Payroll</th>
                  <th class="text-right">Share</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="c in analytics.companyMetrics" :key="c.companyId">
                  <td class="py-3">
                    <div class="font-weight-bold">{{ c.companyName }}</div>
                    <div class="text-caption text-medium-emphasis">{{ c.companyCode }}</div>
                  </td>
                  <td class="text-center">
                    <v-chip color="primary" size="small" variant="tonal">{{ c.activeEmployees }}</v-chip>
                  </td>
                  <td class="text-right font-weight-bold text-success">{{ formatIdr(c.monthlyFixedPayroll) }}</td>
                  <td class="text-right" style="min-width: 120px">
                    <div class="text-caption font-weight-medium">
                      {{ analytics.totalMonthlyFixedPayroll > 0 ? Math.round((c.monthlyFixedPayroll / analytics.totalMonthlyFixedPayroll) * 100) : 0 }}%
                    </div>
                    <v-progress-linear
                      :model-value="analytics.totalMonthlyFixedPayroll > 0 ? (c.monthlyFixedPayroll / analytics.totalMonthlyFixedPayroll) * 100 : 0"
                      color="primary"
                      height="6"
                      rounded
                    />
                  </td>
                </tr>
              </tbody>
            </v-table>
          </v-card>
        </v-col>

        <v-col cols="12" md="5">
          <v-card class="h-100">
            <v-card-item class="border-b">
              <v-card-title>Operations, Finance &amp; Compliance Pulse</v-card-title>
              <v-card-subtitle>Actionable alerts across Approvals, Loans, Attendance &amp; Vault</v-card-subtitle>
            </v-card-item>
            <v-list density="compact">
              <v-list-item prepend-icon="mdi-checkbox-marked-circle-auto-outline" title="Pending Approvals (All Menus)" @click="router.push('/approvals')">
                <template #append><v-chip color="warning" size="small" variant="flat">{{ analytics.totalPendingApprovals }}</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-hand-coin-outline" title="Active Employee Loan Portfolio" @click="router.push('/hris/loans-expenses')">
                <template #append><span class="font-weight-bold text-primary">{{ formatIdr(analytics.activeLoanPortfolio) }}</span></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-receipt-text-check-outline" title="Unpaid Expense Reimbursements" @click="router.push('/hris/loans-expenses?tab=expenses')">
                <template #append><span class="font-weight-bold text-warning">{{ formatIdr(analytics.pendingExpenseClaimsAmount) }}</span></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-clock-fast" title="Total Logged Overtime Hours" @click="router.push('/hris/overtime')">
                <template #append><v-chip color="info" size="small" variant="tonal">{{ analytics.totalOvertimeHours }} hrs</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-account-search-outline" title="Open Vacancies / Active Candidates" @click="router.push('/hris/recruitment')">
                <template #append><v-chip color="success" size="small" variant="tonal">{{ analytics.openJobVacancies }} open • {{ analytics.activeCandidatesInPipeline }} active</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-school-outline" title="Training Enrollments / Certified" @click="router.push('/hris/training')">
                <template #append><v-chip color="primary" size="small" variant="tonal">{{ analytics.activeTrainingEnrollments }} enrolled • {{ analytics.completedTrainingsCount }} cert</v-chip></template>
              </v-list-item>
              <v-list-item prepend-icon="mdi-file-alert-outline" title="Contracts & Legal Docs Expiring ≤ 60d" @click="router.push('/hris/documents')">
                <template #append><v-chip :color="analytics.expiringSoonDocumentsCount > 0 ? 'warning' : 'success'" size="small" variant="flat">{{ analytics.expiringSoonDocumentsCount }}</v-chip></template>
              </v-list-item>
            </v-list>
          </v-card>
        </v-col>
      </v-row>

      <!-- Row 3: Department Breakdown, Recruitment Funnel & Performance Ratings -->
      <v-row>
        <v-col cols="12" md="4">
          <v-card class="h-100">
            <v-card-item class="border-b"><v-card-title>Department Distribution</v-card-title></v-card-item>
            <v-card-text>
              <div v-for="(d, idx) in analytics.departmentBreakdown" :key="d.label" class="mb-3">
                <div class="d-flex justify-space-between text-body-2 mb-1">
                  <span class="font-weight-medium">{{ d.label }}</span>
                  <span>{{ d.count }} ({{ d.percentage }}%)</span>
                </div>
                <v-progress-linear :model-value="d.percentage" :color="palette[idx % palette.length]" height="8" rounded />
              </div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" md="4">
          <v-card class="h-100">
            <v-card-item class="border-b"><v-card-title>Recruitment ATS Funnel</v-card-title></v-card-item>
            <v-card-text>
              <div v-for="(f, idx) in analytics.recruitmentFunnel" :key="f.label" class="mb-3">
                <div class="d-flex justify-space-between text-body-2 mb-1">
                  <span class="font-weight-medium">{{ f.label }}</span>
                  <span>{{ f.count }} ({{ f.percentage }}%)</span>
                </div>
                <v-progress-linear :model-value="f.percentage" :color="palette[idx % palette.length]" height="8" rounded />
              </div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" md="4">
          <v-card class="h-100">
            <v-card-item class="border-b"><v-card-title>Performance Rating Distribution</v-card-title></v-card-item>
            <v-card-text>
              <div v-for="(r, idx) in analytics.ratingDistribution" :key="r.label" class="mb-3">
                <div class="d-flex justify-space-between text-body-2 mb-1">
                  <span class="font-weight-medium">{{ r.label }}</span>
                  <span>{{ r.count }} ({{ r.percentage }}%)</span>
                </div>
                <v-progress-linear :model-value="r.percentage" :color="palette[idx % palette.length]" height="8" rounded />
              </div>
              <div v-if="analytics.ratingDistribution.length === 0" class="text-caption text-medium-emphasis">
                No appraisals completed yet.
              </div>
            </v-card-text>
          </v-card>
        </v-col>
      </v-row>
    </template>
  </div>
</template>
