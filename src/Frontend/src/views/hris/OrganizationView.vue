<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse } from '@/types/api'
import type { HrisLookups, OrganizationOverview } from '@/types/hris'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const activeTab = ref('companies')
const selectedCompanyId = ref<string | null>(null)

const overview = ref<OrganizationOverview>({
  companies: [],
  legalEntities: [],
  businessUnits: [],
  divisions: [],
  departments: [],
  sections: [],
  costCenters: [],
  workLocations: [],
})
const lookups = ref<HrisLookups | null>(null)

// Dialogs
const companyDialog = ref(false)
const deptDialog = ref(false)
const locDialog = ref(false)

const companyForm = ref({ code: '', name: '', taxId: '', industry: '', address: '', phone: '', email: '' })
const deptForm = ref({ divisionId: '', costCenterId: null as string | null, code: '', name: '' })
const locForm = ref({ companyId: '', code: '', name: '', address: '', cityId: null as string | null, geofenceRadiusMeters: 150 })

const fetchData = async () => {
  loading.value = true
  try {
    const [orgRes, refRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview', {
        params: { companyId: selectedCompanyId.value || undefined },
      }),
      api.get<ApiResponse<HrisLookups>>('/hris/references'),
    ])
    overview.value = orgRes.data.data
    lookups.value = refRes.data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load organization structure', 'error')
  } finally {
    loading.value = false
  }
}

const createCompany = async () => {
  saving.value = true
  try {
    await api.post('/hris/organization/companies', companyForm.value)
    snackbar.notify('Company created.')
    companyDialog.value = false
    companyForm.value = { code: '', name: '', taxId: '', industry: '', address: '', phone: '', email: '' }
    await fetchData()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create company', 'error')
  } finally {
    saving.value = false
  }
}

const createDepartment = async () => {
  saving.value = true
  try {
    await api.post('/hris/organization/departments', deptForm.value)
    snackbar.notify('Department created.')
    deptDialog.value = false
    deptForm.value = { divisionId: '', costCenterId: null, code: '', name: '' }
    await fetchData()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create department', 'error')
  } finally {
    saving.value = false
  }
}

const createWorkLocation = async () => {
  saving.value = true
  try {
    await api.post('/hris/organization/work-locations', locForm.value)
    snackbar.notify('Work Location created.')
    locDialog.value = false
    locForm.value = { companyId: '', code: '', name: '', address: '', cityId: null, geofenceRadiusMeters: 150 }
    await fetchData()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create work location', 'error')
  } finally {
    saving.value = false
  }
}

watch(selectedCompanyId, fetchData)
onMounted(fetchData)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <div class="text-h5 font-weight-bold">Multi-Company Organization Structure</div>
        <div class="text-body-2 text-medium-emphasis">
          Manage Holding Companies, Legal Entities, Business Units, Divisions, Departments, Cost Centers, and Geofenced Work Locations
        </div>
      </div>

      <div class="d-flex flex-wrap align-center ga-2">
        <v-select
          v-model="selectedCompanyId"
          :items="overview.companies"
          item-title="name"
          item-value="id"
          label="Filter by Company (All)"
          clearable
          hide-details
          density="compact"
          style="min-width: 240px"
        />
        <v-btn v-can="'Hris.Organization.Manage'" color="primary" prepend-icon="mdi-domain-plus" @click="companyDialog = true">
          Add Company
        </v-btn>
      </div>
    </div>

    <!-- Multi-Company Summary Cards -->
    <v-row dense class="mb-5">
      <v-col v-for="comp in overview.companies" :key="comp.id" cols="12" md="6">
        <v-card
          class="materio-card pa-5 cursor-pointer"
          :style="selectedCompanyId === comp.id ? 'outline: 2px solid rgb(var(--v-theme-primary))' : ''"
          @click="selectedCompanyId = selectedCompanyId === comp.id ? null : comp.id"
        >
          <div class="d-flex align-start justify-space-between">
            <div>
              <div class="d-flex align-center ga-2 mb-1">
                <v-chip size="x-small" color="primary" variant="flat" class="font-weight-bold">{{ comp.code }}</v-chip>
                <span class="text-subtitle-1 font-weight-bold">{{ comp.name }}</span>
              </div>
              <div class="text-caption text-medium-emphasis">{{ comp.industry || 'Enterprise Entity' }} • NPWP: {{ comp.taxId || '—' }}</div>
              <div class="text-caption text-medium-emphasis mt-1">{{ comp.address }}</div>
            </div>
            <div class="text-end">
              <div class="text-h5 font-weight-bold text-primary">{{ comp.employeeCount }}</div>
              <div class="text-caption text-medium-emphasis">Employees</div>
            </div>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <v-card class="materio-card">
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2">
        <v-tab value="companies" prepend-icon="mdi-office-building-outline">Legal Entities & Hierarchy</v-tab>
        <v-tab value="departments" prepend-icon="mdi-sitemap-outline">Departments & Sections ({{ overview.departments.length }})</v-tab>
        <v-tab value="locations" prepend-icon="mdi-map-marker-radius-outline">Work Locations & Cost Centers</v-tab>
      </v-tabs>
      <v-divider />
      <v-progress-linear v-if="loading" indeterminate color="primary" />

      <v-window v-model="activeTab">
        <!-- Tab 1: Legal Entities, Business Units, Divisions -->
        <v-window-item value="companies" class="pa-5">
          <div class="text-subtitle-2 font-weight-bold mb-2">Legal Entities ({{ overview.legalEntities.length }})</div>
          <v-table density="comfortable" class="mb-6 border rounded-lg">
            <thead>
              <tr><th>Code</th><th>Legal Entity Name</th><th>Parent Company</th><th>NPWP / Tax ID</th><th>Country</th></tr>
            </thead>
            <tbody>
              <tr v-for="le in overview.legalEntities" :key="le.id">
                <td class="font-weight-bold text-primary">{{ le.code }}</td>
                <td class="font-weight-medium">{{ le.name }}</td>
                <td>{{ le.companyName }}</td>
                <td class="text-caption">{{ le.taxId || '—' }}</td>
                <td>{{ le.countryName || 'Indonesia' }}</td>
              </tr>
            </tbody>
          </v-table>

          <v-row>
            <v-col cols="12" md="6">
              <div class="text-subtitle-2 font-weight-bold mb-2">Business Units ({{ overview.businessUnits.length }})</div>
              <v-table density="compact" class="border rounded-lg">
                <thead><tr><th>Code</th><th>Business Unit</th><th>Legal Entity</th></tr></thead>
                <tbody>
                  <tr v-for="bu in overview.businessUnits" :key="bu.id">
                    <td class="font-weight-semibold">{{ bu.code }}</td>
                    <td>{{ bu.name }}</td>
                    <td class="text-caption text-medium-emphasis">{{ bu.parentName }}</td>
                  </tr>
                </tbody>
              </v-table>
            </v-col>
            <v-col cols="12" md="6">
              <div class="text-subtitle-2 font-weight-bold mb-2">Divisions ({{ overview.divisions.length }})</div>
              <v-table density="compact" class="border rounded-lg">
                <thead><tr><th>Code</th><th>Division</th><th>Business Unit</th></tr></thead>
                <tbody>
                  <tr v-for="d in overview.divisions" :key="d.id">
                    <td class="font-weight-semibold">{{ d.code }}</td>
                    <td>{{ d.name }}</td>
                    <td class="text-caption text-medium-emphasis">{{ d.parentName }}</td>
                  </tr>
                </tbody>
              </v-table>
            </v-col>
          </v-row>
        </v-window-item>

        <!-- Tab 2: Departments & Sections -->
        <v-window-item value="departments" class="pa-5">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-2 font-weight-bold">Departments</div>
            <v-btn v-can="'Hris.Organization.Manage'" size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="deptDialog = true">
              Add Department
            </v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded-lg">
            <thead>
              <tr><th>Code</th><th>Department</th><th>Division</th><th>Company</th><th>Cost Center</th><th>Headcount</th></tr>
            </thead>
            <tbody>
              <tr v-for="dept in overview.departments" :key="dept.id">
                <td class="font-weight-bold text-primary">{{ dept.code }}</td>
                <td class="font-weight-semibold">{{ dept.name }}</td>
                <td>{{ dept.divisionName }}</td>
                <td><v-chip size="x-small" variant="tonal" color="info">{{ dept.companyName }}</v-chip></td>
                <td class="text-caption">{{ dept.costCenterCode || '—' }}</td>
                <td><v-chip size="x-small" color="success" variant="tonal">{{ dept.headcount }} staff</v-chip></td>
              </tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 font-weight-bold mb-2">Sections ({{ overview.sections.length }})</div>
          <v-table density="compact" class="border rounded-lg">
            <thead><tr><th>Code</th><th>Section</th><th>Department</th><th>Company</th></tr></thead>
            <tbody>
              <tr v-for="sec in overview.sections" :key="sec.id">
                <td class="font-weight-semibold">{{ sec.code }}</td>
                <td>{{ sec.name }}</td>
                <td>{{ sec.parentName }}</td>
                <td class="text-caption text-medium-emphasis">{{ sec.companyName }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- Tab 3: Work Locations & Cost Centers -->
        <v-window-item value="locations" class="pa-5">
          <div class="d-flex justify-space-between align-center mb-3">
            <div class="text-subtitle-2 font-weight-bold">Work Locations (Attendance Geofencing Ready)</div>
            <v-btn v-can="'Hris.Organization.Manage'" size="small" color="primary" variant="tonal" prepend-icon="mdi-map-marker-plus" @click="locDialog = true">
              Add Work Location
            </v-btn>
          </div>
          <v-table density="comfortable" class="mb-6 border rounded-lg">
            <thead>
              <tr><th>Code</th><th>Location Name</th><th>Company</th><th>City</th><th>GPS &amp; Radius</th></tr>
            </thead>
            <tbody>
              <tr v-for="loc in overview.workLocations" :key="loc.id">
                <td class="font-weight-bold text-primary">{{ loc.code }}</td>
                <td>
                  <div class="font-weight-semibold">{{ loc.name }}</div>
                  <div class="text-caption text-medium-emphasis">{{ loc.address }}</div>
                </td>
                <td>{{ loc.companyName }}</td>
                <td>{{ loc.cityName || '—' }}</td>
                <td class="text-caption">
                  <span v-if="loc.latitude">{{ loc.latitude }}, {{ loc.longitude }}</span>
                  <v-chip size="x-small" color="info" variant="tonal" class="ms-1">{{ loc.geofenceRadiusMeters }}m</v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 font-weight-bold mb-2">Cost Centers ({{ overview.costCenters.length }})</div>
          <v-table density="compact" class="border rounded-lg">
            <thead><tr><th>Code</th><th>Cost Center Name</th><th>Company</th></tr></thead>
            <tbody>
              <tr v-for="cc in overview.costCenters" :key="cc.id">
                <td class="font-weight-semibold">{{ cc.code }}</td>
                <td>{{ cc.name }}</td>
                <td class="text-caption text-medium-emphasis">{{ cc.companyName }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Create Company Dialog -->
    <v-dialog v-model="companyDialog" max-width="560" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Add New Company (Multi-Company)</div>
        <v-form @submit.prevent="createCompany">
          <v-row dense>
            <v-col cols="12" sm="4"><v-text-field v-model="companyForm.code" label="Company Code" required /></v-col>
            <v-col cols="12" sm="8"><v-text-field v-model="companyForm.name" label="Company Legal Name" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="companyForm.taxId" label="NPWP / Tax ID" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="companyForm.industry" label="Industry" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="companyForm.phone" label="Phone" /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="companyForm.email" label="HR Email" /></v-col>
            <v-col cols="12"><v-textarea v-model="companyForm.address" label="Headquarters Address" rows="2" /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="tonal" color="secondary" @click="companyDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">Save Company</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Create Department Dialog -->
    <v-dialog v-model="deptDialog" max-width="500" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Add Department</div>
        <v-form @submit.prevent="createDepartment">
          <v-select v-model="deptForm.divisionId" :items="overview.divisions" item-title="name" item-value="id" label="Division" class="mb-3" required />
          <v-select v-model="deptForm.costCenterId" :items="overview.costCenters" item-title="name" item-value="id" label="Cost Center (Optional)" clearable class="mb-3" />
          <v-text-field v-model="deptForm.code" label="Department Code" class="mb-3" required />
          <v-text-field v-model="deptForm.name" label="Department Name" required />
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="tonal" color="secondary" @click="deptDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">Save Department</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Create Work Location Dialog -->
    <v-dialog v-model="locDialog" max-width="520" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Add Work Location</div>
        <v-form @submit.prevent="createWorkLocation">
          <v-select v-model="locForm.companyId" :items="overview.companies" item-title="name" item-value="id" label="Company" class="mb-3" required />
          <v-row dense>
            <v-col cols="5"><v-text-field v-model="locForm.code" label="Location Code" required /></v-col>
            <v-col cols="7"><v-text-field v-model="locForm.name" label="Location Name" required /></v-col>
          </v-row>
          <v-select v-model="locForm.cityId" :items="lookups?.cities ?? []" item-title="name" item-value="id" label="City" clearable class="mb-3" />
          <v-text-field v-model.number="locForm.geofenceRadiusMeters" label="Geofence Radius (meters)" type="number" class="mb-3" />
          <v-textarea v-model="locForm.address" label="Address" rows="2" />
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="tonal" color="secondary" @click="locDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">Save Location</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
