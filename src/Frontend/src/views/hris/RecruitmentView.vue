<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, ApprovalStatus } from '@/types/api'
import type { JobPositionOverview, OrganizationOverview } from '@/types/hris'
import type { ApplicantItem, JobVacancyItem, RecruitmentOverview } from '@/types/hrisTalent'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const activeTab = ref('applicants')
const companyFilter = ref<string | null>(null)
const statusFilter = ref<ApprovalStatus | null>(null)
const stageFilter = ref<string | null>(null)
const search = ref('')

const org = ref<OrganizationOverview | null>(null)
const jobs = ref<JobPositionOverview | null>(null)
const data = ref<RecruitmentOverview>({
  stages: [],
  vacancies: [],
  applicants: [],
  vacancyCounts: { draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 },
  menuRequiresApproval: true,
  menuApprovalStepsCount: 1,
})

const filteredApplicants = computed(() =>
  stageFilter.value ? data.value.applicants.filter((a) => a.currentStageId === stageFilter.value) : data.value.applicants,
)
const openVacancies = computed(() => data.value.vacancies.filter((v) => v.approvalStatus === 'Approved' && v.vacancyStatus !== 'Closed'))

// Vacancy Create Modal
const vacDialog = ref(false)
const vacForm = ref({
  companyId: '',
  departmentId: '',
  positionId: '',
  title: '',
  headcountNeeded: 1,
  salaryRangeMin: 12000000,
  salaryRangeMax: 18000000,
  employmentType: 'Permanent',
  targetHireDate: new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10),
  description: '',
})

// Add Candidate Modal
const appDialog = ref(false)
const appForm = ref({
  jobVacancyId: '',
  fullName: '',
  email: '',
  phoneNumber: '+62 812-',
  source: 'LinkedIn',
  expectedSalary: 15000000,
  notes: '',
})

// Move Stage Modal
const stageDialog = ref(false)
const stageTarget = ref<ApplicantItem | null>(null)
const stageForm = ref({ targetStageId: '', ratingScore: 4, offeredSalary: 0, notes: '' })

// Hire & Convert Modal
const hireDialog = ref(false)
const hireTarget = ref<ApplicantItem | null>(null)
const hireForm = ref({
  employeeNo: '',
  joinDate: new Date().toISOString().slice(0, 10),
  initialBasicSalary: 15000000,
})

// Workflow Action Modal
const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<JobVacancyItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const formatIdr = (val?: number | null) =>
  val ? new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val) : '—'

const fetchOverview = async () => {
  loading.value = true
  try {
    const res = await api.get<ApiResponse<RecruitmentOverview>>('/hris/recruitment', {
      params: {
        companyId: companyFilter.value || undefined,
        status: statusFilter.value || undefined,
        search: search.value || undefined,
      },
    })
    data.value = res.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load recruitment data', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, jobRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<JobPositionOverview>>('/hris/jobs/overview'),
    ])
    org.value = orgRes.data.data
    jobs.value = jobRes.data.data
    if (org.value.companies.length) vacForm.value.companyId = org.value.companies[0].id
    if (org.value.departments.length) vacForm.value.departmentId = org.value.departments[0].id
    if (jobs.value.positions.length) vacForm.value.positionId = jobs.value.positions[0].id
  } catch {
    // ignore
  }
}

const saveVacancy = async (submitImmediately: boolean) => {
  saving.value = true
  try {
    await api.post('/hris/recruitment/vacancies', { ...vacForm.value, submitImmediately })
    snackbar.notify(submitImmediately ? 'Job vacancy submitted for approval.' : 'Job vacancy saved as Draft.')
    vacDialog.value = false
    vacForm.value.title = ''
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create vacancy', 'error')
  } finally {
    saving.value = false
  }
}

const openAddApplicant = () => {
  appForm.value.jobVacancyId = openVacancies.value[0]?.id ?? ''
  appForm.value.fullName = ''
  appForm.value.email = ''
  appForm.value.notes = ''
  appDialog.value = true
}

const saveApplicant = async () => {
  saving.value = true
  try {
    await api.post('/hris/recruitment/applicants', appForm.value)
    snackbar.notify('Candidate added to pipeline.')
    appDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add candidate', 'error')
  } finally {
    saving.value = false
  }
}

const openMoveStage = (a: ApplicantItem) => {
  stageTarget.value = a
  stageForm.value = {
    targetStageId: a.currentStageId,
    ratingScore: a.ratingScore ?? 4,
    offeredSalary: a.offeredSalary ?? a.expectedSalary ?? 0,
    notes: a.notes ?? '',
  }
  stageDialog.value = true
}

const confirmMoveStage = async () => {
  if (!stageTarget.value) return
  saving.value = true
  try {
    await api.put(`/hris/recruitment/applicants/${stageTarget.value.id}/stage`, {
      targetStageId: stageForm.value.targetStageId,
      ratingScore: stageForm.value.ratingScore || null,
      offeredSalary: stageForm.value.offeredSalary || null,
      notes: stageForm.value.notes || null,
    })
    snackbar.notify('Candidate stage updated.')
    stageDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to update stage', 'error')
  } finally {
    saving.value = false
  }
}

const openHireConvert = (a: ApplicantItem) => {
  hireTarget.value = a
  hireForm.value = {
    employeeNo: `EMP-${new Date().getFullYear()}-${Math.floor(100 + Math.random() * 900)}`,
    joinDate: new Date().toISOString().slice(0, 10),
    initialBasicSalary: a.offeredSalary ?? a.expectedSalary ?? 15000000,
  }
  hireDialog.value = true
}

const confirmHire = async () => {
  if (!hireTarget.value) return
  saving.value = true
  try {
    await api.post(`/hris/recruitment/applicants/${hireTarget.value.id}/hire`, hireForm.value)
    snackbar.notify('Candidate hired and converted to an active Employee profile!', 'success')
    hireDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to hire candidate', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (v: JobVacancyItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
  actionTarget.value = v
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
    const res = await api.post(`/hris/recruitment/vacancies/${actionTarget.value.id}/${actionType.value}`, {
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

const deleteVacancy = async (id: string) => {
  try {
    await api.delete(`/hris/recruitment/vacancies/${id}`)
    snackbar.notify('Draft vacancy deleted.')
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
        <h4 class="text-h4 font-weight-bold mb-1">Recruitment &amp; Applicant Tracking (ATS)</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Approvable multi-company job requisitions, stage pipeline tracking, and 1-click Hire &amp; Convert to Employee.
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
          v-if="authStore.hasPermission('Hris.Recruitment.Manage')"
          color="secondary"
          variant="tonal"
          prepend-icon="mdi-briefcase-plus-outline"
          @click="vacDialog = true"
        >
          New Vacancy
        </v-btn>
        <v-btn
          v-if="authStore.hasPermission('Hris.Recruitment.Manage') && openVacancies.length > 0"
          color="primary"
          prepend-icon="mdi-account-plus-outline"
          @click="openAddApplicant"
        >
          Add Candidate
        </v-btn>
      </div>
    </div>

    <!-- Pipeline Stage KPI Strip -->
    <v-row class="mb-5">
      <v-col v-for="st in data.stages" :key="st.id" cols="6" sm="4" md="2">
        <v-card
          :variant="stageFilter === st.id ? 'tonal' : 'elevated'"
          :color="stageFilter === st.id ? st.color : undefined"
          class="cursor-pointer"
          @click="stageFilter = stageFilter === st.id ? null : st.id; activeTab = 'applicants'"
        >
          <v-card-text class="pa-3 text-center">
            <v-chip :color="st.color" size="x-small" variant="tonal" class="mb-1">{{ st.name }}</v-chip>
            <div class="text-h5 font-weight-bold">
              {{ data.applicants.filter((a) => a.currentStageId === st.id).length }}
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="applicants" prepend-icon="mdi-account-tie-outline">
          Candidate Pipeline ({{ filteredApplicants.length }})
        </v-tab>
        <v-tab value="vacancies" prepend-icon="mdi-briefcase-outline">
          Job Vacancies ({{ data.vacancies.length }})
        </v-tab>
      </v-tabs>

      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <!-- TAB 1: CANDIDATE PIPELINE -->
        <v-window-item value="applicants">
          <v-table hover>
            <thead>
              <tr>
                <th>Candidate</th>
                <th>Vacancy &amp; Source</th>
                <th>Stage &amp; Rating</th>
                <th class="text-right">Expected / Offered</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="a in filteredApplicants" :key="a.id">
                <td class="py-2">
                  <div class="d-flex align-center ga-2">
                    <span class="font-weight-bold">{{ a.fullName }}</span>
                    <v-chip v-if="a.convertedEmployeeId" size="x-small" color="success" variant="flat">
                      CONVERTED TO EMPLOYEE
                    </v-chip>
                  </div>
                  <div class="text-caption text-medium-emphasis">{{ a.applicantNo }} • {{ a.email }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ a.vacancyTitle }}</div>
                  <div class="text-caption text-medium-emphasis">{{ a.companyName }} • via {{ a.source }}</div>
                </td>
                <td>
                  <v-chip :color="a.stageColor" size="small" variant="tonal" class="mr-2">{{ a.stageName }}</v-chip>
                  <span v-if="a.ratingScore" class="text-caption font-weight-bold text-warning">★ {{ a.ratingScore }}/5</span>
                  <div v-if="a.notes" class="text-caption text-medium-emphasis mt-1">{{ a.notes }}</div>
                </td>
                <td class="text-right">
                  <div>Exp: {{ formatIdr(a.expectedSalary) }}</div>
                  <div v-if="a.offeredSalary" class="text-caption text-success font-weight-bold">Off: {{ formatIdr(a.offeredSalary) }}</div>
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn
                      v-if="!a.convertedEmployeeId && authStore.hasPermission('Hris.Recruitment.Manage')"
                      size="small"
                      variant="tonal"
                      color="info"
                      prepend-icon="mdi-swap-horizontal"
                      @click="openMoveStage(a)"
                    >
                      Stage
                    </v-btn>
                    <v-btn
                      v-if="!a.convertedEmployeeId && authStore.hasPermission('Hris.Recruitment.Hire')"
                      size="small"
                      variant="flat"
                      color="success"
                      prepend-icon="mdi-account-check-outline"
                      @click="openHireConvert(a)"
                    >
                      Hire
                    </v-btn>
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- TAB 2: JOB VACANCIES -->
        <v-window-item value="vacancies">
          <v-table hover>
            <thead>
              <tr>
                <th>Requisition &amp; Role</th>
                <th>Company &amp; Dept</th>
                <th>Headcount &amp; Applicants</th>
                <th>Salary Range</th>
                <th>Approval Status</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="v in data.vacancies" :key="v.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ v.title }}</div>
                  <div class="text-caption text-medium-emphasis">{{ v.documentNumber }} • {{ v.employmentType }} • Target {{ v.targetHireDate.slice(0, 10) }}</div>
                </td>
                <td>
                  <div>{{ v.companyName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ v.departmentName }} • {{ v.positionName }}</div>
                </td>
                <td>
                  <v-chip :color="v.vacancyStatus === 'Open' ? 'success' : 'secondary'" size="x-small" variant="tonal" class="mr-1">
                    {{ v.vacancyStatus }}
                  </v-chip>
                  <span class="text-caption">{{ v.hiredCount }}/{{ v.headcountNeeded }} hired • {{ v.applicantCount }} applicants</span>
                </td>
                <td class="text-caption">
                  {{ formatIdr(v.salaryRangeMin) }} – {{ formatIdr(v.salaryRangeMax) }}
                </td>
                <td>
                  <ApprovalStatusChip :status="v.approvalStatus" :current-step="v.currentStepOrder" :total-steps="v.totalSteps" />
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn v-if="v.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Recruitment.Submit')" icon="mdi-send-outline" size="small" variant="text" color="primary" @click="openAction(v, 'submit')" />
                    <v-btn v-if="v.approvalStatus === 'Pending' && v.canCurrentUserApprove" icon="mdi-check-circle-outline" size="small" variant="text" color="success" @click="openAction(v, 'approve')" />
                    <v-btn v-if="v.approvalStatus === 'Pending' && v.canCurrentUserApprove" icon="mdi-close-circle-outline" size="small" variant="text" color="error" @click="openAction(v, 'reject')" />
                    <v-btn v-if="v.approvalStatus === 'Approved' && authStore.hasPermission('Hris.Recruitment.Void')" icon="mdi-cancel" size="small" variant="text" color="warning" @click="openAction(v, 'void')" />
                    <v-btn v-if="v.approvalInstanceId" icon="mdi-timeline-clock-outline" size="small" variant="text" @click="selectedInstanceId = v.approvalInstanceId; timelineOpen = true" />
                    <v-btn v-if="v.approvalStatus === 'Draft'" icon="mdi-delete-outline" size="small" variant="text" color="error" @click="deleteVacancy(v.id)" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Create Vacancy Dialog -->
    <v-dialog v-model="vacDialog" max-width="600">
      <v-card>
        <v-card-title class="pa-5 pb-2">New Job Requisition / Vacancy</v-card-title>
        <v-card-text class="pt-3">
          <v-row>
            <v-col cols="12" sm="6"><v-select v-model="vacForm.companyId" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="vacForm.departmentId" :items="org?.departments ?? []" item-title="name" item-value="id" label="Department" /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="vacForm.positionId" :items="jobs?.positions ?? []" item-title="name" item-value="id" label="Position" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="vacForm.title" label="Vacancy Title" placeholder="e.g. Backend Engineer" /></v-col>
            <v-col cols="6" sm="4"><v-text-field v-model.number="vacForm.headcountNeeded" label="Headcount" type="number" min="1" /></v-col>
            <v-col cols="6" sm="4"><v-select v-model="vacForm.employmentType" :items="['Permanent', 'Contract', 'Intern']" label="Type" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="vacForm.targetHireDate" label="Target Date" type="date" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="vacForm.salaryRangeMin" label="Min Salary (IDR)" type="number" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="vacForm.salaryRangeMax" label="Max Salary (IDR)" type="number" /></v-col>
            <v-col cols="12"><v-textarea v-model="vacForm.description" label="Role Description" rows="2" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="vacDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="saveVacancy(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveVacancy(true)">Submit Now</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Add Candidate Dialog -->
    <v-dialog v-model="appDialog" max-width="520">
      <v-card>
        <v-card-title class="pa-5 pb-2">Add Candidate to Pipeline</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="appForm.jobVacancyId" :items="openVacancies" item-title="title" item-value="id" label="Open Vacancy" class="mb-3" />
          <v-text-field v-model="appForm.fullName" label="Candidate Full Name" class="mb-3" />
          <v-row>
            <v-col cols="6"><v-text-field v-model="appForm.email" label="Email" /></v-col>
            <v-col cols="6"><v-text-field v-model="appForm.phoneNumber" label="Phone" /></v-col>
            <v-col cols="6"><v-select v-model="appForm.source" :items="['LinkedIn', 'JobStreet', 'Referral', 'CareerPortal']" label="Source" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="appForm.expectedSalary" label="Expected Salary" type="number" /></v-col>
          </v-row>
          <v-textarea v-model="appForm.notes" label="Notes" rows="2" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="appDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveApplicant">Add Candidate</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Move Stage Dialog -->
    <v-dialog v-model="stageDialog" max-width="480">
      <v-card>
        <v-card-title class="pa-5 pb-2">Move Pipeline Stage — {{ stageTarget?.fullName }}</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="stageForm.targetStageId" :items="data.stages" item-title="name" item-value="id" label="Target Stage" class="mb-3" />
          <v-row>
            <v-col cols="6"><v-text-field v-model.number="stageForm.ratingScore" label="Rating (1-5)" type="number" min="1" max="5" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="stageForm.offeredSalary" label="Offered Salary (IDR)" type="number" /></v-col>
          </v-row>
          <v-textarea v-model="stageForm.notes" label="Interview / Stage Notes" rows="2" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="stageDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="confirmMoveStage">Update Stage</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Hire & Convert Dialog -->
    <v-dialog v-model="hireDialog" max-width="480">
      <v-card>
        <v-card-title class="pa-5 pb-2">Hire &amp; Convert to Employee</v-card-title>
        <v-card-text class="pt-3">
          <v-alert type="success" variant="tonal" density="compact" class="mb-4">
            Converting <strong>{{ hireTarget?.fullName }}</strong> will automatically create their Core HR Employee Profile, Primary Employment, and Payroll Compensation record.
          </v-alert>
          <v-text-field v-model="hireForm.employeeNo" label="New Employee No (NIK Karyawan)" class="mb-3" />
          <v-text-field v-model="hireForm.joinDate" label="Join Date" type="date" class="mb-3" />
          <v-text-field v-model.number="hireForm.initialBasicSalary" label="Initial Basic Salary (IDR)" type="number" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="hireDialog = false">Cancel</v-btn>
          <v-btn color="success" :loading="saving" @click="confirmHire">Confirm Hire &amp; Onboard</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Action Dialog -->
    <v-dialog v-model="actionDialog" max-width="440">
      <v-card>
        <v-card-title class="pa-5 pb-2 text-capitalize">{{ actionType }} Vacancy</v-card-title>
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
