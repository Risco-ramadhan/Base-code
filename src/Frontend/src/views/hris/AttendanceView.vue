<script setup lang="ts">
import { ref, onMounted, onUnmounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type {
  AttendanceCorrectionItem,
  AttendanceCorrectionListResult,
  DailyAttendanceDto,
  MyTodayAttendanceDto,
} from '@/types/hrisTimeLeave'

const snackbar = useSnackbarStore()

const activeTab = ref('daily')
const liveClock = ref(new Date().toLocaleTimeString())
let clockTimer: number | null = null

const todayInfo = ref<MyTodayAttendanceDto | null>(null)
const clocking = ref(false)

const loading = ref(false)
const dailyItems = ref<DailyAttendanceDto[]>([])
const dailyTotal = ref(0)
const page = ref(1)
const pageSize = ref(15)
const companyFilter = ref<string | null>(null)
const statusFilter = ref<string | null>(null)
const search = ref('')

const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])

// Corrections state
const corrections = ref<AttendanceCorrectionItem[]>([])
const corrTotal = ref(0)
const corrDialog = ref(false)
const corrForm = ref({ employeeId: '', workDate: new Date().toISOString().slice(0, 10), requestedInTime: '08:30', requestedOutTime: '17:30', reason: '' })
const savingCorr = ref(false)
const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const dailyHeaders = [
  { title: 'Employee', key: 'employeeName', sortable: false },
  { title: 'Work Date & Shift', key: 'workDate', sortable: false },
  { title: 'Clock In / Out', key: 'actualIn', sortable: false },
  { title: 'Work / Late / OT', key: 'workMinutes', sortable: false },
  { title: 'Status & Geofence', key: 'attendanceStatus', sortable: false },
]

const corrHeaders = [
  { title: 'Document & Employee', key: 'documentNumber', sortable: false },
  { title: 'Date & Requested Time', key: 'workDate', sortable: false },
  { title: 'Reason', key: 'reason', sortable: false },
  { title: 'Status', key: 'approvalStatus', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const statusColor = (status: string) => {
  if (status === 'Present') return 'success'
  if (status === 'Late') return 'warning'
  if (status === 'Leave') return 'info'
  if (status === 'Absent') return 'error'
  return 'secondary'
}

const fmtTime = (iso?: string | null) => (iso ? new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '—')

const fetchToday = async () => {
  const { data } = await api.get<ApiResponse<MyTodayAttendanceDto>>('/hris/attendance/today')
  todayInfo.value = data.data
}

const fetchDaily = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PagedResponse<DailyAttendanceDto>>>('/hris/attendance/daily', {
      params: {
        companyId: companyFilter.value || undefined,
        status: statusFilter.value || undefined,
        search: search.value || undefined,
        page: page.value,
        pageSize: pageSize.value,
      },
    })
    dailyItems.value = data.data.items
    dailyTotal.value = data.data.totalCount
  } finally {
    loading.value = false
  }
}

const fetchCorrections = async () => {
  const { data } = await api.get<ApiResponse<AttendanceCorrectionListResult>>('/hris/attendance/corrections', {
    params: { companyId: companyFilter.value || undefined, page: 1, pageSize: 20 },
  })
  corrections.value = data.data.pageData.items
  corrTotal.value = data.data.pageData.totalCount
}

const doClock = async (logType: 'ClockIn' | 'ClockOut') => {
  clocking.value = true
  try {
    await api.post('/hris/attendance/clock', {
      employeeId: todayInfo.value?.employeeId || null,
      logType,
      latitude: todayInfo.value?.locationLatitude ?? -6.2248,
      longitude: todayInfo.value?.locationLongitude ?? 106.8091,
      source: 'WebESS',
      notes: `${logType} via Materio ESS`,
    })
    snackbar.notify(`${logType} recorded successfully!`)
    await Promise.all([fetchToday(), fetchDaily()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Clock failed', 'error')
  } finally {
    clocking.value = false
  }
}

const saveCorrection = async (submitImmediately: boolean) => {
  savingCorr.value = true
  try {
    await api.post('/hris/attendance/corrections', {
      employeeId: corrForm.value.employeeId || todayInfo.value?.employeeId,
      workDate: corrForm.value.workDate,
      requestedIn: `${corrForm.value.workDate}T${corrForm.value.requestedInTime}:00`,
      requestedOut: `${corrForm.value.workDate}T${corrForm.value.requestedOutTime}:00`,
      reason: corrForm.value.reason,
      submitImmediately,
    })
    snackbar.notify(submitImmediately ? 'Correction submitted for approval!' : 'Correction saved as Draft.')
    corrDialog.value = false
    await fetchCorrections()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create correction', 'error')
  } finally {
    savingCorr.value = false
  }
}

const actCorrection = async (item: AttendanceCorrectionItem, action: 'submit' | 'approve' | 'reject') => {
  const remarks = action === 'reject' ? window.prompt('Rejection reason (mandatory):') : ''
  if (action === 'reject' && !remarks) return
  try {
    await api.post(`/hris/attendance/corrections/${item.id}/${action}`, { remarks })
    snackbar.notify(`Correction ${action}d.`)
    await Promise.all([fetchCorrections(), fetchDaily()])
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Action failed', 'error')
  }
}

watch([companyFilter, statusFilter], () => {
  page.value = 1
  fetchDaily()
  fetchCorrections()
})

onMounted(async () => {
  clockTimer = window.setInterval(() => {
    liveClock.value = new Date().toLocaleTimeString()
  }, 1000)

  const [orgRes, empRes] = await Promise.all([
    api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
  ])
  org.value = orgRes.data.data
  employees.value = empRes.data.data.items
  await Promise.all([fetchToday(), fetchDaily(), fetchCorrections()])
})

onUnmounted(() => {
  if (clockTimer) clearInterval(clockTimer)
})
</script>

<template>
  <div>
    <!-- Live ESS Clock-In / Clock-Out Banner Card -->
    <v-card class="materio-card pa-6 mb-5">
      <div class="d-flex flex-wrap align-center justify-space-between ga-4">
        <div>
          <div class="d-flex align-center ga-2 mb-1">
            <v-chip size="small" color="primary" variant="tonal" prepend-icon="mdi-fingerprint">Live ESS Attendance</v-chip>
            <v-chip v-if="todayInfo?.workLocationName" size="small" color="info" variant="tonal" prepend-icon="mdi-map-marker-radius">
              {{ todayInfo.workLocationName }} ({{ todayInfo.geofenceRadiusMeters }}m)
            </v-chip>
          </div>
          <div class="text-h5 font-weight-bold mt-2">
            {{ todayInfo?.employeeName || 'Link ESS Employee to Clock In' }}
            <span class="text-primary ms-2">{{ liveClock }}</span>
          </div>
          <div class="text-body-2 text-medium-emphasis mt-1">
            Shift: <strong>{{ todayInfo?.shiftName || 'Regular Office' }}</strong> ({{ todayInfo?.shiftHours || '08:30 - 17:30' }}) •
            Today In: <strong>{{ fmtTime(todayInfo?.todayRecord?.actualIn) }}</strong> •
            Out: <strong>{{ fmtTime(todayInfo?.todayRecord?.actualOut) }}</strong>
          </div>
        </div>

        <div class="d-flex flex-wrap ga-2">
          <v-btn
            v-can="'Hris.Attendance.Clock'"
            color="success"
            size="large"
            prepend-icon="mdi-login-variant"
            :loading="clocking"
            :disabled="!todayInfo?.employeeId"
            @click="doClock('ClockIn')"
          >
            Clock In
          </v-btn>
          <v-btn
            v-can="'Hris.Attendance.Clock'"
            color="warning"
            size="large"
            prepend-icon="mdi-logout-variant"
            :loading="clocking"
            :disabled="!todayInfo?.employeeId"
            @click="doClock('ClockOut')"
          >
            Clock Out
          </v-btn>
          <v-btn
            v-can="'Hris.Attendance.Correct'"
            variant="tonal"
            color="primary"
            size="large"
            prepend-icon="mdi-calendar-edit-outline"
            @click="corrForm.employeeId = todayInfo?.employeeId || employees[0]?.id || ''; corrDialog = true"
          >
            Request Correction
          </v-btn>
        </div>
      </div>
    </v-card>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2">
        <v-tab value="daily" prepend-icon="mdi-calendar-clock">Daily Attendance Monitor ({{ dailyTotal }})</v-tab>
        <v-tab value="corrections" prepend-icon="mdi-file-document-edit-outline">Attendance Corrections ({{ corrTotal }})</v-tab>
      </v-tabs>
      <v-divider />

      <v-window v-model="activeTab">
        <v-window-item value="daily">
          <div class="pa-5">
            <v-row dense>
              <v-col cols="12" md="4">
                <v-text-field v-model="search" placeholder="Search employee name / NIK..." prepend-inner-icon="mdi-magnify" hide-details clearable @keyup.enter="fetchDaily" />
              </v-col>
              <v-col cols="12" sm="6" md="3">
                <v-select v-model="companyFilter" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" clearable hide-details />
              </v-col>
              <v-col cols="12" sm="6" md="3">
                <v-select v-model="statusFilter" :items="['Present', 'Late', 'Leave', 'Absent']" label="Status" clearable hide-details />
              </v-col>
              <v-col cols="12" md="2" class="d-flex align-center">
                <v-btn block variant="tonal" color="primary" @click="fetchDaily">Filter</v-btn>
              </v-col>
            </v-row>
          </div>
          <v-divider />

          <v-data-table-server
            v-model:items-per-page="pageSize"
            v-model:page="page"
            :headers="dailyHeaders"
            :items="dailyItems"
            :items-length="dailyTotal"
            :loading="loading"
            @update:options="fetchDaily"
          >
            <template #item.employeeName="{ item }">
              <div class="py-2">
                <div class="text-body-2 font-weight-semibold">{{ item.employeeName }}</div>
                <div class="text-caption text-medium-emphasis">{{ item.employeeNo }} • {{ item.companyName }}</div>
              </div>
            </template>

            <template #item.workDate="{ item }">
              <div class="font-weight-medium">{{ new Date(item.workDate).toLocaleDateString() }}</div>
              <div class="text-caption text-medium-emphasis">{{ item.shiftCode || 'Regular' }}</div>
            </template>

            <template #item.actualIn="{ item }">
              <div class="text-body-2 font-weight-semibold">{{ fmtTime(item.actualIn) }} → {{ fmtTime(item.actualOut) }}</div>
              <div v-if="item.notes" class="text-caption text-medium-emphasis text-truncate" style="max-width: 220px">{{ item.notes }}</div>
            </template>

            <template #item.workMinutes="{ item }">
              <div class="text-caption">
                Work: <strong>{{ (item.workMinutes / 60).toFixed(1) }}h</strong>
                <span v-if="item.lateMinutes > 0" class="text-warning ms-2">Late: {{ item.lateMinutes }}m</span>
                <span v-if="item.overtimeMinutes > 0" class="text-info ms-2">OT: {{ (item.overtimeMinutes / 60).toFixed(1) }}h</span>
              </div>
            </template>

            <template #item.attendanceStatus="{ item }">
              <div class="d-flex align-center ga-1">
                <v-chip size="small" :color="statusColor(item.attendanceStatus)" variant="tonal" class="font-weight-semibold">
                  {{ item.attendanceStatus }}
                </v-chip>
                <v-chip size="x-small" :color="item.isWithinGeofence ? 'success' : 'error'" variant="outlined">
                  {{ item.isWithinGeofence ? 'In Zone' : 'Outside' }}
                </v-chip>
              </div>
            </template>
          </v-data-table-server>
        </v-window-item>

        <v-window-item value="corrections" class="pa-5">
          <v-data-table :headers="corrHeaders" :items="corrections">
            <template #item.documentNumber="{ item }">
              <div class="font-weight-bold text-primary">{{ item.documentNumber }}</div>
              <div class="text-caption">{{ item.employeeName }} ({{ item.employeeNo }})</div>
            </template>
            <template #item.workDate="{ item }">
              <div>{{ new Date(item.workDate).toLocaleDateString() }}</div>
              <div class="text-caption text-medium-emphasis">{{ fmtTime(item.requestedIn) }} → {{ fmtTime(item.requestedOut) }}</div>
            </template>
            <template #item.approvalStatus="{ item }">
              <ApprovalStatusChip :status="item.approvalStatus" :current-step="item.currentStepOrder" :total-steps="item.totalSteps" />
            </template>
            <template #item.actions="{ item }">
              <div class="d-flex justify-end ga-1">
                <v-btn v-if="item.approvalStatus === 'Draft'" size="small" color="primary" variant="tonal" @click="actCorrection(item, 'submit')">Submit</v-btn>
                <v-btn v-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove" size="small" color="success" variant="tonal" @click="actCorrection(item, 'approve')">Approve</v-btn>
                <v-btn v-if="item.approvalStatus === 'Pending' && item.canCurrentUserApprove" size="small" color="error" variant="tonal" @click="actCorrection(item, 'reject')">Reject</v-btn>
                <v-btn v-if="item.approvalInstanceId" icon size="small" variant="text" color="info" @click="selectedInstanceId = item.approvalInstanceId; timelineOpen = true">
                  <v-icon size="18">mdi-timeline-text-outline</v-icon>
                </v-btn>
              </div>
            </template>
          </v-data-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Create Attendance Correction Dialog -->
    <v-dialog v-model="corrDialog" max-width="520" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Request Attendance Correction</div>
        <v-select v-model="corrForm.employeeId" :items="employees" item-title="fullName" item-value="id" label="Employee" class="mb-3" />
        <v-text-field v-model="corrForm.workDate" label="Work Date" type="date" class="mb-3" />
        <v-row dense>
          <v-col cols="6"><v-text-field v-model="corrForm.requestedInTime" label="Actual In (HH:mm)" /></v-col>
          <v-col cols="6"><v-text-field v-model="corrForm.requestedOutTime" label="Actual Out (HH:mm)" /></v-col>
        </v-row>
        <v-textarea v-model="corrForm.reason" label="Reason (e.g. Forgot to clock out)" rows="2" class="mt-2" />
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="corrDialog = false">Cancel</v-btn>
          <v-btn variant="tonal" color="primary" :loading="savingCorr" @click="saveCorrection(false)">Save Draft</v-btn>
          <v-btn color="primary" :loading="savingCorr" @click="saveCorrection(true)">Submit</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" @acted="fetchCorrections(); fetchDaily()" />
  </div>
</template>
