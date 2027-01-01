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
          path: 'hris/employees',
          name: 'hris-employees',
          component: resolveClientView('EmployeesView.vue', () => import('@/views/hris/EmployeesView.vue')),
          meta: { title: 'Employees', permission: 'Hris.Employees.View', module: 'HrisCore' },
        },
        {
          path: 'hris/organization',
          name: 'hris-organization',
          component: resolveClientView('OrganizationView.vue', () => import('@/views/hris/OrganizationView.vue')),
          meta: { title: 'Organization', permission: 'Hris.Organization.View', module: 'HrisCore' },
        },
        {
          path: 'hris/custom-fields',
          name: 'hris-custom-fields',
          component: resolveClientView('CustomFieldsView.vue', () => import('@/views/hris/CustomFieldsView.vue')),
          meta: { title: 'Custom Fields', permission: 'Hris.CustomFields.Manage', module: 'HrisCore' },
        },
        {
          path: 'hris/delegations',
          name: 'hris-delegations',
          component: resolveClientView('DelegationsView.vue', () => import('@/views/hris/DelegationsView.vue')),
          meta: { title: 'Approval Delegations', permission: 'Hris.Delegations.Manage', module: 'HrisCore' },
        },
        {
          path: 'hris/attendance',
          name: 'hris-attendance',
          component: resolveClientView('AttendanceView.vue', () => import('@/views/hris/AttendanceView.vue')),
          meta: { title: 'Attendance', permission: 'Hris.Time.View', module: 'HrisTime' },
        },
        {
          path: 'hris/shifts',
          name: 'hris-shifts',
          component: resolveClientView('ShiftsView.vue', () => import('@/views/hris/ShiftsView.vue')),
          meta: { title: 'Shifts & Roster', permission: 'Hris.Time.View', module: 'HrisTime' },
        },
        {
          path: 'hris/leave',
          name: 'hris-leave',
          component: resolveClientView('LeaveView.vue', () => import('@/views/hris/LeaveView.vue')),
          meta: { title: 'Leave & TOIL', permission: 'Hris.Leave.View', module: 'HrisTime' },
        },
        {
          path: 'hris/overtime',
          name: 'hris-overtime',
          component: resolveClientView('OvertimeView.vue', () => import('@/views/hris/OvertimeView.vue')),
          meta: { title: 'Overtime (SPL)', permission: 'Hris.Overtime.View', module: 'HrisTime' },
        },
        {
          path: 'hris/devices',
          name: 'hris-devices',
          component: resolveClientView('DevicesView.vue', () => import('@/views/hris/DevicesView.vue')),
          meta: { title: 'Devices & Sync', permission: 'Hris.Time.ManageDevices', module: 'HrisTime' },
        },
        {
          path: 'hris/payroll/runs',
          name: 'hris-payroll-runs',
          component: resolveClientView('PayrollRunsView.vue', () => import('@/views/hris/PayrollRunsView.vue')),
          meta: { title: 'Payroll Runs', permission: 'Hris.Payroll.View', module: 'HrisPayroll' },
        },
        {
          path: 'hris/payroll/compensation',
          name: 'hris-payroll-comp',
          component: resolveClientView('EmployeeCompensationView.vue', () => import('@/views/hris/EmployeeCompensationView.vue')),
          meta: { title: 'Compensation', permission: 'Hris.Payroll.ManageCompensation', module: 'HrisPayroll' },
        },
        {
          path: 'hris/payroll/setup',
          name: 'hris-payroll-setup',
          component: resolveClientView('PayrollSetupView.vue', () => import('@/views/hris/PayrollSetupView.vue')),
          meta: { title: 'Payroll Setup', permission: 'Hris.Payroll.View', module: 'HrisPayroll' },
        },
        {
          path: 'hris/payroll/my-payslips',
          name: 'hris-my-payslips',
          component: resolveClientView('MyPayslipsView.vue', () => import('@/views/hris/MyPayslipsView.vue')),
          meta: { title: 'My Payslips', permission: 'Hris.Payroll.ViewOwnPayslip', module: 'HrisPayroll' },
        },
        {
          path: 'hris/reimbursements',
          name: 'hris-reimbursements',
          component: resolveClientView('ReimbursementView.vue', () => import('@/views/hris/ReimbursementView.vue')),
          meta: { title: 'Reimbursements', permission: 'Hris.Reimbursement.View', module: 'HrisReimbursement' },
        },
        {
          path: 'hris/loans',
          name: 'hris-loans',
          component: resolveClientView('LoansView.vue', () => import('@/views/hris/LoansView.vue')),
          meta: { title: 'Loans & Kasbon', permission: 'Hris.Loans.View', module: 'HrisLoans' },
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
