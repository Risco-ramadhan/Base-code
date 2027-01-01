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
  AttendanceCorrectionItem,
  AttendanceStatusCounts,
  DailyAttendanceListResult,
  DailyInspectorData,
  DailySummaryItem,
  PagedResponse,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const activeTab = ref<'daily' | 'corrections'>('daily')
const loading = ref(false)
const acting = ref(false)

const todayIso = new Date().toISOString().slice(0, 10)
const weekAgoIso = new Date(Date.now() - 6 * 86400000).toISOString().slice(0, 10)
const fromDate = ref(weekAgoIso)
const toDate = ref(todayIso)
const statusFilter = ref('')

const summaries = ref<DailySummaryItem[]>([])
const counts = ref<AttendanceStatusCounts>({
  total: 0, present: 0, late: 0, absent: 0, onLeave: 0, incomplete: 0, anomalies: 0,
})
const corrections = ref<AttendanceCorrectionItem[]>([])

const canManage = computed(() => authStore.hasPermission('Hris.Time.ManageAttendance'))
const canLock = computed(() => authStore.hasPermission('Hris.Time.LockAttendance'))
const canActApproval = computed(() => authStore.hasPermission('Workflow.Approvals.Act'))

// Slide-Over Inspector
const inspectorOpen = ref(false)
const inspectorLoading = ref(false)
const inspector = ref<DailyInspectorData | null>(null)

// Web Clock-In / Clock-Out Dialog (ESS / Mobile Ready)
const punchDialog = ref(false)
const punchDirection = ref<'In' | 'Out'>('In')
const punchNotes = ref('')

// Correction Request Dialog
const correctionDialog = ref(false)
const corrForm = ref({
  workDate: todayIso,
  checkInLocal: '08:30',
  checkOutLocal: '17:30',
  reason: '',
})

// Approval action dialog
const actDialog = ref(false)
const actTarget = ref<AttendanceCorrectionItem | null>(null)
const actDecision = ref<'Approve' | 'Reject'>('Approve')
const actComments = ref('')

const statusColor = (status: string) => {
  switch (status) {
    case 'Present': return 'rgb(var(--v-theme-success))'
    case 'Late': return '#B45309'
    case 'Absent': return 'rgb(var(--v-theme-error))'
    case 'OnLeave': return '#0369A1'
    case 'Incomplete': return '#64748B'
    case 'RestDay':
    case 'PublicHoliday': return '#94A3B8'
    default: return '#64748B'
  }
}

const approvalDot = (s: string) => {
  switch (s) {
    case 'Pending': return '#B45309'
    case 'Approved': return '#15803D'
    case 'Rejected': return '#DC2626'
    case 'Void': return '#64748B'
    default: return '#71717A'
  }
}

const fmtTime = (iso?: string | null) => {
  if (!iso) return '—'
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return '—'
  return d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', hour12: false })
}

const fmtHours = (minutes: number) => {
  const h = Math.floor(minutes / 60)
  const m = minutes % 60
  return `${h}h ${String(m).padStart(2, '0')}m`
}

const fetchDaily = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<DailyAttendanceListResult>>('/hris/attendance/daily', {
      params: {
        fromDate: fromDate.value,
        toDate: toDate.value,
        status: statusFilter.value || undefined,
        page: 1,
        pageSize: 60,
      },
    })
    summaries.value = data.data.pageData.items
    counts.value = data.data.counts
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load daily attendance'), 'error')
  } finally {
    loading.value = false
  }
}

const fetchCorrections = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PagedResponse<AttendanceCorrectionItem>>>('/hris/attendance/corrections', {
      params: { page: 1, pageSize: 30 },
    })
    corrections.value = data.data.items
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load corrections'), 'error')
  } finally {
    loading.value = false
  }
}

const refreshActive = async () => {
  if (activeTab.value === 'daily') await fetchDaily()
  else await fetchCorrections()
}

const openInspector = async (row: DailySummaryItem) => {
  inspectorOpen.value = true
  inspectorLoading.value = true
  inspector.value = null
  try {
    const { data } = await api.get<ApiResponse<DailyInspectorData>>('/hris/attendance/inspector', {
      params: { employeeId: row.employeeId, workDate: row.workDate },
    })
    inspector.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to inspect attendance logs'), 'error')
  } finally {
    inspectorLoading.value = false
  }
}

const submitWebPunch = async () => {
  acting.value = true
  try {
    const eventId = `WEB-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
    let latitude: number | null = null
    let longitude: number | null = null
    if (navigator.geolocation) {
      await new Promise<void>((resolve) => {
        navigator.geolocation.getCurrentPosition(
          (pos) => {
            latitude = Number(pos.coords.latitude.toFixed(6))
            longitude = Number(pos.coords.longitude.toFixed(6))
            resolve()
          },
          () => resolve(),
          { timeout: 2500 },
        )
      })
    }
    const { data } = await api.post('/hris/attendance/mobile/punch', {
      clientEventId: eventId,
      punchTimeUtc: new Date().toISOString(),
      punchDirection: punchDirection.value,
      latitude,
      longitude,
      gpsAccuracyMeters: null,
      isMockLocationSuspected: false,
      livenessScore: null,
      photoReferenceUrl: null,
      isOfflineSynced: false,
      notes: punchNotes.value.trim() || `Web clock-${punchDirection.value.toLowerCase()}`,
    })
    snackbar.notify(data.message || `Clock-${punchDirection.value} recorded.`)
    punchDialog.value = false
    punchNotes.value = ''
    await fetchDaily()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to record clock punch'), 'error')
  } finally {
    acting.value = false
  }
}

const recalculate = async () => {
  acting.value = true
  try {
    const { data } = await api.post<ApiResponse<number>>('/hris/attendance/recalculate', {
      fromDate: fromDate.value,
      toDate: toDate.value,
      reason: 'Manual HR recalculation',
    })
    snackbar.notify(data.message || `Recalculated ${data.data} record(s).`)
    await fetchDaily()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to recalculate attendance'), 'error')
  } finally {
    acting.value = false
  }
}

const lockPeriod = async () => {
  if (!confirm(`Lock attendance summaries from ${fromDate.value} to ${toDate.value} for payroll? Subsequent edits will generate delta adjustments.`)) return
  acting.value = true
  try {
    const { data } = await api.post<ApiResponse<number>>('/hris/attendance/lock', {
      fromDate: fromDate.value,
      toDate: toDate.value,
    })
    snackbar.notify(data.message || `Locked ${data.data} record(s).`)
    await fetchDaily()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to lock attendance period'), 'error')
  } finally {
    acting.value = false
  }
}

const toUtcIsoFromLocal = (dateIso: string, hhmm: string) => {
  if (!hhmm) return null
  const d = new Date(`${dateIso}T${hhmm}:00`)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}

const submitCorrection = async () => {
  if (!corrForm.value.reason.trim()) {
    snackbar.notify('Reason is required.', 'warning')
    return
  }
  acting.value = true
  try {
    await api.post('/hris/attendance/corrections', {
      employeeId: null,
      workDate: corrForm.value.workDate,
      requestedCheckInUtc: toUtcIsoFromLocal(corrForm.value.workDate, corrForm.value.checkInLocal),
      requestedCheckOutUtc: toUtcIsoFromLocal(corrForm.value.workDate, corrForm.value.checkOutLocal),
      reason: corrForm.value.reason.trim(),
      evidenceUrl: null,
      submitImmediately: true,
    })
    snackbar.notify('Correction request submitted.')
    correctionDialog.value = false
    corrForm.value.reason = ''
    activeTab.value = 'corrections'
    await fetchCorrections()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to submit correction'), 'error')
  } finally {
    acting.value = false
  }
}

const openDecision = (item: AttendanceCorrectionItem, decision: 'Approve' | 'Reject') => {
  actTarget.value = item
  actDecision.value = decision
  actComments.value = ''
  actDialog.value = true
}

const submitDecision = async () => {
  if (!actTarget.value) return
  acting.value = true
  try {
    await api.post(`/hris/attendance/corrections/${actTarget.value.id}/act`, {
      decision: actDecision.value,
      comments: actComments.value.trim() || null,
    })
    snackbar.notify(`Correction ${actDecision.value.toLowerCase()}d.`)
    actDialog.value = false
    await fetchCorrections()
    await fetchDaily()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to process decision'), 'error')
  } finally {
    acting.value = false
  }
}

onMounted(async () => {
  await Promise.all([fetchDaily(), fetchCorrections()])
})
</script>

<template>
  <div>
    <PageHeader
      title="Attendance"
      subtitle="Daily summaries, raw punch audit, geofence anomalies, payroll locking, and attendance corrections."
    >
      <template #actions>
        <v-btn variant="outlined" color="secondary" size="small" prepend-icon="mdi-clock-edit-outline" @click="correctionDialog = true">
          Request Correction
        </v-btn>
        <v-btn v-if="canManage" variant="outlined" color="secondary" size="small" prepend-icon="mdi-refresh" :loading="acting" @click="recalculate">
          Recalculate
        </v-btn>
        <v-btn v-if="canLock" variant="outlined" color="secondary" size="small" prepend-icon="mdi-lock-outline" :loading="acting" @click="lockPeriod">
          Lock Payroll
        </v-btn>
        <v-btn color="primary" size="small" prepend-icon="mdi-fingerprint" @click="punchDialog = true">
          Clock In / Out
        </v-btn>
      </template>
    </PageHeader>

    <!-- Unified KPI Strip -->
    <v-card class="eb-surface mb-4">
      <div class="d-flex flex-wrap">
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Records</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">{{ counts.total }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Present</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">{{ counts.present }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Late</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1" style="color: #B45309">{{ counts.late }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Absent</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1" style="color: rgb(var(--v-theme-error))">{{ counts.absent }}</div>
        </div>
        <div class="flex-grow-1 pa-4 border-e">
          <div class="text-caption text-medium-emphasis">Incomplete</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">{{ counts.incomplete }}</div>
        </div>
        <div class="flex-grow-1 pa-4">
          <div class="text-caption text-medium-emphasis">Anomalies</div>
          <div class="text-h6 font-weight-semibold eb-tabular mt-1">{{ counts.anomalies }}</div>
        </div>
      </div>
    </v-card>

    <v-card class="eb-surface">
      <div class="d-flex flex-wrap align-center justify-space-between ga-3 pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary" @update:model-value="refreshActive">
          <v-tab value="daily">Daily Summaries</v-tab>
          <v-tab value="corrections">Corrections ({{ corrections.length }})</v-tab>
        </v-tabs>

        <div v-if="activeTab === 'daily'" class="d-flex flex-wrap align-center ga-2">
          <v-text-field v-model="fromDate" type="date" label="From" density="compact" hide-details style="max-width: 150px" @change="fetchDaily" />
          <v-text-field v-model="toDate" type="date" label="To" density="compact" hide-details style="max-width: 150px" @change="fetchDaily" />
          <v-select
            v-model="statusFilter"
            :items="['', 'Present', 'Late', 'Absent', 'OnLeave', 'Incomplete', 'RestDay', 'PublicHoliday']"
            label="Status"
            density="compact"
            hide-details
            style="max-width: 150px"
            @update:model-value="fetchDaily"
          />
        </div>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <!-- Daily Summaries Table -->
      <template v-if="activeTab === 'daily'">
        <v-table v-if="summaries.length > 0">
          <thead>
            <tr>
              <th>Date</th>
              <th>Employee</th>
              <th>Shift</th>
              <th>Check In / Out</th>
              <th class="text-end">Worked</th>
              <th class="text-end">Late</th>
              <th class="text-end">OT Index</th>
              <th>Status</th>
              <th class="text-end">Inspect</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in summaries" :key="row.id">
              <td class="eb-mono text-caption text-no-wrap">{{ row.workDate }}</td>
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ row.employeeName }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ row.employeeNumber }} · {{ row.orgUnitName || '—' }}</div>
              </td>
              <td>
                <div class="eb-mono text-caption">{{ row.shiftCode || row.dayType }}</div>
                <div v-if="row.isLockedForPayroll" class="text-caption text-medium-emphasis">Locked</div>
              </td>
              <td class="eb-mono eb-tabular text-caption text-no-wrap">
                {{ fmtTime(row.actualCheckInUtc) }} — {{ fmtTime(row.actualCheckOutUtc) }}
              </td>
              <td class="text-end eb-tabular text-caption">{{ fmtHours(row.workedMinutes) }}</td>
              <td class="text-end eb-tabular text-caption" :style="row.lateMinutes > 0 ? 'color: #B45309' : ''">
                {{ row.lateMinutes > 0 ? `${row.lateMinutes}m` : '—' }}
              </td>
              <td class="text-end eb-tabular text-caption">
                <span v-if="row.overtimeIndexUnits > 0">{{ row.overtimeIndexUnits.toFixed(2) }}</span>
                <span v-else class="text-medium-emphasis">—</span>
              </td>
              <td>
                <div class="d-flex align-center flex-wrap ga-1">
                  <span class="eb-status-badge eb-status-badge--sm">
                    <span class="eb-status-dot" :style="{ backgroundColor: statusColor(row.attendanceStatus) }" />
                    <span>{{ row.attendanceStatus }}</span>
                  </span>
                  <span v-if="row.anomalyFlags.length > 0" class="eb-status-badge eb-status-badge--sm" style="color: #B45309">
                    {{ row.anomalyFlags.length }} flag
                  </span>
                </div>
              </td>
              <td class="text-end">
                <v-btn icon size="small" variant="text" title="Inspect raw punches & deltas" @click="openInspector(row)">
                  <v-icon size="17">mdi-magnify-expand</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState
          v-else-if="!loading"
          icon="mdi-clock-outline"
          title="No attendance records for this range"
          description="Click Recalculate to compute daily summaries from raw punches and schedules."
        />
      </template>

      <!-- Corrections Table -->
      <template v-else>
        <v-table v-if="corrections.length > 0">
          <thead>
            <tr>
              <th>Document</th>
              <th>Employee</th>
              <th>Work Date</th>
              <th>Requested Times</th>
              <th>Reason</th>
              <th>Status</th>
              <th class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="item in corrections" :key="item.id">
              <td class="eb-mono text-caption">{{ item.documentNumber }}</td>
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ item.employeeName }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ item.employeeNumber }}</div>
              </td>
              <td class="eb-mono text-caption">{{ item.workDate }}</td>
              <td class="eb-mono eb-tabular text-caption">
                {{ fmtTime(item.requestedCheckInUtc) }} — {{ fmtTime(item.requestedCheckOutUtc) }}
              </td>
              <td class="text-caption" style="max-width: 240px">{{ item.reason }}</td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">
                  <span class="eb-status-dot" :style="{ backgroundColor: approvalDot(item.approvalStatus) }" />
                  <span>{{ item.approvalStatus }}</span>
                </span>
              </td>
              <td class="text-end text-no-wrap">
                <template v-if="canActApproval && item.canCurrentUserApprove && item.approvalStatus === 'Pending'">
                  <v-btn size="x-small" variant="outlined" color="primary" class="me-1" @click="openDecision(item, 'Approve')">Approve</v-btn>
                  <v-btn size="x-small" variant="outlined" color="error" @click="openDecision(item, 'Reject')">Reject</v-btn>
                </template>
                <span v-else class="text-caption text-medium-emphasis">—</span>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState
          v-else-if="!loading"
          icon="mdi-clock-edit-outline"
          title="No attendance corrections"
          description="Submit a correction if you missed a punch or encountered a device sync issue."
          action-label="Request Correction"
          @action="correctionDialog = true"
        />
      </template>
    </v-card>

    <!-- Slide-Over Inspector Drawer -->
    <v-navigation-drawer v-model="inspectorOpen" location="right" temporary width="460">
      <div class="pa-5">
        <div class="d-flex align-center justify-space-between mb-4">
          <div>
            <div class="text-subtitle-1 font-weight-semibold">Attendance Inspector</div>
            <div v-if="inspector?.summary" class="eb-mono text-caption text-medium-emphasis">
              {{ inspector.summary.employeeNumber }} · {{ inspector.summary.workDate }}
            </div>
          </div>
          <v-btn icon variant="text" size="x-small" @click="inspectorOpen = false">
            <v-icon size="18">mdi-close</v-icon>
          </v-btn>
        </div>

        <v-progress-linear v-if="inspectorLoading" indeterminate color="primary" height="2" class="mb-4" />

        <template v-else-if="inspector?.summary">
          <div class="eb-surface pa-4 rounded mb-4">
            <div class="d-flex justify-space-between text-body-2 mb-2">
              <span class="text-medium-emphasis">Status</span>
              <span class="font-weight-medium">{{ inspector.summary.attendanceStatus }}</span>
            </div>
            <div class="d-flex justify-space-between text-body-2 mb-2">
              <span class="text-medium-emphasis">Shift / Day Type</span>
              <span class="eb-mono">{{ inspector.summary.shiftCode || inspector.summary.dayType }}</span>
            </div>
            <div class="d-flex justify-space-between text-body-2 mb-2">
              <span class="text-medium-emphasis">Worked / Late</span>
              <span class="eb-tabular">{{ fmtHours(inspector.summary.workedMinutes) }} / {{ inspector.summary.lateMinutes }}m</span>
            </div>
            <div class="d-flex justify-space-between text-body-2">
              <span class="text-medium-emphasis">Payroll Lock</span>
              <span>{{ inspector.summary.isLockedForPayroll ? 'Locked' : 'Open' }}</span>
            </div>
            <div v-if="inspector.summary.anomalyFlags.length > 0" class="mt-3 pt-3 border-t">
              <div class="text-caption font-weight-medium mb-1">Anomaly Flags</div>
              <div class="d-flex flex-wrap ga-1">
                <span v-for="flag in inspector.summary.anomalyFlags" :key="flag" class="eb-status-badge eb-status-badge--sm" style="color: #B45309">
                  {{ flag }}
                </span>
              </div>
            </div>
          </div>

          <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">
            Raw Punch Logs ({{ inspector.rawLogs.length }})
          </div>
          <div v-if="inspector.rawLogs.length === 0" class="text-caption text-medium-emphasis mb-4">
            No raw punch logs recorded in this shift window.
          </div>
          <div v-else class="d-flex flex-column ga-2 mb-4">
            <div v-for="log in inspector.rawLogs" :key="log.id" class="eb-surface pa-3 rounded">
              <div class="d-flex justify-space-between align-center">
                <span class="eb-mono text-caption font-weight-medium">{{ fmtTime(log.punchTimeUtc) }} · {{ log.punchDirection }}</span>
                <span class="eb-status-badge eb-status-badge--sm">{{ log.source }}</span>
              </div>
              <div class="text-caption text-medium-emphasis mt-1">
                <span v-if="log.deviceName">{{ log.deviceName }} · </span>
                <span v-if="log.distanceMeters !== null && log.distanceMeters !== undefined">
                  {{ log.distanceMeters }}m ({{ log.isWithinGeofence ? 'In geofence' : 'Outside geofence' }})
                </span>
                <span v-if="log.isOfflineSynced"> · Offline synced</span>
                <span v-if="log.isMockLocationSuspected" style="color: rgb(var(--v-theme-error))"> · Mock GPS suspected</span>
              </div>
            </div>
          </div>

          <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">
            Payroll-Lock Delta Adjustments ({{ inspector.deltas.length }})
          </div>
          <div v-if="inspector.deltas.length === 0" class="text-caption text-medium-emphasis">
            No retroactive delta adjustments recorded.
          </div>
          <div v-else class="d-flex flex-column ga-2">
            <div v-for="d in inspector.deltas" :key="d.id" class="eb-surface pa-3 rounded">
              <div class="text-caption font-weight-medium">{{ d.previousStatus }} → {{ d.newStatus }}</div>
              <div class="eb-tabular text-caption text-medium-emphasis mt-1">
                Worked Δ {{ d.deltaWorkedMinutes }}m · Late Δ {{ d.deltaLateMinutes }}m · OT Δ {{ d.deltaOvertimeIndexUnits }}
              </div>
              <div class="text-caption mt-1">{{ d.reason }}</div>
            </div>
          </div>
        </template>
      </div>
    </v-navigation-drawer>

    <!-- Web Clock In/Out Dialog -->
    <v-dialog v-model="punchDialog" max-width="420" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">Clock In / Out</div>
          <v-btn icon variant="text" size="x-small" @click="punchDialog = false">
            <v-icon size="18">mdi-close</v-icon>
          </v-btn>
        </div>
        <v-btn-toggle v-model="punchDirection" mandatory color="primary" class="w-100 mb-4" density="compact">
          <v-btn value="In" class="flex-grow-1">Clock In</v-btn>
          <v-btn value="Out" class="flex-grow-1">Clock Out</v-btn>
        </v-btn-toggle>
        <v-text-field v-model="punchNotes" label="Notes (optional)" placeholder="Working from HQ / site visit" class="mb-4" />
        <div class="d-flex justify-end ga-2">
          <v-btn variant="outlined" color="secondary" size="small" @click="punchDialog = false">Cancel</v-btn>
          <v-btn color="primary" size="small" :loading="acting" @click="submitWebPunch">Submit Punch</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Correction Request Dialog -->
    <v-dialog v-model="correctionDialog" max-width="480" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">Request Attendance Correction</div>
          <v-btn icon variant="text" size="x-small" @click="correctionDialog = false">
            <v-icon size="18">mdi-close</v-icon>
          </v-btn>
        </div>
        <v-form @submit.prevent="submitCorrection">
          <v-row dense>
            <v-col cols="12">
              <v-text-field v-model="corrForm.workDate" type="date" label="Work Date" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="corrForm.checkInLocal" type="time" label="Actual Check-In" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="corrForm.checkOutLocal" type="time" label="Actual Check-Out" />
            </v-col>
            <v-col cols="12">
              <v-textarea v-model="corrForm.reason" label="Reason" rows="2" required />
            </v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="correctionDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="acting">Submit</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Approval Decision Dialog -->
    <v-dialog v-model="actDialog" max-width="420" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-2">
          {{ actDecision }} Correction {{ actTarget?.documentNumber }}
        </div>
        <div class="text-caption text-medium-emphasis mb-4">
          {{ actTarget?.employeeName }} · {{ actTarget?.workDate }}
        </div>
        <v-textarea v-model="actComments" label="Comments (optional)" rows="2" class="mb-4" />
        <div class="d-flex justify-end ga-2">
          <v-btn variant="outlined" color="secondary" size="small" @click="actDialog = false">Cancel</v-btn>
          <v-btn :color="actDecision === 'Approve' ? 'primary' : 'error'" size="small" :loading="acting" @click="submitDecision">
            Confirm {{ actDecision }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>
  </div>
</template>
