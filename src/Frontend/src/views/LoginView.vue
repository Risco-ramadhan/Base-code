<script setup lang="ts">
import { ref } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useClientConfigStore } from '@/stores/clientConfig'
import { useSnackbarStore } from '@/stores/snackbar'

const router = useRouter()
const route = useRoute()
const authStore = useAuthStore()
const clientStore = useClientConfigStore()
const snackbar = useSnackbarStore()

const isDev = import.meta.env.DEV
const usernameOrEmail = ref(isDev ? 'admin@materio.local' : '')
const password = ref(isDev ? 'AdminPassword123!' : '')
const showPassword = ref(false)
const loading = ref(false)
const errorMessage = ref('')

const demoAccounts = [
  { label: 'SuperAdmin', email: 'admin@materio.local', pass: 'AdminPassword123!' },
  { label: 'Manager', email: 'manager@materio.local', pass: 'Manager123!' },
  { label: 'Staff', email: 'staff@materio.local', pass: 'Staff123!' },
]

const fillDemo = (email: string, pass: string) => {
  usernameOrEmail.value = email
  password.value = pass
  errorMessage.value = ''
}

const handleLogin = async () => {
  errorMessage.value = ''
  loading.value = true
  try {
    await authStore.login(usernameOrEmail.value, password.value)
    snackbar.notify(`Signed in as ${authStore.user?.fullName}.`)
    const redirect = (route.query.redirect as string) || '/dashboard'
    router.push(redirect)
  } catch (err: any) {
    errorMessage.value = err?.response?.data?.message || 'Sign in failed. Please check your credentials.'
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <v-main class="bg-surface" style="min-height: 100vh">
    <div class="d-flex flex-column flex-md-row" style="min-height: 100vh">
      <!-- Left: Sign-in form -->
      <div class="d-flex flex-column justify-space-between flex-grow-1 pa-6 pa-sm-10" style="min-width: 0">
        <div class="d-flex align-center ga-3">
          <svg width="26" height="26" viewBox="0 0 28 28" fill="none" aria-hidden="true">
            <rect width="28" height="28" rx="6" fill="rgb(var(--v-theme-primary))" />
            <path d="M8 9.5H20M8 14H15.5M8 18.5H18" stroke="white" stroke-width="2" stroke-linecap="round" />
          </svg>
          <span class="text-body-1 font-weight-semibold" style="letter-spacing: -0.01em">
            {{ clientStore.branding.appName }}
          </span>
        </div>

        <div class="mx-auto w-100 py-8" style="max-width: 380px">
          <h1 class="text-h5 font-weight-semibold mb-1" style="letter-spacing: -0.02em">
            Sign in
          </h1>
          <p class="text-body-2 text-medium-emphasis mb-6">
            Enter your account credentials to continue to {{ clientStore.clientInfo?.clientName || 'your workspace' }}.
          </p>

          <v-alert v-if="errorMessage" type="error" variant="tonal" density="compact" class="mb-4" closable>
            {{ errorMessage }}
          </v-alert>

          <v-form @submit.prevent="handleLogin">
            <div class="text-caption font-weight-medium mb-1">Email or username</div>
            <v-text-field
              v-model="usernameOrEmail"
              placeholder="name@company.com"
              autocomplete="username"
              class="mb-4"
              hide-details="auto"
              required
            />

            <div class="text-caption font-weight-medium mb-1">Password</div>
            <v-text-field
              v-model="password"
              placeholder="Enter password"
              autocomplete="current-password"
              :type="showPassword ? 'text' : 'password'"
              :append-inner-icon="showPassword ? 'mdi-eye-off-outline' : 'mdi-eye-outline'"
              @click:append-inner="showPassword = !showPassword"
              class="mb-5"
              hide-details="auto"
              required
            />

            <v-btn
              type="submit"
              color="primary"
              block
              size="large"
              :loading="loading"
              class="font-weight-medium"
            >
              Sign in
            </v-btn>
          </v-form>

          <div
            v-if="isDev"
            class="mt-6 pa-4"
            style="border: var(--eb-border); border-radius: 8px; background: rgb(var(--v-theme-background))"
          >
            <div class="d-flex align-center justify-space-between mb-2">
              <span class="text-caption font-weight-medium text-medium-emphasis">Local demo accounts</span>
              <span class="eb-mono text-medium-emphasis" style="font-size: 10px">DEV</span>
            </div>
            <div class="d-flex flex-wrap ga-2">
              <v-btn
                v-for="acc in demoAccounts"
                :key="acc.email"
                size="x-small"
                variant="outlined"
                color="secondary"
                @click="fillDemo(acc.email, acc.pass)"
              >
                {{ acc.label }}
              </v-btn>
            </div>
          </div>
        </div>

        <div class="text-caption text-medium-emphasis">
          {{ clientStore.branding.footerCopyright }}
        </div>
      </div>

      <!-- Right: Calm editorial brand panel -->
      <aside
        class="eb-login-panel d-none d-md-flex flex-column justify-space-between pa-12 text-white"
        style="width: 46%; max-width: 560px; flex-shrink: 0"
      >
        <div class="d-flex align-center justify-space-between">
          <span class="eb-mono" style="font-size: 11px; opacity: 0.6">
            {{ clientStore.clientInfo?.clientCode || 'ENTERPRISE' }}
          </span>
          <span class="text-caption" style="opacity: 0.6">
            {{ clientStore.clientInfo?.environmentLabel || 'Workspace' }}
          </span>
        </div>

        <div style="max-width: 380px">
          <h2 class="text-h4 font-weight-semibold mb-3" style="letter-spacing: -0.025em; line-height: 1.2">
            {{ clientStore.clientInfo?.clientName || clientStore.branding.appName }}
          </h2>
          <p class="text-body-1" style="opacity: 0.72; line-height: 1.55">
            {{ clientStore.branding.appTagline }}
          </p>
        </div>

        <div class="pt-6" style="border-top: 1px solid rgba(255, 255, 255, 0.12)">
          <div class="d-flex flex-column ga-2 text-caption" style="opacity: 0.68">
            <div class="d-flex align-center ga-2">
              <v-icon size="14">mdi-shield-check-outline</v-icon>
              <span>Role-based access control and scoped permissions</span>
            </div>
            <div class="d-flex align-center ga-2">
              <v-icon size="14">mdi-check-decagram-outline</v-icon>
              <span>Configurable multi-step document approval workflows</span>
            </div>
            <div class="d-flex align-center ga-2">
              <v-icon size="14">mdi-history</v-icon>
              <span>Recorded change history for compliance reviews</span>
            </div>
          </div>
        </div>
      </aside>
    </div>
  </v-main>
</template>
