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
        // Product MI v2 — Master Data Sub 1: Core & Organisasi
        {
          path: 'mi/core/companies',
          name: 'mi-companies',
          component: () => import('@/views/mi/core/MiCompaniesView.vue'),
          meta: { title: 'Company', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/departments',
          name: 'mi-departments',
          component: () => import('@/views/mi/core/MiDepartmentsView.vue'),
          meta: { title: 'Department', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/master-values',
          name: 'mi-master-values',
          component: () => import('@/views/mi/core/MiMasterValuesView.vue'),
          meta: { title: 'Master Value', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/currencies',
          name: 'mi-currencies',
          component: () => import('@/views/mi/core/MiCurrenciesView.vue'),
          meta: { title: 'Currency', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/currency-rates',
          name: 'mi-currency-rates',
          component: () => import('@/views/mi/core/MiCurrencyRatesView.vue'),
          meta: { title: 'Currency Rate', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/markets',
          name: 'mi-markets',
          component: () => import('@/views/mi/core/MiMarketsView.vue'),
          meta: { title: 'Market', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/market-holidays',
          name: 'mi-market-holidays',
          component: () => import('@/views/mi/core/MiMarketHolidaysView.vue'),
          meta: { title: 'Market Holiday', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        {
          path: 'mi/core/sinvest-setups',
          name: 'mi-sinvest-setups',
          component: () => import('@/views/mi/core/MiSinvestSetupsView.vue'),
          meta: { title: 'S-INVEST Setup', permission: 'MI.CoreMaster.View', module: 'MiCoreMaster' },
        },
        // Product MI v2 — Master Data Sub 2: Bank & Counterparty
        {
          path: 'mi/bank/holdings',
          name: 'mi-holdings',
          component: () => import('@/views/mi/bank/MiHoldingsView.vue'),
          meta: { title: 'Holding', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/issuers',
          name: 'mi-issuers',
          component: () => import('@/views/mi/bank/MiIssuersView.vue'),
          meta: { title: 'Issuer', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/banks',
          name: 'mi-banks',
          component: () => import('@/views/mi/bank/MiBanksView.vue'),
          meta: { title: 'Bank', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/bank-branches',
          name: 'mi-bank-branches',
          component: () => import('@/views/mi/bank/MiBankBranchesView.vue'),
          meta: { title: 'Bank Branch', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/bank-interest-setups',
          name: 'mi-bank-interest-setups',
          component: () => import('@/views/mi/bank/MiBankInterestSetupsView.vue'),
          meta: { title: 'Bank Interest Setup', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/counterparts',
          name: 'mi-counterparts',
          component: () => import('@/views/mi/bank/MiCounterpartsView.vue'),
          meta: { title: 'Counterpart', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/counterpart-commissions',
          name: 'mi-counterpart-commissions',
          component: () => import('@/views/mi/bank/MiCounterpartCommissionsView.vue'),
          meta: { title: 'Counterpart Commission', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        {
          path: 'mi/bank/consignees',
          name: 'mi-consignees',
          component: () => import('@/views/mi/bank/MiConsigneesView.vue'),
          meta: { title: 'Consignee', permission: 'MI.BankCounterparty.View', module: 'MiBankCounterparty' },
        },
        // Product MI v2 — Master Data Sub 3: Instruments & Market Data
        {
          path: 'mi/instruments/classifications',
          name: 'mi-classifications',
          component: () => import('@/views/mi/instruments/MiClassificationsView.vue'),
          meta: { title: 'Classification Setup', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/types-boards',
          name: 'mi-instrument-types-boards',
          component: () => import('@/views/mi/instruments/MiInstrumentTypesBoardsView.vue'),
          meta: { title: 'Instrument Type & Board', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/list',
          name: 'mi-instruments',
          component: () => import('@/views/mi/instruments/MiInstrumentsView.vue'),
          meta: { title: 'Instrument', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/universes',
          name: 'mi-universes',
          component: () => import('@/views/mi/instruments/MiUniversesView.vue'),
          meta: { title: 'Instrument Universe', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/syariah',
          name: 'mi-instrument-syariah',
          component: () => import('@/views/mi/instruments/MiInstrumentSyariahView.vue'),
          meta: { title: 'Instrument Syariah (DES)', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/bond-ratings',
          name: 'mi-bond-ratings',
          component: () => import('@/views/mi/instruments/MiBondRatingsView.vue'),
          meta: { title: 'Bond Rating', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/indices',
          name: 'mi-indices',
          component: () => import('@/views/mi/instruments/MiIndicesView.vue'),
          meta: { title: 'Index & Constituents', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/benchmark-indices',
          name: 'mi-benchmark-indices',
          component: () => import('@/views/mi/instruments/MiBenchmarkIndicesView.vue'),
          meta: { title: 'Benchmark Index', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/close-prices',
          name: 'mi-close-prices',
          component: () => import('@/views/mi/instruments/MiClosePricesView.vue'),
          meta: { title: 'Close Price & Valuation', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        {
          path: 'mi/instruments/aum',
          name: 'mi-market-aum',
          component: () => import('@/views/mi/instruments/MiMarketAumView.vue'),
          meta: { title: 'Market AUM', permission: 'MI.InstrumentMarket.View', module: 'MiInstrumentMarket' },
        },
        // Product MI v2 — Master Data Sub 4: Fund & Selling Agent (APERD)
        {
          path: 'mi/fund/funds',
          name: 'mi-funds',
          component: () => import('@/views/mi/fund/MiFundsView.vue'),
          meta: { title: 'Fund', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/fees',
          name: 'mi-fund-fees',
          component: () => import('@/views/mi/fund/MiFundFeesView.vue'),
          meta: { title: 'Fund Fee & BackLoad', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/indices',
          name: 'mi-fund-indices',
          component: () => import('@/views/mi/fund/MiFundIndicesView.vue'),
          meta: { title: 'Fund Index & Benchmark', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/cash-refs',
          name: 'mi-fund-cash-refs',
          component: () => import('@/views/mi/fund/MiFundCashRefsView.vue'),
          meta: { title: 'Fund Cash Reference', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/switching-cutoff',
          name: 'mi-switching-cutoff',
          component: () => import('@/views/mi/fund/MiSwitchingCutoffView.vue'),
          meta: { title: 'Switching & APERD Cut-Off', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/agents',
          name: 'mi-agents',
          component: () => import('@/views/mi/fund/MiAgentsView.vue'),
          meta: { title: 'Selling Agent (APERD)', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/agent-fees',
          name: 'mi-agent-fees',
          component: () => import('@/views/mi/fund/MiAgentFeeSetupsView.vue'),
          meta: { title: 'Agent Fee Setup', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        {
          path: 'mi/fund/agent-movements',
          name: 'mi-agent-movements',
          component: () => import('@/views/mi/fund/MiParentAgentMovementsView.vue'),
          meta: { title: 'Parent Agent Movement', permission: 'MI.FundAgent.View', module: 'MiFundAgent' },
        },
        // Product MI v2 — Master Data Sub 5: Investor/KYC, Additional Org & AML Compliance
        {
          path: 'mi/compliance/offices',
          name: 'mi-offices',
          component: () => import('@/views/mi/compliance/MiOfficesView.vue'),
          meta: { title: 'Office & Branch', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/employees',
          name: 'mi-employees',
          component: () => import('@/views/mi/compliance/MiEmployeesView.vue'),
          meta: { title: 'Employee & Officer', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/signatures',
          name: 'mi-signatures',
          component: () => import('@/views/mi/compliance/MiSignaturesView.vue'),
          meta: { title: 'Authorized Signature', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/fund-clients',
          name: 'mi-fund-clients',
          component: () => import('@/views/mi/compliance/MiFundClientsView.vue'),
          meta: { title: 'Investor Master (Direct KYC)', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/fund-client-aperds',
          name: 'mi-fund-client-aperds',
          component: () => import('@/views/mi/compliance/MiFundClientAperdsView.vue'),
          meta: { title: 'APERD Investor (KYC)', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/fund-client-documents',
          name: 'mi-fund-client-documents',
          component: () => import('@/views/mi/compliance/MiFundClientDocumentsView.vue'),
          meta: { title: 'Investor KYC Document', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/risk-scores',
          name: 'mi-risk-scores',
          component: () => import('@/views/mi/compliance/MiRiskScoresView.vue'),
          meta: { title: 'Risk Profile & Scoring', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/risk-questionnaires',
          name: 'mi-risk-questionnaires',
          component: () => import('@/views/mi/compliance/MiRiskQuestionnairesView.vue'),
          meta: { title: 'Risk Questionnaire', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
        },
        {
          path: 'mi/compliance/aml-watchlist',
          name: 'mi-aml-watchlist',
          component: () => import('@/views/mi/compliance/MiAmlWatchlistView.vue'),
          meta: { title: 'AML Watchlist & High-Risk', permission: 'MI.ClientCompliance.View', module: 'MiClientCompliance' },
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
