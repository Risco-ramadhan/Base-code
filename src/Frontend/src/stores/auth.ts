import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import axios from 'axios'
import api, { setAccessToken } from '@/services/api'
import type { ApiResponse, AuthResponse, CurrentUserSession } from '@/types/api'

export const useAuthStore = defineStore('auth', () => {
  const accessToken = ref<string | null>(null)
  const user = ref<CurrentUserSession | null>(null)
  const initialized = ref(false)

  // Clean up any legacy tokens left in localStorage from older versions
  localStorage.removeItem('eb_access_token')
  localStorage.removeItem('eb_refresh_token')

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
    user.value = data.data.user
    initialized.value = true
    setAccessToken(data.data.accessToken)
    return data.data
  }

  const fetchCurrentUser = async () => {
    try {
      if (!accessToken.value) {
        // Attempt silent session restoration via HttpOnly refresh cookie
        const refreshRes = await axios.post<ApiResponse<AuthResponse>>(
          '/api/v1/auth/refresh',
          {},
          { withCredentials: true },
        )
        accessToken.value = refreshRes.data.data.accessToken
        user.value = refreshRes.data.data.user
        setAccessToken(refreshRes.data.data.accessToken)
        return refreshRes.data.data.user
      }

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
    user.value = null
    setAccessToken(null)
    localStorage.removeItem('eb_access_token')
    localStorage.removeItem('eb_refresh_token')
  }

  return {
    accessToken,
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
