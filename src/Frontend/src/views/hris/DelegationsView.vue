<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { useSnackbarStore } from '@/stores/snackbar'
import { getApiErrorMessage } from '@/utils/apiError'
import PageHeader from '@/components/common/PageHeader.vue'
import EmptyState from '@/components/common/EmptyState.vue'
import type { ApiResponse, ApprovalDelegationItem, PagedResponse, UserListItem } from '@/types/api'

const snackbar = useSnackbarStore()
const loading = ref(false)
const saving = ref(false)
const items = ref<ApprovalDelegationItem[]>([])
const users = ref<UserListItem[]>([])
const activeOnly = ref(false)

const dialogOpen = ref(false)
const todayIso = new Date().toISOString().slice(0, 10)
const nextWeekIso = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10)

const form = ref({
  delegatorUserId: '' as string,
  delegateUserId: '' as string,
  startDate: todayIso,
  endDate: nextWeekIso,
  menuCode: '',
  reason: '',
})

const fetchAll = async () => {
  loading.value = true
  try {
    const [delRes, usrRes] = await Promise.all([
      api.get<ApiResponse<ApprovalDelegationItem[]>>('/hris/delegations', { params: { activeOnly: activeOnly.value } }),
      api.get<ApiResponse<PagedResponse<UserListItem>>>('/users', { params: { page: 1, pageSize: 100 } }).catch(() => null),
    ])
    items.value = delRes.data.data
    if (usrRes) users.value = usrRes.data.data.items
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to load delegations'), 'error')
  } finally {
    loading.value = false
  }
}

const openCreate = () => {
  form.value = {
    delegatorUserId: '',
    delegateUserId: '',
    startDate: todayIso,
    endDate: nextWeekIso,
    menuCode: '',
    reason: '',
  }
  dialogOpen.value = true
}

const save = async () => {
  if (!form.value.delegatorUserId || !form.value.delegateUserId) {
    snackbar.notify('Please select both Delegator and Delegate users.', 'warning')
    return
  }
  saving.value = true
  try {
    await api.post('/hris/delegations', {
      delegatorUserId: form.value.delegatorUserId,
      delegateUserId: form.value.delegateUserId,
      startDate: form.value.startDate,
      endDate: form.value.endDate,
      menuCode: form.value.menuCode.trim() || null,
      reason: form.value.reason.trim() || null,
    })
    snackbar.notify('Approval delegation created.')
    dialogOpen.value = false
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to create delegation'), 'error')
  } finally {
    saving.value = false
  }
}

const revoke = async (item: ApprovalDelegationItem) => {
  if (!confirm(`Revoke delegation from ${item.delegatorName} to ${item.delegateName}?`)) return
  try {
    await api.delete(`/hris/delegations/${item.id}`)
    snackbar.notify('Delegation revoked.')
    await fetchAll()
  } catch (err) {
    snackbar.notify(getApiErrorMessage(err, 'Failed to revoke delegation'), 'error')
  }
}

onMounted(fetchAll)
</script>

<template>
  <div>
    <PageHeader
      title="Approval Delegations"
      subtitle="Route pending approvals to a temporary delegate when a manager or approver is out of office."
    >
      <template #actions>
        <v-btn variant="outlined" color="secondary" size="small" @click="activeOnly = !activeOnly; fetchAll()">
          {{ activeOnly ? 'Showing Active Only' : 'Show Active Only' }}
        </v-btn>
        <v-btn color="primary" size="small" prepend-icon="mdi-plus" @click="openCreate">
          New Delegation
        </v-btn>
      </template>
    </PageHeader>

    <v-card class="eb-surface">
      <v-progress-linear v-if="loading" indeterminate color="primary" height="2" />

      <v-table v-if="items.length > 0">
        <thead>
          <tr>
            <th>Delegator (Out of Office)</th>
            <th>Delegate (Acting Approver)</th>
            <th>Effective Window</th>
            <th>Scope</th>
            <th>Status</th>
            <th class="text-end">Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="item in items" :key="item.id">
            <td class="py-3 text-body-2 font-weight-medium">{{ item.delegatorName }}</td>
            <td class="text-body-2 font-weight-medium">{{ item.delegateName }}</td>
            <td class="eb-mono eb-tabular text-caption">
              {{ item.startDate }} → {{ item.endDate }}
            </td>
            <td class="text-caption">
              <span class="eb-mono">{{ item.menuCode || 'ALL MENUS' }}</span>
              <div v-if="item.reason" class="text-medium-emphasis">{{ item.reason }}</div>
            </td>
            <td>
              <span class="eb-status-badge eb-status-badge--sm">
                <span
                  class="eb-status-dot"
                  :style="{ backgroundColor: item.isCurrentlyEffective ? 'rgb(var(--v-theme-success))' : 'rgb(var(--v-theme-warning))' }"
                />
                <span>{{ item.isCurrentlyEffective ? 'Effective Now' : 'Scheduled / Ended' }}</span>
              </span>
            </td>
            <td class="text-end">
              <v-btn size="x-small" variant="outlined" color="error" @click="revoke(item)">Revoke</v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>

      <EmptyState
        v-else-if="!loading"
        icon="mdi-account-switch-outline"
        title="No approval delegations"
        description="Assign an out-of-office delegate so pending documents continue moving without bottlenecks."
        action-label="New Delegation"
        @action="openCreate"
      />
    </v-card>

    <v-dialog v-model="dialogOpen" max-width="520" persistent>
      <v-card class="eb-surface pa-6">
        <div class="d-flex align-center justify-space-between mb-4">
          <div class="text-subtitle-1 font-weight-semibold">New Approval Delegation</div>
          <v-btn icon variant="text" size="x-small" @click="dialogOpen = false">
            <v-icon size="18">mdi-close</v-icon>
          </v-btn>
        </div>

        <v-form @submit.prevent="save">
          <v-row dense>
            <v-col cols="12">
              <v-select
                v-model="form.delegatorUserId"
                :items="users"
                item-title="fullName"
                item-value="id"
                label="Delegator (Original Approver)"
                required
              />
            </v-col>
            <v-col cols="12">
              <v-select
                v-model="form.delegateUserId"
                :items="users"
                item-title="fullName"
                item-value="id"
                label="Delegate (Acting Approver)"
                required
              />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.startDate" label="Start Date" type="date" required />
            </v-col>
            <v-col cols="12" sm="6">
              <v-text-field v-model="form.endDate" label="End Date" type="date" required />
            </v-col>
            <v-col cols="12">
              <v-text-field
                v-model="form.menuCode"
                label="Menu Code Scope (Optional)"
                placeholder="Leave blank for all menus, or e.g. PURCHASE_REQUESTS"
              />
            </v-col>
            <v-col cols="12">
              <v-textarea v-model="form.reason" label="Reason" rows="2" placeholder="e.g. Annual leave" />
            </v-col>
          </v-row>

          <div class="d-flex justify-end ga-2 mt-5">
            <v-btn variant="outlined" color="secondary" size="small" @click="dialogOpen = false">Cancel</v-btn>
            <v-btn type="submit" color="primary" size="small" :loading="saving">Create Delegation</v-btn>
          </div>
        </v-form>
      </v-card>
    </v-dialog>
  </div>
</template>
