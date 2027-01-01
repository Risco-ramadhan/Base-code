<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type {
  ApiResponse,
  CustomFieldDefinition,
  EmployeeDetail,
  EmployeeListItem,
  EmployeeListResult,
  EmployeeStatusCounts,
  JobGradeItem,
  JobPositionItem,
  LegalEntityItem,
  OrgUnitItem,
  PagedResponse,
  UserListItem,
  WorkLocationItem,
} from '@/types/api'

const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const items = ref<EmployeeListItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(15)
const search = ref('')
const filterStatus = ref<string | null>(null)
const filterOrgUnitId = ref<string | null>(null)
const filterLocationId = ref<string | null>(null)
const filterEmpType = ref<string | null>(null)
const effectiveDataScope = ref('All')
const counts = ref<EmployeeStatusCounts>({ total: 0, active: 0, probation: 0, resigned: 0, expiringContracts: 0 })

// Master dropdowns & dynamic custom fields
const legalEntities = ref<LegalEntityItem[]>([])
const orgUnits = ref<OrgUnitItem[]>([])
const workLocations = ref<WorkLocationItem[]>([])
const jobPositions = ref<JobPositionItem[]>([])
const jobGrades = ref<JobGradeItem[]>([])
const users = ref<UserListItem[]>([])
const customFields = ref<CustomFieldDefinition[]>([])

// Slide-Over Employee Profile Drawer
const drawerOpen = ref(false)
const drawerLoading = ref(false)
const drawerTab = ref('profile')
const selectedDetail = ref<EmployeeDetail | null>(null)

// Create / Edit Employee Dialog
const formDialog = ref(false)
const editingEmployee = ref<EmployeeDetail | null>(null)
const todayIso = new Date().toISOString().slice(0, 10)
const empForm = ref({
  employeeNumber: '',
  attendanceDevicePin: '',
  userId: null as string | null,
  fullName: '',
  preferredName: '',
  email: '',
  phone: '',
  gender: 'Male',
  dateOfBirth: '',
  nationalId: '',
  taxId: '',
  ptkpStatus: 'TK/0',
  bankName: '',
  bankAccountNumber: '',
  bankAccountHolder: '',
  joinDate: todayIso,
  resignDate: '',
  employmentStatus: 'Active',
  employmentType: 'PKWTT',
  customAttributes: {} as Record<string, any>,
  // Initial assignment (Create only)
  legalEntityId: '',
  orgUnitId: '',
  workLocationId: '',
  jobPositionId: '',
  jobGradeId: null as string | null,
  directManagerEmployeeId: null as string | null,
  matrixManagerEmployeeId: null as string | null,
  initialContractNumber: '',
  initialContractEndDate: '',
})

// Record Effective-Dated Assignment Mutation / Promotion Dialog
const assignDialog = ref(false)
const assignForm = ref({
  effectiveFrom: todayIso,
  changeReason: 'Promotion',
  legalEntityId: '',
  orgUnitId: '',
  workLocationId: '',
  jobPositionId: '',
  jobGradeId: null as string | null,
  directManagerEmployeeId: null as string | null,
  matrixManagerEmployeeId: null as string | null,
  notes: '',
})

// Add Contract Dialog
const contractDialog = ref(false)
const contractForm = ref({
  contractNumber: '',
  contractType: 'PKWT',
  startDate: todayIso,
  endDate: '',
  probationEndDate: '',
  status: 'Active',
  notes: '',
})

const headers = [
  { title: 'Employee', key: 'employeeNumber', sortable: false, minWidth: '220px' },
  { title: 'Position & Org Unit', key: 'jobPositionTitle', sortable: false },
  { title: 'Work Location', key: 'workLocationName', sortable: false },
  { title: 'Type & Manager', key: 'employmentType', sortable: false },
  { title: 'Status', key: 'employmentStatus', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const ptkpOptions = ['TK/0', 'TK/1', 'TK/2', 'TK/3', 'K/0', 'K/1', 'K/2', 'K/3']
const employmentTypes = ['PKWTT', 'PKWT', 'Daily', 'Intern', 'Outsourcing']
const employmentStatuses = ['Active', 'Probation', 'Suspended', 'Resigned', 'Terminated']
const changeReasons = ['Promotion', 'Mutation', 'Demotion', 'Restructure', 'Correction']

const managerOptions = computed(() =>
  items.value.map((e) => ({ id: e.id, label: `${e.fullName} (${e.employeeNumber})` })),
)

const statusDotColor = (status: string) => {
  switch (status) {
    case 'Active':
      return 'rgb(var(--v-theme-success))'
    case 'Probation':
      return 'rgb(var(--v-theme-warning))'
    case 'Suspended':
      return 'rgb(var(--v-theme-info))'
    case 'Resigned':
    case 'Terminated':
      return 'rgb(var(--v-theme-error))'
    default:
      return '#71717A'
  }
}

const fetchMasters = async () => {
  const [leRes, ouRes, locRes, posRes, grdRes, cfRes, usrRes] = await Promise.all([
    api.get<ApiResponse<LegalEntityItem[]>>('/hris/legal-entities', { params: { includeInactive: false } }).catch(() => null),
    api.get<ApiResponse<OrgUnitItem[]>>('/hris/org-units', { params: { includeInactive: false } }).catch(() => null),
    api.get<ApiResponse<WorkLocationItem[]>>('/hris/work-locations', { params: { includeInactive: false } }).catch(() => null),
    api.get<ApiResponse<JobPositionItem[]>>('/hris/job-positions').catch(() => null),
    api.get<ApiResponse<JobGradeItem[]>>('/hris/job-grades').catch(() => null),
    api.get<ApiResponse<CustomFieldDefinition[]>>('/hris/custom-fields', { params: { entityType: 'Employee', includeInactive: false } }).catch(() => null),
    api.get<ApiResponse<PagedResponse<UserListItem>>>('/users', { params: { page: 1, pageSize: 100 } }).catch(() => null),
  ])
  if (leRes) legalEntities.value = leRes.data.data
  if (ouRes) orgUnits.value = ouRes.data.data
  if (locRes) workLocations.value = locRes.data.data
  if (posRes) jobPositions.value = posRes.data.data
  if (grdRes) jobGrades.value = grdRes.data.data
  if (cfRes) customFields.value = cfRes.data.data
  if (usrRes) users.value = usrRes.data.data.items
}

const fetchEmployees = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<EmployeeListResult>>('/hris/employees', {
      params: {
        search: search.value || undefined,
        orgUnitId: filterOrgUnitId.value || undefined,
        workLocationId: filterLocationId.value || undefined,
        status: filterStatus.value || undefined,
        employmentType: filterEmpType.value || undefined,
        page: page.value,
        pageSize: pageSize.value,
      },
    })
    items.value = data.data.pageData.items
    totalCount.value = data.data.pageData.totalCount
    counts.value = data.data.counts
    effectiveDataScope.value = data.data.effectiveDataScope
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load employees'), 'error')
  } finally {
    loading.value = false
  }
}

const openProfileDrawer = async (id: string) => {
  drawerOpen.value = true
  drawerTab.value = 'profile'
  drawerLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<EmployeeDetail>>(`/hris/employees/${id}`)
    selectedDetail.value = data.data
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load employee profile'), 'error')
    drawerOpen.value = false
  } finally {
    drawerLoading.value = false
  }
}

const handleRowClick = (_event: Event, payload: { item: EmployeeListItem }) => {
  openProfileDrawer(payload.item.id)
}

const clearFilters = () => {
  search.value = ''
  filterStatus.value = null
  filterOrgUnitId.value = null
  filterLocationId.value = null
  filterEmpType.value = null
  page.value = 1
  fetchEmployees()
}

const buildEmptyCustomMap = () => {
  const map: Record<string, any> = {}
  for (const cf of customFields.value) {
    map[cf.fieldKey] = cf.dataType === 'Boolean' ? false : ''
  }
  return map
}

const openCreate = () => {
  editingEmployee.value = null
  empForm.value = {
    employeeNumber: '',
    attendanceDevicePin: '',
    userId: null,
    fullName: '',
    preferredName: '',
    email: '',
    phone: '',
    gender: 'Male',
    dateOfBirth: '',
    nationalId: '',
    taxId: '',
    ptkpStatus: 'TK/0',
    bankName: '',
    bankAccountNumber: '',
    bankAccountHolder: '',
    joinDate: todayIso,
    resignDate: '',
    employmentStatus: 'Active',
    employmentType: 'PKWTT',
    customAttributes: buildEmptyCustomMap(),
    legalEntityId: legalEntities.value.find((l) => l.isDefault)?.id ?? legalEntities.value[0]?.id ?? '',
    orgUnitId: orgUnits.value[0]?.id ?? '',
    workLocationId: workLocations.value[0]?.id ?? '',
    jobPositionId: jobPositions.value[0]?.id ?? '',
    jobGradeId: jobGrades.value[0]?.id ?? null,
    directManagerEmployeeId: null,
    matrixManagerEmployeeId: null,
    initialContractNumber: '',
    initialContractEndDate: '',
  }
  formDialog.value = true
}

const openEditFromDrawer = () => {
  if (!selectedDetail.value) return
  const d = selectedDetail.value
  editingEmployee.value = d
  const mergedCustom = { ...buildEmptyCustomMap(), ...(d.customAttributes || {}) }
  empForm.value = {
    employeeNumber: d.employeeNumber,
    attendanceDevicePin: d.attendanceDevicePin || '',
    userId: d.userId ?? null,
    fullName: d.fullName,
    preferredName: d.preferredName || '',
    email: d.email || '',
    phone: d.phone || '',
    gender: d.gender || 'Male',
    dateOfBirth: d.dateOfBirth || '',
    nationalId: d.nationalId || '',
    taxId: d.taxId || '',
    ptkpStatus: d.ptkpStatus || 'TK/0',
    bankName: d.bankName || '',
    bankAccountNumber: d.bankAccountNumber || '',
    bankAccountHolder: d.bankAccountHolder || '',
    joinDate: d.joinDate,
    resignDate: d.resignDate || '',
    employmentStatus: d.employmentStatus,
    employmentType: d.employmentType,
    customAttributes: mergedCustom,
    legalEntityId: d.currentAssignment?.legalEntityId ?? '',
    orgUnitId: d.currentAssignment?.orgUnitId ?? '',
    workLocationId: d.currentAssignment?.workLocationId ?? '',
    jobPositionId: d.currentAssignment?.jobPositionId ?? '',
    jobGradeId: d.currentAssignment?.jobGradeId ?? null,
    directManagerEmployeeId: d.currentAssignment?.directManagerEmployeeId ?? null,
    matrixManagerEmployeeId: d.currentAssignment?.matrixManagerEmployeeId ?? null,
    initialContractNumber: '',
    initialContractEndDate: '',
  }
  formDialog.value = true
}

const saveEmployee = async () => {
  saving.value = true
  try {
    const cleanedCustom: Record<string, any> = {}
    for (const cf of customFields.value) {
      const val = empForm.value.customAttributes[cf.fieldKey]
      if (val !== '' && val !== null && val !== undefined) {
        cleanedCustom[cf.fieldKey] = cf.dataType === 'Number' ? Number(val) : val
      }
    }

    if (editingEmployee.value) {
      const { data } = await api.put<ApiResponse<EmployeeDetail>>(`/hris/employees/${editingEmployee.value.id}`, {
        attendanceDevicePin: empForm.value.attendanceDevicePin || null,
        userId: empForm.value.userId || null,
        fullName: empForm.value.fullName,
        preferredName: empForm.value.preferredName || null,
        email: empForm.value.email || null,
        phone: empForm.value.phone || null,
        gender: empForm.value.gender || null,
        dateOfBirth: empForm.value.dateOfBirth || null,
        nationalId: empForm.value.nationalId || null,
        taxId: empForm.value.taxId || null,
        ptkpStatus: empForm.value.ptkpStatus || null,
        bankName: empForm.value.bankName || null,
        bankAccountNumber: empForm.value.bankAccountNumber || null,
        bankAccountHolder: empForm.value.bankAccountHolder || null,
        joinDate: empForm.value.joinDate,
        resignDate: empForm.value.resignDate || null,
        employmentStatus: empForm.value.employmentStatus,
        employmentType: empForm.value.employmentType,
        customAttributes: cleanedCustom,
      })
      selectedDetail.value = data.data
      snackbar.notify('Employee profile updated.')
    } else {
      await api.post('/hris/employees', {
        employeeNumber: empForm.value.employeeNumber,
        attendanceDevicePin: empForm.value.attendanceDevicePin || null,
        userId: empForm.value.userId || null,
        fullName: empForm.value.fullName,
        preferredName: empForm.value.preferredName || null,
        email: empForm.value.email || null,
        phone: empForm.value.phone || null,
        gender: empForm.value.gender || null,
        dateOfBirth: empForm.value.dateOfBirth || null,
        nationalId: empForm.value.nationalId || null,
        taxId: empForm.value.taxId || null,
        ptkpStatus: empForm.value.ptkpStatus || null,
        bankName: empForm.value.bankName || null,
        bankAccountNumber: empForm.value.bankAccountNumber || null,
        bankAccountHolder: empForm.value.bankAccountHolder || null,
        joinDate: empForm.value.joinDate,
        employmentStatus: empForm.value.employmentStatus,
        employmentType: empForm.value.employmentType,
        customAttributes: cleanedCustom,
        legalEntityId: empForm.value.legalEntityId,
        orgUnitId: empForm.value.orgUnitId,
        workLocationId: empForm.value.workLocationId,
        jobPositionId: empForm.value.jobPositionId,
        jobGradeId: empForm.value.jobGradeId || null,
        directManagerEmployeeId: empForm.value.directManagerEmployeeId || null,
        matrixManagerEmployeeId: empForm.value.matrixManagerEmployeeId || null,
        initialContractNumber: empForm.value.initialContractNumber || null,
        initialContractEndDate: empForm.value.initialContractEndDate || null,
      })
      snackbar.notify('Employee created with initial effective-dated assignment.')
    }
    formDialog.value = false
    await fetchEmployees()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to save employee'), 'error')
  } finally {
    saving.value = false
  }
}

const openRecordAssignment = () => {
  if (!selectedDetail.value) return
  const cur = selectedDetail.value.currentAssignment
  assignForm.value = {
    effectiveFrom: todayIso,
    changeReason: 'Promotion',
    legalEntityId: cur?.legalEntityId ?? legalEntities.value[0]?.id ?? '',
    orgUnitId: cur?.orgUnitId ?? orgUnits.value[0]?.id ?? '',
    workLocationId: cur?.workLocationId ?? workLocations.value[0]?.id ?? '',
    jobPositionId: cur?.jobPositionId ?? jobPositions.value[0]?.id ?? '',
    jobGradeId: cur?.jobGradeId ?? null,
    directManagerEmployeeId: cur?.directManagerEmployeeId ?? null,
    matrixManagerEmployeeId: cur?.matrixManagerEmployeeId ?? null,
    notes: '',
  }
  assignDialog.value = true
}

const saveAssignment = async () => {
  if (!selectedDetail.value) return
  saving.value = true
  try {
    await api.post(`/hris/employees/${selectedDetail.value.id}/assignments`, {
      ...assignForm.value,
      jobGradeId: assignForm.value.jobGradeId || null,
      directManagerEmployeeId: assignForm.value.directManagerEmployeeId || null,
      matrixManagerEmployeeId: assignForm.value.matrixManagerEmployeeId || null,
      notes: assignForm.value.notes || null,
    })
    snackbar.notify('Effective-dated assignment recorded.')
    assignDialog.value = false
    await openProfileDrawer(selectedDetail.value.id)
    await fetchEmployees()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to record assignment'), 'error')
  } finally {
    saving.value = false
  }
}

const openAddContract = () => {
  if (!selectedDetail.value) return
  contractForm.value = {
    contractNumber: '',
    contractType: selectedDetail.value.employmentType || 'PKWT',
    startDate: todayIso,
    endDate: '',
    probationEndDate: '',
    status: 'Active',
    notes: '',
  }
  contractDialog.value = true
}

const saveContract = async () => {
  if (!selectedDetail.value) return
  saving.value = true
  try {
    await api.post(`/hris/employees/${selectedDetail.value.id}/contracts`, {
      contractNumber: contractForm.value.contractNumber,
      contractType: contractForm.value.contractType,
      startDate: contractForm.value.startDate,
      endDate: contractForm.value.endDate || null,
      probationEndDate: contractForm.value.probationEndDate || null,
      status: contractForm.value.status,
      notes: contractForm.value.notes || null,
    })
    snackbar.notify('Contract recorded.')
    contractDialog.value = false
    await openProfileDrawer(selectedDetail.value.id)
    await fetchEmployees()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to record contract'), 'error')
  } finally {
    saving.value = false
  }
}

watch([filterStatus, filterOrgUnitId, filterLocationId, filterEmpType], () => {
  page.value = 1
  fetchEmployees()
})

onMounted(async () => {
  await Promise.all([fetchMasters(), fetchEmployees()])
})
</script>

<template>
  <div>
    <PageHeader title="Employees">
      <template #subtitle>
        <p class="eb-page-subtitle">
          Employee directory, effective-dated assignments, contracts, and custom attributes · Scope:
          <span class="eb-mono">{{ effectiveDataScope }}</span>
        </p>
      </template>
      <template #actions>
        <span v-if="counts.expiringContracts > 0" class="eb-status-badge">
          <span class="eb-status-dot" style="background-color: rgb(var(--v-theme-warning))" />
          <span class="eb-tabular">{{ counts.expiringContracts }} contract expiring (&le;60d)</span>
        </span>
        <v-btn v-can="'Hris.Employees.Create'" color="primary" size="small" prepend-icon="mdi-plus" @click="openCreate">
          New Employee
        </v-btn>
      </template>
    </PageHeader>

    <!-- Status Filter Segments -->
    <div class="eb-segment-bar mb-4" role="tablist">
      <button type="button" class="eb-segment-btn" :class="{ 'eb-segment-btn--active': filterStatus === null }" @click="filterStatus = null">
        <span>All</span>
        <span class="eb-segment-count">{{ counts.total }}</span>
      </button>
      <button type="button" class="eb-segment-btn" :class="{ 'eb-segment-btn--active': filterStatus === 'Active' }" @click="filterStatus = filterStatus === 'Active' ? null : 'Active'">
        <span>Active</span>
        <span class="eb-segment-count">{{ counts.active }}</span>
      </button>
      <button type="button" class="eb-segment-btn" :class="{ 'eb-segment-btn--active': filterStatus === 'Probation' }" @click="filterStatus = filterStatus === 'Probation' ? null : 'Probation'">
        <span>Probation</span>
        <span class="eb-segment-count">{{ counts.probation }}</span>
      </button>
      <button type="button" class="eb-segment-btn" :class="{ 'eb-segment-btn--active': filterStatus === 'Resigned' }" @click="filterStatus = filterStatus === 'Resigned' ? null : 'Resigned'">
        <span>Resigned</span>
        <span class="eb-segment-count">{{ counts.resigned }}</span>
      </button>
    </div>

    <!-- Directory Card -->
    <v-card class="eb-surface">
      <div class="pa-4">
        <v-row dense>
          <v-col cols="12" md="4">
            <v-text-field
              v-model="search"
              placeholder="Search NIK, name, device PIN, email..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchEmployees()"
              @click:clear="search = ''; page = 1; fetchEmployees()"
            />
          </v-col>
          <v-col cols="12" sm="4" md="3">
            <v-select v-model="filterOrgUnitId" :items="orgUnits" item-title="name" item-value="id" label="Org Unit" clearable hide-details />
          </v-col>
          <v-col cols="12" sm="4" md="3">
            <v-select v-model="filterLocationId" :items="workLocations" item-title="name" item-value="id" label="Work Location" clearable hide-details />
          </v-col>
          <v-col cols="12" sm="4" md="2">
            <v-select v-model="filterEmpType" :items="employmentTypes" label="Type" clearable hide-details />
          </v-col>
        </v-row>
      </div>
      <v-divider />

      <v-data-table-server
        v-model:items-per-page="pageSize"
        v-model:page="page"
        :headers="headers"
        :items="items"
        :items-length="totalCount"
        :loading="loading"
        class="eb-table-clickable"
        @update:options="fetchEmployees"
        @click:row="handleRowClick"
      >
        <template #item.employeeNumber="{ item }">
          <div class="py-2">
            <div class="text-body-2 font-weight-medium">{{ item.fullName }}</div>
            <div class="eb-mono text-caption text-medium-emphasis text-no-wrap">
              {{ item.employeeNumber }}
              <span v-if="item.attendanceDevicePin"> · PIN {{ item.attendanceDevicePin }}</span>
            </div>
          </div>
        </template>

        <template #item.jobPositionTitle="{ item }">
          <div class="text-body-2 font-weight-medium">{{ item.jobPositionTitle || '—' }}</div>
          <div class="text-caption text-medium-emphasis">
            {{ item.orgUnitName || '—' }}<span v-if="item.jobGradeName"> · {{ item.jobGradeName }}</span>
          </div>
        </template>

        <template #item.workLocationName="{ item }">
          <div class="text-body-2">{{ item.workLocationName || '—' }}</div>
          <div class="text-caption text-medium-emphasis">{{ item.legalEntityName || '' }}</div>
        </template>

        <template #item.employmentType="{ item }">
          <div class="d-flex align-center ga-2">
            <span class="eb-status-badge eb-status-badge--sm">{{ item.employmentType }}</span>
            <span v-if="item.activeContractEndDate" class="eb-mono text-caption text-warning">
              until {{ item.activeContractEndDate }}
            </span>
          </div>
          <div class="text-caption text-medium-emphasis mt-1">
            Mgr: {{ item.directManagerName || '—' }}
          </div>
        </template>

        <template #item.employmentStatus="{ item }">
          <span class="eb-status-badge eb-status-badge--sm">
            <span class="eb-status-dot" :style="{ backgroundColor: statusDotColor(item.employmentStatus) }" />
            <span>{{ item.employmentStatus }}</span>
          </span>
        </template>

        <template #item.actions="{ item }">
          <v-btn icon size="small" variant="text" color="medium-emphasis" title="Open profile drawer" @click.stop="openProfileDrawer(item.id)">
            <v-icon size="18">mdi-dock-right</v-icon>
          </v-btn>
        </template>

        <template #no-data>
          <EmptyState
            icon="mdi-badge-account-horizontal-outline"
            title="No employees found"
            :description="search || filterStatus || filterOrgUnitId ? 'Try adjusting your search or filters.' : 'Onboard your first employee record.'"
            :action-label="search || filterStatus || filterOrgUnitId ? 'Clear filters' : undefined"
            @action="clearFilters"
          />
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Slide-Over Employee Profile Drawer -->
    <v-navigation-drawer v-model="drawerOpen" location="right" temporary width="580" color="surface" class="eb-review-drawer">
      <div class="d-flex flex-column h-100">
        <div class="px-5 py-4 d-flex align-start justify-space-between ga-3 flex-shrink-0" style="border-bottom: var(--eb-border)">
          <div v-if="selectedDetail" style="min-width: 0">
            <div class="d-flex align-center flex-wrap ga-2">
              <span class="text-subtitle-1 font-weight-semibold">{{ selectedDetail.fullName }}</span>
              <span class="eb-status-badge eb-status-badge--sm">
                <span class="eb-status-dot" :style="{ backgroundColor: statusDotColor(selectedDetail.employmentStatus) }" />
                <span>{{ selectedDetail.employmentStatus }}</span>
              </span>
            </div>
            <div class="eb-mono text-caption text-medium-emphasis mt-1">
              {{ selectedDetail.employeeNumber }}
              <span v-if="selectedDetail.attendanceDevicePin"> · PIN {{ selectedDetail.attendanceDevicePin }}</span>
              <span v-if="selectedDetail.linkedUsername"> · @{{ selectedDetail.linkedUsername }}</span>
            </div>
          </div>
          <div v-else class="text-subtitle-1 font-weight-semibold">Employee Profile</div>

          <div class="d-flex align-center ga-1">
            <v-btn v-if="selectedDetail" v-can="'Hris.Employees.Edit'" size="x-small" variant="outlined" color="secondary" @click="openEditFromDrawer">
              Edit
            </v-btn>
            <v-btn icon variant="text" size="small" @click="drawerOpen = false"><v-icon size="18">mdi-close</v-icon></v-btn>
          </div>
        </div>

        <v-progress-linear v-if="drawerLoading" indeterminate color="primary" height="2" />

        <v-tabs v-if="selectedDetail" v-model="drawerTab" color="primary" density="compact" class="px-4 flex-shrink-0">
          <v-tab value="profile">Profile &amp; Custom</v-tab>
          <v-tab value="assignments">Assignments ({{ selectedDetail.assignments.length }})</v-tab>
          <v-tab value="contracts">Contracts ({{ selectedDetail.contracts.length }})</v-tab>
        </v-tabs>
        <v-divider v-if="selectedDetail" />

        <div v-if="selectedDetail" class="flex-grow-1 overflow-y-auto px-5 py-5">
          <!-- TAB: Profile & Custom Fields -->
          <div v-if="drawerTab === 'profile'">
            <div class="mb-5" style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <div class="px-4 py-2 text-caption font-weight-semibold text-uppercase text-medium-emphasis" style="background: rgba(var(--v-theme-on-surface), 0.02); border-bottom: var(--eb-border)">
                Employment &amp; Contact
              </div>
              <div class="pa-4">
                <v-row dense class="text-body-2">
                  <v-col cols="6"><span class="text-caption text-medium-emphasis d-block">Position</span>{{ selectedDetail.currentAssignment?.jobPositionTitle || '—' }}</v-col>
                  <v-col cols="6"><span class="text-caption text-medium-emphasis d-block">Org Unit</span>{{ selectedDetail.currentAssignment?.orgUnitName || '—' }}</v-col>
                  <v-col cols="6" class="mt-2"><span class="text-caption text-medium-emphasis d-block">Location</span>{{ selectedDetail.currentAssignment?.workLocationName || '—' }}</v-col>
                  <v-col cols="6" class="mt-2"><span class="text-caption text-medium-emphasis d-block">Direct Manager</span>{{ selectedDetail.currentAssignment?.directManagerName || '—' }}</v-col>
                  <v-col cols="6" class="mt-2"><span class="text-caption text-medium-emphasis d-block">Join Date / Type</span><span class="eb-mono">{{ selectedDetail.joinDate }}</span> · {{ selectedDetail.employmentType }}</v-col>
                  <v-col cols="6" class="mt-2"><span class="text-caption text-medium-emphasis d-block">Email / Phone</span>{{ selectedDetail.email || '—' }}<div class="text-caption text-medium-emphasis">{{ selectedDetail.phone || '' }}</div></v-col>
                </v-row>
              </div>
            </div>

            <div class="mb-5" style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <div class="px-4 py-2 d-flex align-center justify-space-between text-caption font-weight-semibold text-uppercase text-medium-emphasis" style="background: rgba(var(--v-theme-on-surface), 0.02); border-bottom: var(--eb-border)">
                <span>Identity, Tax &amp; Bank</span>
                <span v-if="selectedDetail.sensitiveDataMasked" class="eb-status-badge eb-status-badge--sm">Masked</span>
              </div>
              <div class="pa-4">
                <v-row dense class="text-body-2">
                  <v-col cols="6"><span class="text-caption text-medium-emphasis d-block">KTP / National ID</span><span class="eb-mono">{{ selectedDetail.nationalId || '—' }}</span></v-col>
                  <v-col cols="6"><span class="text-caption text-medium-emphasis d-block">NPWP / PTKP</span><span class="eb-mono">{{ selectedDetail.taxId || '—' }}</span> · {{ selectedDetail.ptkpStatus || '—' }}</v-col>
                  <v-col cols="6" class="mt-2"><span class="text-caption text-medium-emphasis d-block">Bank</span>{{ selectedDetail.bankName || '—' }}</v-col>
                  <v-col cols="6" class="mt-2"><span class="text-caption text-medium-emphasis d-block">Account Number</span><span class="eb-mono">{{ selectedDetail.bankAccountNumber || '—' }}</span></v-col>
                </v-row>
              </div>
            </div>

            <div v-if="customFields.length > 0" style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <div class="px-4 py-2 text-caption font-weight-semibold text-uppercase text-medium-emphasis" style="background: rgba(var(--v-theme-on-surface), 0.02); border-bottom: var(--eb-border)">
                Custom Attributes
              </div>
              <div class="pa-4">
                <v-row dense class="text-body-2">
                  <v-col v-for="cf in customFields" :key="cf.id" cols="6" class="mb-2">
                    <span class="text-caption text-medium-emphasis d-block">{{ cf.label }}</span>
                    <span v-if="cf.dataType === 'Boolean'">
                      {{ selectedDetail.customAttributes?.[cf.fieldKey] ? 'Yes' : 'No' }}
                    </span>
                    <span v-else>{{ selectedDetail.customAttributes?.[cf.fieldKey] ?? '—' }}</span>
                  </v-col>
                </v-row>
              </div>
            </div>
          </div>

          <!-- TAB: Effective-Dated Assignments -->
          <div v-else-if="drawerTab === 'assignments'">
            <div class="d-flex justify-space-between align-center mb-3">
              <span class="text-caption text-medium-emphasis">Effective-dated history (SCD Type-2)</span>
              <v-btn v-can="'Hris.Employees.ManageAssignments'" size="x-small" color="primary" prepend-icon="mdi-plus" @click="openRecordAssignment">
                Record Mutation / Promotion
              </v-btn>
            </div>

            <div style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <div
                v-for="(a, idx) in selectedDetail.assignments"
                :key="a.id"
                class="pa-4"
                :style="idx > 0 ? 'border-top: var(--eb-border)' : ''"
              >
                <div class="d-flex align-center justify-space-between ga-2 mb-1">
                  <div class="d-flex align-center ga-2">
                    <span class="text-body-2 font-weight-semibold">{{ a.jobPositionTitle }}</span>
                    <span class="eb-status-badge eb-status-badge--sm">{{ a.changeReason }}</span>
                  </div>
                  <span v-if="a.isCurrent" class="eb-status-badge eb-status-badge--sm">
                    <span class="eb-status-dot" style="background-color: rgb(var(--v-theme-success))" />
                    <span>Current</span>
                  </span>
                </div>
                <div class="eb-mono text-caption text-medium-emphasis mb-1">
                  {{ a.effectiveFrom }} → {{ a.effectiveTo || 'Present' }}
                </div>
                <div class="text-caption text-medium-emphasis">
                  {{ a.orgUnitName }} · {{ a.workLocationName }}<span v-if="a.jobGradeName"> · {{ a.jobGradeName }}</span>
                </div>
                <div v-if="a.directManagerName" class="text-caption text-medium-emphasis">
                  Reports to: {{ a.directManagerName }}
                </div>
                <div v-if="a.notes" class="text-caption mt-1">{{ a.notes }}</div>
              </div>
            </div>
          </div>

          <!-- TAB: Contracts -->
          <div v-else>
            <div class="d-flex justify-space-between align-center mb-3">
              <span class="text-caption text-medium-emphasis">PKWT / PKWTT contract history</span>
              <v-btn v-can="'Hris.Employees.ManageAssignments'" size="x-small" color="primary" prepend-icon="mdi-plus" @click="openAddContract">
                Add Contract
              </v-btn>
            </div>

            <div v-if="selectedDetail.contracts.length > 0" style="border: var(--eb-border); border-radius: 6px; overflow: hidden">
              <div
                v-for="(c, idx) in selectedDetail.contracts"
                :key="c.id"
                class="pa-4"
                :style="idx > 0 ? 'border-top: var(--eb-border)' : ''"
              >
                <div class="d-flex align-center justify-space-between mb-1">
                  <span class="eb-mono text-body-2 font-weight-medium">{{ c.contractNumber }}</span>
                  <span class="eb-status-badge eb-status-badge--sm">{{ c.contractType }} · {{ c.status }}</span>
                </div>
                <div class="eb-mono text-caption text-medium-emphasis">
                  {{ c.startDate }} → {{ c.endDate || 'Permanent' }}
                  <span v-if="c.daysRemaining != null" class="ms-2 font-weight-medium text-warning">
                    ({{ c.daysRemaining }} days left)
                  </span>
                </div>
                <div v-if="c.notes" class="text-caption text-medium-emphasis mt-1">{{ c.notes }}</div>
              </div>
            </div>
            <EmptyState v-else icon="mdi-file-sign" title="No contracts recorded" description="Add a PKWT or PKWTT contract for this employee." />
          </div>
        </div>
      </div>
    </v-navigation-drawer>

    <!-- Create / Edit Employee Dialog -->
    <v-dialog v-model="formDialog" max-width="760" scrollable persistent>
      <v-card class="eb-surface">
        <div class="px-6 py-4 d-flex align-center justify-space-between" style="border-bottom: var(--eb-border)">
          <div class="text-subtitle-1 font-weight-semibold">
            {{ editingEmployee ? `Edit Employee (${editingEmployee.employeeNumber})` : 'Onboard New Employee' }}
          </div>
          <v-btn icon variant="text" size="x-small" @click="formDialog = false"><v-icon size="18">mdi-close</v-icon></v-btn>
        </div>

        <v-card-text class="pa-6" style="max-height: 620px">
          <v-form @submit.prevent="saveEmployee">
            <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">Core Identity</div>
            <v-row dense class="mb-4">
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.employeeNumber" label="Employee Number (NIK)" :disabled="Boolean(editingEmployee)" required /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.attendanceDevicePin" label="Device PIN (Fingerprint/Face)" /></v-col>
              <v-col cols="12" sm="4"><v-select v-model="empForm.userId" :items="users" item-title="username" item-value="id" label="Linked Login User (Optional)" clearable /></v-col>
              <v-col cols="12" sm="6"><v-text-field v-model="empForm.fullName" label="Full Name" required /></v-col>
              <v-col cols="12" sm="6"><v-text-field v-model="empForm.email" label="Work Email" type="email" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.phone" label="Phone" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.joinDate" label="Join Date" type="date" required /></v-col>
              <v-col cols="12" sm="4"><v-select v-model="empForm.employmentType" :items="employmentTypes" label="Employment Type" /></v-col>
              <v-col cols="12" sm="4"><v-select v-model="empForm.employmentStatus" :items="employmentStatuses" label="Status" /></v-col>
              <v-col cols="12" sm="4"><v-select v-model="empForm.ptkpStatus" :items="ptkpOptions" label="PTKP Status" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.nationalId" label="KTP / National ID" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.taxId" label="NPWP" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.bankName" label="Bank Name" /></v-col>
              <v-col cols="12" sm="4"><v-text-field v-model="empForm.bankAccountNumber" label="Bank Account No." /></v-col>
            </v-row>

            <template v-if="!editingEmployee">
              <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">Initial Assignment &amp; Contract</div>
              <v-row dense class="mb-4">
                <v-col cols="12" sm="6"><v-select v-model="empForm.legalEntityId" :items="legalEntities" item-title="name" item-value="id" label="Legal Entity" required /></v-col>
                <v-col cols="12" sm="6"><v-select v-model="empForm.orgUnitId" :items="orgUnits" item-title="name" item-value="id" label="Org Unit" required /></v-col>
                <v-col cols="12" sm="6"><v-select v-model="empForm.workLocationId" :items="workLocations" item-title="name" item-value="id" label="Work Location" required /></v-col>
                <v-col cols="12" sm="6"><v-select v-model="empForm.jobPositionId" :items="jobPositions" item-title="title" item-value="id" label="Job Position" required /></v-col>
                <v-col cols="12" sm="6"><v-select v-model="empForm.jobGradeId" :items="jobGrades" item-title="name" item-value="id" label="Job Grade" clearable /></v-col>
                <v-col cols="12" sm="6"><v-select v-model="empForm.directManagerEmployeeId" :items="managerOptions" item-title="label" item-value="id" label="Direct Manager" clearable /></v-col>
                <v-col cols="12" sm="6"><v-text-field v-model="empForm.initialContractNumber" label="Initial Contract No. (Optional)" /></v-col>
                <v-col cols="12" sm="6"><v-text-field v-model="empForm.initialContractEndDate" label="Contract End Date (for PKWT)" type="date" /></v-col>
              </v-row>
            </template>

            <template v-if="customFields.length > 0">
              <div class="text-caption font-weight-semibold text-uppercase text-medium-emphasis mb-2">Custom Fields</div>
              <v-row dense>
                <v-col v-for="cf in customFields" :key="cf.id" cols="12" sm="6">
                  <v-select
                    v-if="cf.dataType === 'Select'"
                    v-model="empForm.customAttributes[cf.fieldKey]"
                    :items="cf.options"
                    :label="cf.isRequired ? `${cf.label} *` : cf.label"
                    clearable
                  />
                  <v-switch
                    v-else-if="cf.dataType === 'Boolean'"
                    v-model="empForm.customAttributes[cf.fieldKey]"
                    :label="cf.label"
                    color="primary"
                    hide-details
                  />
                  <v-text-field
                    v-else
                    v-model="empForm.customAttributes[cf.fieldKey]"
                    :label="cf.isRequired ? `${cf.label} *` : cf.label"
                    :type="cf.dataType === 'Number' ? 'number' : cf.dataType === 'Date' ? 'date' : 'text'"
                  />
                </v-col>
              </v-row>
            </template>
          </v-form>
        </v-card-text>

        <v-divider />
        <div class="px-6 py-4 d-flex justify-end ga-2">
          <v-btn variant="outlined" color="secondary" size="small" @click="formDialog = false">Cancel</v-btn>
          <v-btn color="primary" size="small" :loading="saving" @click="saveEmployee">
            {{ editingEmployee ? 'Save Changes' : 'Create Employee' }}
          </v-btn>
        </div>
      </v-card>
    </v-dialog>

    <!-- Record Effective-Dated Assignment Dialog -->
    <v-dialog v-model="assignDialog" max-width="600" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-1">Record Mutation / Promotion</div>
        <div class="text-caption text-medium-emphasis mb-4">
          Automatically closes the previous assignment one day before the new Effective From date.
        </div>
        <v-form @submit.prevent="saveAssignment">
          <v-row dense>
            <v-col cols="12" sm="6"><v-text-field v-model="assignForm.effectiveFrom" label="Effective From" type="date" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.changeReason" :items="changeReasons" label="Change Reason" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.legalEntityId" :items="legalEntities" item-title="name" item-value="id" label="Legal Entity" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.orgUnitId" :items="orgUnits" item-title="name" item-value="id" label="Org Unit" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.workLocationId" :items="workLocations" item-title="name" item-value="id" label="Work Location" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.jobPositionId" :items="jobPositions" item-title="title" item-value="id" label="Job Position" required /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.jobGradeId" :items="jobGrades" item-title="name" item-value="id" label="Job Grade" clearable /></v-col>
            <v-col cols="12" sm="6"><v-select v-model="assignForm.directManagerEmployeeId" :items="managerOptions.filter((m) => m.id !== selectedDetail?.id)" item-title="label" item-value="id" label="Direct Manager" clearable /></v-col>
            <v-col cols="12"><v-textarea v-model="assignForm.notes" label="Decision / SK Reference Notes" rows="2" /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="assignDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Assignment</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Add Contract Dialog -->
    <v-dialog v-model="contractDialog" max-width="500" persistent>
      <v-card class="eb-surface pa-6">
        <div class="text-subtitle-1 font-weight-semibold mb-4">Add Employee Contract</div>
        <v-form @submit.prevent="saveContract">
          <v-row dense>
            <v-col cols="12" sm="7"><v-text-field v-model="contractForm.contractNumber" label="Contract Number" required /></v-col>
            <v-col cols="12" sm="5"><v-select v-model="contractForm.contractType" :items="employmentTypes" label="Type" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="contractForm.startDate" label="Start Date" type="date" required /></v-col>
            <v-col cols="12" sm="6"><v-text-field v-model="contractForm.endDate" label="End Date (blank for PKWTT)" type="date" /></v-col>
            <v-col cols="12"><v-textarea v-model="contractForm.notes" label="Notes" rows="2" /></v-col>
          </v-row>
          <div class="d-flex justify-end ga-2 mt-4">
            <v-btn variant="outlined" color="secondary" size="small" @click="contractDialog = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Save Contract</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
