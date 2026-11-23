<script setup lang="ts">
import { ref, onMounted, watch, computed } from 'vue'
import { useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse, PagedResponse } from '@/types/api'
import type { EmployeeListItem, HrisLookups, JobPositionOverview, OrganizationOverview } from '@/types/hris'

const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const employees = ref<EmployeeListItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const search = ref('')
const companyFilter = ref<string | null>(null)
const deptFilter = ref<string | null>(null)

const org = ref<OrganizationOverview | null>(null)
const jp = ref<JobPositionOverview | null>(null)
const lookups = ref<HrisLookups | null>(null)

const onboardDialog = ref(false)
const form = ref({
  companyId: '',
  employeeNo: '',
  fullName: '',
  nickName: '',
  gender: 'Male',
  dateOfBirth: '',
  placeOfBirth: '',
  nationalityId: null as string | null,
  religionId: null as string | null,
  maritalStatusId: null as string | null,
  bloodType: 'O',
  hireDate: new Date().toISOString().slice(0, 10),
  emailCompany: '',
  emailPersonal: '',
  mobileNo: '',
  ktpNumber: '',
  npwp: '',
  bpjsKesehatanNo: '',
  bpjsTkNo: '',
  taxStatus: 'TK/0',
  employmentTypeId: '',
  employmentStatusId: '',
  departmentId: '',
  positionId: '',
  workLocationId: null as string | null,
})

const filteredDepts = computed(() =>
  (org.value?.departments ?? []).filter((d) => !form.value.companyId || d.companyId === form.value.companyId),
)
const filteredPositions = computed(() =>
  (jp.value?.positions ?? []).filter((p) => !form.value.companyId || p.companyId === form.value.companyId),
)
const filteredLocations = computed(() =>
  (org.value?.workLocations ?? []).filter((l) => !form.value.companyId || l.companyId === form.value.companyId),
)

const headers = [
  { title: 'Employee', key: 'fullName', sortable: false },
  { title: 'Company & Location', key: 'companyName', sortable: false },
  { title: 'Department & Position', key: 'positionName', sortable: false },
  { title: 'Employment & PTKP', key: 'employmentTypeName', sortable: false },
  { title: 'ESS', key: 'hasEssAccount', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchMasterData = async () => {
  const [orgRes, jpRes, refRes] = await Promise.all([
    api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
    api.get<ApiResponse<JobPositionOverview>>('/hris/jobs/overview'),
    api.get<ApiResponse<HrisLookups>>('/hris/references'),
  ])
  org.value = orgRes.data.data
  jp.value = jpRes.data.data
  lookups.value = refRes.data.data
}

const fetchEmployees = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', {
      params: {
        companyId: companyFilter.value || undefined,
        departmentId: deptFilter.value || undefined,
        search: search.value || undefined,
        page: page.value,
        pageSize: pageSize.value,
      },
    })
    employees.value = data.data.items
    totalCount.value = data.data.totalCount
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load employees', 'error')
  } finally {
    loading.value = false
  }
}

const openOnboard = () => {
  const defaultComp = org.value?.companies[0]?.id ?? ''
  const defaultType = lookups.value?.employmentTypes[0]?.id ?? ''
  const defaultStatus = lookups.value?.employmentStatuses.find((s) => s.code === 'ACTIVE')?.id ?? ''
  const defaultCountry = lookups.value?.countries.find((c) => c.code === 'ID')?.id ?? null
  form.value = {
    companyId: defaultComp,
    employeeNo: `EMP-${new Date().getFullYear()}-${String(totalCount.value + 1).padStart(3, '0')}`,
    fullName: '',
    nickName: '',
    gender: 'Male',
    dateOfBirth: '',
    placeOfBirth: '',
    nationalityId: defaultCountry,
    religionId: lookups.value?.religions[0]?.id ?? null,
    maritalStatusId: lookups.value?.maritalStatuses[0]?.id ?? null,
    bloodType: 'O',
    hireDate: new Date().toISOString().slice(0, 10),
    emailCompany: '',
    emailPersonal: '',
    mobileNo: '',
    ktpNumber: '',
    npwp: '',
    bpjsKesehatanNo: '',
    bpjsTkNo: '',
    taxStatus: 'TK/0',
    employmentTypeId: defaultType,
    employmentStatusId: defaultStatus,
    departmentId: '',
    positionId: '',
    workLocationId: null,
  }
  onboardDialog.value = true
}

const submitOnboard = async () => {
  saving.value = true
  try {
    const { data } = await api.post('/hris/employees', {
      ...form.value,
      dateOfBirth: form.value.dateOfBirth || null,
      userId: null,
      contractStartDate: null,
      contractEndDate: null,
    })
    snackbar.notify(`Onboarded ${data.data.fullName} successfully!`)
    onboardDialog.value = false
    await fetchEmployees()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Onboarding failed', 'error')
  } finally {
    saving.value = false
  }
}

watch([companyFilter, deptFilter], () => {
  page.value = 1
  fetchEmployees()
})

onMounted(async () => {
  await fetchMasterData()
  await fetchEmployees()
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <div class="text-h5 font-weight-bold">Employee Directory (Multi-Company 360°)</div>
        <div class="text-body-2 text-medium-emphasis">
          Centralized employee master across all legal entities, complete with PTKP, BPJS, Dependents, and ESS links
        </div>
      </div>

      <v-btn v-can="'Hris.Employees.Create'" color="primary" prepend-icon="mdi-account-plus-outline" @click="openOnboard">
        Onboard Employee
      </v-btn>
    </div>

    <v-card class="materio-card">
      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="4">
            <v-text-field
              v-model="search"
              placeholder="Search NIK, name, email, mobile..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchEmployees()"
              @click:clear="search = ''; page = 1; fetchEmployees()"
            />
          </v-col>
          <v-col cols="12" sm="6" md="3">
            <v-select
              v-model="companyFilter"
              :items="org?.companies ?? []"
              item-title="name"
              item-value="id"
              label="Filter Company"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" sm="6" md="3">
            <v-select
              v-model="deptFilter"
              :items="org?.departments ?? []"
              item-title="name"
              item-value="id"
              label="Filter Department"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" prepend-icon="mdi-magnify" @click="page = 1; fetchEmployees()">
              Search
            </v-btn>
          </v-col>
        </v-row>
      </div>
      <v-divider />

      <v-data-table-server
        v-model:items-per-page="pageSize"
        v-model:page="page"
        :headers="headers"
        :items="employees"
        :items-length="totalCount"
        :loading="loading"
        @update:options="fetchEmployees"
      >
        <template #item.fullName="{ item }">
          <div class="d-flex align-center py-2 cursor-pointer" @click="router.push(`/hris/employees/${item.id}`)">
            <v-avatar color="primary" variant="tonal" size="38" class="me-3">
              <span class="text-caption font-weight-bold">
                {{ item.fullName.split(' ').slice(0, 2).map((s) => s[0]).join('').toUpperCase() }}
              </span>
            </v-avatar>
            <div>
              <div class="text-body-2 font-weight-bold text-primary">{{ item.fullName }}</div>
              <div class="text-caption text-medium-emphasis">{{ item.employeeNo }} • {{ item.emailCompany || '—' }}</div>
            </div>
          </div>
        </template>

        <template #item.companyName="{ item }">
          <div class="text-body-2 font-weight-medium">{{ item.companyName }}</div>
          <div class="text-caption text-medium-emphasis">{{ item.workLocationName || '—' }}</div>
        </template>

        <template #item.positionName="{ item }">
          <div class="text-body-2 font-weight-semibold">
            {{ item.positionName || '—' }}
            <v-chip v-if="item.gradeCode" size="x-small" color="primary" variant="tonal" class="ms-1">{{ item.gradeCode }}</v-chip>
          </div>
          <div class="text-caption text-medium-emphasis">{{ item.departmentName || '—' }}</div>
        </template>

        <template #item.employmentTypeName="{ item }">
          <div class="d-flex flex-wrap ga-1">
            <v-chip size="x-small" color="success" variant="tonal">{{ item.employmentTypeName || '—' }}</v-chip>
            <v-chip size="x-small" color="info" variant="outlined">PTKP: {{ item.taxStatus }}</v-chip>
          </div>
        </template>

        <template #item.hasEssAccount="{ item }">
          <v-chip size="x-small" :color="item.hasEssAccount ? 'primary' : 'secondary'" variant="tonal">
            {{ item.hasEssAccount ? 'ESS Linked' : 'No Login' }}
          </v-chip>
        </template>

        <template #item.actions="{ item }">
          <v-btn size="small" variant="tonal" color="primary" prepend-icon="mdi-account-details-outline" @click="router.push(`/hris/employees/${item.id}`)">
            360° Profile
          </v-btn>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Onboard Employee Dialog -->
    <v-dialog v-model="onboardDialog" max-width="760" scrollable persistent>
      <v-card class="materio-card">
        <v-card-title class="pa-6 pb-3 d-flex align-center justify-space-between">
          <span class="text-h6 font-weight-bold">Onboard New Employee</span>
          <v-btn icon variant="text" size="small" @click="onboardDialog = false"><v-icon>mdi-close</v-icon></v-btn>
        </v-card-title>
        <v-divider />
        <v-card-text class="pa-6" style="max-height: 560px">
          <v-row dense>
            <v-col cols="12"><div class="text-caption font-weight-bold text-uppercase text-primary mb-1">1. Company &amp; Identity</div></v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.companyId" :items="org?.companies ?? []" item-title="name" item-value="id" label="Company" required />
            </v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="form.employeeNo" label="Employee No (NIK)" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="form.fullName" label="Full Name" required /></v-col>
            <v-col cols="12" sm="3">
              <v-select v-model="form.gender" :items="['Male', 'Female']" label="Gender" />
            </v-col>
            <v-col cols="12" sm="3"><v-text-field v-model="form.hireDate" label="Hire Date" type="date" /></v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.religionId" :items="lookups?.religions ?? []" item-title="name" item-value="id" label="Religion" clearable />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.maritalStatusId" :items="lookups?.maritalStatuses ?? []" item-title="name" item-value="id" label="Marital Status" clearable />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.taxStatus" :items="['TK/0', 'TK/1', 'TK/2', 'TK/3', 'K/0', 'K/1', 'K/2', 'K/3']" label="Tax Status (PTKP)" />
            </v-col>

            <v-col cols="12"><div class="text-caption font-weight-bold text-uppercase text-primary mt-2 mb-1">2. Contact &amp; Compliance (KTP / NPWP / BPJS)</div></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="form.emailCompany" label="Company Email" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="form.mobileNo" label="Mobile Phone" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.ktpNumber" label="KTP Number" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.npwp" label="NPWP" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model="form.bpjsKesehatanNo" label="BPJS Kesehatan No" /></v-col>

            <v-col cols="12"><div class="text-caption font-weight-bold text-uppercase text-primary mt-2 mb-1">3. Initial Employment Placement</div></v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.departmentId" :items="filteredDepts" item-title="name" item-value="id" label="Department" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.positionId" :items="filteredPositions" item-title="name" item-value="id" label="Position" required />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.employmentTypeId" :items="lookups?.employmentTypes ?? []" item-title="name" item-value="id" label="Employment Type" required />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.employmentStatusId" :items="lookups?.employmentStatuses ?? []" item-title="name" item-value="id" label="Status" required />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.workLocationId" :items="filteredLocations" item-title="name" item-value="id" label="Work Location" clearable />
            </v-col>
          </v-row>
        </v-card-text>
        <v-divider />
        <v-card-actions class="pa-5 justify-end">
          <v-btn variant="tonal" color="secondary" @click="onboardDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" prepend-icon="mdi-check" @click="submitOnboard">Onboard Employee</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
