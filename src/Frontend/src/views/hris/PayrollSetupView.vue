<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse, PagedResponse } from '@/types/api'
import type { EmployeeListItem, OrganizationOverview } from '@/types/hris'
import type { EmployeeCompensation, PayrollSetup } from '@/types/hrisPayroll'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const activeTab = ref('compensations')
const companyFilter = ref<string | null>(null)
const org = ref<OrganizationOverview | null>(null)
const employees = ref<EmployeeListItem[]>([])
const setup = ref<PayrollSetup>({
  compensations: [],
  bpjsConfigs: [],
  periods: [],
  expenseCategories: [],
})

const compDialog = ref(false)
const compForm = ref({
  employeeId: '',
  basicSalary: 10000000,
  positionAllowance: 1500000,
  transportAllowance: 750000,
  mealAllowance: 650000,
  effectiveDate: new Date().toISOString().slice(0, 10),
})

const periodDialog = ref(false)
const periodForm = ref({
  companyId: '',
  year: new Date().getFullYear(),
  month: new Date().getMonth() + 1,
  payDate: new Date(new Date().getFullYear(), new Date().getMonth(), 25).toISOString().slice(0, 10),
})

const formatIdr = (val: number) =>
  new Intl.NumberFormat('id-ID', { style: 'currency', currency: 'IDR', maximumFractionDigits: 0 }).format(val || 0)

const formatPct = (ratio: number) => `${Number(((ratio || 0) * 100).toFixed(2))}%`

const fetchSetup = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PayrollSetup>>('/hris/payroll-setup', {
      params: { companyId: companyFilter.value || undefined },
    })
    setup.value = data.data
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load payroll setup', 'error')
  } finally {
    loading.value = false
  }
}

const fetchRefs = async () => {
  try {
    const [orgRes, empRes] = await Promise.all([
      api.get<ApiResponse<OrganizationOverview>>('/hris/organization/overview'),
      api.get<ApiResponse<PagedResponse<EmployeeListItem>>>('/hris/employees', { params: { page: 1, pageSize: 100 } }),
    ])
    org.value = orgRes.data.data
    employees.value = empRes.data.data.items
    if (org.value.companies.length && !periodForm.value.companyId) {
      periodForm.value.companyId = org.value.companies[0].id
    }
  } catch {
    // ignore optional ref failure
  }
}

const openEditCompensation = (comp?: EmployeeCompensation) => {
  if (comp) {
    compForm.value = {
      employeeId: comp.employeeId,
      basicSalary: comp.basicSalary,
      positionAllowance: comp.positionAllowance,
      transportAllowance: comp.transportAllowance,
      mealAllowance: comp.mealAllowance,
      effectiveDate: comp.effectiveDate.slice(0, 10),
    }
  } else {
    compForm.value = {
      employeeId: employees.value[0]?.id ?? '',
      basicSalary: 10000000,
      positionAllowance: 1500000,
      transportAllowance: 750000,
      mealAllowance: 650000,
      effectiveDate: new Date().toISOString().slice(0, 10),
    }
  }
  compDialog.value = true
}

const saveCompensation = async () => {
  saving.value = true
  try {
    await api.put('/hris/payroll-setup/compensation', compForm.value)
    snackbar.notify('Employee compensation saved.')
    compDialog.value = false
    await fetchSetup()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save compensation', 'error')
  } finally {
    saving.value = false
  }
}

const createPeriod = async () => {
  saving.value = true
  try {
    await api.post('/hris/payroll-setup/periods', periodForm.value)
    snackbar.notify('Payroll period created.')
    periodDialog.value = false
    await fetchSetup()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to create payroll period', 'error')
  } finally {
    saving.value = false
  }
}

watch(companyFilter, fetchSetup)

onMounted(async () => {
  await Promise.all([fetchRefs(), fetchSetup()])
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-4 mb-6">
      <div>
        <h4 class="text-h4 font-weight-bold mb-1">Payroll & Indonesia Tax Setup</h4>
        <p class="text-body-2 text-medium-emphasis mb-0">
          Employee salary structures, BPJS Kesehatan &amp; Ketenagakerjaan statutory rates, PPh 21 TER (PP 58/2023), and Payroll Periods.
        </p>
      </div>
      <div class="d-flex align-center ga-3">
        <v-select
          v-model="companyFilter"
          :items="org?.companies ?? []"
          item-title="name"
          item-value="id"
          label="Filter Company"
          clearable
          hide-details
          style="min-width: 240px"
        />
        <v-btn
          v-if="authStore.hasPermission('Hris.PayrollSetup.Manage') && activeTab === 'compensations'"
          color="primary"
          prepend-icon="mdi-cash-plus"
          @click="openEditCompensation()"
        >
          Set Salary
        </v-btn>
        <v-btn
          v-if="authStore.hasPermission('Hris.PayrollSetup.Manage') && activeTab === 'periods'"
          color="primary"
          prepend-icon="mdi-calendar-plus"
          @click="periodDialog = true"
        >
          New Period
        </v-btn>
      </div>
    </div>

    <!-- Regulatory Compliance Info Banner -->
    <v-alert type="info" variant="tonal" border="start" class="mb-6">
      <div class="d-flex flex-wrap align-center justify-space-between ga-2">
        <div>
          <span class="font-weight-bold">Indonesia Statutory Engine Active:</span>
          PPh 21 Tarif Efektif Rata-Rata (TER PP 58/2023 &amp; PMK 168/2023 Kategori A/B/C) + BPJS Kesehatan (4%/1%, Cap Rp 12.000.000) + BPJS Ketenagakerjaan (JKK, JKM, JHT 3.7%/2%, JP 2%/1% Cap Rp 10.547.400) + Lembur PP 35/2021.
        </div>
        <v-chip color="primary" size="small" variant="flat">PP 58/2023</v-chip>
      </div>
    </v-alert>

    <v-card>
      <v-tabs v-model="activeTab" color="primary" class="px-4 pt-2 border-b">
        <v-tab value="compensations" prepend-icon="mdi-account-cash-outline">
          Employee Compensations ({{ setup.compensations.length }})
        </v-tab>
        <v-tab value="bpjs" prepend-icon="mdi-shield-check-outline">
          BPJS Config ({{ setup.bpjsConfigs.length }})
        </v-tab>
        <v-tab value="periods" prepend-icon="mdi-calendar-month-outline">
          Payroll Periods ({{ setup.periods.length }})
        </v-tab>
        <v-tab value="expenses" prepend-icon="mdi-tag-multiple-outline">
          Expense Categories ({{ setup.expenseCategories.length }})
        </v-tab>
      </v-tabs>

      <v-window v-model="activeTab">
        <!-- TAB 1: COMPENSATIONS -->
        <v-window-item value="compensations">
          <v-progress-linear v-if="loading" indeterminate color="primary" />
          <v-table hover>
            <thead>
              <tr>
                <th>Employee</th>
                <th>Company &amp; PTKP</th>
                <th class="text-right">Basic Salary</th>
                <th class="text-right">Allowances</th>
                <th class="text-right">Total Fixed</th>
                <th>Payroll Bank</th>
                <th class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="c in setup.compensations" :key="c.id">
                <td>
                  <div class="font-weight-bold">{{ c.employeeName }}</div>
                  <div class="text-caption text-medium-emphasis">{{ c.employeeNo }} • Eff. {{ c.effectiveDate.slice(0, 10) }}</div>
                </td>
                <td>
                  <div class="text-body-2">{{ c.companyName }}</div>
                  <v-chip size="x-small" color="info" variant="tonal" class="mt-1">PTKP {{ c.taxStatus }}</v-chip>
                </td>
                <td class="text-right font-weight-medium">{{ formatIdr(c.basicSalary) }}</td>
                <td class="text-right">
                  <div>{{ formatIdr(c.positionAllowance + c.transportAllowance + c.mealAllowance) }}</div>
                  <div class="text-caption text-medium-emphasis">
                    Pos {{ formatIdr(c.positionAllowance) }} • Tr {{ formatIdr(c.transportAllowance) }} • Ml {{ formatIdr(c.mealAllowance) }}
                  </div>
                </td>
                <td class="text-right font-weight-bold text-primary">{{ formatIdr(c.totalFixedCompensation) }}</td>
                <td>
                  <div v-if="c.bankName" class="text-body-2">{{ c.bankName }}</div>
                  <div v-if="c.bankAccountNo" class="text-caption text-medium-emphasis">{{ c.bankAccountNo }}</div>
                  <span v-else class="text-caption text-disabled">Not set</span>
                </td>
                <td class="text-right">
                  <v-btn
                    v-if="authStore.hasPermission('Hris.PayrollSetup.Manage')"
                    icon="mdi-pencil-outline"
                    size="small"
                    variant="text"
                    color="primary"
                    @click="openEditCompensation(c)"
                  />
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- TAB 2: BPJS CONFIG -->
        <v-window-item value="bpjs">
          <v-card-text>
            <v-row>
              <v-col v-for="b in setup.bpjsConfigs" :key="b.id" cols="12" md="6">
                <v-card variant="outlined" class="h-100">
                  <v-card-item>
                    <template #prepend>
                      <v-avatar color="primary" variant="tonal" rounded>
                        <v-icon icon="mdi-shield-account-outline" />
                      </v-avatar>
                    </template>
                    <v-card-title>{{ b.companyName }}</v-card-title>
                    <v-card-subtitle>Statutory BPJS Kesehatan &amp; Ketenagakerjaan Rates</v-card-subtitle>
                  </v-card-item>
                  <v-divider />
                  <v-table density="compact">
                    <thead>
                      <tr>
                        <th>Program</th>
                        <th class="text-right">Employer</th>
                        <th class="text-right">Employee</th>
                        <th class="text-right">Wage Cap</th>
                      </tr>
                    </thead>
                    <tbody>
                      <tr>
                        <td class="font-weight-medium">BPJS Kesehatan</td>
                        <td class="text-right">{{ formatPct(b.kesehatanEmployerRate) }}</td>
                        <td class="text-right">{{ formatPct(b.kesehatanEmployeeRate) }}</td>
                        <td class="text-right font-weight-medium">{{ formatIdr(b.kesehatanWageCap) }}</td>
                      </tr>
                      <tr>
                        <td class="font-weight-medium">JKK (Kecelakaan Kerja)</td>
                        <td class="text-right">{{ formatPct(b.jkkEmployerRate) }}</td>
                        <td class="text-right">0%</td>
                        <td class="text-right text-medium-emphasis">Uncapped</td>
                      </tr>
                      <tr>
                        <td class="font-weight-medium">JKM (Kematian)</td>
                        <td class="text-right">{{ formatPct(b.jkmEmployerRate) }}</td>
                        <td class="text-right">0%</td>
                        <td class="text-right text-medium-emphasis">Uncapped</td>
                      </tr>
                      <tr>
                        <td class="font-weight-medium">JHT (Hari Tua)</td>
                        <td class="text-right">{{ formatPct(b.jhtEmployerRate) }}</td>
                        <td class="text-right">{{ formatPct(b.jhtEmployeeRate) }}</td>
                        <td class="text-right text-medium-emphasis">Uncapped</td>
                      </tr>
                      <tr>
                        <td class="font-weight-medium">JP (Pensiun)</td>
                        <td class="text-right">{{ formatPct(b.jpEmployerRate) }}</td>
                        <td class="text-right">{{ formatPct(b.jpEmployeeRate) }}</td>
                        <td class="text-right font-weight-medium">{{ formatIdr(b.jpWageCap) }}</td>
                      </tr>
                    </tbody>
                  </v-table>
                </v-card>
              </v-col>
            </v-row>
          </v-card-text>
        </v-window-item>

        <!-- TAB 3: PAYROLL PERIODS -->
        <v-window-item value="periods">
          <v-table hover>
            <thead>
              <tr>
                <th>Period Code</th>
                <th>Company</th>
                <th>Coverage Dates</th>
                <th>Pay Date</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="p in setup.periods" :key="p.id">
                <td>
                  <div class="font-weight-bold">{{ p.periodCode }}</div>
                  <div class="text-caption text-medium-emphasis">{{ p.periodName }}</div>
                </td>
                <td>{{ p.companyName }}</td>
                <td>{{ p.startDate.slice(0, 10) }} → {{ p.endDate.slice(0, 10) }}</td>
                <td class="font-weight-medium">{{ p.payDate.slice(0, 10) }}</td>
                <td>
                  <v-chip :color="p.isClosed ? 'secondary' : 'success'" size="small" variant="tonal">
                    {{ p.isClosed ? 'Closed (Paid)' : 'Open' }}
                  </v-chip>
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>

        <!-- TAB 4: EXPENSE CATEGORIES -->
        <v-window-item value="expenses">
          <v-table hover>
            <thead>
              <tr>
                <th>Code</th>
                <th>Category Name</th>
                <th>Reimbursable</th>
                <th class="text-right">Max Limit / Claim</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="cat in setup.expenseCategories" :key="cat.id">
                <td class="font-weight-bold">{{ cat.code }}</td>
                <td>{{ cat.name }}</td>
                <td>
                  <v-chip :color="cat.isReimbursable ? 'success' : 'secondary'" size="x-small" variant="tonal">
                    {{ cat.isReimbursable ? 'Yes (Non-Taxable)' : 'No' }}
                  </v-chip>
                </td>
                <td class="text-right font-weight-medium">
                  {{ cat.maxLimitPerClaim ? formatIdr(cat.maxLimitPerClaim) : 'No Limit' }}
                </td>
              </tr>
            </tbody>
          </v-table>
        </v-window-item>
      </v-window>
    </v-card>

    <!-- Upsert Compensation Dialog -->
    <v-dialog v-model="compDialog" max-width="580">
      <v-card>
        <v-card-title class="pa-5 pb-2">Employee Salary Structure</v-card-title>
        <v-card-text class="pt-3">
          <v-select
            v-model="compForm.employeeId"
            :items="employees"
            item-title="fullName"
            item-value="id"
            label="Employee"
            class="mb-3"
          />
          <v-row>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="compForm.basicSalary" label="Basic Salary (IDR)" type="number" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="compForm.positionAllowance" label="Position Allowance" type="number" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="compForm.transportAllowance" label="Transport Allowance" type="number" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model.number="compForm.mealAllowance" label="Meal Allowance" type="number" />
            </v-col>
            <v-col cols="12">
              <v-text-field v-model="compForm.effectiveDate" label="Effective Date" type="date" />
            </v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="compDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveCompensation">Save Compensation</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Create Payroll Period Dialog -->
    <v-dialog v-model="periodDialog" max-width="480">
      <v-card>
        <v-card-title class="pa-5 pb-2">Create Payroll Period</v-card-title>
        <v-card-text class="pt-3">
          <v-select
            v-model="periodForm.companyId"
            :items="org?.companies ?? []"
            item-title="name"
            item-value="id"
            label="Company"
            class="mb-3"
          />
          <v-row>
            <v-col cols="6">
              <v-text-field v-model.number="periodForm.year" label="Year" type="number" />
            </v-col>
            <v-col cols="6">
              <v-text-field v-model.number="periodForm.month" label="Month (1-12)" type="number" min="1" max="12" />
            </v-col>
            <v-col cols="12">
              <v-text-field v-model="periodForm.payDate" label="Pay Date" type="date" />
            </v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="pa-4 pt-0">
          <v-spacer />
          <v-btn variant="text" @click="periodDialog = false">Cancel</v-btn>
          <v-btn color="primary" :loading="saving" @click="createPeriod">Create Period</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
