import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useClientConfigStore } from '@/stores/clientConfig'
import { resolveClientView } from '@/clients/clientViewResolver'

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
          path: 'hris/analytics',
          name: 'hris-analytics',
          component: resolveClientView('HrisAnalyticsView.vue', () => import('@/views/hris/HrisAnalyticsView.vue')),
          meta: { title: 'HRIS Executive Analytics', permission: 'Hris.Analytics.View', module: 'HrisCore' },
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
          path: 'hris/organization',
          name: 'hris-organization',
          component: resolveClientView('OrganizationView.vue', () => import('@/views/hris/OrganizationView.vue')),
          meta: { title: 'Organization Structure', permission: 'Hris.Organization.View', module: 'HrisCore' },
        },
        {
          path: 'hris/jobs',
          name: 'hris-jobs',
          component: resolveClientView('JobPositionView.vue', () => import('@/views/hris/JobPositionView.vue')),
          meta: { title: 'Jobs & Positions', permission: 'Hris.JobPosition.View', module: 'HrisCore' },
        },
        {
          path: 'hris/employees',
          name: 'hris-employees',
          component: resolveClientView('EmployeesListView.vue', () => import('@/views/hris/EmployeesListView.vue')),
          meta: { title: 'Employees', permission: 'Hris.Employees.View', module: 'HrisCore' },
        },
        {
          path: 'hris/employees/:id',
          name: 'hris-employee-detail',
          component: resolveClientView('EmployeeDetailView.vue', () => import('@/views/hris/EmployeeDetailView.vue')),
          meta: { title: 'Employee 360 Profile', permission: 'Hris.Employees.View', module: 'HrisCore' },
        },
        {
          path: 'hris/movements',
          name: 'hris-movements',
          component: resolveClientView('EmployeeMovementsView.vue', () => import('@/views/hris/EmployeeMovementsView.vue')),
          meta: { title: 'Career Movements', permission: 'Hris.Movements.View', module: 'HrisCore' },
        },
        {
          path: 'hris/position-hierarchy',
          name: 'hris-position-hierarchy',
          component: resolveClientView('PositionHierarchyView.vue', () => import('@/views/hris/PositionHierarchyView.vue')),
          meta: { title: 'Position Hierarchy', permission: 'Hris.JobPosition.View', module: 'HrisCore' },
        },
        {
          path: 'hris/time-setup',
          name: 'hris-time-setup',
          component: resolveClientView('TimeLeaveSetupView.vue', () => import('@/views/hris/TimeLeaveSetupView.vue')),
          meta: { title: 'Time & Leave Setup', permission: 'Hris.TimeSetup.View', module: 'HrisTimeLeave' },
        },
        {
          path: 'hris/attendance',
          name: 'hris-attendance',
          component: resolveClientView('AttendanceView.vue', () => import('@/views/hris/AttendanceView.vue')),
          meta: { title: 'Attendance & Clock-In', permission: 'Hris.Attendance.View', module: 'HrisTimeLeave' },
        },
        {
          path: 'hris/overtime',
          name: 'hris-overtime',
          component: resolveClientView('OvertimeView.vue', () => import('@/views/hris/OvertimeView.vue')),
          meta: { title: 'Overtime Requests', permission: 'Hris.Overtime.View', module: 'HrisTimeLeave' },
        },
        {
          path: 'hris/leave',
          name: 'hris-leave',
          component: resolveClientView('LeaveManagementView.vue', () => import('@/views/hris/LeaveManagementView.vue')),
          meta: { title: 'Leave Management', permission: 'Hris.Leave.View', module: 'HrisTimeLeave' },
        },
        {
          path: 'hris/payroll-setup',
          name: 'hris-payroll-setup',
          component: resolveClientView('PayrollSetupView.vue', () => import('@/views/hris/PayrollSetupView.vue')),
          meta: { title: 'Payroll & Tax Setup', permission: 'Hris.PayrollSetup.View', module: 'HrisPayroll' },
        },
        {
          path: 'hris/payroll-runs',
          name: 'hris-payroll-runs',
          component: resolveClientView('PayrollRunsView.vue', () => import('@/views/hris/PayrollRunsView.vue')),
          meta: { title: 'Payroll Runs & Slips', permission: 'Hris.PayrollRuns.View', module: 'HrisPayroll' },
        },
        {
          path: 'hris/loans-expenses',
          name: 'hris-loans-expenses',
          component: resolveClientView('LoansExpensesView.vue', () => import('@/views/hris/LoansExpensesView.vue')),
          meta: { title: 'Loans & Expenses', permission: 'Hris.Loans.View', module: 'HrisPayroll' },
        },
        {
          path: 'hris/benefits',
          name: 'hris-benefits',
          component: resolveClientView('BenefitsView.vue', () => import('@/views/hris/BenefitsView.vue')),
          meta: { title: 'Benefits Enrollment', permission: 'Hris.Benefits.View', module: 'HrisPayroll' },
        },
        {
          path: 'hris/recruitment',
          name: 'hris-recruitment',
          component: resolveClientView('RecruitmentView.vue', () => import('@/views/hris/RecruitmentView.vue')),
          meta: { title: 'Recruitment & ATS', permission: 'Hris.Recruitment.View', module: 'HrisTalent' },
        },
        {
          path: 'hris/performance',
          name: 'hris-performance',
          component: resolveClientView('PerformanceView.vue', () => import('@/views/hris/PerformanceView.vue')),
          meta: { title: 'Performance & KPI', permission: 'Hris.Performance.View', module: 'HrisTalent' },
        },
        {
          path: 'hris/training',
          name: 'hris-training',
          component: resolveClientView('TrainingView.vue', () => import('@/views/hris/TrainingView.vue')),
          meta: { title: 'Training & LMS', permission: 'Hris.Training.View', module: 'HrisTalent' },
        },
        {
          path: 'hris/documents',
          name: 'hris-documents',
          component: resolveClientView('DocumentsView.vue', () => import('@/views/hris/DocumentsView.vue')),
          meta: { title: 'Document Vault', permission: 'Hris.Documents.View', module: 'HrisTalent' },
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

export default router
