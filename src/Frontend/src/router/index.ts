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
        // ProductMI Fase 1 Routes
        {
          path: 'mi/master-values',
          name: 'mi-master-values',
          component: resolveClientView('MiMasterValuesView.vue', () => import('@/views/mi/MiMasterValuesView.vue')),
          meta: { title: 'Master Value', permission: 'MI.Reference.View', module: 'MiMasterData' },
        },
        {
          path: 'mi/reference',
          name: 'mi-reference',
          component: resolveClientView('MiReferenceView.vue', () => import('@/views/mi/MiReferenceView.vue')),
          meta: { title: 'Reference & Banks', permission: 'MI.Reference.View', module: 'MiMasterData' },
        },
        {
          path: 'mi/instruments',
          name: 'mi-instruments',
          component: resolveClientView('MiInstrumentsView.vue', () => import('@/views/mi/MiInstrumentsView.vue')),
          meta: { title: 'Instruments & Market Data', permission: 'MI.Instruments.View', module: 'MiMasterData' },
        },
        {
          path: 'mi/funds',
          name: 'mi-funds',
          component: resolveClientView('MiFundsView.vue', () => import('@/views/mi/MiFundsView.vue')),
          meta: { title: 'Funds & Agents', permission: 'MI.Funds.View', module: 'MiMasterData' },
        },
        {
          path: 'mi/clients',
          name: 'mi-clients',
          component: resolveClientView('MiClientsView.vue', () => import('@/views/mi/MiClientsView.vue')),
          meta: { title: 'Fund Clients & KYC', permission: 'MI.Clients.View', module: 'MiUnitRegistry' },
        },
        {
          path: 'mi/compliance',
          name: 'mi-compliance',
          component: resolveClientView('MiComplianceView.vue', () => import('@/views/mi/MiComplianceView.vue')),
          meta: { title: 'Blacklist & Risk Matrix', permission: 'MI.Compliance.View', module: 'MiCompliance' },
        },
        // ProductMI Fase 2 Routes (Unit Registry Core & APERD)
        {
          path: 'mi/unit-transactions',
          name: 'mi-unit-transactions',
          component: resolveClientView('MiUnitTransactionsView.vue', () => import('@/views/mi/MiUnitTransactionsView.vue')),
          meta: { title: 'Unit Transactions', permission: 'MI.UnitTransactions.View', module: 'MiUnitRegistry' },
        },
        {
          path: 'mi/aperd',
          name: 'mi-aperd',
          component: resolveClientView('MiAperdView.vue', () => import('@/views/mi/MiAperdView.vue')),
          meta: { title: 'APERD Staging', permission: 'MI.Aperd.View', module: 'MiUnitRegistry' },
        },
        {
          path: 'mi/positions',
          name: 'mi-positions',
          component: resolveClientView('MiPositionsView.vue', () => import('@/views/mi/MiPositionsView.vue')),
          meta: { title: 'FCP, Fees & Reconcile', permission: 'MI.Positions.View', module: 'MiUnitRegistry' },
        },
        {
          path: 'mi/distributed-income',
          name: 'mi-distributed-income',
          component: resolveClientView('MiDistributedIncomeView.vue', () => import('@/views/mi/MiDistributedIncomeView.vue')),
          meta: { title: 'Income & Regular Instr.', permission: 'MI.DistributedIncome.View', module: 'MiUnitRegistry' },
        },
        // ProductMI Fase 3 Routes (Front Office OMS, Dealing, Settlement & Risk Alerts)
        {
          path: 'mi/oms',
          name: 'mi-oms',
          component: resolveClientView('MiOmsView.vue', () => import('@/views/mi/MiOmsView.vue')),
          meta: { title: 'Order Management (OMS)', permission: 'MI.Oms.View', module: 'MiPortfolioOms' },
        },
        {
          path: 'mi/dealing',
          name: 'mi-dealing',
          component: resolveClientView('MiDealingSettlementView.vue', () => import('@/views/mi/MiDealingSettlementView.vue')),
          meta: { title: 'Dealing & Settlement', permission: 'MI.Dealing.View', module: 'MiPortfolioOms' },
        },
        {
          path: 'mi/corporate-actions',
          name: 'mi-corporate-actions',
          component: resolveClientView('MiCorporateActionsView.vue', () => import('@/views/mi/MiCorporateActionsView.vue')),
          meta: { title: 'Corp Action & Movement', permission: 'MI.CorporateActions.View', module: 'MiPortfolioOms' },
        },
        {
          path: 'mi/risk-alerts',
          name: 'mi-risk-alerts',
          component: resolveClientView('MiRiskAlertsView.vue', () => import('@/views/mi/MiRiskAlertsView.vue')),
          meta: { title: 'Exposure & Risk Alerts', permission: 'MI.RiskMonitoring.View', module: 'MiCompliance' },
        },
        // ProductMI Fase 4 Routes (Fund Accounting, EOD, Close NAV, Journals, TB Reconcile & Reports)
        {
          path: 'mi/eod-nav',
          name: 'mi-eod-nav',
          component: resolveClientView('MiEodNavView.vue', () => import('@/views/mi/MiEodNavView.vue')),
          meta: { title: 'EOD Trails & Close NAV', permission: 'MI.EodNav.View', module: 'MiFundAccounting' },
        },
        {
          path: 'mi/journals',
          name: 'mi-journals',
          component: resolveClientView('MiJournalsView.vue', () => import('@/views/mi/MiJournalsView.vue')),
          meta: { title: 'Fund Journal & COA', permission: 'MI.FundJournal.View', module: 'MiFundAccounting' },
        },
        {
          path: 'mi/tb-reconcile',
          name: 'mi-tb-reconcile',
          component: resolveClientView('MiTbReconcileView.vue', () => import('@/views/mi/MiTbReconcileView.vue')),
          meta: { title: 'TB Reconcile with BK', permission: 'MI.TbReconcile.View', module: 'MiFundAccounting' },
        },
        {
          path: 'mi/reports',
          name: 'mi-reports',
          component: resolveClientView('MiReportsView.vue', () => import('@/views/mi/MiReportsView.vue')),
          meta: { title: 'MI Reports & Monitoring', permission: 'MI.Reports.View', module: 'MiFundAccounting' },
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
