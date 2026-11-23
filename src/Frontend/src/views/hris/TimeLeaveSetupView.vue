<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type { OrganizationOverview } from '@/types/hris'
import type { TimeLeaveSetupDto } from '@/types/hrisTimeLeave'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const activeTab = ref('shifts')
const companyFilter = ref<string | null>(null)

const org = ref<OrganizationOverview | null>(null)
const setup = ref<TimeLeaveSetupDto>({ shifts: [], holidayCalendars: [], leaveTypes: [], leavePolicies: [] })

const shiftDialog = ref(false)
const shiftForm = ref({ companyId: '', code: '', name: '', startTime: '08:30', endTime: '17:30', breakMinutes: 60, graceLateMinutes: 15, isOvernight: false })

const holidayDialog = ref(false)
const holidayForm = ref({ holidayCalendarId: '', holidayDate: '', name: '', holidayType: 'National', isPaid: true })

const fetchAll = async () => {
  loading.value = true
  try {
    const [setupRes, orgRes] = await Promise.all([
      api.get<ApiResponse<TimeLeaveSetupDto>>('/hris/time-setup', { params: { companyId: companyFilter.value || undefined } }),
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    ])
    setup.value = setupRes.data.data
    org.value = orgRes.data.data
    if (!shiftForm.value.companyId && org.value.companies.length) shiftForm.value.companyId = org.value.companies[0].id
    if (!holidayForm.value.holidayCalendarId && setup.value.holidayCalendars.length) holidayForm.value.holidayCalendarId = setup.value.holidayCalendars[0].id
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load setup', 'error')
  } finally {
    loading.value = false
  }
}

const saveShift = async () => {
  saving.value = true
  try {
    await api.post('/hris/time-setup/shifts', shiftForm.value)
    snackbar.notify('Shift created.')
    shiftDialog.value = false
    await fetchAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create shift', 'error')
  } finally {
    saving.value = false
  }
}

const saveHoliday = async () => {
  saving.value = true
  try {
    await api.post('/hris/time-setup/holidays', holidayForm.value)
    snackbar.notify('Holiday added.')
    holidayDialog.value = false
    await fetchAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add holiday', 'error')
  } finally {
    saving.value = false
  }
}

watch(companyFilter, fetchAll)
onMounted(fetchAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <div class="text-h5 font-weight-bold">Time, Shift &amp; Leave Policy Setup</div>
        <div class="text-body-2 text-medium-emphasis">
          Configure company shifts, Indonesian holiday calendars, and leave types/quotas
        </div>
      </div>

      <v-select
        v-model="companyFilter"
        :items="org?.companies ?? []"
        item-title="name"
        item-value="id"
        label="Filter Company"
        clearable
        hide-details
        density="compact"
        style="max-width: 260px"
      />
    </div>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2">
        <v-tab value="shifts" prepend-icon="mdi-clock-outline">Work Shifts ({{ setup.shifts.length }})</v-tab>
        <v-tab value="holidays" prepend-icon="mdi-calendar-star">Holiday Calendars</v-tab>
        <v-tab value="leave" prepend-icon="mdi-beach">Leave Types &amp; Policies</v-tab>
      </v-tabs>
      <v-divider />
      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <v-window-item value="shifts" class="pa-5">
          <div class="d-flex justify-end mb-3">
            <v-btn v-can="'Hris.TimeSetup.Manage'" size="small" color="primary" prepend-icon="mdi-plus" @click="shiftDialog = true">
              Add Shift
            </v-btn>
          </div>
          <v-table density="comfortable" class="border rounded-lg">
            <thead>
              <tr><th>Code</th><th>Shift Name</th><th>Company</th><th>Working Hours</th><th>Break / Grace</th><th>Type</th></tr>
            </thead>
            <tbody>
              <tr v-for="s in setup.shifts" :key="s.id">
                <td class="font-weight-bold text-primary">{{ s.code }}</td>
                <td class="font-weight-semibold">{{ s.name }}</td>
                <td>{{ s.companyName }}</td>
                <td class="font-weight-medium">{{ s.startTime }} – {{ s.endTime }}</td>
                <td class="text-caption">{{ s.breakMinutes }}m break • {{ s.graceLateMinutes }}m grace</td>
                <td>
                  <v-chip size="x-small" :color="s.isOvernight ? 'deep-purple-lighten-1' : 'success'" variant="tonal">
                    {{ s.isOvernight ? 'Overnight' : 'Day Shift' }}
                  </v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <v-window-item value="holidays" class="pa-5">
          <div class="d-flex justify-end mb-3">
            <v-btn v-can="'Hris.TimeSetup.Manage'" size="small" color="primary" prepend-icon="mdi-calendar-plus" @click="holidayDialog = true">
              Add Holiday
            </v-btn>
          </div>
          <div v-for="cal in setup.holidayCalendars" :key="cal.id" class="mb-4">
            <div class="text-subtitle-1 font-weight-bold mb-2">{{ cal.name }} ({{ cal.year }})</div>
            <v-table density="compact" class="border rounded-lg">
              <thead><tr><th>Date</th><th>Holiday Name</th><th>Category</th><th>Paid</th></tr></thead>
              <tbody>
                <tr v-for="h in cal.holidays" :key="h.id">
                  <td class="font-weight-semibold text-primary">{{ new Date(h.holidayDate).toLocaleDateString() }}</td>
                  <td class="font-weight-medium">{{ h.name }}</td>
                  <td><v-chip size="x-small" color="info" variant="tonal">{{ h.holidayType }}</v-chip></td>
                  <td><v-chip size="x-small" :color="h.isPaid ? 'success' : 'secondary'" variant="tonal">{{ h.isPaid ? 'Paid' : 'Unpaid' }}</v-chip></td>
                </tr>
              </tbody>
            </v-table>
          </div>
        </v-window-item>

        <v-window-item value="leave" class="pa-5">
          <div class="text-subtitle-2 font-weight-bold mb-2">Leave Types ({{ setup.leaveTypes.length }})</div>
          <v-table density="comfortable" class="border rounded-lg mb-6">
            <thead><tr><th>Code</th><th>Leave Type</th><th>Category</th><th>Paid</th><th>Deducts Quota</th><th>Default Quota</th></tr></thead>
            <tbody>
              <tr v-for="lt in setup.leaveTypes" :key="lt.id">
                <td class="font-weight-bold text-primary">{{ lt.code }}</td>
                <td class="font-weight-semibold">{{ lt.name }}</td>
                <td><v-chip size="x-small" variant="outlined">{{ lt.category }}</v-chip></td>
                <td><v-chip size="x-small" :color="lt.isPaid ? 'success' : 'warning'" variant="tonal">{{ lt.isPaid ? 'Paid' : 'Unpaid' }}</v-chip></td>
                <td>{{ lt.deductsBalance ? 'Yes (Tracked in Ledger)' : 'No' }}</td>
                <td>{{ lt.defaultQuotaDays }} days/yr</td>
              </tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 font-weight-bold mb-2">Company Leave Policies ({{ setup.leavePolicies.length }})</div>
          <v-table density="compact" class="border rounded-lg">
            <thead><tr><th>Company</th><th>Leave Type</th><th>Annual Quota</th><th>Carry Forward</th><th>Expiry Month</th></tr></thead>
            <tbody>
              <tr v-for="p in setup.leavePolicies" :key="p.id">
                <td class="font-weight-semibold">{{ p.companyName }}</td>
                <td>{{ p.leaveTypeName }}</td>
                <td>{{ p.quotaDays }} days</td>
                <td>{{ p.carryForwardAllowed ? `Max ${p.maxCarryForwardDays} days` : 'No' }}</td>
                <td>Month {{ p.expiryMonth }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Add Shift Dialog -->
    <v-dialog v-model="shiftDialog" max-width="520" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Create Work Shift</div>
        <v-select v-model="shiftForm.companyId" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" class="mb-3" />
        <v-row dense>
          <v-col cols="5"><v-text-field v-model="shiftForm.code" label="Shift Code" /></v-col>
          <v-col cols="7"><v-text-field v-model="shiftForm.name" label="Shift Name" /></v-col>
          <v-col cols="6"><v-text-field v-model="shiftForm.startTime" label="Start (HH:mm)" /></v-col>
          <v-col cols="6"><v-text-field v-model="shiftForm.endTime" label="End (HH:mm)" /></v-col>
          <v-col cols="6"><v-text-field v-model.number="shiftForm.breakMinutes" label="Break (min)" type="number" /></v-col>
          <v-col cols="6"><v-text-field v-model.number="shiftForm.graceLateMinutes" label="Grace Late (min)" type="number" /></v-col>
        </v-row>
        <v-switch v-model="shiftForm.isOvernight" label="Overnight Shift (crosses midnight)" color="primary" hide-details />
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="shiftDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveShift">Save Shift</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Add Holiday Dialog -->
    <v-dialog v-model="holidayDialog" max-width="460" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Add Holiday Date</div>
        <v-text-field v-model="holidayForm.holidayDate" label="Holiday Date" type="date" class="mb-3" />
        <v-text-field v-model="holidayForm.name" label="Holiday Name" class="mb-3" />
        <v-select v-model="holidayForm.holidayType" :items="['National', 'CollectiveLeave', 'CompanyHoliday']" label="Type" class="mb-3" />
        <div class="d-flex justify-end ga-2 mt-4">
          <v-btn variant="tonal" color="secondary" @click="holidayDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveHoliday">Save Holiday</v-btn>
        </div>
      </v-card>
    </v-dialog>
  </div>
</template>
