<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type { TrainingEnrollmentItem, TrainingOverview } from '@/types/hrisTalent'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const activeTab = ref('enrollments')
const companyFilter = ref<string | null>(null)
const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const data = ref<TrainingOverview>({
  courses: [],
  sessions: [],
  enrollments: [],
  enrollmentCounts: { draft: 0, pending: 0, approved: 0, rejected: 0, void: 0 },
  menuRequiresApproval: true,
  menuApprovalStepsCount: 1,
})

// Enroll Modal
const enrollDialog = ref(false)
const enrollForm = ref({ trainingSessionId: '', employeeId: '', notes: '' })

// Complete & Certify Modal
const completeDialog = ref(false)
const completeTarget = ref<TrainingEnrollmentItem | null>(null)
const completeForm = ref({ assessmentScore: 90, certificateNo: '' })

// Workflow Action Modal
const actionDialog = ref(false)
const actionType = ref<'submit' | 'approve' | 'reject' | 'void'>('submit')
const actionTarget = ref<TrainingEnrollmentItem | null>(null)
const actionRemarks = ref('')
const actionLoading = ref(false)
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const formatIdr = (val: number) =>
  new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val || 0)

const fetchOverview = async () => {
  loading.value = true
  try {
    const res = await api.get<ApiResponse<TrainingOverview>>('/hris/training', {
      params: { companyId: companyFilter.value || undefined },
    })
    data.value = res.data.data
    if (data.value.sessions.length && !enrollForm.value.trainingSessionId) {
      enrollForm.value.trainingSessionId = data.value.sessions[0].id
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load training LMS data', 'error')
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
    await api.post('/hris/training/enrollments', { ...enrollForm.value, submitImmediately })
    snackbar.notify(submitImmediately ? 'Training request submitted for approval.' : 'Saved as Draft.')
    enrollDialog.value = false
    enrollForm.value.notes = ''
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Enrollment failed', 'error')
  } finally {
    saving.value = false
  }
}

const openComplete = (e: TrainingEnrollmentItem) => {
  completeTarget.value = e
  completeForm.value = { assessmentScore: 92, certificateNo: `CERT-2026-${Math.floor(1000 + Math.random() * 9000)}` }
  completeDialog.value = true
}

const confirmComplete = async () => {
  if (!completeTarget.value) return
  saving.value = true
  try {
    await api.post(`/hris/training/enrollments/${completeTarget.value.id}/complete`, completeForm.value)
    snackbar.notify('Training marked Completed & Certificate issued!', 'success')
    completeDialog.value = false
    await fetchOverview()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to complete training', 'error')
  } finally {
    saving.value = false
  }
}

const openAction = (e: TrainingEnrollmentItem, type: 'submit' | 'approve' | 'reject' | 'void') => {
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
    const res = await api.post(`/hris/training/enrollments/${actionTarget.value.id}/${actionType.value}`, {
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

watch(companyFilter, fetchOverview)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchOverview()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Training &amp; Learning Management (LMS)</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Course catalog, scheduled training batches, approvable employee enrollments, and certification issuance.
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
          v-if="authStore.hasPermission('Hris.Training.Manage')"
          color="primary"
          prepend-icon="mdi-school-outline"
          @click="enrollDialog = true"
        >
          Enroll Employee
        </v-btn>
      </div>
    </div>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="enrollments" prepend-icon="mdi-account-school-outline">
          Enrollments ({{ data.enrollments.length }})
        </v-tab>
        <v-tab value="sessions" prepend-icon="mdi-calendar-clock-outline">
          Scheduled Sessions ({{ data.sessions.length }})
        </v-tab>
        <v-tab value="courses" prepend-icon="mdi-book-open-variant-outline">
          Course Catalog ({{ data.courses.length }})
        </v-tab>
      </v-tabs>

      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <v-window-item value="enrollments">
          <v-table hover>
            <thead>
              <tr>
                <th>Enrollment &amp; Employee</th>
                <th>Course &amp; Session</th>
                <th class="text-right">Est. Cost</th>
                <th>Attendance / Certificate</th>
                <th>Status</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="e in data.enrollments" :key="e.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ e.employeeName }} ({{ e.employeeNo }})</div>
                  <div class="text-caption text-medium-emphasis">{{ e.documentNumber }} • {{ e.companyName }}</div>
                </td>
                <td>
                  <div class="font-weight-medium">{{ e.courseTitle }}</div>
                  <div class="text-caption text-medium-emphasis">{{ e.sessionCode }} • Starts {{ e.sessionStartDate.slice(0, 10) }}</div>
                </td>
                <td class="text-right font-weight-medium">{{ formatIdr(e.estimatedCost) }}</td>
                <td>
                  <v-chip :color="e.attendanceStatus === 'Completed' ? 'success' : e.attendanceStatus === 'Enrolled' ? 'info' : 'secondary'" size="x-small" variant="tonal">
                    {{ e.attendanceStatus }}
                  </v-chip>
                  <div v-if="e.certificateNo" class="text-caption text-success font-weight-bold mt-1">
                    {{ e.certificateNo }} (Score {{ e.assessmentScore }})
                  </div>
                </td>
                <td>
                  <ApprovalStatusChip :status="e.approvalStatus" :current-step="e.currentStepOrder" :total-steps="e.totalSteps" />
                </td>
                <td class="text-right">
                  <div class="d-flex justify-end ga-1">
                    <v-btn
                      v-if="e.approvalStatus === 'Approved' && e.attendanceStatus !== 'Completed' && authStore.hasPermission('Hris.Training.Manage')"
                      size="small" variant="tonal" color="success" prepend-icon="mdi-certificate-outline"
                      @click="openComplete(e)"
                    >
                      Certify
                    </v-btn>
                    <v-btn v-if="e.approvalStatus === 'Draft' && authStore.hasPermission('Hris.Training.Submit')" icon="mdi-send-outline" size="small" variant="text" color="primary" @click="openAction(e, 'submit')" />
                    <v-btn v-if="e.approvalStatus === 'Pending' && e.canCurrentUserApprove" icon="mdi-check-circle-outline" size="small" variant="text" color="success" @click="openAction(e, 'approve')" />
                    <v-btn v-if="e.approvalStatus === 'Pending' && e.canCurrentUserApprove" icon="mdi-close-circle-outline" size="small" variant="text" color="error" @click="openAction(e, 'reject')" />
                    <v-btn v-if="e.approvalStatus === 'Approved' && authStore.hasPermission('Hris.Training.Void')" icon="mdi-cancel" size="small" variant="text" color="warning" @click="openAction(e, 'void')" />
                    <v-btn v-if="e.approvalInstanceId" icon="mdi-timeline-clock-outline" size="small" variant="text" @click="selectedInstanceId = e.approvalInstanceId; timelineOpen = true" />
                  </div>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="sessions">
          <v-table hover>
            <thead>
              <tr><th>Session &amp; Course</th><th>Company &amp; Trainer</th><th>Schedule &amp; Venue</th><th>Seats</th><th class="text-right">Cost / Pax</th></tr>
            </thead>
            <tbody>
              <tr v-for="s in data.sessions" :key="s.id">
                <td class="py-2">
                  <div class="font-weight-bold">{{ s.courseTitle }}</div>
                  <div class="text-caption text-medium-emphasis">{{ s.sessionCode }} ({{ s.courseCode }})</div>
                </td>
                <td>
                  <div>{{ s.companyName }}</div>
                  <div class="text-caption text-medium-emphasis">Trainer: {{ s.trainerName }}</div>
                </td>
                <td>
                  <div>{{ s.startDate.slice(0, 10) }} → {{ s.endDate.slice(0, 10) }}</div>
                  <div class="text-caption text-medium-emphasis">{{ s.locationOrUrl }}</div>
                </td>
                <td>
                  <v-chip size="small" color="primary" variant="tonal">{{ s.enrolledCount }} / {{ s.maxParticipants }}</v-chip>
                </td>
                <td class="text-right font-weight-medium">{{ formatIdr(s.costPerParticipant) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="courses">
          <v-table hover>
            <thead>
              <tr><th>Code &amp; Title</th><th>Category &amp; Provider</th><th>Duration</th><th class="text-right">Cost / Pax</th></tr>
            </thead>
            <tbody>
              <tr v-for="c in data.courses" :key="c.id">
                <td class="py-2">
                  <div class="d-flex align-center ga-2">
                    <span class="font-weight-bold">{{ c.title }}</span>
                    <v-chip v-if="c.isMandatory" size="x-small" color="error" variant="tonal">MANDATORY</v-chip>
                  </div>
                  <div class="text-caption text-medium-emphasis">{{ c.code }} • {{ c.description }}</div>
                </td>
                <td>
                  <v-chip size="x-small" color="info" variant="tonal" class="mr-1">{{ c.category }}</v-chip>
                  <span class="text-caption">{{ c.provider }}</span>
                </td>
                <td>{{ c.durationHours }} hours</td>
                <td class="text-right font-weight-bold">{{ formatIdr(c.costPerParticipant) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Enroll Modal -->
    <v-dialog v-model="enrollDialog" max-width="500">
      <v-card>
        <v-card-title class="pa-5 pb-2">Enroll Employee in Training</v-card-title>
        <v-card-text class="pt-3">
          <v-select v-model="enrollForm.trainingSessionId" :items="data.sessions" item-title="courseTitle" item-value="id" label="Training Session" class="mb-3" />
          <v-select v-model="enrollForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
          <v-textarea v-model="enrollForm.notes" label="Learning Objective / Notes" rows="2" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="enrollDialog = false">Cancel</v-btn>
          <v-btn color="secondary" variant="tonal" :loading="saving" @click="saveEnrollment(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveEnrollment(true)">Submit Now</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Complete & Certify Modal -->
    <v-dialog v-model="completeDialog" max-width="440">
      <v-card>
        <v-card-title class="pa-5 pb-2">Complete Training &amp; Issue Certificate</v-card-title>
        <v-card-text class="pt-3">
          <v-text-field v-model.number="completeForm.assessmentScore" label="Assessment Score (0-100)" type="number" min="0" max="100" class="mb-3" />
          <v-text-field v-model="completeForm.certificateNo" label="Certificate Number" />
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="completeDialog = false">Cancel</v-btn>
          <v-btn color="success" :loading="saving" @click="confirmComplete">Issue Certificate</v-btn>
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
