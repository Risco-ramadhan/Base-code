<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import type { ApiResponse, PagedResponse, RoleSummary, UserListItem } from '@/types/api'

const snackbar = useSnackbarStore()

const loading = ref(false)
const saving = ref(false)
const users = ref<UserListItem[]>([])
const totalCount = ref(0)
const page = ref(1)
const pageSize = ref(10)
const search = ref('')
const filterRoleId = ref<string | null>(null)
const filterStatus = ref<boolean | null>(null)
const roles = ref<RoleSummary[]>([])

const dialogOpen = ref(false)
const editingUser = ref<UserListItem | null>(null)
const form = ref({
  username: '',
  email: '',
  fullName: '',
  jobTitle: '',
  phoneNumber: '',
  password: '',
  isActive: true,
  roleIds: [] as string[],
})

const headers = [
  { title: 'User', key: 'fullName', sortable: false },
  { title: 'Roles', key: 'roles', sortable: false },
  { title: 'Job Title', key: 'jobTitle', sortable: false },
  { title: 'Status', key: 'isActive', sortable: false },
  { title: 'Last Login', key: 'lastLoginAt', sortable: false },
  { title: 'Actions', key: 'actions', sortable: false, align: 'end' as const },
]

const fetchRoles = async () => {
  try {
    const { data } = await api.get<ApiResponse<RoleSummary[]>>('/roles')
    roles.value = data.data
  } catch {
    // Role view permission might be restricted for non-admin users
  }
}

const fetchUsers = async () => {
  loading.value = true
  try {
    const { data } = await api.get<ApiResponse<PagedResponse<UserListItem>>>('/users', {
      params: {
        page: page.value,
        pageSize: pageSize.value,
        search: search.value || undefined,
        roleId: filterRoleId.value || undefined,
        isActive: filterStatus.value ?? undefined,
      },
    })
    users.value = data.data.items
    totalCount.value = data.data.totalCount
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Failed to load users', 'error')
  } finally {
    loading.value = false
  }
}

const openCreateDialog = () => {
  editingUser.value = null
  const defaultRole = roles.value.find((r) => r.isDefault)
  form.value = {
    username: '',
    email: '',
    fullName: '',
    jobTitle: '',
    phoneNumber: '',
    password: '',
    isActive: true,
    roleIds: defaultRole ? [defaultRole.id] : [],
  }
  dialogOpen.value = true
}

const openEditDialog = (user: UserListItem) => {
  editingUser.value = user
  form.value = {
    username: user.username,
    email: user.email,
    fullName: user.fullName,
    jobTitle: user.jobTitle || '',
    phoneNumber: user.phoneNumber || '',
    password: '',
    isActive: user.isActive,
    roleIds: user.roles.map((r) => r.id),
  }
  dialogOpen.value = true
}

const saveUser = async () => {
  saving.value = true
  try {
    if (editingUser.value) {
      await api.put(`/users/${editingUser.value.id}`, {
        email: form.value.email,
        fullName: form.value.fullName,
        jobTitle: form.value.jobTitle || null,
        phoneNumber: form.value.phoneNumber || null,
        isActive: form.value.isActive,
        newPassword: form.value.password || null,
        roleIds: form.value.roleIds,
      })
      snackbar.notify('User updated successfully.')
    } else {
      await api.post('/users', {
        username: form.value.username,
        email: form.value.email,
        fullName: form.value.fullName,
        password: form.value.password,
        jobTitle: form.value.jobTitle || null,
        phoneNumber: form.value.phoneNumber || null,
        isActive: form.value.isActive,
        roleIds: form.value.roleIds,
      })
      snackbar.notify('User created successfully.')
    }
    dialogOpen.value = false
    await fetchUsers()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Operation failed', 'error')
  } finally {
    saving.value = false
  }
}

const toggleStatus = async (user: UserListItem) => {
  try {
    await api.patch(`/users/${user.id}/status`, { isActive: !user.isActive })
    snackbar.notify(`User ${!user.isActive ? 'activated' : 'deactivated'}.`)
    await fetchUsers()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Cannot update status', 'error')
  }
}

const deleteUser = async (user: UserListItem) => {
  if (!window.confirm(`Soft delete user "${user.fullName}"?`)) return
  try {
    await api.delete(`/users/${user.id}`)
    snackbar.notify('User deleted (recorded in Audit Trail).')
    await fetchUsers()
  } catch (err: any) {
    snackbar.notify(err?.response?.data?.message || 'Cannot delete user', 'error')
  }
}

watch([filterRoleId, filterStatus], () => {
  page.value = 1
  fetchUsers()
})

onMounted(async () => {
  await fetchRoles()
  await fetchUsers()
})
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-center justify-space-between ga-3 mb-5">
      <div>
        <div class="text-h5 font-weight-bold">User Management</div>
        <div class="text-body-2 text-medium-emphasis">
          Manage identities, assign multiple RBAC roles, and control account status
        </div>
      </div>

      <v-btn v-can="'Identity.Users.Create'" color="primary" prepend-icon="mdi-plus" @click="openCreateDialog">
        Add New User
      </v-btn>
    </div>

    <v-card class="materio-card">
      <!-- Filter Toolbar -->
      <div class="pa-5">
        <v-row dense>
          <v-col cols="12" md="5">
            <v-text-field
              v-model="search"
              placeholder="Search name, username, email..."
              prepend-inner-icon="mdi-magnify"
              hide-details
              clearable
              @keyup.enter="page = 1; fetchUsers()"
              @click:clear="search = ''; page = 1; fetchUsers()"
            />
          </v-col>
          <v-col cols="12" sm="6" md="3">
            <v-select
              v-model="filterRoleId"
              :items="roles"
              item-title="name"
              item-value="id"
              label="Filter by Role"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" sm="6" md="2">
            <v-select
              v-model="filterStatus"
              :items="[{ title: 'Active', value: true }, { title: 'Inactive', value: false }]"
              label="Status"
              clearable
              hide-details
            />
          </v-col>
          <v-col cols="12" md="2" class="d-flex align-center">
            <v-btn block variant="tonal" color="primary" prepend-icon="mdi-magnify" @click="page = 1; fetchUsers()">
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
        :items="users"
        :items-length="totalCount"
        :loading="loading"
        @update:options="fetchUsers"
      >
        <template #item.fullName="{ item }">
          <div class="d-flex align-center py-2">
            <v-avatar color="primary" variant="tonal" size="36" class="me-3">
              <span class="text-caption font-weight-bold">
                {{ item.fullName.split(' ').slice(0, 2).map((s) => s[0]).join('').toUpperCase() }}
              </span>
            </v-avatar>
            <div>
              <div class="text-body-2 font-weight-semibold">
                {{ item.fullName }}
                <v-chip v-if="item.isSystemUser" size="x-small" color="primary" variant="flat" class="ms-1">System</v-chip>
              </div>
              <div class="text-caption text-medium-emphasis">@{{ item.username }} • {{ item.email }}</div>
            </div>
          </div>
        </template>

        <template #item.roles="{ item }">
          <div class="d-flex flex-wrap ga-1">
            <v-chip
              v-for="r in item.roles"
              :key="r.id"
              size="small"
              :color="r.accentColor || 'primary'"
              variant="tonal"
              class="font-weight-medium"
            >
              {{ r.name }}
            </v-chip>
          </div>
        </template>

        <template #item.isActive="{ item }">
          <v-chip size="small" :color="item.isActive ? 'success' : 'secondary'" variant="tonal">
            {{ item.isActive ? 'Active' : 'Inactive' }}
          </v-chip>
        </template>

        <template #item.lastLoginAt="{ item }">
          <span class="text-caption text-medium-emphasis">
            {{ item.lastLoginAt ? new Date(item.lastLoginAt).toLocaleString() : 'Never' }}
          </span>
        </template>

        <template #item.actions="{ item }">
          <div class="d-flex justify-end ga-1">
            <v-btn
              v-can="'Identity.Users.Edit'"
              icon
              size="small"
              variant="text"
              color="primary"
              @click="openEditDialog(item)"
              title="Edit user"
            >
              <v-icon size="18">mdi-pencil-outline</v-icon>
            </v-btn>
            <v-btn
              v-if="!item.isSystemUser"
              v-can="'Identity.Users.Edit'"
              icon
              size="small"
              variant="text"
              :color="item.isActive ? 'warning' : 'success'"
              @click="toggleStatus(item)"
              :title="item.isActive ? 'Deactivate' : 'Activate'"
            >
              <v-icon size="18">{{ item.isActive ? 'mdi-account-off-outline' : 'mdi-account-check-outline' }}</v-icon>
            </v-btn>
            <v-btn
              v-if="!item.isSystemUser"
              v-can="'Identity.Users.Delete'"
              icon
              size="small"
              variant="text"
              color="error"
              @click="deleteUser(item)"
              title="Delete user"
            >
              <v-icon size="18">mdi-delete-outline</v-icon>
            </v-btn>
          </div>
        </template>
      </v-data-table-server>
    </v-card>

    <!-- Create / Edit User Dialog -->
    <v-dialog v-model="dialogOpen" max-width="600" persistent>
      <v-card class="materio-card pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-h6 font-weight-bold">{{ editingUser ? 'Edit User Account' : 'Create New User' }}</div>
          <v-btn icon variant="text" size="small" @click="dialogOpen = false"><v-icon>mdi-close</v-icon></v-btn>
        </div>

        <v-form @submit.prevent="saveUser">
          <v-row dense>
            <v-col cols="12" sm="6">
              <v-text-field
                v-model="form.username"
                label="Username"
                :disabled="Boolean(editingUser)"
                required
              />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.email" label="Email" type="email" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.fullName" label="Full Name" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.jobTitle" label="Job Title" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.phoneNumber" label="Phone Number" />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field
                v-model="form.password"
                :label="editingUser ? 'New Password (optional)' : 'Password'"
                type="password"
                :required="!editingUser"
              />
            </v-col>
            <v-col cols="12">
              <v-select
                v-model="form.roleIds"
                :items="roles"
                item-title="name"
                item-value="id"
                label="Assigned Roles"
                multiple
                chips
                closable-chips
              />
            </v-col>
            <v-col cols="12">
              <v-switch
                v-model="form.isActive"
                label="Account Active"
                color="success"
                :disabled="editingUser?.isSystemUser"
                hide-details
              />
            </v-col>
          </v-row>

          <div class="d-flex justify-end ga-2 mt-6">
            <v-btn variant="tonal" color="secondary" @click="dialogOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" :loading="saving">
              {{ editingUser ? 'Save Changes' : 'Create User' }}
            </v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
