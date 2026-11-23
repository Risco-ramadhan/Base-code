<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type { JobPositionOverview, OrganizationOverview } from '@/types/hris'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const activeTab = ref('positions')
const selectedCompanyId = ref<string | null>(null)

const data = ref<JobPositionOverview>({ jobFamilies: [], jobFunctions: [], jobs: [], grades: [], positions: [] })
const org = ref<OrganizationOverview | null>(null)

const posDialog = ref(false)
const posForm = ref({
  companyId: '',
  departmentId: null as string | null,
  code: '',
  name: '',
  jobId: '',
  gradeId: '',
  parentPositionId: null as string | null,
  budgetHeadcount: 1,
})

const formatIdr = (val: number) => `Rp ${new Intl.NumberFormat('id-ID').format(val)}`

const fetchAll = async () => {
  loading.value = true
  try {
    const [jpRes, orgRes] = await Promise.all([
      api.get<ApiResponse<JobPositionOverview>>('/hris/jobs/overview', {
        params: { companyId: selectedCompanyId.value || undefined },
      }),
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    ])
    data.value = jpRes.data.data
    org.value = orgRes.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load job & position catalog', 'error')
  } finally {
    loading.value = false
  }
}

const createPosition = async () => {
  saving.value = true
  try {
    await api.post('/hris/jobs/positions', posForm.value)
    snackbar.notify('Position created.')
    posDialog.value = false
    await fetchAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create position', 'error')
  } finally {
    saving.value = false
  }
}

watch(selectedCompanyId, fetchAll)
onMounted(fetchAll)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <div class="text-h5 font-weight-bold">Jobs, Salary Grades &amp; Positions</div>
        <div class="text-body-2 text-medium-emphasis">
          Job catalog, grade salary bands (Min / Mid / Max), reporting lines, and budgeted headcount per company
        </div>
      </div>

      <div class="d-flex flex-wrap ga-2 align-center">
        <v-select
          v-model="selectedCompanyId"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          density="compact"
          style="min-width: 220px"
        />
        <v-btn v-can="'Hris.JobPosition.Manage'" color="primary" prepend-icon="mdi-plus" @click="posDialog = true">
          Add Position
        </v-btn>
      </div>
    </div>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2">
        <v-tab value="positions" prepend-icon="mdi-account-tie-outline">Positions &amp; Headcount ({{ data.positions.length }})</v-tab>
        <v-tab value="jobs" prepend-icon="mdi-briefcase-outline">Job Catalog ({{ data.jobs.length }})</v-tab>
        <v-tab value="grades" prepend-icon="mdi-ladder">Salary Grades &amp; Steps ({{ data.grades.length }})</v-tab>
      </v-tabs>
      <v-divider />
      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <!-- Tab 1: Positions -->
        <v-window-item value="positions" class="pa-5">
          <v-table density="comfortable" class="border rounded-lg">
            <thead>
              <tr>
                <th>Code &amp; Position</th>
                <th>Company &amp; Department</th>
                <th>Job &amp; Grade</th>
                <th>Reports To</th>
                <th>Headcount (Filled / Budget)</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="p in data.positions" :key="p.id">
                <td>
                  <div class="font-weight-bold text-primary">{{ p.code }}</div>
                  <div class="font-weight-semibold">{{ p.name }}</div>
                </td>
                <td>
                  <div class="text-body-2">{{ p.companyName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ p.departmentName || 'Corporate' }}</div>
                </td>
                <td>
                  <div class="text-body-2">{{ p.jobTitle }}</div>
                  <v-chip size="x-small" color="primary" variant="tonal">{{ p.gradeCode }} — {{ p.gradeName }}</v-chip>
                </td>
                <td class="text-caption text-medium-emphasis">{{ p.parentPositionName || 'Top-Level' }}</td>
                <td>
                  <v-chip size="small" :color="p.filledHeadcount >= p.budgetHeadcount ? 'warning' : 'success'" variant="tonal">
                    {{ p.filledHeadcount }} / {{ p.budgetHeadcount }}
                  </v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Tab 2: Jobs -->
        <v-window-item value="jobs" class="pa-5">
          <v-table density="comfortable" class="border rounded-lg">
            <thead>
              <tr><th>Code</th><th>Job Title</th><th>Family</th><th>Function</th><th>Description</th></tr>
            </thead>
            <tbody>
              <tr v-for="j in data.jobs" :key="j.id">
                <td class="font-weight-bold text-primary">{{ j.code }}</td>
                <td class="font-weight-semibold">{{ j.title }}</td>
                <td><v-chip size="x-small" variant="tonal" color="info">{{ j.jobFamilyName || '—' }}</v-chip></td>
                <td>{{ j.jobFunctionName || '—' }}</td>
                <td class="text-caption text-medium-emphasis">{{ j.description || '—' }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Tab 3: Grades & Salary Steps -->
        <v-window-item value="grades" class="pa-5">
          <v-row>
            <v-col v-for="g in data.grades" :key="g.id" cols="12" md="6">
              <v-card variant="outlined" class="pa-4 rounded-lg h-100">
                <div class="d-flex align-center justify-space-between mb-3">
                  <div>
                    <v-chip size="small" color="primary" variant="flat" class="me-2 font-weight-bold">{{ g.code }}</v-chip>
                    <span class="text-subtitle-1 font-weight-bold">{{ g.name }}</span>
                  </div>
                  <v-chip size="x-small" variant="tonal" color="secondary">Level {{ g.level }} • {{ g.band }}</v-chip>
                </div>

                <v-table density="compact">
                  <thead><tr><th>Step</th><th>Min Salary</th><th>Mid Salary</th><th>Max Salary</th></tr></thead>
                  <tbody>
                    <tr v-for="s in g.steps" :key="s.id">
                      <td class="font-weight-semibold">Step {{ s.stepNo }}</td>
                      <td>{{ formatIdr(s.minSalary) }}</td>
                      <td class="font-weight-semibold text-primary">{{ formatIdr(s.midSalary) }}</td>
                      <td>{{ formatIdr(s.maxSalary) }}</td>
                    </tr>
                  </tbody>
                </v-table>
              </v-card>
            </v-col>
          </v-row>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Create Position Dialog -->
    <v-dialog v-model="posDialog" max-width="580" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Create New Position</div>
        <v-form @submit.prevent="createPosition">
          <v-row dense>
            <v-col cols="12" sm="6">
              <v-select v-model="posForm.companyId" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="posForm.departmentId" :items="org?.departments ?? []" item-title="name" item-value="id" label="Department" clearable />
            </v-col>
            <v-col cols="12" sm="5"><v-text-field v-model="posForm.code" label="Position Code" required /></v-col>
            <v-col cols="12" sm="7"><v-text-field v-model="posForm.name" label="Position Name" required /></v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="posForm.jobId" :items="data.jobs" item-title="title" item-value="id" label="Job" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="posForm.gradeId" :items="data.grades" item-title="name" item-value="id" label="Grade" required />
            </v-col>
            <v-col cols="12" sm="8">
              <v-select v-model="posForm.parentPositionId" :items="data.positions" item-title="name" item-value="id" label="Reports To Position" clearable />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="posForm.budgetHeadcount" label="Budget Headcount" type="number" />
            </v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="tonal" color="secondary" @click="posDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">Save Position</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
