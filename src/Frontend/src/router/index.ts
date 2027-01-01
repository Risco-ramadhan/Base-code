import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useClientConfigStore } from '@/stores/clientConfig'
import { resolveClientView } from '@/clients/clientViewResolver'
import { registerAuthFailureHandler } from '@/services/api'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('@/views/LoginView.vue'),
      meta: { guestOnly: true, title: 'Sign In' },
    },
    {
      path: '/',
      component: () => import('@/layouts/MaterioVerticalLayout.vue'),
      meta: { requiresAuth: true },
      redirect: '/dashboard',
      children: [
        {
          path: 'dashboard',
          name: 'dashboard',
          component: resolveClientView('DashboardView.vue', () => import('@/views/DashboardView.vue')),
          meta: { title: 'Dashboard', permission: 'Dashboard.View' },
        },
        {
          path: 'approvals',
          name: 'approvals',
          component: resolveClientView('ApprovalInboxView.vue', () => import('@/views/approvals/ApprovalInboxView.vue')),
          meta: { title: 'Approval Center', permission: 'Workflow.Approvals.View', module: 'ApprovalWorkflow' },
        },
        {
          path: 'purchase-requests',
          name: 'purchase-requests',
          component: resolveClientView('PurchaseRequestsView.vue', () => import('@/views/transactions/PurchaseRequestsView.vue')),
          meta: { title: 'Purchase Requests', permission: 'Transactions.PurchaseRequests.View', module: 'PurchaseRequests' },
        },
        {
          path: 'users',
          name: 'users',
          component: resolveClientView('UsersListView.vue', () => import('@/views/users/UsersListView.vue')),
          meta: { title: 'Users', permission: 'Identity.Users.View', module: 'UserManagement' },
        },
        {
          path: 'roles',
          name: 'roles',
          component: resolveClientView('RolesPermissionView.vue', () => import('@/views/roles/RolesPermissionView.vue')),
          meta: { title: 'Roles & Permissions', permission: 'Identity.Roles.View', module: 'RolePermissionManagement' },
        },
        {
          path: 'menus',
          name: 'menus',
          component: resolveClientView('MenuManagementView.vue', () => import('@/views/menus/MenuManagementView.vue')),
          meta: { title: 'Menu Management', permission: 'System.Menus.View', module: 'MenuManagement' },
        },
        {
          path: 'audit-logs',
          name: 'audit-logs',
          component: resolveClientView('AuditLogsView.vue', () => import('@/views/audit/AuditLogsView.vue')),
          meta: { title: 'Audit Trail', permission: 'System.AuditLogs.View', module: 'AuditTrail' },
        },
        {
          path: 'client-profile',
          name: 'client-profile',
          component: resolveClientView('ClientProfileView.vue', () => import('@/views/system/ClientProfileView.vue')),
          meta: { title: 'Client Server Setup', permission: 'System.ClientConfig.View', module: 'SystemSettings' },
        },
        {
          path: 'forbidden',
          name: 'forbidden',
          component: () => import('@/views/ForbiddenView.vue'),
          meta: { title: 'Access Denied' },
        },
      ],
    },
    {
      path: '/:pathMatch(.*)*',
      redirect: '/dashboard',
    },
  ],
})

router.beforeEach(async (to) => {
  const clientStore = useClientConfigStore()
  if (!clientStore.loaded) {
    await clientStore.fetchClientInfo()
  }

  const authStore = useAuthStore()
  if (!authStore.initialized) {
    await authStore.fetchCurrentUser()
  }

  if (to.meta.guestOnly && authStore.isAuthenticated) {
    return { name: 'dashboard' }
  }

  if (to.meta.requiresAuth && !authStore.isAuthenticated) {
    return { name: 'login', query: { redirect: to.fullPath } }
  }

  const requiredModule = to.meta.module as string | undefined
  if (requiredModule && !clientStore.isModuleEnabled(requiredModule)) {
    return { name: 'forbidden', query: { reason: `Module '${requiredModule}' is disabled on this client server.` } }
  }

  const requiredPermission = to.meta.permission as string | undefined
  if (requiredPermission && !authStore.hasPermission(requiredPermission)) {
    return { name: 'forbidden', query: { reason: `Missing required permission: ${requiredPermission}` } }
  }

  return true
})

router.afterEach((to) => {
  const clientStore = useClientConfigStore()
  const appName = clientStore.branding.appName || 'EnterpriseBase'
  const pageTitle = to.meta.title as string | undefined
  document.title = pageTitle ? `${pageTitle} · ${appName}` : appName
})

registerAuthFailureHandler(() => {
  const authStore = useAuthStore()
  authStore.clearSession()
  if (router.currentRoute.value.name !== 'login') {
    router.push({ name: 'login', query: { redirect: router.currentRoute.value.fullPath } })
  }
})

export default router
