<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  EmployeeListResult,
  JobGradeItem,
  JobPositionItem,
  LegalEntityItem,
  OrgUnitItem,
  OrgUnitTypeItem,
  WorkLocationItem,
} from '@/types/api'

const snackbar = useSnackbarStore()
const activeTab = ref('org-tree')
const loading = ref(false)
const saving = ref(false)

const legalEntities = ref<LegalEntityItem[]>([])
const workLocations = ref<WorkLocationItem[]>([])
const orgUnitTypes = ref<OrgUnitTypeItem[]>([])
const orgUnits = ref<OrgUnitItem[]>([])
const jobGrades = ref<JobGradeItem[]>([])
const jobPositions = ref<JobPositionItem[]>([])
const employeeChoices = ref<{ id: string; label: string }[]>([])

const timeZones = ['Asia/Jakarta', 'Asia/Makassar', 'Asia/Jayapura', 'UTC']

// Dialog states
const leDialog = ref(false)
const editingLe = ref<LegalEntityItem | null>(null)
const leForm = ref({ code: '', name: '', taxId: '', address: '', isDefault: false, isActive: true })

const locDialog = ref(false)
const editingLoc = ref<WorkLocationItem | null>(null)
const locForm = ref({
  legalEntityId: '',
  code: '',
  name: '',
  address: '',
  timeZone: 'Asia/Jakarta',
  latitude: null as number | null,
  longitude: null as number | null,
  geofenceRadiusMeters: 150,
  isActive: true,
})

const typeDialog = ref(false)
const editingType = ref<OrgUnitTypeItem | null>(null)
const typeForm = ref({ code: '', name: '', levelOrder: 1, isActive: true })

const ouDialog = ref(false)
const editingOu = ref<OrgUnitItem | null>(null)
const ouForm = ref({
  parentId: null as string | null,
  orgUnitTypeId: '',
  legalEntityId: '',
  code: '',
  name: '',
  costCenterCode: '',
  headEmployeeId: null as string | null,
  effectiveFrom: new Date().toISOString().slice(0, 10),
  effectiveTo: '' as string,
  isActive: true,
})

const gradeDialog = ref(false)
const editingGrade = ref<JobGradeItem | null>(null)
const gradeForm = ref({
  code: '',
  name: '',
  levelRank: 1,
  minSalary: null as number | null,
  maxSalary: null as number | null,
  description: '',
  isActive: true,
})

const posDialog = ref(false)
const editingPos = ref<JobPositionItem | null>(null)
const posForm = ref({
  code: '',
  title: '',
  defaultOrgUnitId: null as string | null,
  defaultJobGradeId: null as string | null,
  isActive: true,
})

const orgUnitDepth = (path: string) => Math.max(0, path.split('/').filter(Boolean).length - 1)

const formatIdr = (val?: number | null) =>
  val == null ? '—' : `IDR ${new Intl.NumberFormat('id-ID').format(val)}`

const defaultLegalEntityId = computed(
  () => legalEntities.value.find((l) => l.isDefault)?.id ?? legalEntities.value[0]?.id ?? '',
)

const fetchAll = async () => {
  loading.value = true
  try {
    const [leRes, locRes, typeRes, ouRes, gradeRes, posRes, empRes] = await Promise.all([
      api.get<ApiResponse<LegalEntityItem[]>>('/hris/legal-entities'),
      api.get<ApiResponse<WorkLocationItem[]>>('/hris/work-locations'),
      api.get<ApiResponse<OrgUnitTypeItem[]>>('/hris/org-unit-types'),
      api.get<ApiResponse<OrgUnitItem[]>>('/hris/org-units'),
      api.get<ApiResponse<JobGradeItem[]>>('/hris/job-grades'),
      api.get<ApiResponse<JobPositionItem[]>>('/hris/job-positions'),
      api.get<ApiResponse<EmployeeListResult>>('/hris/employees', { params: { page: 1, pageSize: 100 } }).catch(() => null),
    ])
    legalEntities.value = leRes.data.data
    workLocations.value = locRes.data.data
    orgUnitTypes.value = typeRes.data.data
    orgUnits.value = ouRes.data.data
    jobGrades.value = gradeRes.data.data
    jobPositions.value = posRes.data.data
    if (empRes) {
      employeeChoices.value = empRes.data.data.pageData.items.map((e) => ({
        id: e.id,
        label: `${e.fullName} (${e.employeeNumber})`,
      }))
    }
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load organization structure'), 'error')
  } finally {
    loading.value = false
  }
}

// --- Org Unit CRUD ---
const openCreateOu = (parentId: string | null = null) => {
  editingOu.value = null
  ouForm.value = {
    parentId,
    orgUnitTypeId: orgUnitTypes.value[0]?.id ?? '',
    legalEntityId: defaultLegalEntityId.value,
    code: '',
    name: '',
    costCenterCode: '',
    headEmployeeId: null,
    effectiveFrom: new Date().toISOString().slice(0, 10),
    effectiveTo: '',
    isActive: true,
  }
  ouDialog.value = true
}

const openEditOu = (ou: OrgUnitItem) => {
  editingOu.value = ou
  ouForm.value = {
    parentId: ou.parentId ?? null,
    orgUnitTypeId: ou.orgUnitTypeId,
    legalEntityId: ou.legalEntityId,
    code: ou.code,
    name: ou.name,
    costCenterCode: ou.costCenterCode ?? '',
    headEmployeeId: ou.headEmployeeId ?? null,
    effectiveFrom: ou.effectiveFrom,
    effectiveTo: ou.effectiveTo ?? '',
    isActive: ou.isActive,
  }
  ouDialog.value = true
}

const saveOu = async () => {
  saving.value = true
  try {
    if (editingOu.value) {
      await api.put(`/hris/org-units/${editingOu.value.id}`, {
        parentId: ouForm.value.parentId || null,
        orgUnitTypeId: ouForm.value.orgUnitTypeId,
        legalEntityId: ouForm.value.legalEntityId,
        name: ouForm.value.name,
        costCenterCode: ouForm.value.costCenterCode || null,
        headEmployeeId: ouForm.value.headEmployeeId || null,
        effectiveFrom: ouForm.value.effectiveFrom,
        effectiveTo: ouForm.value.effectiveTo || null,
        isActive: ouForm.value.isActive,
      })
      snackbar.notify('Organization unit updated.')
    } else {
      await api.post('/hris/org-units', {
        parentId: ouForm.value.parentId || null,
        orgUnitTypeId: ouForm.value.orgUnitTypeId,
        legalEntityId: ouForm.value.legalEntityId,
        code: ouForm.value.code,
        name: ouForm.value.name,
        costCenterCode: ouForm.value.costCenterCode || null,
        headEmployeeId: ouForm.value.headEmployeeId || null,
        effectiveFrom: ouForm.value.effectiveFrom || null,
        isActive: ouForm.value.isActive,
      })
      snackbar.notify('Organization unit created.')
    }
    ouDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save org unit'), 'error')
  } finally {
    saving.value = false
  }
}

const deleteOu = async (ou: OrgUnitItem) => {
  if (!confirm(`Delete org unit "${ou.name}" (${ou.code})?`)) return
  try {
    await api.delete(`/hris/org-units/${ou.id}`)
    snackbar.notify('Org unit deleted.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to delete org unit'), 'error')
  }
}

// --- Org Unit Type CRUD ---
const openCreateType = () => {
  editingType.value = null
  typeForm.value = { code: '', name: '', levelOrder: orgUnitTypes.value.length + 1, isActive: true }
  typeDialog.value = true
}
const openEditType = (t: OrgUnitTypeItem) => {
  editingType.value = t
  typeForm.value = { code: t.code, name: t.name, levelOrder: t.levelOrder, isActive: t.isActive }
  typeDialog.value = true
}
const saveType = async () => {
  saving.value = true
  try {
    if (editingType.value) {
      await api.put(`/hris/org-unit-types/${editingType.value.id}`, {
        name: typeForm.value.name,
        levelOrder: Number(typeForm.value.levelOrder) || 1,
        isActive: typeForm.value.isActive,
      })
    } else {
      await api.post('/hris/org-unit-types', {
        code: typeForm.value.code,
        name: typeForm.value.name,
        levelOrder: Number(typeForm.value.levelOrder) || 1,
        isActive: typeForm.value.isActive,
      })
    }
    snackbar.notify('Org unit type saved.')
    typeDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save org unit type'), 'error')
  } finally {
    saving.value = false
  }
}

// --- Work Location CRUD ---
const openCreateLoc = () => {
  editingLoc.value = null
  locForm.value = {
    legalEntityId: defaultLegalEntityId.value,
    code: '',
    name: '',
    address: '',
    timeZone: 'Asia/Jakarta',
    latitude: null,
    longitude: null,
    geofenceRadiusMeters: 150,
    isActive: true,
  }
  locDialog.value = true
}
const openEditLoc = (l: WorkLocationItem) => {
  editingLoc.value = l
  locForm.value = {
    legalEntityId: l.legalEntityId,
    code: l.code,
    name: l.name,
    address: l.address ?? '',
    timeZone: l.timeZone,
    latitude: l.latitude ?? null,
    longitude: l.longitude ?? null,
    geofenceRadiusMeters: l.geofenceRadiusMeters,
    isActive: l.isActive,
  }
  locDialog.value = true
}
const saveLoc = async () => {
  saving.value = true
  try {
    const payload = {
      legalEntityId: locForm.value.legalEntityId,
      name: locForm.value.name,
      address: locForm.value.address || null,
      timeZone: locForm.value.timeZone,
      latitude: locForm.value.latitude === null || locForm.value.latitude === ('' as any) ? null : Number(locForm.value.latitude),
      longitude: locForm.value.longitude === null || locForm.value.longitude === ('' as any) ? null : Number(locForm.value.longitude),
      geofenceRadiusMeters: Number(locForm.value.geofenceRadiusMeters) || 150,
      isActive: locForm.value.isActive,
    }
    if (editingLoc.value) {
      await api.put(`/hris/work-locations/${editingLoc.value.id}`, payload)
    } else {
      await api.post('/hris/work-locations', { code: locForm.value.code, ...payload })
    }
    snackbar.notify('Work location saved.')
    locDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save work location'), 'error')
  } finally {
    saving.value = false
  }
}

// --- Legal Entity CRUD ---
const openCreateLe = () => {
  editingLe.value = null
  leForm.value = { code: '', name: '', taxId: '', address: '', isDefault: false, isActive: true }
  leDialog.value = true
}
const openEditLe = (l: LegalEntityItem) => {
  editingLe.value = l
  leForm.value = { code: l.code, name: l.name, taxId: l.taxId ?? '', address: l.address ?? '', isDefault: l.isDefault, isActive: l.isActive }
  leDialog.value = true
}
const saveLe = async () => {
  saving.value = true
  try {
    const payload = {
      name: leForm.value.name,
      taxId: leForm.value.taxId || null,
      address: leForm.value.address || null,
      isDefault: leForm.value.isDefault,
      isActive: leForm.value.isActive,
    }
    if (editingLe.value) {
      await api.put(`/hris/legal-entities/${editingLe.value.id}`, payload)
    } else {
      await api.post('/hris/legal-entities', { code: leForm.value.code, ...payload })
    }
    snackbar.notify('Legal entity saved.')
    leDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save legal entity'), 'error')
  } finally {
    saving.value = false
  }
}

// --- Grade & Position CRUD ---
const openCreateGrade = () => {
  editingGrade.value = null
  gradeForm.value = { code: '', name: '', levelRank: jobGrades.value.length + 1, minSalary: null, maxSalary: null, description: '', isActive: true }
  gradeDialog.value = true
}
const openEditGrade = (g: JobGradeItem) => {
  editingGrade.value = g
  gradeForm.value = { code: g.code, name: g.name, levelRank: g.levelRank, minSalary: g.minSalary ?? null, maxSalary: g.maxSalary ?? null, description: g.description ?? '', isActive: g.isActive }
  gradeDialog.value = true
}
const saveGrade = async () => {
  saving.value = true
  try {
    const payload = {
      name: gradeForm.value.name,
      levelRank: Number(gradeForm.value.levelRank) || 1,
      minSalary: gradeForm.value.minSalary ? Number(gradeForm.value.minSalary) : null,
      maxSalary: gradeForm.value.maxSalary ? Number(gradeForm.value.maxSalary) : null,
      description: gradeForm.value.description || null,
      isActive: gradeForm.value.isActive,
    }
    if (editingGrade.value) {
      await api.put(`/hris/job-grades/${editingGrade.value.id}`, payload)
    } else {
      await api.post('/hris/job-grades', { code: gradeForm.value.code, ...payload })
    }
    snackbar.notify('Job grade saved.')
    gradeDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save job grade'), 'error')
  } finally {
    saving.value = false
  }
}

const openCreatePos = () => {
  editingPos.value = null
  posForm.value = { code: '', title: '', defaultOrgUnitId: null, defaultJobGradeId: null, isActive: true }
  posDialog.value = true
}
const openEditPos = (p: JobPositionItem) => {
  editingPos.value = p
  posForm.value = { code: p.code, title: p.title, defaultOrgUnitId: p.defaultOrgUnitId ?? null, defaultJobGradeId: p.defaultJobGradeId ?? null, isActive: p.isActive }
  posDialog.value = true
}
const savePos = async () => {
  saving.value = true
  try {
    const payload = {
      title: posForm.value.title,
      defaultOrgUnitId: posForm.value.defaultOrgUnitId || null,
      defaultJobGradeId: posForm.value.defaultJobGradeId || null,
      isActive: posForm.value.isActive,
    }
    if (editingPos.value) {
      await api.put(`/hris/job-positions/${editingPos.value.id}`, payload)
    } else {
      await api.post('/hris/job-positions', { code: posForm.value.code, ...payload })
    }
    snackbar.notify('Job position saved.')
    posDialog.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save job position'), 'error')
  } finally {
    saving.value = false
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Organization Structure"
      subtitle="Configure legal entities, work locations (geofence & timezone), arbitrary org hierarchy depth, grades, and positions."
    />

    <v-card class="eb-surface">
      <v-tabs v-model="activeTab" color="primary" class="px-4">
        <v-tab value="org-tree">Org Structure ({{ orgUnits.length }})</v-tab>
        <v-tab value="locations">Work Locations ({{ workLocations.length }})</v-tab>
        <v-tab value="entities">Legal Entities ({{ legalEntities.length }})</v-tab>
        <v-tab value="grades-positions">Grades &amp; Positions</v-tab>
      </v-tabs>
      <v-divider />
      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <!-- TAB 1: Dynamic Org Tree & Org Unit Types -->
      <div v-if="activeTab === 'org-tree'" class="pa-5">
        <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-4">
          <div class="d-flex flex-wrap align-center ga-2">
            <span class="text-caption text-medium-emphasis">Hierarchy Levels:</span>
            <button
              v-for="t in orgUnitTypes"
              :key="t.id"
              type="button"
              class="eb-status-badge eb-status-badge--sm cursor-pointer"
              @click="openEditType(t)"
              title="Click to edit org unit type"
            >
              <span class="eb-mono">L{{ t.levelOrder }}</span>
              <span>{{ t.name }}</span>
            </button>
            <v-btn v-can="'Hris.Organization.Manage'" size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-plus" @click="openCreateType">
              Add Level
            </v-btn>
          </div>

          <v-btn v-can="'Hris.Organization.Manage'" color="primary" size="small" prepend-icon="mdi-plus" @click="openCreateOu(null)">
            New Org Unit
          </v-btn>
        </div>

        <v-table v-if="orgUnits.length > 0">
          <thead>
            <tr>
              <th>Unit Name &amp; Hierarchy</th>
              <th>Type</th>
              <th>Legal Entity / Cost Center</th>
              <th>Head of Unit</th>
              <th class="text-end">Headcount</th>
              <th class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="ou in orgUnits" :key="ou.id">
              <td class="py-3">
                <div class="d-flex align-center" :style="{ paddingLeft: `${orgUnitDepth(ou.hierarchyPath) * 22}px` }">
                  <v-icon v-if="orgUnitDepth(ou.hierarchyPath) > 0" size="15" color="medium-emphasis" class="me-2">
                    mdi-subdirectory-arrow-right
                  </v-icon>
                  <div>
                    <div class="text-body-2 font-weight-medium">{{ ou.name }}</div>
                    <div class="eb-mono text-caption text-medium-emphasis">{{ ou.code }} · {{ ou.hierarchyPath }}</div>
                  </div>
                </div>
              </td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">{{ ou.orgUnitTypeName }}</span>
              </td>
              <td class="text-caption">
                <div>{{ ou.legalEntityName }}</div>
                <div v-if="ou.costCenterCode" class="eb-mono text-medium-emphasis">{{ ou.costCenterCode }}</div>
              </td>
              <td class="text-body-2">{{ ou.headEmployeeName || '—' }}</td>
              <td class="text-end eb-mono eb-tabular">{{ ou.employeeCount }}</td>
              <td class="text-end text-no-wrap">
                <v-btn v-can="'Hris.Organization.Manage'" icon size="small" variant="text" title="Add child unit" @click="openCreateOu(ou.id)">
                  <v-icon size="17">mdi-plus</v-icon>
                </v-btn>
                <v-btn v-can="'Hris.Organization.Manage'" icon size="small" variant="text" title="Edit" @click="openEditOu(ou)">
                  <v-icon size="17">mdi-pencil-outline</v-icon>
                </v-btn>
                <v-btn v-can="'Hris.Organization.Manage'" icon size="small" variant="text" color="error" title="Delete" @click="deleteOu(ou)">
                  <v-icon size="17">mdi-delete-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState v-else title="No organization units defined" description="Create your first division, branch, or department." />
      </div>

      <!-- TAB 2: Work Locations -->
      <div v-else-if="activeTab === 'locations'" class="pa-5">
        <div class="d-flex justify-end mb-4">
          <v-btn v-can="'Hris.Organization.Manage'" color="primary" size="small" prepend-icon="mdi-plus" @click="openCreateLoc">
            New Work Location
          </v-btn>
        </div>

        <v-table v-if="workLocations.length > 0">
          <thead>
            <tr>
              <th>Code &amp; Name</th>
              <th>Legal Entity</th>
              <th>Timezone</th>
              <th>Geofence Coordinates</th>
              <th class="text-end">Radius</th>
              <th class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="loc in workLocations" :key="loc.id">
              <td class="py-3">
                <div class="text-body-2 font-weight-medium">{{ loc.name }}</div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ loc.code }}</div>
                <div v-if="loc.address" class="text-caption text-medium-emphasis">{{ loc.address }}</div>
              </td>
              <td class="text-body-2">{{ loc.legalEntityName }}</td>
              <td class="eb-mono text-caption">{{ loc.timeZone }}</td>
              <td class="eb-mono text-caption text-medium-emphasis">
                <span v-if="loc.latitude != null && loc.longitude != null">{{ loc.latitude }}, {{ loc.longitude }}</span>
                <span v-else>—</span>
              </td>
              <td class="text-end eb-mono eb-tabular">{{ loc.geofenceRadiusMeters }} m</td>
              <td class="text-end">
                <v-btn v-can="'Hris.Organization.Manage'" icon size="small" variant="text" @click="openEditLoc(loc)">
                  <v-icon size="17">mdi-pencil-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
        <EmptyState v-else title="No work locations" description="Add offices, branches, or plants with geofence coordinates." />
      </div>

      <!-- TAB 3: Legal Entities -->
      <div v-else-if="activeTab === 'entities'" class="pa-5">
        <div class="d-flex justify-end mb-4">
          <v-btn v-can="'Hris.Organization.Manage'" color="primary" size="small" prepend-icon="mdi-plus" @click="openCreateLe">
            New Legal Entity
          </v-btn>
        </div>

        <v-table v-if="legalEntities.length > 0">
          <thead>
            <tr>
              <th>Code &amp; Legal Name</th>
              <th>Tax ID (NPWP)</th>
              <th>Address</th>
              <th>Status</th>
              <th class="text-end">Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="le in legalEntities" :key="le.id">
              <td class="py-3">
                <div class="d-flex align-center ga-2">
                  <span class="text-body-2 font-weight-medium">{{ le.name }}</span>
                  <span v-if="le.isDefault" class="eb-status-badge eb-status-badge--sm">Default</span>
                </div>
                <div class="eb-mono text-caption text-medium-emphasis">{{ le.code }}</div>
              </td>
              <td class="eb-mono text-caption">{{ le.taxId || '—' }}</td>
              <td class="text-caption text-medium-emphasis">{{ le.address || '—' }}</td>
              <td>
                <span class="eb-status-badge eb-status-badge--sm">
                  <span class="eb-status-dot" :style="{ backgroundColor: le.isActive ? 'rgb(var(--v-theme-success))' : '#71717A' }" />
                  <span>{{ le.isActive ? 'Active' : 'Inactive' }}</span>
                </span>
              </td>
              <td class="text-end">
                <v-btn v-can="'Hris.Organization.Manage'" icon size="small" variant="text" @click="openEditLe(le)">
                  <v-icon size="17">mdi-pencil-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </div>

      <!-- TAB 4: Grades & Positions -->
      <div v-else class="pa-5">
        <v-row>
          <v-col cols="12" lg="6">
            <div class="d-flex align-center justify-space-between mb-3">
              <div class="text-subtitle-2 font-weight-semibold">Job Grades ({{ jobGrades.length }})</div>
              <v-btn v-can="'Hris.Organization.Manage'" size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-plus" @click="openCreateGrade">
                New Grade
              </v-btn>
            </div>
            <div style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <v-table density="compact">
                <thead>
                  <tr>
                    <th>Grade</th>
                    <th class="text-end">Salary Band</th>
                    <th class="text-end">Edit</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="g in jobGrades" :key="g.id">
                    <td class="py-2">
                      <span class="eb-mono font-weight-medium me-2">{{ g.code }}</span>
                      <span class="text-body-2">{{ g.name }}</span>
                    </td>
                    <td class="text-end eb-mono eb-tabular text-caption text-medium-emphasis">
                      {{ formatIdr(g.minSalary) }} – {{ formatIdr(g.maxSalary) }}
                    </td>
                    <td class="text-end">
                      <v-btn v-can="'Hris.Organization.Manage'" icon size="x-small" variant="text" @click="openEditGrade(g)">
                        <v-icon size="15">mdi-pencil-outline</v-icon>
                      </v-btn>
                    </td>
                  </tr>
                </tbody>
              </v-table>
            </div>
          </v-col>

          <v-col cols="12" lg="6">
            <div class="d-flex align-center justify-space-between mb-3">
              <div class="text-subtitle-2 font-weight-semibold">Job Positions ({{ jobPositions.length }})</div>
              <v-btn v-can="'Hris.Organization.Manage'" size="x-small" variant="outlined" color="secondary" prepend-icon="mdi-plus" @click="openCreatePos">
                New Position
              </v-btn>
            </div>
            <div style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <v-table density="compact">
                <thead>
                  <tr>
                    <th>Position</th>
                    <th>Default Unit / Grade</th>
                    <th class="text-end">Edit</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="p in jobPositions" :key="p.id">
                    <td class="py-2">
                      <div class="text-body-2 font-weight-medium">{{ p.title }}</div>
                      <div class="eb-mono text-caption text-medium-emphasis">{{ p.code }}</div>
                    </td>
                    <td class="text-caption text-medium-emphasis">
                      {{ p.defaultOrgUnitName || '—' }} · {{ p.defaultJobGradeName || '—' }}
                    </td>
                    <td class="text-end">
                      <v-btn v-can="'Hris.Organization.Manage'" icon size="x-small" variant="text" @click="openEditPos(p)">
                        <v-icon size="15">mdi-pencil-outline</v-icon>
                      </v-btn>
                    </td>
                  </tr>
                </tbody>
              </v-table>
            </div>
          </v-col>
        </v-row>
      </div>
    </v-card>

    <!-- Dialog: Org Unit -->
    <v-dialog v-model="ouDialog" max-width="580" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">{{ editingOu ? 'Edit Org Unit' : 'New Org Unit' }}</div>
          <v-btn icon variant="text" size="x-small" @click="ouDialog = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>
        <v-form @submit.prevent="saveOu">
          <v-row dense>
            <v-col cols="12" sm="5">
              <v-text-field v-model="ouForm.code" label="Unit Code" :disabled="Boolean(editingOu)" required />
            </v-col>
            <v-col cols="12" sm="7">
              <v-text-field v-model="ouForm.name" label="Unit Name" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="ouForm.orgUnitTypeId" :items="orgUnitTypes" item-title="name" item-value="id" label="Org Unit Type" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="ouForm.legalEntityId" :items="legalEntities" item-title="name" item-value="id" label="Legal Entity" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="ouForm.parentId" :items="orgUnits.filter((x) => x.id !== editingOu?.id)" item-title="name" item-value="id" label="Parent Org Unit" clearable />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="ouForm.headEmployeeId" :items="employeeChoices" item-title="label" item-value="id" label="Head of Unit (for OrgUnitHead Approval)" clearable />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="ouForm.costCenterCode" label="Cost Center Code" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="ouForm.effectiveFrom" label="Effective From" type="date" required />
            </v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="ouDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Unit</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Dialog: Org Unit Type -->
    <v-dialog v-model="typeDialog" max-width="440" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ editingType ? 'Edit Hierarchy Level' : 'New Hierarchy Level' }}</div>
        <v-form @submit.prevent="saveType">
          <v-text-field v-model="typeForm.code" label="Code (e.g. SECTION)" :disabled="Boolean(editingType)" class="mb-3" required />
          <v-text-field v-model="typeForm.name" label="Name" class="mb-3" required />
          <v-text-field v-model.number="typeForm.levelOrder" label="Level Order" type="number" class="mb-4" required />
          <div class="d-flex justify-end ga-2">
            <v-btn variant="outlined" color="secondary" size="small" @click="typeDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Dialog: Work Location -->
    <v-dialog v-model="locDialog" max-width="560" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ editingLoc ? 'Edit Work Location' : 'New Work Location' }}</div>
        <v-form @submit.prevent="saveLoc">
          <v-row dense>
            <v-col cols="12" sm="4"><v-text-field v-model="locForm.code" label="Code" :disabled="Boolean(editingLoc)" required /></v-col>
            <v-col cols="12" sm="8"><v-text-field v-model="locForm.name" label="Location Name" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="locForm.legalEntityId" :items="legalEntities" item-title="name" item-value="id" label="Legal Entity" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="locForm.timeZone" :items="timeZones" label="Timezone" required /></v-col>
            <v-col cols="12"><v-text-field v-model="locForm.address" label="Address" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="locForm.latitude" label="Latitude" type="number" step="0.000001" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="locForm.longitude" label="Longitude" type="number" step="0.000001" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="locForm.geofenceRadiusMeters" label="Radius (m)" type="number" /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="locDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Location</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Dialog: Legal Entity -->
    <v-dialog v-model="leDialog" max-width="500" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ editingLe ? 'Edit Legal Entity' : 'New Legal Entity' }}</div>
        <v-form @submit.prevent="saveLe">
          <v-text-field v-model="leForm.code" label="Code" :disabled="Boolean(editingLe)" class="mb-3" required />
          <v-text-field v-model="leForm.name" label="Legal Name (PT)" class="mb-3" required />
          <v-text-field v-model="leForm.taxId" label="NPWP / Tax ID" class="mb-3" />
          <v-textarea v-model="leForm.address" label="Address" rows="2" class="mb-2" />
          <v-switch v-model="leForm.isDefault" label="Default legal entity" color="primary" hide-details />
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="leDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Entity</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Dialog: Job Grade -->
    <v-dialog v-model="gradeDialog" max-width="480" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ editingGrade ? 'Edit Job Grade' : 'New Job Grade' }}</div>
        <v-form @submit.prevent="saveGrade">
          <v-row dense>
            <v-col cols="12" sm="4"><v-text-field v-model="gradeForm.code" label="Code" :disabled="Boolean(editingGrade)" required /></v-col>
            <v-col cols="12" sm="8"><v-text-field v-model="gradeForm.name" label="Name" required /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="gradeForm.levelRank" label="Rank" type="number" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="gradeForm.minSalary" label="Min Salary" type="number" /></v-col>
            <v-col cols="12" sm="4"><v-text-field v-model.number="gradeForm.maxSalary" label="Max Salary" type="number" /></v-col>
            <v-col cols="12"><v-text-field v-model="gradeForm.description" label="Description" /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="gradeDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Grade</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Dialog: Job Position -->
    <v-dialog v-model="posDialog" max-width="480" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">{{ editingPos ? 'Edit Job Position' : 'New Job Position' }}</div>
        <v-form @submit.prevent="savePos">
          <v-text-field v-model="posForm.code" label="Position Code" :disabled="Boolean(editingPos)" class="mb-3" required />
          <v-text-field v-model="posForm.title" label="Position Title" class="mb-3" required />
          <v-select v-model="posForm.defaultOrgUnitId" :items="orgUnits" item-title="name" item-value="id" label="Default Org Unit" clearable class="mb-3" />
          <v-select v-model="posForm.defaultJobGradeId" :items="jobGrades" item-title="name" item-value="id" label="Default Job Grade" clearable />
          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="posDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Position</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
