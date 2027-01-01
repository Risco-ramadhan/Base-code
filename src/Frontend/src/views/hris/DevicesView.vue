<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  AttendanceDeviceCreated,
  AttendanceDeviceItem,
  PagedResponse,
  PunchIngestResult,
  RawLogItem,
  WorkLocationItem,
} from '@/types/api'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)

const devices = ref<AttendanceDeviceItem[]>([])
const locations = ref<WorkLocationItem[]>([])
const rawLogs = ref<RawLogItem[]>([])

// Create Device Dialog
const createOpen = ref(false)
const form = ref({
  serialNumber: '',
  name: '',
  workLocationId: '',
  vendorType: 'ZKTeco',
  debounceSeconds: 120,
})

// One-time API Key reveal dialog
const keyRevealOpen = ref(false)
const revealedKey = ref('')
const revealedSerial = ref('')

// Built-in Device Webhook Simulator
const simOpen = ref(false)
const simForm = ref({
  apiKey: '',
  serialNumber: '',
  devicePin: '1003',
  punchDirection: 'Auto',
})
const simResult = ref<PunchIngestResult[] | null>(null)

const fetchAll = async () => {
  loading.value = true
  try {
    const [devRes, locRes, logRes] = await Promise.all([
      api.get<ApiResponse<AttendanceDeviceItem[]>>('/hris/attendance/devices'),
      api.get<ApiResponse<WorkLocationItem[]>>('/hris/work-locations'),
      api.get<ApiResponse<PagedResponse<RawLogItem>>>('/hris/attendance/raw-logs', { params: { page: 1, pageSize: 20 } }),
    ])
    devices.value = devRes.data.data
    locations.value = locRes.data.data
    rawLogs.value = logRes.data.data.items
    if (!form.value.workLocationId && locations.value.length > 0) {
      form.value.workLocationId = locations.value[0].id
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load devices'), 'error')
  } finally {
    loading.value = false
  }
}

const registerDevice = async () => {
  saving.value = true
  try {
    const { data } = await api.post<ApiResponse<AttendanceDeviceCreated>>('/hris/attendance/devices', {
      serialNumber: form.value.serialNumber,
      name: form.value.name,
      workLocationId: form.value.workLocationId,
      vendorType: form.value.vendorType,
      debounceSeconds: Number(form.value.debounceSeconds) || 120,
    })
    createOpen.value = false
    revealedKey.value = data.data.plainTextApiKey
    revealedSerial.value = data.data.device.serialNumber
    keyRevealOpen.value = true
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to register device'), 'error')
  } finally {
    saving.value = false
  }
}

const rotateKey = async (dev: AttendanceDeviceItem) => {
  if (!confirm(`Rotate API key for device ${dev.serialNumber}? The previous key stops working immediately.`)) return
  try {
    const { data } = await api.post<ApiResponse<AttendanceDeviceCreated>>(`/hris/attendance/devices/${dev.id}/rotate-key`)
    revealedKey.value = data.data.plainTextApiKey
    revealedSerial.value = data.data.device.serialNumber
    keyRevealOpen.value = true
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to rotate device key'), 'error')
  }
}

const removeDevice = async (dev: AttendanceDeviceItem) => {
  if (!confirm(`Remove device ${dev.serialNumber}?`)) return
  try {
    await api.delete(`/hris/attendance/devices/${dev.id}`)
    snackbar.notify('Device removed.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to remove device'), 'error')
  }
}

const copyKey = async () => {
  try {
    await navigator.clipboard.writeText(revealedKey.value)
    snackbar.notify('API key copied.')
  } catch {
    snackbar.notify('Select and copy the key manually.', 'info')
  }
}

const runSimulator = async () => {
  saving.value = true
  simResult.value = null
  try {
    const { data } = await api.post<ApiResponse<PunchIngestResult[]>>(
      '/hris/attendance/devices/ingest',
      {
        serialNumber: simForm.value.serialNumber || null,
        punches: [
          {
            clientEventId: `SIM-${Date.now()}`,
            devicePin: simForm.value.devicePin,
            punchTimeUtc: new Date().toISOString(),
            punchDirection: simForm.value.punchDirection,
          },
        ],
      },
      { headers: { 'X-Device-Key': simForm.value.apiKey } },
    )
    simResult.value = data.data
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Simulator request failed'), 'error')
  } finally {
    saving.value = false
  }
}

const fmtDateTime = (iso?: string | null) => {
  if (!iso) return '—'
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? '—' : d.toLocaleString()
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Devices & Sync"
      subtitle="Biometric terminal registry, hashed X-Device-Key bridge credentials, heartbeat status, and raw punch ingestion."
    >
      <template #actions>
        <v-btn variant="outlined" color="secondary" size="small" prepend-icon="mdi-play-box-outline" @click="simOpen = true">
          Webhook Simulator
        </v-btn>
        <v-btn color="primary" size="small" prepend-icon="mdi-plus" @click="createOpen = true">
          Register Device
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface mb-4">
      <div class="pa-4 border-b text-subtitle-2 font-weight-semibold">Registered Biometric Terminals</div>
      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />
      <v-table v-if="devices.length > 0">
        <thead>
          <tr>
            <th>Device</th>
            <th>Location</th>
            <th>Vendor</th>
            <th>Key Prefix</th>
            <th>Last Heartbeat</th>
            <th>Status</th>
            <th class="text-end">Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="d in devices" :key="d.id">
            <td class="py-3">
              <div class="text-body-2 font-weight-medium">{{ d.name }}</div>
              <div class="eb-mono text-caption text-medium-emphasis">{{ d.serialNumber }}</div>
            </td>
            <td class="text-caption">{{ d.workLocationName }}</td>
            <td><span class="eb-status-badge eb-status-badge--sm">{{ d.vendorType }}</span></td>
            <td class="eb-mono text-caption">{{ d.apiKeyPrefix }}…</td>
            <td class="text-caption text-medium-emphasis">{{ fmtDateTime(d.lastHeartbeatAtUtc) }}</td>
            <td>
              <span class="eb-status-badge eb-status-badge--sm">
                <span class="eb-status-dot" :style="{ backgroundColor: d.isOnline ? 'rgb(var(--v-theme-success))' : '#71717A' }" />
                <span>{{ d.isOnline ? 'Online' : 'Offline' }}</span>
              </span>
            </td>
            <td class="text-end text-no-wrap">
              <v-btn icon size="small" variant="text" title="Rotate API key" @click="rotateKey(d)">
                <v-icon size="17">mdi-key-change</v-icon>
              </v-btn>
              <v-btn icon size="small" variant="text" color="error" title="Remove device" @click="removeDevice(d)">
                <v-icon size="17">mdi-delete-outline</v-icon>
              </v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>
      <EmptyState
        v-else-if="!loading"
        icon="mdi-fingerprint"
        title="No devices registered"
        description="Register ZKTeco, Fingerspot, or Hikvision agents to push punches via X-Device-Key."
        action-label="Register Device"
        @action="createOpen = true"
      />
    </v-card>

    <!-- Recent Raw Logs -->
    <v-card class="eb-surface">
      <div class="pa-4 border-b text-subtitle-2 font-weight-semibold">Recent Immutable Raw Punches</div>
      <v-table v-if="rawLogs.length > 0" density="compact">
        <thead>
          <tr>
            <th>Punch Time</th>
            <th>Employee</th>
            <th>Source</th>
            <th>Direction</th>
            <th class="text-end">Distance</th>
            <th>Event ID</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="l in rawLogs" :key="l.id">
            <td class="eb-mono eb-tabular text-caption">{{ fmtDateTime(l.punchTimeUtc) }}</td>
            <td class="text-caption">{{ l.employeeName }} ({{ l.employeeNumber }})</td>
            <td><span class="eb-status-badge eb-status-badge--sm">{{ l.source }}</span></td>
            <td class="eb-mono text-caption">{{ l.punchDirection }}</td>
            <td class="text-end eb-tabular text-caption">{{ l.distanceMeters != null ? `${l.distanceMeters}m` : '—' }}</td>
            <td class="eb-mono text-caption text-medium-emphasis">{{ l.clientEventId }}</td>
          </tr>
        </tbody>
      </v-table>
      <EmptyState v-else-if="!loading" icon="mdi-database-clock-outline" title="No raw logs yet" description="Raw punch events from mobile or biometric bridges will appear here." />
    </v-card>

    <!-- Register Device Dialog -->
    <v-dialog v-model="createOpen" max-width="460" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">Register Attendance Device</div>
        <v-form @submit.prevent="registerDevice">
          <v-text-field v-model="form.serialNumber" label="Serial Number" placeholder="e.g. ZK-JKT-02" required class="mb-2" />
          <v-text-field v-model="form.name" label="Terminal Name" placeholder="HQ Lobby Gate" required class="mb-2" />
          <v-select v-model="form.workLocationId" :items="locations" item-title="name" item-value="id" label="Work Location" required class="mb-2" />
          <v-select v-model="form.vendorType" :items="['ZKTeco', 'Fingerspot', 'Hikvision', 'GenericWebhook']" label="Vendor Bridge" class="mb-2" />
          <v-text-field v-model.number="form.debounceSeconds" type="number" label="Debounce Window (seconds)" class="mb-4" />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="createOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Register</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- One-time API Key Reveal Dialog -->
    <v-dialog v-model="keyRevealOpen" max-width="500" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-1">Device API Key Created</div>
        <div class="text-caption text-medium-emphasis mb-4">
          Save this <span class="eb-mono">X-Device-Key</span> for <strong>{{ revealedSerial }}</strong> now. For security, only a SHA-256 hash is stored on the server.
        </div>
        <div class="eb-surface pa-3 rounded d-flex align-center justify-space-between ga-2 mb-4">
          <code class="eb-mono text-caption" style="word-break: break-all">{{ revealedKey }}</code>
          <v-btn icon size="small" variant="text" @click="copyKey"><v-icon size="17">mdi-content-copy</v-icon></v-btn>
        </div>
        <div class="d-flex justify-end">
          <v-btn color="primary" size="small" @click="keyRevealOpen = false">I have saved this key</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Webhook Simulator Dialog -->
    <v-dialog v-model="simOpen" max-width="480" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-1">Device Ingestion Simulator</div>
        <div class="text-caption text-medium-emphasis mb-4">Test <span class="eb-mono">POST /api/v1/hris/attendance/devices/ingest</span> using a device API key.</div>
        <v-text-field v-model="simForm.apiKey" label="X-Device-Key" class="mb-2" />
        <v-text-field v-model="simForm.serialNumber" label="Serial Number (optional)" class="mb-2" />
        <v-row dense>
          <v-col cols="6"><v-text-field v-model="simForm.devicePin" label="Employee Device PIN" /></v-col>
          <v-col cols="6"><v-select v-model="simForm.punchDirection" :items="['Auto', 'In', 'Out']" label="Direction" /></v-col>
        </v-row>
        <div v-if="simResult" class="eb-surface pa-3 rounded mt-3">
          <pre class="eb-mono text-caption" style="white-space: pre-wrap; margin: 0">{{ JSON.stringify(simResult, null, 2) }}</pre>
        </div>
        <div class="d-flex justify-end ga-2 mt-4">
          <v-btn variant="outlined" color="secondary" size="small" @click="simOpen = false">Close</v-btn>
          <v-btn color="primary" size="small" :loading="saving" @click="runSimulator">Send Test Punch</v-btn>
        </div>
      </v-card>
    </v-dialog>
  </div>
</template>
