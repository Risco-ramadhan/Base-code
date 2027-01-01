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
  HolidayItem,
  OvertimePolicyItem,
  RosterDayCell,
  RosterEmployeeRow,
  ShiftDefinitionItem,
  WorkScheduleItem,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()
const canManage = computed(() => authStore.hasPermission('Hris.Time.ManageShifts'))

const activeTab = ref<'roster' | 'shifts' | 'schedules' | 'holidays'>('roster')
const loading = ref(false)
const saving = ref(false)

const shifts = ref<ShiftDefinitionItem[]>([])
const schedules = ref<WorkScheduleItem[]>([])
const roster = ref<RosterEmployeeRow[]>([])
const holidays = ref<HolidayItem[]>([])
const otPolicies = ref<OvertimePolicyItem[]>([])

const todayIso = new Date().toISOString().slice(0, 10)
const rosterFrom = ref(todayIso)
const rosterTo = ref(new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10))

const dateHeaders = computed(() => roster.value[0]?.days.map((d) => d.workDate) ?? [])

// Shift Dialog
const shiftDialog = ref(false)
const shiftForm = ref({
  id: '' as string,
  code: '',
  name: '',
  shiftMode: 'Fixed',
  startTime: '08:30',
  endTime: '17:30',
  isCrossMidnight: false,
  requiredWorkMinutes: 480,
  breakMinutes: 60,
  lateGraceMinutes: 10,
  earlyLeaveGraceMinutes: 5,
  isNightShift: false,
  colorHex: '#1E3A5F',
  isActive: true,
})

// Holiday Dialog
const holidayDialog = ref(false)
const holidayForm = ref({
  holidayDate: todayIso,
  name: '',
  holidayType: 'National',
  reducesAnnualLeave: false,
})

// Roster Override Dialog
const overrideDialog = ref(false)
const overrideForm = ref({
  employeeId: '',
  employeeName: '',
  workDate: '',
  dayType: 'Workday',
  shiftDefinitionId: '' as string,
  reason: '',
})

const fetchAll = async () => {
  loading.value = true
  try {
    const [shRes, scRes, rosRes, holRes, otRes] = await Promise.all([
      api.get<ApiResponse<ShiftDefinitionItem[]>>('/hris/shifts'),
      api.get<ApiResponse<WorkScheduleItem[]>>('/hris/work-schedules'),
      api.get<ApiResponse<RosterEmployeeRow[]>>('/hris/roster', { params: { fromDate: rosterFrom.value, toDate: rosterTo.value } }),
      api.get<ApiResponse<HolidayItem[]>>('/hris/holidays'),
      api.get<ApiResponse<OvertimePolicyItem[]>>('/hris/overtime/policies').catch(() => null),
    ])
    shifts.value = shRes.data.data
    schedules.value = scRes.data.data
    roster.value = rosRes.data.data
    holidays.value = holRes.data.data
    if (otRes) otPolicies.value = otRes.data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load shift & roster data'), 'error')
  } finally {
    loading.value = false
  }
}

const fetchRoster = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<RosterEmployeeRow[]>>('/hris/roster', {
      params: { fromDate: rosterFrom.value, toDate: rosterTo.value },
    })
    roster.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load roster matrix'), 'error')
  } finally {
    loading.value = false
  }
}

const openNewShift = () => {
  shiftForm.value = {
    id: '', code: '', name: '', shiftMode: 'Fixed', startTime: '08:30', endTime: '17:30',
    isCrossMidnight: false, requiredWorkMinutes: 480, breakMinutes: 60, lateGraceMinutes: 10,
    earlyLeaveGraceMinutes: 5, isNightShift: false, colorHex: '#1E3A5F', isActive: true,
  }
  shiftDialog.value = true
}

const openEditShift = (s: ShiftDefinitionItem) => {
  shiftForm.value = {
    id: s.id, code: s.code, name: s.name, shiftMode: s.shiftMode, startTime: s.startTime, endTime: s.endTime,
    isCrossMidnight: s.isCrossMidnight, requiredWorkMinutes: s.requiredWorkMinutes, breakMinutes: s.breakMinutes,
    lateGraceMinutes: s.lateGraceMinutes, earlyLeaveGraceMinutes: s.earlyLeaveGraceMinutes,
    isNightShift: s.isNightShift, colorHex: s.colorHex, isActive: s.isActive,
  }
  shiftDialog.value = true
}

const saveShift = async () => {
  saving.value = true
  try {
    await api.post('/hris/shifts', {
      id: shiftForm.value.id || null,
      code: shiftForm.value.code,
      name: shiftForm.value.name,
      shiftMode: shiftForm.value.shiftMode,
      startTime: shiftForm.value.startTime,
      endTime: shiftForm.value.endTime,
      isCrossMidnight: shiftForm.value.isCrossMidnight,
      coreStartTime: null,
      coreEndTime: null,
      requiredWorkMinutes: Number(shiftForm.value.requiredWorkMinutes) || 480,
      breakMinutes: Number(shiftForm.value.breakMinutes) || 0,
      autoDeductBreakAfterMinutes: 300,
      checkInWindowBeforeMinutes: 180,
      checkOutWindowAfterMinutes: 360,
      lateGraceMinutes: Number(shiftForm.value.lateGraceMinutes) || 0,
      earlyLeaveGraceMinutes: Number(shiftForm.value.earlyLeaveGraceMinutes) || 0,
      halfDayThresholdMinutes: Math.floor((Number(shiftForm.value.requiredWorkMinutes) || 480) / 2),
      isNightShift: shiftForm.value.isNightShift,
      colorHex: shiftForm.value.colorHex,
      isActive: shiftForm.value.isActive,
    })
    snackbar.notify('Shift saved.')
    shiftDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save shift'), 'error')
  } finally {
    saving.value = false
  }
}

const deleteShift = async (s: ShiftDefinitionItem) => {
  if (!confirm(`Delete shift "${s.name}"?`)) return
  try {
    await api.delete(`/hris/shifts/${s.id}`)
    snackbar.notify('Shift deleted.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to delete shift'), 'error')
  }
}

const openOverride = (row: RosterEmployeeRow, cell: RosterDayCell) => {
  if (!canManage.value) return
  overrideForm.value = {
    employeeId: row.employeeId,
    employeeName: row.employeeName,
    workDate: cell.workDate,
    dayType: cell.dayType === 'PublicHoliday' ? 'Workday' : cell.dayType,
    shiftDefinitionId: cell.shiftDefinitionId || '',
    reason: '',
  }
  overrideDialog.value = true
}

const saveOverride = async () => {
  saving.value = true
  try {
    await api.post('/hris/roster/override', {
      employeeId: overrideForm.value.employeeId,
      workDate: overrideForm.value.workDate,
      dayType: overrideForm.value.dayType,
      shiftDefinitionId: overrideForm.value.dayType === 'RestDay' ? null : (overrideForm.value.shiftDefinitionId || null),
      sourceType: 'Manual',
      reason: overrideForm.value.reason.trim() || 'Manual roster override',
    })
    snackbar.notify('Roster override saved.')
    overrideDialog.value = false
    await fetchRoster()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save override'), 'error')
  } finally {
    saving.value = false
  }
}

const createHoliday = async () => {
  saving.value = true
  try {
    await api.post('/hris/holidays', {
      holidayDate: holidayForm.value.holidayDate,
      name: holidayForm.value.name,
      holidayType: holidayForm.value.holidayType,
      legalEntityId: null,
      workLocationId: null,
      reducesAnnualLeave: holidayForm.value.reducesAnnualLeave,
    })
    snackbar.notify('Holiday added.')
    holidayDialog.value = false
    holidayForm.value.name = ''
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to add holiday'), 'error')
  } finally {
    saving.value = false
  }
}

const deleteHoliday = async (h: HolidayItem) => {
  if (!confirm(`Delete holiday "${h.name}"?`)) return
  try {
    await api.delete(`/hris/holidays/${h.id}`)
    snackbar.notify('Holiday deleted.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to delete holiday'), 'error')
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Shifts & Roster"
      subtitle="Manage fixed and cross-midnight shifts, cyclic 3-shift rotations, daily overrides, and holidays."
    >
      <template #actions>
        <v-btn v-if="canManage && activeTab === 'holidays'" color="primary" size="small" prepend-icon="mdi-plus" @click="holidayDialog = true">
          Add Holiday
        </v-btn>
        <v-btn v-if="canManage && activeTab !== 'holidays'" color="primary" size="small" prepend-icon="mdi-plus" @click="openNewShift">
          New Shift
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface">
      <div class="d-flex flex-wrap align-center justify-space-between ga-3 pa-4 border-b">
        <v-tabs v-model="activeTab" density="compact" color="primary">
          <v-tab value="roster">Roster Matrix</v-tab>
          <v-tab value="shifts">Shifts ({{ shifts.length }})</v-tab>
          <v-tab value="schedules">Cyclic Schedules ({{ schedules.length }})</v-tab>
          <v-tab value="holidays">Holidays ({{ holidays.length }})</v-tab>
        </v-tabs>

        <div v-if="activeTab === 'roster'" class="d-flex align-center ga-2">
          <v-text-field v-model="rosterFrom" type="date" label="From" density="compact" hide-details style="max-width: 150px" @change="fetchRoster" />
          <v-text-field v-model="rosterTo" type="date" label="To" density="compact" hide-details style="max-width: 150px" @change="fetchRoster" />
        </div>
      </div>

      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <!-- Weekly Roster Matrix -->
      <template v-if="activeTab === 'roster'">
        <div v-if="roster.length > 0" style="overflow-x: auto">
          <v-table density="compact">
            <thead>
              <tr>
                <th style="min-width: 190px">Employee</th>
                <th>Pattern</th>
                <th v-for="dt in dateHeaders" :key="dt" class="text-center eb-mono text-caption text-no-wrap">
                  {{ dt.slice(5) }}
                </th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="row in roster" :key="row.employeeId">
                <td class="py-2">
                  <div class="text-body-2 font-weight-medium">{{ row.employeeName }}</div>
                  <div class="eb-mono text-caption text-medium-emphasis">{{ row.employeeNumber }}</div>
                </td>
                <td class="eb-mono text-caption text-medium-emphasis">{{ row.scheduleCode || '—' }}</td>
                <td v-for="cell in row.days" :key="cell.workDate" class="text-center px-1">
                  <button
                    type="button"
                    class="eb-status-badge eb-status-badge--sm"
                    :style="{
                      cursor: canManage ? 'pointer' : 'default',
                      borderColor: cell.isOverride ? 'rgb(var(--v-theme-primary))' : undefined,
                      minWidth: '72px',
                      justifyContent: 'center',
                    }"
                    :title="cell.holidayName || cell.shiftName || cell.dayType"
                    @click="openOverride(row, cell)"
                  >
                    <span
                      class="eb-status-dot"
                      :style="{
                        backgroundColor: cell.dayType === 'PublicHoliday'
                          ? '#DC2626'
                          : (cell.colorHex || '#94A3B8'),
                      }"
                    />
                    <span class="eb-mono">{{ cell.dayType === 'RestDay' ? 'OFF' : (cell.dayType === 'PublicHoliday' ? 'HOL' : (cell.shiftCode || 'WD')) }}</span>
                  </button>
                </td>
              </tr>
            </tbody>
          </v-table>
        </div>
        <EmptyState v-else-if="!loading" icon="mdi-calendar-blank-outline" title="No roster data available" description="Assign employees to work schedules to generate the roster matrix." />
      </template>

      <!-- Shift Definitions -->
      <template v-else-if="activeTab === 'shifts'">
        <v-table v-if="shifts.length > 0">
          <thead>
            <tr>
              <th>Shift</th>
              <th>Window</th>
              <th class="text-end">Required</th>
              <th class="text-end">Break</th>
              <th class="text-end">Late Grace</th>
              <th>Attributes</th>
              <th v-if="canManage" class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in shifts" :key="s.id">
              <td class="py-3">
                <div class="d-flex align-center ga-2">
                  <span class="eb-status-dot" :style="{ backgroundColor: s.colorHex }" />
                  <div>
                    <div class="text-body-2 font-weight-medium">{{ s.name }}</div>
                    <div class="eb-mono text-caption text-medium-emphasis">{{ s.code }}</div>
                  </div>
                </div>
              </td>
              <td class="eb-mono eb-tabular text-caption">{{ s.startTime }} — {{ s.endTime }}</td>
              <td class="text-end eb-tabular text-caption">{{ s.requiredWorkMinutes }}m</td>
              <td class="text-end eb-tabular text-caption">{{ s.breakMinutes }}m</td>
              <td class="text-end eb-tabular text-caption">{{ s.lateGraceMinutes }}m</td>
              <td>
                <div class="d-flex ga-1">
                  <span v-if="s.isCrossMidnight" class="eb-status-badge eb-status-badge--sm">Cross-Midnight</span>
                  <span v-if="s.isNightShift" class="eb-status-badge eb-status-badge--sm">Night</span>
                  <span v-if="!s.isCrossMidnight && !s.isNightShift" class="text-caption text-medium-emphasis">{{ s.shiftMode }}</span>
                </div>
              </td>
              <td v-if="canManage" class="text-end text-no-wrap">
                <v-btn icon size="small" variant="text" @click="openEditShift(s)">
                  <v-icon size="17">mdi-pencil-outline</v-icon>
                </v-btn>
                <v-btn icon size="small" variant="text" color="error" @click="deleteShift(s)">
                  <v-icon size="17">mdi-delete-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </template>

      <!-- Work Schedules -->
      <template v-else-if="activeTab === 'schedules'">
        <div class="pa-4 d-flex flex-column ga-3">
          <div v-for="sc in schedules" :key="sc.id" class="eb-surface pa-4 rounded">
            <div class="d-flex flex-wrap justify-space-between align-center mb-3">
              <div>
                <div class="text-body-2 font-weight-semibold">{{ sc.name }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">
                  {{ sc.code }} · {{ sc.workWeekType }} · {{ sc.cycleLengthDays }}-day cycle · OT: {{ sc.overtimePolicyName || 'Default' }}
                </div>
              </div>
              <span class="eb-status-badge eb-status-badge--sm">Anchor {{ sc.referenceAnchorDate }}</span>
            </div>
            <div class="d-flex flex-wrap ga-2">
              <div v-for="d in sc.days" :key="d.dayIndex" class="eb-status-badge eb-status-badge--sm">
                <span class="eb-mono text-medium-emphasis">D{{ d.dayIndex + 1 }}</span>
                <span class="eb-status-dot" :style="{ backgroundColor: d.colorHex || '#94A3B8' }" />
                <span>{{ d.dayType === 'RestDay' ? 'OFF' : (d.shiftCode || d.dayType) }}</span>
              </div>
            </div>
          </div>
          <EmptyState v-if="schedules.length === 0 && !loading" icon="mdi-calendar-sync-outline" title="No work schedules" description="Define cyclic schedules to power automated roster generation." />
        </div>
      </template>

      <!-- Holidays -->
      <template v-else>
        <v-table v-if="holidays.length > 0">
          <thead>
            <tr>
              <th>Date</th>
              <th>Name</th>
              <th>Type</th>
              <th>Scope</th>
              <th v-if="canManage" class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="h in holidays" :key="h.id">
              <td class="eb-mono text-caption">{{ h.holidayDate }}</td>
              <td class="text-body-2 font-weight-medium">{{ h.name }}</td>
              <td><span class="eb-status-badge eb-status-badge--sm">{{ h.holidayType }}</span></td>
              <td class="text-caption text-medium-emphasis">{{ h.workLocationName || h.legalEntityName || 'All locations' }}</td>
              <td v-if="canManage" class="text-end">
                <v-btn icon size="small" variant="text" color="error" @click="deleteHoliday(h)">
                  <v-icon size="17">mdi-delete-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState v-else-if="!loading" icon="mdi-calendar-star" title="No holidays registered" description="Add national or site-specific holidays for accurate payroll & leave day counts." action-label="Add Holiday" @action="holidayDialog = true" />
      </template>
    </v-card>

    <!-- Shift Dialog -->
    <v-dialog v-model="shiftDialog" max-width="520" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">{{ shiftForm.id ? 'Edit Shift' : 'New Shift' }}</div>
          <v-btn icon variant="text" size="x-small" @click="shiftDialog = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>
        <v-form @submit.prevent="saveShift">
          <v-row dense>
            <v-col cols="12" sm="4"><v-text-field v-model="shiftForm.code" label="Code" required :disabled="Boolean(shiftForm.id)" /></v-col>
            <v-col cols="12" sm="8"><v-text-field v-model="shiftForm.name" label="Name" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="shiftForm.startTime" type="time" label="Start Time" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="shiftForm.endTime" type="time" label="End Time" required /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="shiftForm.requiredWorkMinutes" type="number" label="Work Mins" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="shiftForm.breakMinutes" type="number" label="Break Mins" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="shiftForm.lateGraceMinutes" type="number" label="Late Grace" /></v-col>
            <v-col cols="12" sm="6"><v-switch v-model="shiftForm.isCrossMidnight" label="Cross-midnight shift" color="primary" hide-details /></v-col>
            <v-col cols="12" sm="6"><v-switch v-model="shiftForm.isNightShift" label="Night shift flag" color="primary" hide-details /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="shiftDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Shift</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Roster Override Dialog -->
    <v-dialog v-model="overrideDialog" max-width="440" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-1">Override Roster Cell</div>
        <div class="eb-mono text-caption text-medium-emphasis mb-4">{{ overrideForm.employeeName }} · {{ overrideForm.workDate }}</div>
        <v-form @submit.prevent="saveOverride">
          <v-select v-model="overrideForm.dayType" :items="['Workday', 'ShortWorkday', 'RestDay']" label="Day Type" class="mb-2" />
          <v-select
            v-if="overrideForm.dayType !== 'RestDay'"
            v-model="overrideForm.shiftDefinitionId"
            :items="shifts"
            item-title="name"
            item-value="id"
            label="Assigned Shift"
            class="mb-2"
          />
          <v-text-field v-model="overrideForm.reason" label="Reason" placeholder="Shift swap / operational coverage" class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="overrideDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Apply Override</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Holiday Dialog -->
    <v-dialog v-model="holidayDialog" max-width="440" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">Add Holiday</div>
        <v-form @submit.prevent="createHoliday">
          <v-text-field v-model="holidayForm.holidayDate" type="date" label="Date" required class="mb-2" />
          <v-text-field v-model="holidayForm.name" label="Holiday Name" required class="mb-2" />
          <v-select v-model="holidayForm.holidayType" :items="['National', 'CollectiveLeave', 'Company']" label="Type" class="mb-2" />
          <v-switch v-model="holidayForm.reducesAnnualLeave" label="Reduces annual leave (Cuti Bersama)" color="primary" hide-details class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="holidayDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Holiday</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
