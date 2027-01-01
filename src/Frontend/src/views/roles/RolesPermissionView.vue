<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { useSnackbarStore } from '@/stores/snackbar'
import type {
  ApiResponse,
  MenuManageItem,
  PermissionGroup,
  RoleDetail,
  RoleSummary,
} from '@/types/api'

const authStore = useAuthStore()
const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const roles = ref<RoleSummary[]>([])
const permissionGroups = ref<PermissionGroup[]>([])
const allMenus = ref<MenuManageItem[]>([])

const roleDialogOpen = ref(false)
const matrixDialogOpen = ref(false)
const matrixTab = ref('permissions')

const editingRole = ref<RoleSummary | null>(null)
const selectedRoleDetail = ref<RoleDetail | null>(null)
const selectedPermissionIds = ref<string[]>([])
const selectedMenuIds = ref<string[]>([])

const roleForm = ref({
  code: '',
  name: '',
  description: '',
  accentColor: '#1E3A5F',
  dataScope: 'All',
  isDefault: false,
})

const dataScopeOptions = [
  { title: 'All Organization Data', value: 'All' },
  { title: 'Own Legal Entity Only', value: 'LegalEntity' },
  { title: 'Own Org Unit Subtree', value: 'OrgUnitSubtree' },
  { title: 'Direct Reports & Self', value: 'DirectReports' },
  { title: 'Self Only (ESS)', value: 'SelfOnly' },
]

const colorPresets = ['#1E3A5F', '#0369A1', '#15803D', '#B45309', '#B91C1C', '#0F766E', '#52525B']

const flattenedMenus = computed(() => {
  const flat: Array<MenuManageItem & { depth: number }> = []
  const walk = (items: MenuManageItem[], depth = 0) => {
    for (const m of items) {
      flat.push({ ...m, depth })
      if (m.children?.length) walk(m.children, depth + 1)
    }
  }
  walk(allMenus.value)
  return flat
})

const allPermissionIds = computed(() =>
  permissionGroups.value.flatMap((g) => g.permissions.map((p) => p.id)),
)

const isAllSelected = computed(
  () =>
    allPermissionIds.value.length > 0 &&
    allPermissionIds.value.every((id) => selectedPermissionIds.value.includes(id)),
)

const toggleSelectAllPermissions = () => {
  if (isAllSelected.value) {
    selectedPermissionIds.value = []
  } else {
    selectedPermissionIds.value = [...allPermissionIds.value]
  }
}

const isGroupFullySelected = (group: PermissionGroup) =>
  group.permissions.every((p) => selectedPermissionIds.value.includes(p.id))

const toggleGroupPermissions = (group: PermissionGroup) => {
  const ids = group.permissions.map((p) => p.id)
  if (isGroupFullySelected(group)) {
    selectedPermissionIds.value = selectedPermissionIds.value.filter((id) => !ids.includes(id))
  } else {
    const merged = new Set([...selectedPermissionIds.value, ...ids])
    selectedPermissionIds.value = Array.from(merged)
  }
}

const loadAll = async () => {
  loading.value = true
  try {
    const [rolesRes, permsRes] = await Promise.all([
      api.get<ApiResponse<RoleSummary[]>>('/roles'),
      api.get<ApiResponse<PermissionGroup[]>>('/roles/permissions-catalog'),
    ])
    roles.value = rolesRes.data.data
    permissionGroups.value = permsRes.data.data

    try {
      const menusRes = await api.get<ApiResponse<MenuManageItem[]>>('/menus')
      allMenus.value = menusRes.data.data
    } catch {
      allMenus.value = []
    }
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load RBAC roles', 'error')
  } finally {
    loading.value = false
  }
}

const openCreateRole = () => {
  editingRole.value = null
  roleForm.value = { code: '', name: '', description: '', accentColor: '#1E3A5F', dataScope: 'All', isDefault: false }
  roleDialogOpen.value = true
}

const openEditRole = (role: RoleSummary) => {
  editingRole.value = role
  roleForm.value = {
    code: role.code,
    name: role.name,
    description: role.description || '',
    accentColor: role.accentColor || '#1E3A5F',
    dataScope: role.dataScope || 'All',
    isDefault: role.isDefault,
  }
  roleDialogOpen.value = true
}

const saveRole = async () => {
  saving.value = true
  try {
    if (editingRole.value) {
      await api.put(`/roles/${editingRole.value.id}`, {
        name: roleForm.value.name,
        description: roleForm.value.description || null,
        accentColor: roleForm.value.accentColor,
        dataScope: roleForm.value.dataScope,
        isDefault: roleForm.value.isDefault,
      })
      snackbar.notify('Role updated.')
    } else {
      await api.post('/roles', {
        code: roleForm.value.code,
        name: roleForm.value.name,
        description: roleForm.value.description || null,
        accentColor: roleForm.value.accentColor,
        dataScope: roleForm.value.dataScope,
        isDefault: roleForm.value.isDefault,
        permissionIds: [],
        menuIds: [],
      })
      snackbar.notify('Role created. Configure its Permission Matrix next!')
    }
    roleDialogOpen.value = false
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to save role', 'error')
  } finally {
    saving.value = false
  }
}

const openPermissionMatrix = async (role: RoleSummary) => {
  try {
    const { data } = await api.get<ApiResponse<RoleDetail>>(`/roles/${role.id}`)
    selectedRoleDetail.value = data.data
    selectedPermissionIds.value = [...data.data.permissionIds]
    selectedMenuIds.value = [...data.data.menuIds]
    matrixTab.value = 'permissions'
    matrixDialogOpen.value = true
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Unable to load role matrix', 'error')
  }
}

const savePermissionMatrix = async () => {
  if (!selectedRoleDetail.value) return
  saving.value = true
  try {
    await api.put(`/roles/${selectedRoleDetail.value.id}/access`, {
      permissionIds: selectedPermissionIds.value,
      menuIds: selectedMenuIds.value,
    })
    snackbar.notify(`Saved permission matrix for "${selectedRoleDetail.value.name}".`)
    matrixDialogOpen.value = false
    await loadAll()
    await authStore.fetchCurrentUser()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to update role access', 'error')
  } finally {
    saving.value = false
  }
}

const deleteRole = async (role: RoleSummary) => {
  if (!window.confirm(`Delete custom role "${role.name}"?`)) return
  try {
    await api.delete(`/roles/${role.id}`)
    snackbar.notify('Role deleted.')
    await loadAll()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Cannot delete role', 'error')
  }
}

onMounted(loadAll)
</script>

<template>
  <div>
    <div class="eb-page-header">
      <div>
        <h1 class="eb-page-title">Roles &amp; Permissions</h1>
        <p class="eb-page-subtitle">
          Define access roles, assign permissions, and configure sidebar visibility.
        </p>
      </div>

      <v-btn v-can="'Identity.Roles.Create'" color="primary" size="small" prepend-icon="mdi-shield-plus-outline" @click="openCreateRole">
        New Role
      </v-btn>
    </div>

    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-4" />

    <!-- Materio Role Cards Grid -->
    <v-row>
      <v-col v-for="role in roles" :key="role.id" cols="12" md="6" lg="4">
        <v-card class="materio-card pa-6 h-100 d-flex flex-column justify-space-between">
          <div>
            <div class="d-flex align-center justify-space-between mb-3">
              <div class="text-body-2 text-medium-emphasis">
                Total <strong>{{ role.userCount }}</strong> user(s)
              </div>
              <div class="d-flex align-center">
                <v-avatar
                  v-for="(u, i) in role.sampleUsers"
                  :key="i"
                  size="28"
                  :color="role.accentColor || 'primary'"
                  variant="tonal"
                  class="ms-n2 border"
                  :title="u"
                >
                  <span style="font-size: 10px" class="font-weight-bold">
                    {{ u.split(' ').slice(0, 2).map((x) => x[0]).join('').toUpperCase() }}
                  </span>
                </v-avatar>
              </div>
            </div>

            <div class="d-flex align-center ga-2 mb-1">
              <span class="rounded-circle d-inline-block" :style="{ width: '10px', height: '10px', backgroundColor: role.accentColor || '#8C57FF' }" />
              <div class="text-h6 font-weight-bold">{{ role.name }}</div>
            </div>

            <div class="d-flex flex-wrap ga-1 mb-3">
              <v-chip size="x-small" variant="outlined">{{ role.code }}</v-chip>
              <v-chip v-if="role.isSystemRole" size="x-small" color="primary" variant="tonal">System</v-chip>
              <v-chip v-if="role.isDefault" size="x-small" color="success" variant="tonal">Default</v-chip>
            </div>

            <p class="text-body-2 text-medium-emphasis mb-4">
              {{ role.description || 'Custom RBAC role with configurable granular permissions.' }}
            </p>
          </div>

          <div>
            <div class="d-flex ga-4 text-caption text-medium-emphasis mb-4">
              <span><v-icon size="15" class="me-1">mdi-key-outline</v-icon>{{ role.permissionCount }} Permissions</span>
              <span><v-icon size="15" class="me-1">mdi-menu</v-icon>{{ role.menuCount }} Menus</span>
            </div>

            <v-divider class="mb-3" />

            <div class="d-flex align-center justify-space-between">
              <v-btn
                v-can="'Identity.Roles.ManagePermissions'"
                size="small"
                variant="tonal"
                color="primary"
                prepend-icon="mdi-tune-variant"
                @click="openPermissionMatrix(role)"
              >
                Permission Matrix
              </v-btn>

              <div class="d-flex ga-1">
                <v-btn
                  v-can="'Identity.Roles.Edit'"
                  icon
                  size="small"
                  variant="text"
                  color="medium-emphasis"
                  @click="openEditRole(role)"
                  title="Edit role info"
                >
                  <v-icon size="18">mdi-pencil-outline</v-icon>
                </v-btn>
                <v-btn
                  v-if="!role.isSystemRole"
                  v-can="'Identity.Roles.Delete'"
                  icon
                  size="small"
                  variant="text"
                  color="error"
                  @click="deleteRole(role)"
                  title="Delete role"
                >
                  <v-icon size="18">mdi-delete-outline</v-icon>
                </v-btn>
              </div>
            </div>
          </div>
        </v-card>
      </v-col>
    </v-row>

    <!-- Create / Edit Role Dialog -->
    <v-dialog v-model="roleDialogOpen" max-width="520" persistent>
      <v-card class="materio-card pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-h6 font-weight-bold">{{ editingRole ? 'Edit Role' : 'Create Custom Role' }}</div>
          <v-btn icon variant="text" size="small" @click="roleDialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </div>

        <v-form @submit.prevent="saveRole">
          <v-text-field
            v-model="roleForm.code"
            label="Role Code (e.g. FINANCE_MANAGER)"
            :disabled="Boolean(editingRole)"
            class="mb-3"
            required
          />
          <v-text-field v-model="roleForm.name" label="Display Name" class="mb-3" required />
          <v-textarea v-model="roleForm.description" label="Description" rows="2" class="mb-3" />
          <v-select
            v-model="roleForm.dataScope"
            :items="dataScopeOptions"
            label="HRIS Row-Level Data Scope"
            :disabled="editingRole?.code === 'SUPER_ADMIN'"
            class="mb-3"
          />

          <div class="text-caption font-weight-bold text-uppercase text-medium-emphasis mb-2">Badge Accent Color</div>
          <div class="d-flex ga-2 mb-4">
            <v-btn
              v-for="c in colorPresets"
              :key="c"
              icon
              size="30"
              :style="{ backgroundColor: c }"
              @click="roleForm.accentColor = c"
            >
              <v-icon v-if="roleForm.accentColor === c" color="white" size="16">mdi-check</v-icon>
            </v-btn>
          </div>

          <v-switch v-model="roleForm.isDefault" label="Default role for newly created users" color="primary" hide-details />

          <div class="d-flex justify-end ga-2 mt-6">
            <v-btn variant="tonal" color="secondary" @click="roleDialogOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">Save Role</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>

    <!-- Interactive Permission Matrix & Menu Visibility Dialog -->
    <v-dialog v-model="matrixDialogOpen" max-width="860" scrollable>
      <v-card class="materio-card">
        <v-card-title class="pa-6 pb-3 d-flex align-center justify-space-between">
          <div>
            <div class="text-h6 font-weight-bold">
              Access Matrix — {{ selectedRoleDetail?.name }}
            </div>
            <div class="text-caption text-medium-emphasis">
              Configure granular API permissions and visible navigation menus for role <strong>{{ selectedRoleDetail?.code }}</strong>
            </div>
          </div>
          <v-btn icon variant="text" size="small" @click="matrixDialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </v-card-title>

        <v-alert
          v-if="selectedRoleDetail?.code === 'SUPER_ADMIN'"
          type="info"
          variant="tonal"
          density="compact"
          class="mx-6 mb-3"
        >
          Super Administrator always retains unrestricted access to all permissions and menus.
        </v-alert>

        <v-tabs v-model="matrixTab" color="primary" class="px-6">
          <v-tab value="permissions" prepend-icon="mdi-key-chain-variant">
            Granular Permissions ({{ selectedPermissionIds.length }})
          </v-tab>
          <v-tab value="menus" prepend-icon="mdi-file-tree-outline">
            Sidebar Menu Visibility ({{ selectedMenuIds.length }})
          </v-tab>
        </v-tabs>
        <v-divider />

        <v-card-text class="pa-6" style="max-height: 520px">
          <v-window v-model="matrixTab">
            <!-- Tab 1: Granular Permissions Matrix -->
            <v-window-item value="permissions">
              <div class="d-flex align-center justify-space-between mb-4">
                <div class="text-body-2 font-weight-semibold">Administrator Global Toggle</div>
                <v-checkbox
                  :model-value="isAllSelected"
                  :disabled="selectedRoleDetail?.code === 'SUPER_ADMIN'"
                  label="Select All Permissions"
                  color="primary"
                  density="compact"
                  hide-details
                  @update:model-value="toggleSelectAllPermissions"
                />
              </div>

              <v-card
                v-for="group in permissionGroups"
                :key="group.group"
                variant="outlined"
                class="pa-4 mb-3 rounded-lg"
              >
                <div class="d-flex align-center justify-space-between mb-2">
                  <div class="text-subtitle-2 font-weight-bold">{{ group.group }}</div>
                  <v-btn
                    size="x-small"
                    variant="tonal"
                    color="primary"
                    :disabled="selectedRoleDetail?.code === 'SUPER_ADMIN'"
                    @click="toggleGroupPermissions(group)"
                  >
                    {{ isGroupFullySelected(group) ? 'Uncheck Module' : 'Check Module' }}
                  </v-btn>
                </div>

                <v-row dense>
                  <v-col v-for="perm in group.permissions" :key="perm.id" cols="12" sm="6">
                    <v-checkbox
                      v-model="selectedPermissionIds"
                      :value="perm.id"
                      :disabled="selectedRoleDetail?.code === 'SUPER_ADMIN' || !perm.isModuleEnabled"
                      color="primary"
                      density="compact"
                      hide-details
                    >
                      <template #label>
                        <div>
                          <div class="text-body-2 font-weight-medium">
                            {{ perm.name }}
                            <v-chip v-if="!perm.isModuleEnabled" size="x-small" color="warning" class="ms-1">Module Off</v-chip>
                          </div>
                          <div class="text-caption text-medium-emphasis">{{ perm.code }}</div>
                        </div>
                      </template>
                    </v-checkbox>
                  </v-col>
                </v-row>
              </v-card>
            </v-window-item>

            <!-- Tab 2: Menu Visibility -->
            <v-window-item value="menus">
              <div class="text-caption text-medium-emphasis mb-3">
                Select which dynamic sidebar menus are visible to users assigned this role.
              </div>
              <v-list density="compact" class="border rounded-lg">
                <v-list-item v-for="menu in flattenedMenus" :key="menu.id" :style="{ paddingLeft: `${16 + menu.depth * 24}px` }">
                  <template #prepend>
                    <v-checkbox-btn
                      v-model="selectedMenuIds"
                      :value="menu.id"
                      :disabled="selectedRoleDetail?.code === 'SUPER_ADMIN' || !menu.isModuleEnabled"
                      color="primary"
                    />
                    <v-icon size="20" class="mx-2" color="primary">{{ menu.icon || 'mdi-circle-small' }}</v-icon>
                  </template>
                  <v-list-item-title class="font-weight-medium">{{ menu.title }}</v-list-item-title>
                  <v-list-item-subtitle>
                    {{ menu.routePath || 'Group container' }} • Section: {{ menu.sectionTitle || 'GENERAL' }}
                  </v-list-item-subtitle>
                  <template #append>
                    <v-chip v-if="!menu.isModuleEnabled" size="x-small" color="warning" variant="tonal">Module Disabled</v-chip>
                    <v-chip v-else-if="menu.permissionCode" size="x-small" variant="outlined">{{ menu.permissionCode }}</v-chip>
                  </template>
                </v-list-item>
              </v-list>
            </v-window-item>
          </v-window>
        </v-card-text>

        <v-divider />
        <v-card-actions class="pa-5 justify-end">
          <v-btn variant="tonal" color="secondary" @click="matrixDialogOpen = false">Cancel</v-btn>
          <v-btn
            v-if="selectedRoleDetail?.code !== 'SUPER_ADMIN'"
            color="primary"
            :loading="saving"
            prepend-icon="mdi-content-save-outline"
            @click="savePermissionMatrix"
          >
            Save Access Matrix
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
