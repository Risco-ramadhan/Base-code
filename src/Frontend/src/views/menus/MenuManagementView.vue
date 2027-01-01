<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import type {
  ApiResponse,
  MenuApprovalRule,
  MenuApprovalStep,
  MenuManageItem,
  PagedResponse,
  PermissionGroup,
  RoleSummary,
  UserListItem,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const menus = ref<MenuManageItem[]>([])
const permissionCodes = ref<string[]>([])
const roles = ref<RoleSummary[]>([])
const users = ref<UserListItem[]>([])

const dialogOpen = ref(false)
const editingMenu = ref<MenuManageItem | null>(null)

// Approval Rule Dialog State
const ruleDialogOpen = ref(false)
const ruleLoading = ref(false)
const ruleSaving = ref(false)
const selectedRuleMenu = ref<MenuManageItem | null>(null)
const ruleForm = ref<{
  requiresApproval: boolean
  steps: Array<{
    stepOrder: number
    stepName: string
    approverType: 'Role' | 'User' | 'DirectManager' | 'ManagerLevel' | 'OrgUnitHead'
    approverLevel: number | null
    approverOrgUnitTypeCode: string | null
    approverRoleId: string | null
    approverUserId: string | null
    isMandatory: boolean
  }>
}>({
  requiresApproval: false,
  steps: [],
})

const approverTypeOptions = [
  { title: 'By Role', value: 'Role' },
  { title: 'Specific User', value: 'User' },
  { title: 'Direct Manager (HRIS)', value: 'DirectManager' },
  { title: 'Manager Level +N (HRIS)', value: 'ManagerLevel' },
  { title: 'Org Unit Head (HRIS)', value: 'OrgUnitHead' },
]

const moduleOptions = [
  { title: 'None (Always Active)', value: null },
  { title: 'UserManagement', value: 'UserManagement' },
  { title: 'RolePermissionManagement', value: 'RolePermissionManagement' },
  { title: 'MenuManagement', value: 'MenuManagement' },
  { title: 'ApprovalWorkflow', value: 'ApprovalWorkflow' },
  { title: 'PurchaseRequests', value: 'PurchaseRequests' },
  { title: 'HrisCore', value: 'HrisCore' },
  { title: 'AuditTrail', value: 'AuditTrail' },
  { title: 'SystemSettings', value: 'SystemSettings' },
]

const form = ref({
  parentId: null as string | null,
  code: '',
  title: '',
  sectionTitle: 'SYSTEM & PLATFORM',
  icon: 'mdi-circle-outline',
  routePath: '',
  permissionCode: null as string | null,
  requiredModule: null as string | null,
  badgeText: '',
  badgeColor: 'primary',
  sortOrder: 60,
  isVisible: true,
})

const flatMenus = computed(() => {
  const result: Array<MenuManageItem & { depth: number }> = []
  const walk = (items: MenuManageItem[], depth = 0) => {
    for (const m of items) {
      result.push({ ...m, depth })
      if (m.children?.length) walk(m.children, depth + 1)
    }
  }
  walk(menus.value)
  return result
})

const parentCandidates = computed(() =>
  flatMenus.value
    .filter((m) => m.id !== editingMenu.value?.id)
    .map((m) => ({ title: `${'— '.repeat(m.depth)}${m.title} (${m.code})`, value: m.id })),
)

const fetchMenus = async () => {
  loading.value = true
  try {
    const [menuRes, permRes, rolesRes, usersRes] = await Promise.all([
      api.get<ApiResponse<MenuManageItem[]>>('/menus'),
      api.get<ApiResponse<PermissionGroup[]>>('/roles/permissions-catalog'),
      api.get<ApiResponse<RoleSummary[]>>('/roles').catch(() => null),
      api.get<ApiResponse<PagedResponse<UserListItem>>>('/users', { params: { page: 1, pageSize: 100 } }).catch(() => null),
    ])
    menus.value = menuRes.data.data
    permissionCodes.value = permRes.data.data.flatMap((g) => g.permissions.map((p) => p.code))
    roles.value = rolesRes?.data.data ?? []
    users.value = usersRes?.data.data.items ?? []
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load menus', 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  editingMenu.value = null
  form.value = {
    parentId: null,
    code: '',
    title: '',
    sectionTitle: 'CUSTOM',
    icon: 'mdi-star-outline',
    routePath: '/dashboard',
    permissionCode: null,
    requiredModule: null,
    badgeText: '',
    badgeColor: 'primary',
    sortOrder: 60,
    isVisible: true,
  }
  dialogOpen.value = true
}

const openEdit = (m: MenuManageItem) => {
  editingMenu.value = m
  form.value = {
    parentId: m.parentId ?? null,
    code: m.code,
    title: m.title,
    sectionTitle: m.sectionTitle || '',
    icon: m.icon || 'mdi-circle-outline',
    routePath: m.routePath || '',
    permissionCode: m.permissionCode ?? null,
    requiredModule: m.requiredModule ?? null,
    badgeText: m.badgeText || '',
    badgeColor: m.badgeColor || 'primary',
    sortOrder: m.sortOrder,
    isVisible: m.isVisible,
  }
  dialogOpen.value = true
}

const saveMenu = async () => {
  saving.value = true
  try {
    if (editingMenu.value) {
      await api.put(`/menus/${editingMenu.value.id}`, {
        parentId: form.value.parentId,
        title: form.value.title,
        sectionTitle: form.value.sectionTitle || null,
        icon: form.value.icon || null,
        routePath: form.value.routePath || null,
        permissionCode: form.value.permissionCode,
        requiredModule: form.value.requiredModule,
        badgeText: form.value.badgeText || null,
        badgeColor: form.value.badgeColor || null,
        sortOrder: Number(form.value.sortOrder),
        isVisible: form.value.isVisible,
      })
      snackbar.notify('Menu updated & sidebar refreshed.')
    } else {
      await api.post('/menus', {
        parentId: form.value.parentId,
        code: form.value.code,
        title: form.value.title,
        sectionTitle: form.value.sectionTitle || null,
        icon: form.value.icon || null,
        routePath: form.value.routePath || null,
        permissionCode: form.value.permissionCode,
        requiredModule: form.value.requiredModule,
        badgeText: form.value.badgeText || null,
        badgeColor: form.value.badgeColor || null,
        sortOrder: Number(form.value.sortOrder),
        isVisible: form.value.isVisible,
      })
      snackbar.notify('Menu created & sidebar refreshed.')
    }
    dialogOpen.value = false
    await fetchMenus()
    await authStore.fetchCurrentUser()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save menu', 'error')
  } finally {
    saving.value = false
  }
}

const deleteMenu = async (m: MenuManageItem) => {
  if (!window.confirm(`Delete custom menu "${m.title}"?`)) return
  try {
    await api.delete(`/menus/${m.id}`)
    snackbar.notify('Menu deleted.')
    await fetchMenus()
    await authStore.fetchCurrentUser()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Cannot delete menu', 'error')
  }
}

// =========================================================================
// Menu Multi-Level Approval Rule Configuration
// =========================================================================
const openApprovalRules = async (m: MenuManageItem) => {
  selectedRuleMenu.value = m
  ruleDialogOpen.value = true
  ruleLoading.value = true
  try {
    const { data } = await api.get<ApiResponse<MenuApprovalRule>>(`/menus/${m.id}/approval-rules`)
    ruleForm.value = {
      requiresApproval: data.data.requiresApproval,
      steps: data.data.steps.map((s: MenuApprovalStep) => ({
        stepOrder: s.stepOrder,
        stepName: s.stepName,
        approverType: (s.approverType as any) || (s.approverUserId ? 'User' : 'Role'),
        approverLevel: s.approverLevel ?? 2,
        approverOrgUnitTypeCode: s.approverOrgUnitTypeCode ?? 'DEPARTMENT',
        approverRoleId: s.approverRoleId ?? null,
        approverUserId: s.approverUserId ?? null,
        isMandatory: s.isMandatory,
      })),
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load approval rules', 'error')
  } finally {
    ruleLoading.value = false
  }
}

const addApprovalStep = () => {
  const nextOrder = ruleForm.value.steps.length + 1
  ruleForm.value.steps.push({
    stepOrder: nextOrder,
    stepName: nextOrder === 1 ? 'Direct Manager Review' : `Level ${nextOrder} Approval`,
    approverType: nextOrder === 1 ? 'DirectManager' : 'Role',
    approverLevel: 2,
    approverOrgUnitTypeCode: 'DEPARTMENT',
    approverRoleId: roles.value[0]?.id ?? null,
    approverUserId: null,
    isMandatory: true,
  })
}

const removeApprovalStep = (index: number) => {
  ruleForm.value.steps.splice(index, 1)
  ruleForm.value.steps.forEach((s, idx) => {
    s.stepOrder = idx + 1
  })
}

const moveStep = (index: number, delta: -1 | 1) => {
  const target = index + delta
  if (target < 0 || target >= ruleForm.value.steps.length) return
  const arr = ruleForm.value.steps
  ;[arr[index], arr[target]] = [arr[target], arr[index]]
  arr.forEach((s, idx) => {
    s.stepOrder = idx + 1
  })
}

const saveApprovalRules = async () => {
  if (!selectedRuleMenu.value) return
  ruleSaving.value = true
  try {
    await api.put(`/menus/${selectedRuleMenu.value.id}/approval-rules`, {
      requiresApproval: ruleForm.value.requiresApproval,
      steps: ruleForm.value.steps.map((s, idx) => ({
        stepOrder: idx + 1,
        stepName: s.stepName,
        approverType: s.approverType,
        approverLevel: s.approverType === 'ManagerLevel' ? (Number(s.approverLevel) || 2) : null,
        approverOrgUnitTypeCode: s.approverType === 'OrgUnitHead' ? (s.approverOrgUnitTypeCode || null) : null,
        approverRoleId: s.approverType === 'User' ? null : s.approverRoleId,
        approverUserId: s.approverType === 'User' ? s.approverUserId : null,
        isMandatory: s.isMandatory,
      })),
    })
    snackbar.notify(`Saved approval rules for menu "${selectedRuleMenu.value.title}".`)
    ruleDialogOpen.value = false
    await fetchMenus()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save approval rules', 'error')
  } finally {
    ruleSaving.value = false
  }
}

onMounted(fetchMenus)
</script>

<template>
  <div>
    <div class="eb-page-header">
      <div>
        <h1 class="eb-page-title">Menus &amp; Approval Rules</h1>
        <p class="eb-page-subtitle">
          Manage sidebar navigation hierarchy and multi-step approval rules per menu.
        </p>
      </div>

      <v-btn v-can="'System.Menus.Create'" color="primary" size="small" prepend-icon="mdi-plus" @click="openCreate">
        Add Menu
      </v-btn>
    </div>

    <v-card class="materio-card">
      <v-progress-linear v-if="loading" indeterminate color="primary" />
      <v-table>
        <thead>
          <tr>
            <th>Menu Title & Hierarchy</th>
            <th>Section</th>
            <th>Route Path</th>
            <th>Approval Rule</th>
            <th>Permission / Module</th>
            <th>Order</th>
            <th>Visible</th>
            <th class="text-end">Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="m in flatMenus" :key="m.id">
            <td>
              <div class="d-flex align-center py-2" :style="{ paddingLeft: `${m.depth * 24}px` }">
                <v-avatar color="primary" variant="tonal" size="32" rounded="md" class="me-3">
                  <v-icon size="18">{{ m.icon || 'mdi-circle-small' }}</v-icon>
                </v-avatar>
                <div>
                  <div class="text-body-2 font-weight-semibold">
                    {{ m.title }}
                    <v-chip v-if="m.badgeText" size="x-small" :color="m.badgeColor || 'primary'" variant="tonal" class="ms-1">
                      {{ m.badgeText }}
                    </v-chip>
                  </div>
                  <div class="text-caption text-medium-emphasis">{{ m.code }}</div>
                </div>
              </div>
            </td>
            <td>
              <v-chip size="x-small" variant="outlined">{{ m.sectionTitle || 'GENERAL' }}</v-chip>
            </td>
            <td class="text-body-2 font-weight-medium">{{ m.routePath || '—' }}</td>
            <td>
              <v-chip
                v-if="m.requiresApproval"
                size="small"
                color="success"
                variant="tonal"
                prepend-icon="mdi-shield-check-outline"
                class="cursor-pointer font-weight-semibold"
                @click="openApprovalRules(m)"
              >
                {{ m.approvalStepCount }} Level{{ m.approvalStepCount > 1 ? 's' : '' }}
              </v-chip>
              <v-chip
                v-else
                size="small"
                color="secondary"
                variant="tonal"
                class="cursor-pointer"
                @click="openApprovalRules(m)"
              >
                Direct / Off
              </v-chip>
            </td>
            <td>
              <div class="d-flex flex-column ga-1 py-1">
                <span v-if="m.permissionCode" class="text-caption">{{ m.permissionCode }}</span>
                <v-chip v-if="m.requiredModule" size="x-small" :color="m.isModuleEnabled ? 'success' : 'warning'" variant="tonal" style="width: fit-content">
                  Module: {{ m.requiredModule }}
                </v-chip>
              </div>
            </td>
            <td>{{ m.sortOrder }}</td>
            <td>
              <v-chip size="small" :color="m.isVisible ? 'success' : 'secondary'" variant="tonal">
                {{ m.isVisible ? 'Shown' : 'Hidden' }}
              </v-chip>
            </td>
            <td class="text-end text-no-wrap">
              <v-btn
                v-can="'System.Menus.ManageApprovalRules'"
                icon
                size="small"
                variant="text"
                color="success"
                title="Configure Multi-Level Approval Rules"
                @click="openApprovalRules(m)"
              >
                <v-icon size="18">mdi-shield-check-outline</v-icon>
              </v-btn>
              <v-btn v-can="'System.Menus.Edit'" icon size="small" variant="text" color="primary" @click="openEdit(m)">
                <v-icon size="18">mdi-pencil-outline</v-icon>
              </v-btn>
              <v-btn
                v-if="!m.isSystemMenu"
                v-can="'System.Menus.Delete'"
                icon
                size="small"
                variant="text"
                color="error"
                @click="deleteMenu(m)"
              >
                <v-icon size="18">mdi-delete-outline</v-icon>
              </v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <!-- Create / Edit Menu Dialog -->
    <v-dialog v-model="dialogOpen" max-width="640" persistent>
      <v-card class="materio-card pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-h6 font-weight-bold">{{ editingMenu ? 'Edit Navigation Menu' : 'Add Navigation Menu' }}</div>
          <v-btn icon variant="text" size="small" @click="dialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </div>

        <v-form @submit.prevent="saveMenu">
          <v-row dense>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.code" label="Menu Code" :disabled="Boolean(editingMenu)" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.title" label="Display Title" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.sectionTitle" label="Section Header (e.g. OVERVIEW)" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.parentId" :items="parentCandidates" label="Parent Menu (optional)" clearable />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field
                v-model="form.icon"
                label="MDI Icon (e.g. mdi-chart-line)"
                :prepend-inner-icon="form.icon || 'mdi-circle-outline'"
              />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.routePath" label="Vue Route Path (e.g. /reports)" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.permissionCode" :items="permissionCodes" label="Required Permission" clearable />
            </v-col>
            <v-col cols="12" sm="6">
              <v-select v-model="form.requiredModule" :items="moduleOptions" label="Required Client Module" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model="form.badgeText" label="Badge Text" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-select v-model="form.badgeColor" :items="['primary', 'info', 'success', 'warning', 'error']" label="Badge Color" />
            </v-col>
            <v-col cols="12" sm="4">
              <v-text-field v-model.number="form.sortOrder" label="Sort Order" type="number" />
            </v-col>
            <v-col cols="12">
              <v-switch v-model="form.isVisible" label="Visible in Sidebar Navigation" color="success" hide-details />
            </v-col>
          </v-row>

          <div class="d-flex justify-end ga-2 mt-6">
            <v-btn variant="tonal" color="secondary" @click="dialogOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">Save Menu</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Multi-Level Menu Approval Rules Dialog -->
    <v-dialog v-model="ruleDialogOpen" max-width="780" scrollable persistent>
      <v-card class="materio-card">
        <v-card-title class="pa-6 pb-3 d-flex align-center justify-space-between">
          <div>
            <div class="text-h6 font-weight-bold">
              Approval Workflow Rules — {{ selectedRuleMenu?.title }}
            </div>
            <div class="text-caption text-medium-emphasis">
              Menu Code: <strong>{{ selectedRuleMenu?.code }}</strong> • Draft → Submit → Multi-Level Pending → Approved / Rejected (Final) / Void (Final)
            </div>
          </div>
          <v-btn icon variant="text" size="small" @click="ruleDialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </v-card-title>
        <v-divider />
        <v-progress-linear v-if="ruleLoading" indeterminate color="primary" />

        <v-card-text class="pa-6" style="max-height: 540px">
          <v-card variant="tonal" :color="ruleForm.requiresApproval ? 'success' : 'secondary'" class="pa-4 rounded-lg mb-5">
            <v-switch
              v-model="ruleForm.requiresApproval"
              color="success"
              hide-details
              :label="ruleForm.requiresApproval ? 'Approval Workflow ENABLED — Submitted drafts enter Pending Multi-Level steps' : 'Approval Workflow DISABLED — Submitted drafts are Auto-Approved immediately'"
            />
          </v-card>

          <div v-if="ruleForm.requiresApproval">
            <div class="d-flex align-center justify-space-between mb-3">
              <div>
                <div class="text-subtitle-2 font-weight-bold">Approval Step Sequence ({{ ruleForm.steps.length }})</div>
                <div class="text-caption text-medium-emphasis">
                  Documents progress sequentially from Step 1 to the final step. Any rejection immediately locks the document as Rejected (Final).
                </div>
              </div>
              <v-btn size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="addApprovalStep">
                Add Level
              </v-btn>
            </div>

            <v-alert v-if="ruleForm.steps.length === 0" type="warning" variant="tonal" density="compact" class="mb-3">
              Add at least 1 approval step below to enable approval workflow for this menu.
            </v-alert>

            <v-card
              v-for="(step, idx) in ruleForm.steps"
              :key="idx"
              variant="outlined"
              class="pa-4 mb-3 rounded-lg"
            >
              <div class="d-flex align-center justify-space-between mb-3">
                <v-chip size="small" color="primary" variant="flat" class="font-weight-bold">
                  Step {{ idx + 1 }}
                </v-chip>
                <div class="d-flex ga-1">
                  <v-btn icon size="x-small" variant="text" :disabled="idx === 0" @click="moveStep(idx, -1)">
                    <v-icon size="16">mdi-arrow-up</v-icon>
                  </v-btn>
                  <v-btn icon size="x-small" variant="text" :disabled="idx === ruleForm.steps.length - 1" @click="moveStep(idx, 1)">
                    <v-icon size="16">mdi-arrow-down</v-icon>
                  </v-btn>
                  <v-btn icon size="x-small" variant="text" color="error" @click="removeApprovalStep(idx)">
                    <v-icon size="16">mdi-delete-outline</v-icon>
                  </v-btn>
                </div>
              </div>

              <v-row dense>
                <v-col cols="12" sm="4">
                  <v-text-field v-model="step.stepName" label="Step Label" density="compact" hide-details />
                </v-col>
                <v-col cols="12" sm="4">
                  <v-select
                    v-model="step.approverType"
                    :items="approverTypeOptions"
                    label="Assign By"
                    density="compact"
                    hide-details
                  />
                </v-col>
                <v-col cols="12" sm="4">
                  <v-select
                    v-if="step.approverType === 'Role'"
                    v-model="step.approverRoleId"
                    :items="roles"
                    item-title="name"
                    item-value="id"
                    label="Approver Role"
                    density="compact"
                    hide-details
                  />
                  <v-select
                    v-else-if="step.approverType === 'User'"
                    v-model="step.approverUserId"
                    :items="users"
                    item-title="fullName"
                    item-value="id"
                    label="Specific Approver User"
                    density="compact"
                    hide-details
                  />
                  <v-text-field
                    v-else-if="step.approverType === 'ManagerLevel'"
                    v-model.number="step.approverLevel"
                    label="Levels Up (1–6)"
                    type="number"
                    min="1"
                    max="6"
                    density="compact"
                    hide-details
                  />
                  <v-text-field
                    v-else-if="step.approverType === 'OrgUnitHead'"
                    v-model="step.approverOrgUnitTypeCode"
                    label="Org Type Code (e.g. DIVISION)"
                    density="compact"
                    hide-details
                  />
                  <v-select
                    v-else
                    v-model="step.approverRoleId"
                    :items="roles"
                    item-title="name"
                    item-value="id"
                    label="Fallback Role (optional)"
                    clearable
                    density="compact"
                    hide-details
                  />
                </v-col>
              </v-row>
            </v-card>
          </div>
        </v-card-text>

        <v-divider />
        <v-card-actions class="pa-5 justify-end">
          <v-btn variant="tonal" color="secondary" @click="ruleDialogOpen = false">Cancel</v-btn>
          <v-btn color="primary" :loading="ruleSaving" prepend-icon="mdi-content-save-outline" @click="saveApprovalRules">
            Save Approval Rules
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
