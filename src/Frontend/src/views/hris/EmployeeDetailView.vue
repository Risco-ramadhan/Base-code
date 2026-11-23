<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import ApprovalStatusChip from '@/components/approval/ApprovalStatusChip.vue'
import ApprovalTimelineDialog from '@/components/approval/ApprovalTimelineDialog.vue'
import type { ApiResponse } from '@/types/api'
import type { Employee360 } from '@/types/hris'

const route = useRoute()
const router = useRouter()
const snackbar = useSnackbarStore()

const loading = ref(true)
const saving = ref(false)
const tab = ref('employment')
const emp = ref<Employee360 | null>(null)

const personalForm = ref({
  ktpNumber: '',
  passportNo: '',
  npwp: '',
  bpjsKesehatanNo: '',
  bpjsTkNo: '',
  drivingLicenseNo: '',
  taxStatus: 'TK/0',
})

const contactForm = ref({
  emailCompany: '',
  emailPersonal: '',
  mobileNo: '',
  emergencyContactName: '',
  emergencyRelation: '',
  emergencyPhone: '',
})

const depDialog = ref(false)
const depForm = ref({ fullName: '', relationship: 'Child', gender: 'Male', dateOfBirth: '', nationalIdNo: '', isTaxDependent: true, isBpjsCovered: true })

const eduDialog = ref(false)
const eduForm = ref({ degree: 'S1', institutionName: '', major: '', startYear: 2016, graduationYear: 2020, gpa: 3.5 })

const timelineOpen = ref(false)
const selectedInstanceId = ref<string | null>(null)

const loadEmployee = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<Employee360>>(`/hris/employees/${route.params.id}`)
    emp.value = data.data
    personalForm.value = {
      ktpNumber: data.data.personalDetail.ktpNumber || '',
      passportNo: data.data.personalDetail.passportNo || '',
      npwp: data.data.personalDetail.npwp || '',
      bpjsKesehatanNo: data.data.personalDetail.bpjsKesehatanNo || '',
      bpjsTkNo: data.data.personalDetail.bpjsTkNo || '',
      drivingLicenseNo: data.data.personalDetail.drivingLicenseNo || '',
      taxStatus: data.data.personalDetail.taxStatus || 'TK/0',
    }
    contactForm.value = {
      emailCompany: data.data.primaryContact?.emailCompany || '',
      emailPersonal: data.data.primaryContact?.emailPersonal || '',
      mobileNo: data.data.primaryContact?.mobileNo || '',
      emergencyContactName: data.data.primaryContact?.emergencyContactName || '',
      emergencyRelation: data.data.primaryContact?.emergencyRelation || '',
      emergencyPhone: data.data.primaryContact?.emergencyPhone || '',
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Employee not found', 'error')
    router.push('/hris/employees')
  } finally {
    loading.value = false
  }
}

const savePersonal = async () => {
  if (!emp.value) return
  saving.value = true
  try {
    await api.put(`/hris/employees/${emp.value.id}/personal-detail`, {
      ...personalForm.value,
      passportExpiry: null,
      visaNo: null,
      kitasNo: null,
    })
    snackbar.notify('Personal, PTKP & BPJS details saved.')
    await loadEmployee()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const saveContact = async () => {
  if (!emp.value) return
  saving.value = true
  try {
    await api.put(`/hris/employees/${emp.value.id}/contact`, contactForm.value)
    snackbar.notify('Contact & emergency info saved.')
    await loadEmployee()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Save failed', 'error')
  } finally {
    saving.value = false
  }
}

const addDependent = async () => {
  if (!emp.value) return
  saving.value = true
  try {
    await api.post(`/hris/employees/${emp.value.id}/dependents`, {
      ...depForm.value,
      dateOfBirth: depForm.value.dateOfBirth || null,
    })
    snackbar.notify('Family dependent added.')
    depDialog.value = false
    depForm.value = { fullName: '', relationship: 'Child', gender: 'Male', dateOfBirth: '', nationalIdNo: '', isTaxDependent: true, isBpjsCovered: true }
    await loadEmployee()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to add dependent', 'error')
  } finally {
    saving.value = false
  }
}

const removeDependent = async (depId: string) => {
  if (!emp.value || !window.confirm('Remove dependent?')) return
  await api.delete(`/hris/employees/${emp.value.id}/dependents/${depId}`)
  snackbar.notify('Dependent removed.')
  await loadEmployee()
}

const addEducation = async () => {
  if (!emp.value) return
  saving.value = true
  try {
    await api.post(`/hris/employees/${emp.value.id}/educations`, eduForm.value)
    snackbar.notify('Education added.')
    eduDialog.value = false
    await loadEmployee()
  } finally {
    saving.value = false
  }
}

onMounted(loadEmployee)
</script>

<template>
  <div>
    <div class="d-flex align-center justify-space-between mb-4">
      <v-btn variant="text" prepend-icon="mdi-arrow-left" @click="router.push('/hris/employees')">
        Back to Employee Directory
      </v-btn>
      <v-btn color="primary" variant="tonal" prepend-icon="mdi-account-arrow-up-outline" @click="router.push('/hris/movements')">
        Career Movements
      </v-btn>
    </div>

    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-4" />

    <template v-if="emp">
      <!-- Materio 360° Employee Header Card -->
      <v-card class="materio-card pa-6 mb-5">
        <div class="d-flex flex-wrap align-center justify-space-between ga-4">
          <div class="d-flex align-center ga-4">
            <v-avatar color="primary" size="68" rounded="lg">
              <span class="text-h5 font-weight-bold text-white">
                {{ emp.fullName.split(' ').slice(0, 2).map((s) => s[0]).join('').toUpperCase() }}
              </span>
            </v-avatar>
            <div>
              <div class="d-flex flex-wrap align-center ga-2">
                <span class="text-h5 font-weight-bold">{{ emp.fullName }}</span>
                <v-chip size="small" color="primary" variant="tonal">{{ emp.employeeNo }}</v-chip>
                <v-chip size="small" color="success" variant="tonal">{{ emp.activeEmployment?.employmentStatusName || 'Active' }}</v-chip>
                <v-chip v-if="emp.linkedUsername" size="small" color="info" variant="tonal" prepend-icon="mdi-account-key">
                  ESS: @{{ emp.linkedUsername }}
                </v-chip>
              </div>
              <div class="text-body-2 text-medium-emphasis mt-1">
                <strong>{{ emp.activeEmployment?.positionName }}</strong> ({{ emp.activeEmployment?.gradeCode }}) •
                {{ emp.activeEmployment?.departmentName }} • <strong>{{ emp.companyName }}</strong>
              </div>
              <div class="text-caption text-medium-emphasis mt-1">
                Hired: {{ new Date(emp.hireDate).toLocaleDateString() }} • Location: {{ emp.activeEmployment?.workLocationName || '—' }} •
                PTKP: <strong>{{ emp.personalDetail.taxStatus }}</strong>
              </div>
            </div>
          </div>
        </div>
      </v-card>

      <!-- 360° Tabs -->
      <v-card class="materio-card">
        <v-tabs v-model="tab" color="primary" class="px-4 pt-2" show-arrows>
          <v-tab value="employment" prepend-icon="mdi-briefcase-outline">Employment</v-tab>
          <v-tab value="personal" prepend-icon="mdi-card-account-details-outline">Tax (PTKP) &amp; BPJS</v-tab>
          <v-tab value="contacts" prepend-icon="mdi-phone-outline">Contacts &amp; Address</v-tab>
          <v-tab value="dependents" prepend-icon="mdi-account-child-outline">Family &amp; Dependents ({{ emp.dependents.length }})</v-tab>
          <v-tab value="background" prepend-icon="mdi-school-outline">Education &amp; Experience</v-tab>
          <v-tab value="movements" prepend-icon="mdi-swap-horizontal-bold">Career Movements ({{ emp.movements.length }})</v-tab>
        </v-tabs>
        <v-divider />

        <v-window v-model="tab">
          <!-- Tab 1: Employment -->
          <v-window-item value="employment" class="pa-6">
            <v-row>
              <v-col cols="12" md="6">
                <v-list density="compact">
                  <v-list-item title="Company (Legal Entity)" :subtitle="emp.activeEmployment?.companyName" prepend-icon="mdi-domain" />
                  <v-list-item title="Department" :subtitle="emp.activeEmployment?.departmentName" prepend-icon="mdi-sitemap" />
                  <v-list-item title="Position & Grade" :subtitle="`${emp.activeEmployment?.positionName} (${emp.activeEmployment?.gradeCode})`" prepend-icon="mdi-account-tie" />
                  <v-list-item title="Work Location" :subtitle="emp.activeEmployment?.workLocationName || '—'" prepend-icon="mdi-map-marker" />
                </v-list>
              </v-col>
              <v-col cols="12" md="6">
                <v-list density="compact">
                  <v-list-item title="Employment Type" :subtitle="emp.activeEmployment?.employmentTypeName" prepend-icon="mdi-file-sign" />
                  <v-list-item title="Join Date" :subtitle="new Date(emp.hireDate).toLocaleDateString()" prepend-icon="mdi-calendar-check" />
                  <v-list-item title="Gender / Religion / Marital" :subtitle="`${emp.gender} • ${emp.religionName || '—'} • ${emp.maritalStatusName || '—'}`" prepend-icon="mdi-account-heart-outline" />
                  <v-list-item title="Place / Date of Birth" :subtitle="`${emp.placeOfBirth || '—'} / ${emp.dateOfBirth ? new Date(emp.dateOfBirth).toLocaleDateString() : '—'}`" prepend-icon="mdi-cake-variant-outline" />
                </v-list>
              </v-col>
            </v-row>
          </v-window-item>

          <!-- Tab 2: Personal, PTKP & BPJS -->
          <v-window-item value="personal" class="pa-6">
            <v-row dense>
              <v-col cols="12" sm="4"><v-text-field v-model="personalForm.ktpNumber" label="KTP (NIK)" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="personalForm.npwp" label="NPWP" /></v-col>
              <v-col cols="12" sm="4">
                <v-select v-model="personalForm.taxStatus" :items="['TK/0', 'TK/1', 'TK/2', 'TK/3', 'K/0', 'K/1', 'K/2', 'K/3']" label="Tax Status (PTKP — PPh 21 TER)" />
              </v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="personalForm.bpjsKesehatanNo" label="BPJS Kesehatan No" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="personalForm.bpjsTkNo" label="BPJS Ketenagakerjaan (KPJ)" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="personalForm.passportNo" label="Passport No" /></v-col>
            </v-row>
            <div class="d-flex justify-end mt-3">
              <v-btn v-can="'Hris.Employees.Edit'" color="primary" :loading="saving" prepend-icon="mdi-content-save" @click="savePersonal">
                Save Tax &amp; BPJS Details
              </v-btn>
            </div>
          </v-window-item>

          <!-- Tab 3: Contacts & Addresses -->
          <v-window-item value="contacts" class="pa-6">
            <v-row dense>
              <v-col cols="12" sm="4"><v-text-field v-model="contactForm.emailCompany" label="Company Email" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="contactForm.emailPersonal" label="Personal Email" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="contactForm.mobileNo" label="Mobile Phone" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="contactForm.emergencyContactName" label="Emergency Contact Name" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="contactForm.emergencyRelation" label="Relationship" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="contactForm.emergencyPhone" label="Emergency Phone" /></v-col>
            </v-row>
            <div class="d-flex justify-end mt-3">
              <v-btn v-can="'Hris.Employees.Edit'" color="primary" :loading="saving" prepend-icon="mdi-content-save" @click="saveContact">
                Save Contact Info
              </v-btn>
            </div>
          </v-window-item>

          <!-- Tab 4: Family & Dependents -->
          <v-window-item value="dependents" class="pa-6">
            <div class="d-flex justify-space-between align-center mb-3">
              <div class="text-subtitle-2 font-weight-bold">Family Members &amp; Dependents (PTKP &amp; BPJS Kesehatan)</div>
              <v-btn v-can="'Hris.Employees.Edit'" size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="depDialog = true">
                Add Dependent
              </v-btn>
            </div>
            <v-table density="comfortable" class="border rounded-lg">
              <thead>
                <tr><th>Name</th><th>Relationship</th><th>Gender</th><th>PTKP Tax</th><th>BPJS Kesehatan</th><th class="text-end">Action</th></tr>
              </thead>
              <tbody>
                <tr v-for="d in emp.dependents" :key="d.id">
                  <td class="font-weight-semibold">{{ d.fullName }}</td>
                  <td>{{ d.relationship }}</td>
                  <td>{{ d.gender }}</td>
                  <td><v-chip size="x-small" :color="d.isTaxDependent ? 'success' : 'secondary'" variant="tonal">{{ d.isTaxDependent ? 'Counted' : 'No' }}</v-chip></td>
                  <td><v-chip size="x-small" :color="d.isBpjsCovered ? 'info' : 'secondary'" variant="tonal">{{ d.isBpjsCovered ? 'Covered' : 'No' }}</v-chip></td>
                  <td class="text-end">
                    <v-btn v-can="'Hris.Employees.Edit'" icon size="x-small" variant="text" color="error" @click="removeDependent(d.id)">
                      <v-icon size="16">mdi-delete-outline</v-icon>
                    </v-btn>
                  </td>
                </tr>
                <tr v-if="emp.dependents.length === 0">
                  <td colspan="6" class="text-center text-caption text-medium-emphasis py-5">No dependents recorded.</td>
                </tr>
              </tbody>
            </v-table>
          </v-window-item>

          <!-- Tab 5: Education & Experience -->
          <v-window-item value="background" class="pa-6">
            <div class="d-flex justify-space-between align-center mb-3">
              <div class="text-subtitle-2 font-weight-bold">Education History</div>
              <v-btn v-can="'Hris.Employees.Edit'" size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="eduDialog = true">
                Add Education
              </v-btn>
            </div>
            <v-table density="compact" class="border rounded-lg mb-5">
              <thead><tr><th>Degree</th><th>Institution</th><th>Major</th><th>Years</th><th>GPA</th></tr></thead>
              <tbody>
                <tr v-for="ed in emp.educations" :key="ed.id">
                  <td class="font-weight-bold">{{ ed.degree }}</td>
                  <td>{{ ed.institutionName }}</td>
                  <td>{{ ed.major || '—' }}</td>
                  <td>{{ ed.startYear }} - {{ ed.graduationYear }}</td>
                  <td>{{ ed.gpa || '—' }}</td>
                </tr>
                <tr v-if="emp.educations.length === 0">
                  <td colspan="5" class="text-center text-caption text-medium-emphasis py-4">No education records yet.</td>
                </tr>
              </tbody>
            </v-table>

            <div class="text-subtitle-2 font-weight-bold mb-2">Previous Work Experience</div>
            <v-table density="compact" class="border rounded-lg">
              <thead><tr><th>Company</th><th>Job Title</th><th>Period</th><th>Summary</th></tr></thead>
              <tbody>
                <tr v-for="ex in emp.experiences" :key="ex.id">
                  <td class="font-weight-semibold">{{ ex.companyName }}</td>
                  <td>{{ ex.jobTitle }}</td>
                  <td class="text-caption">{{ new Date(ex.startDate).getFullYear() }} - {{ ex.endDate ? new Date(ex.endDate).getFullYear() : 'Present' }}</td>
                  <td class="text-caption text-medium-emphasis">{{ ex.summary || '—' }}</td>
                </tr>
                <tr v-if="emp.experiences.length === 0">
                  <td colspan="4" class="text-center text-caption text-medium-emphasis py-4">No work experience recorded.</td>
                </tr>
              </tbody>
            </v-table>
          </v-window-item>

          <!-- Tab 6: Career Movements -->
          <v-window-item value="movements" class="pa-6">
            <v-table density="comfortable" class="border rounded-lg">
              <thead><tr><th>Document</th><th>Type</th><th>Target Placement</th><th>Effective</th><th>Status</th><th class="text-end">Timeline</th></tr></thead>
              <tbody>
                <tr v-for="m in emp.movements" :key="m.id">
                  <td class="font-weight-bold text-primary">{{ m.documentNumber }}</td>
                  <td><v-chip size="x-small" color="info" variant="tonal">{{ m.movementType }}</v-chip></td>
                  <td class="text-caption">{{ m.toCompanyName }} • {{ m.toDepartmentName }} • <strong>{{ m.toPositionName }}</strong></td>
                  <td class="text-caption">{{ new Date(m.effectiveDate).toLocaleDateString() }}</td>
                  <td><ApprovalStatusChip :status="m.approvalStatus" :current-step="m.currentStepOrder" :total-steps="m.totalSteps" /></td>
                  <td class="text-end">
                    <v-btn v-if="m.approvalInstanceId" icon size="small" variant="text" color="info" @click="selectedInstanceId = m.approvalInstanceId; timelineOpen = true">
                      <v-icon size="18">mdi-timeline-text-outline</v-icon>
                    </v-btn>
                  </td>
                </tr>
                <tr v-if="emp.movements.length === 0">
                  <td colspan="6" class="text-center text-caption text-medium-emphasis py-5">No career movement records yet.</td>
                </tr>
              </tbody>
            </v-table>
          </v-window-item>
        </v-window>
      </v-card>
    </template>

    <!-- Add Dependent Dialog -->
    <v-dialog v-model="depDialog" max-width="480" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Add Family Member / Dependent</div>
        <v-text-field v-model="depForm.fullName" label="Full Name" class="mb-3" required />
        <v-row dense>
          <v-col cols="6"><v-select v-model="depForm.relationship" :items="['Spouse', 'Child', 'Parent']" label="Relationship" /></v-col>
          <v-col cols="6"><v-select v-model="depForm.gender" :items="['Male', 'Female']" label="Gender" /></v-col>
        </v-row>
        <v-switch v-model="depForm.isTaxDependent" label="Count as PTKP Tax Dependent" color="success" hide-details />
        <v-switch v-model="depForm.isBpjsCovered" label="Covered under BPJS Kesehatan" color="info" hide-details />
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="depDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="addDependent">Save</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Add Education Dialog -->
    <v-dialog v-model="eduDialog" max-width="480" persistent>
      <v-card class="materio-card pa-6">
        <div class="text-h6 font-weight-bold mb-4">Add Education</div>
        <v-select v-model="eduForm.degree" :items="['SMA', 'D3', 'S1', 'S2', 'S3']" label="Degree" class="mb-3" />
        <v-text-field v-model="eduForm.institutionName" label="Institution / University" class="mb-3" required />
        <v-text-field v-model="eduForm.major" label="Major" class="mb-3" />
        <v-row dense>
          <v-col cols="4"><v-text-field v-model.number="eduForm.startYear" label="Start Year" type="number" /></v-col>
          <v-col cols="4"><v-text-field v-model.number="eduForm.graduationYear" label="Grad Year" type="number" /></v-col>
          <v-col cols="4"><v-text-field v-model.number="eduForm.gpa" label="GPA" type="number" step="0.01" /></v-col>
        </v-row>
        <div class="d-flex justify-end ga-2 mt-5">
          <v-btn variant="tonal" color="secondary" @click="eduDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="addEducation">Save</v-btn>
        </div>
      </v-card>
    </v-dialog>

    <ApprovalTimelineDialog v-model="timelineOpen" :instance-id="selectedInstanceId" @acted="loadEmployee" />
  </div>
</template>
