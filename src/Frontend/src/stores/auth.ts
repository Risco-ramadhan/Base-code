import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import api from '@/services/api'
import type { ApiResponse, AuthResponse, CurrentUserSession } from '@/types/api'

export const useAuthStore = defineStore('auth', () => {
  const accessToken = ref<string | null>(localStorage.getItem('eb_access_token'))
  const refreshToken = ref<string | null>(localStorage.getItem('eb_refresh_token'))
  const user = ref<CurrentUserSession | null>(null)
  const initialized = ref(false)

  const isAuthenticated = computed(() => Boolean(accessToken.value && user.value))
  const permissions = computed(() => new Set((user.value?.permissions ?? []).map((p) => p.toLowerCase())))
  const isSuperAdmin = computed(() =>
    (user.value?.roles ?? []).some((r) => r.toLowerCase() === 'super administrator' || r.toLowerCase() === 'super_admin'),
  )

  const hasPermission = (permissionCode?: string | null) => {
    if (!permissionCode) return true
    if (isSuperAdmin.value) return true
    return permissions.value.has(permissionCode.toLowerCase())
  }

  const login = async (usernameOrEmail: string, password: string) => {
    const { data } = await api.post<ApiResponse<AuthResponse>>('/auth/login', {
      usernameOrEmail,
      password,
    })

    accessToken.value = data.data.accessToken
    refreshToken.value = data.data.refreshToken
    user.value = data.data.user
    initialized.value = true

    localStorage.setItem('eb_access_token', data.data.accessToken)
    localStorage.setItem('eb_refresh_token', data.data.refreshToken)
    return data.data
  }

  const fetchCurrentUser = async () => {
    if (!accessToken.value) {
      initialized.value = true
      return null
    }
    try {
      const { data } = await api.get<ApiResponse<CurrentUserSession>>('/auth/me')
      user.value = data.data
      return data.data
    } catch {
      clearSession()
      return null
    } finally {
      initialized.value = true
    }
  }

  const logout = async () => {
    try {
      if (accessToken.value) {
        await api.post('/auth/logout')
      }
    } catch {
      // Ignore logout API errors
    } finally {
      clearSession()
    }
  }

  const clearSession = () => {
    accessToken.value = null
    refreshToken.value = null
    user.value = null
    localStorage.removeItem('eb_access_token')
    localStorage.removeItem('eb_refresh_token')
  }

  return {
    accessToken,
    refreshToken,
    user,
    initialized,
    isAuthenticated,
    isSuperAdmin,
    hasPermission,
    login,
    fetchCurrentUser,
    logout,
    clearSession,
  }
})
