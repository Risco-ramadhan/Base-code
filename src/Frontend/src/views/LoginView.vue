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

const usernameOrEmail = ref('admin@materio.local')
const password = ref('AdminPassword123!')
const showPassword = ref(false)
const loading = ref(false)
const errorMessage = ref('')

const demoAccounts = [
  { label: 'SuperAdmin', email: 'admin@materio.local', pass: 'AdminPassword123!', color: 'primary' },
  { label: 'Admin', email: 'manager@materio.local', pass: 'Manager123!', color: 'info' },
  { label: 'Staff', email: 'staff@materio.local', pass: 'Staff123!', color: 'success' },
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
    snackbar.notify(`Welcome back, ${authStore.user?.fullName}!`)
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
  <v-main class="bg-background d-flex align-center justify-center pa-4" style="min-height: 100vh">
    <v-card class="materio-card pa-8" width="100%" max-width="460">
      <!-- Materio Brand Mark -->
      <div class="d-flex align-center justify-center mb-6">
        <div
          class="d-flex align-center justify-center rounded-lg"
          style="width: 40px; height: 40px; background: linear-gradient(135deg, rgb(var(--v-theme-primary)), rgba(var(--v-theme-primary), 0.65))"
        >
          <v-icon color="white" size="24">mdi-hexagon-multiple</v-icon>
        </div>
        <span class="ms-3 text-h5 font-weight-bold" style="letter-spacing: 0.5px">
          {{ clientStore.branding.appName }}
        </span>
      </div>

      <div class="mb-5">
        <div class="text-h6 font-weight-semibold mb-1">
          Welcome to {{ clientStore.clientInfo?.clientName || 'EnterpriseBase' }}! 👋
        </div>
        <div class="text-body-2 text-medium-emphasis">
          {{ clientStore.branding.appTagline }}
        </div>
        <div class="d-flex flex-wrap ga-2 mt-3">
          <v-chip size="x-small" color="primary" variant="tonal" prepend-icon="mdi-identifier">
            {{ clientStore.clientInfo?.clientCode || 'MATERIO-HQ' }}
          </v-chip>
          <v-chip size="x-small" color="info" variant="tonal" prepend-icon="mdi-database">
            {{ clientStore.clientInfo?.databaseProvider || 'SqlServer' }}
          </v-chip>
          <v-chip size="x-small" color="success" variant="tonal" prepend-icon="mdi-shield-check">
            {{ clientStore.clientInfo?.edition || 'Enterprise' }}
          </v-chip>
        </div>
      </div>

      <v-alert v-if="errorMessage" type="error" variant="tonal" density="compact" class="mb-4" closable>
        {{ errorMessage }}
      </v-alert>

      <v-form @submit.prevent="handleLogin">
        <v-text-field
          v-model="usernameOrEmail"
          label="Email or Username"
          prepend-inner-icon="mdi-account-outline"
          class="mb-3"
          required
        />

        <v-text-field
          v-model="password"
          label="Password"
          prepend-inner-icon="mdi-lock-outline"
          :type="showPassword ? 'text' : 'password'"
          :append-inner-icon="showPassword ? 'mdi-eye-off-outline' : 'mdi-eye-outline'"
          @click:append-inner="showPassword = !showPassword"
          class="mb-4"
          required
        />

        <v-btn
          type="submit"
          color="primary"
          block
          size="large"
          :loading="loading"
          class="text-none font-weight-semibold mb-5"
        >
          Sign In
        </v-btn>
      </v-form>

      <v-divider class="mb-4" />

      <div class="text-caption text-medium-emphasis mb-2 text-center">
        Quick-fill seeded RBAC accounts to test permissions:
      </div>
      <div class="d-flex justify-center flex-wrap ga-2">
        <v-chip
          v-for="acc in demoAccounts"
          :key="acc.email"
          size="small"
          :color="acc.color"
          variant="tonal"
          class="cursor-pointer"
          @click="fillDemo(acc.email, acc.pass)"
        >
          {{ acc.label }}
        </v-chip>
      </div>
    </v-card>
  </v-main>
</template>
