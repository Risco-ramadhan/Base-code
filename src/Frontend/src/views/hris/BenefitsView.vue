<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type { BenefitEnrollmentItem, BenefitsOverview } from '@/types/hrisPhase5'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const activeTab = ref('enrollments')
const companyFilter = ref<string | null>(null)
const statusFilter = ref<ApprovalStatus | null>(null)

const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const data = ref<BenefitsOverview>({
  plans: [],
  coverages: [],
  enrollments: [],
  enrollmentCounts: { draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 },
  totalMonthlyEmployerCost: 0,
  totalMonthlyEmployeeShare: 0,
  menuRequiresApproval: true,
  menuApprovalStepsCount: 1,
})

const enrollDialog = ref(false)
const enrollForm = ref({
  employeeId: '',
  benefitCoverageId: '',
  effectiveFrom: new Date().toISOString().slice(0, 10),
  effectiveTo: new Date(new Date().getFullYear(), 11, 31).toISOString().slice(0, 10),
  dependentCount: 0,
  policyNumber: '',
  notes: '',
})

const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<BenefitEnrollmentItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const formatIdr = (val: number) =>
  new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val || 0)

const fetchOverview = async () => {
  loading.value = true
  try {
    const res = await api.get<ApiResponse<BenefitsOverview>>('/hris/benefits', {
      params: { companyId: companyFilter.value || undefined, status: statusFilter.value || undefined },
    })
    data.value = res.data.data
    if (data.value.coverages.length && !enrollForm.value.benefitCoverageId) {
      enrollForm.value.benefitCoverageId = data.value.coverages[0].id
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load benefits', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, empRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
    ])
    org.value = orgRes.data.data
    employees.value = empRes.data.data.items
    if (employees.value.length) enrollForm.value.employeeId = employees.value[0].id
  } catch {
    // ignore
  }
}

const saveEnrollment = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/benefits/enrollments', {
      ...enrollForm.value,
      effectiveTo: enrollForm.value.effectiveTo || null,
      submitImmediately,
    })
    snackbar.notify(submitImmediately ? 'Benefit enrollment submitted!' : 'Saved as Draft.')
    enrollDialog.value = false
    enrollForm.value.notes = ''
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to enroll benefit', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (e: BenefitEnrollmentItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = e
  actionType.value = type
  actionRemarks.value = ''
  actionDialog.value = true
}

const confirmAction = async () => {
  if (!actionTarget.value) return
  if ((actionType.value === 'reject' || actionType.value === 'void') && !actionRemarks.value.trim()) {
    snackbar.notify('Reason is required.', 'warning')
    return
  }
  actionLoading.value = true
  try {
    const res = await api.post(`/hris/benefits/enrollments/${actionTarget.value.id}/${actionType.value}`, {
      remarks: actionRemarks.value.trim() || null,
    })
    snackbar.notify(res.data.message || 'Status updated.')
    actionDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  } finally {
    actionLoading.value = false
  }
}

const deleteDraft = async (id: string) => {
  try {
    await api.delete(`/hris/benefits/enrollments/${id}`)
    snackbar.notify('Draft deleted.')
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Delete failed', 'error')
  }
}

watch([companyFilter, statusFilter], fetchOverview)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchOverview()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Employee Benefits &amp; Insurance Plans</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Private health insurance, optical/dental, and wellness benefit plans with employer vs employee cost sharing.
        </p>
      </div>
      <div class="d-flex align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          style="min-width: 220px"
        />
        <v-btn
          v-if="authStore.hasPermission('Hris.Benefits.Manage')"
          color="primary"
          prepend-icon="mdi-heart-plus-outline"
          @click="enrollDialog = true"
        >
          Enroll Benefit
        </v-btn>
      </div>
    </div>

    <!-- Benefit Cost Summary KPI Row -->
    <v-row class="mb-5">
      <v-col cols="12" sm="4">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Active Benefit Enrollments</div>
              <div class="text-h5 font-weight-bold text-primary mt-1">{{ data.enrollmentCounts.approved }}</div>
            </div>
            <v-avatar color="primary" variant="tonal" rounded><v-icon icon="mdi-shield-check-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" sm="4">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Monthly Employer Contribution</div>
              <div class="text-h5 font-weight-bold text-success mt-1">{{ formatIdr(data.totalMonthlyEmployerCost) }}</div>
            </div>
            <v-avatar color="success" variant="tonal" rounded><v-icon icon="mdi-office-building-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" sm="4">
        <v-card>
          <v-card-text class="d-flex align-center justify-space-between pa-4">
            <div>
              <div class="text-caption text-medium-emphasis">Monthly Employee Co-Pay Share</div>
              <div class="text-h5 font-weight-bold text-info mt-1">{{ formatIdr(data.totalMonthlyEmployeeShare) }}</div>
            </div>
            <v-avatar color="info" variant="tonal" rounded><v-icon icon="mdi-account-cash-outline" /></v-avatar>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="enrollments" prepend-icon="mdi-card-account-details-outline">
          Employee Enrollments ({{ data.enrollments.length }})
        </v-tab>
        <v-tab value="plans" prepend-icon="mdi-medical-bag">
          Plans &amp; Coverage Tiers ({{ data.plans.length }})
        </v-tab>
      </v-tabs>

      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <v-window-item value="enrollments">
          <v-table hover>
            <thead>
              <tr>
                <th>Policy &amp; Employee</th>
                <th>Plan &amp; Coverage Tier</th>
                <th>Validity &amp; Dependents</th>
                <th class="text-right">Monthly Cost (Co / Emp)</th>
                <th>Status</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="e in data.enrollments" :key="e.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ e.employeeName }} ({{ e.employeeNo }})</div>
                  <div class="text-caption text-medium-emphasis">{{ e.documentNumber }} • Policy {{ e.policyNumber }} • {{ e.companyName }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ e.planName }}</div>
                  <div class="text-caption text-medium-emphasis">
                    {{ e.coverageName }} • {{ e.provider }} • Limit {{ formatIdr(e.annualLimitAmount) }}/yr
                  </div>
                </td>
                <td>
                  <div class="text-caption">{{ e.effectiveFrom.slice(0, 10) }} → {{ e.effectiveTo ? e.effectiveTo.slice(0, 10) : 'Ongoing' }}</div>
                  <v-chip size="x-small" color="info" variant="tonal" class="mt-1">
                    Employee + {{ e.dependentCount }} Dependents
                  </v-chip>
                </td>
                <td class="text-right">
                  <div class="font-weight-bold text-success">{{ formatIdr(e.monthlyEmployerCost) }}</div>
                  <div class="text-caption text-medium-emphasis">Emp Share: {{ formatIdr(e.monthlyEmployeeShare) }}</div>
                </td>
                <td>
                  <ApprovalStatusChip :status="e.approvalStatus" :current-step="e.currentStepOrder" :total-steps="e.totalSteps" />
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn v-if="e.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Benefits.Submit')" icon="mdi-send-outline" size="small" variant="text" color="primary" @click="openAction(e, 'submit')" />
                    <v-btn v-if="e.approvalStatus === 'Pending' && e.canCurrentUserApprove" icon="mdi-check-circle-outline" size="small" variant="text" color="success" @click="openAction(e, 'approve')" />
                    <v-btn v-if="e.approvalStatus === 'Pending' && e.canCurrentUserApprove" icon="mdi-close-circle-outline" size="small" variant="text" color="error" @click="openAction(e, 'reject')" />
                    <v-btn v-if="e.approvalStatus === 'Approved' && authStore.hasPermission('Hris.Benefits.Void')" icon="mdi-cancel" size="small" variant="text" color="warning" @click="openAction(e, 'void')" />
                    <v-btn v-if="e.approvalInstanceId" icon="mdi-timeline-clock-outline" size="small" variant="text" @click="selectedInstanceId = e.approvalInstanceId; timelineOpen = true" />
                    <v-btn v-if="e.approvalStatus === 'Draft'" icon="mdi-delete-outline" size="small" variant="text" color="error" @click="deleteDraft(e.id)" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="plans">
          <v-card-text>
            <v-row>
              <v-col v-for="p in data.plans" :key="p.id" cols="12" md="6">
                <v-card variant="outlined" class="h-100">
                  <v-card-item>
                    <template #prepend>
                      <v-avatar color="primary" variant="tonal" rounded><v-icon icon="mdi-heart-pulse" /></v-avatar>
                    </template>
                    <v-card-title>{{ p.name }}</v-card-title>
                    <v-card-subtitle>{{ p.code }} • {{ p.benefitType }} • {{ p.provider }}</v-card-subtitle>
                  </v-card-item>
                  <v-divider />
                  <v-table density="compact">
                    <thead>
                      <tr><th>Coverage Tier</th><th class="text-right">Annual Limit</th><th class="text-right">Co / Emp Monthly</th></tr>
                    </thead>
                    <tbody>
                      <tr v-for="c in p.coverages" :key="c.id">
                        <td class="font-weight-medium">{{ c.name }}</td>
                        <td class="text-right font-weight-bold">{{ formatIdr(c.annualLimitAmount) }}</td>
                        <td class="text-right text-caption">
                          <span class="text-success font-weight-bold">{{ formatIdr(c.monthlyEmployerCost) }}</span> / {{ formatIdr(c.monthlyEmployeeShare) }}
                        </td>
                      </tr>
                    </tbody>
                  </v-table>
                </v-card>
              </v-col>
            </v-row>
          </v-card-text>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Enroll Modal -->
    <v-dialog v-model="enrollDialog" max-width="540">
      <v-card>
        <v-card-title class="pa-5 pb-2">Enroll Employee into Benefit Plan</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="enrollForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
          <v-select
            v-model="enrollForm.benefitCoverageId"
            :items="data.coverages"
            :item-title="(c: any) => `${c.planName} — ${c.name} (Co. ${formatIdr(c.monthlyEmployerCost)}/mo)`"
            item-value="id"
            label="Plan & Coverage Tier"
            class="mb-3"
          />
          <v-row>
            <v-col cols="6"><v-text-field v-model="enrollForm.effectiveFrom" label="Effective From" type="date" /></v-col>
            <v-col cols="6"><v-text-field v-model="enrollForm.effectiveTo" label="Effective To" type="date" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="enrollForm.dependentCount" label="Covered Dependents" type="number" min="0" /></v-col>
            <v-col cols="6"><v-text-field v-model="enrollForm.policyNumber" label="Policy No (Auto if blank)" /></v-col>
            <v-col cols="12"><v-textarea v-model="enrollForm.notes" label="Notes" rows="2" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="enrollDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="saveEnrollment(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveEnrollment(true)">Submit Now</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Action Modal -->
    <v-dialog v-model="actionDialog" max-width="440">
      <v-card>
        <v-card-title class="pa-5 pb-2 text-capitalize">{{ actionType }} Enrollment</v-card-title>
        <v-card-text>
          <v-textarea v-model="actionRemarks" :label="actionType === 'reject' || actionType === 'void' ? 'Reason (Required)' : 'Comments'" rows="3" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="actionDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="actionLoading" @click="confirmAction">Confirm</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" />
  </div>
</template>
