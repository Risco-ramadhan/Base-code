import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import api from '@/services/api'
import { vuetify } from '@/plugins/vuetify'
import type { ApiResponse, PublicClientInfo } from '@/types/api'

export const useClientConfigStore = defineStore('clientConfig', () => {
  const clientInfo = ref<PublicClientInfo | null>(null)
  const loaded = ref(false)
  const skin = ref<'default' | 'bordered'>('default')
  const activePrimaryColor = ref('#8C57FF')

  const branding = computed(() => clientInfo.value?.branding ?? {
    appName: 'Materio Core',
    appTagline: 'Enterprise Multi-Client Base Portal',
    logoText: 'MATERIO',
    primaryColor: '#8C57FF',
    secondaryColor: '#8A8D93',
    defaultTheme: 'light',
    skin: 'default',
    footerCopyright: '© 2026 EnterpriseBase.',
  })

  const applyThemeFromClient = (info: PublicClientInfo) => {
    const savedTheme = localStorage.getItem('eb_theme')
    const targetTheme = savedTheme === 'dark' || savedTheme === 'light'
      ? savedTheme
      : info.branding.defaultTheme === 'dark' ? 'dark' : 'light'

    vuetify.theme.global.name.value = targetTheme

    const savedPrimary = localStorage.getItem('eb_primary_color') || info.branding.primaryColor || '#8C57FF'
    setPrimaryColor(savedPrimary, false)

    const savedSkin = localStorage.getItem('eb_skin')
    skin.value = savedSkin === 'bordered' || savedSkin === 'default'
      ? savedSkin
      : (info.branding.skin === 'bordered' ? 'bordered' : 'default')

    document.title = `${info.branding.appName} — ${info.clientName}`
  }

  const setPrimaryColor = (hex: string, persist = true) => {
    activePrimaryColor.value = hex
    vuetify.theme.themes.value.light.colors.primary = hex
    vuetify.theme.themes.value.dark.colors.primary = hex
    if (persist) localStorage.setItem('eb_primary_color', hex)
  }

  const setThemeMode = (mode: 'light' | 'dark') => {
    vuetify.theme.global.name.value = mode
    localStorage.setItem('eb_theme', mode)
  }

  const setSkin = (nextSkin: 'default' | 'bordered') => {
    skin.value = nextSkin
    localStorage.setItem('eb_skin', nextSkin)
  }

  const resetBrandingOverrides = () => {
    localStorage.removeItem('eb_primary_color')
    localStorage.removeItem('eb_theme')
    localStorage.removeItem('eb_skin')
    if (clientInfo.value) {
      applyThemeFromClient(clientInfo.value)
    }
  }

  const isModuleEnabled = (moduleName?: string | null) => {
    if (!moduleName) return true
    return clientInfo.value?.modules?.[moduleName] ?? true
  }

  const isFeatureEnabled = (flag: string, fallback = false) => {
    return clientInfo.value?.featureFlags?.[flag] ?? fallback
  }

  const fetchClientInfo = async () => {
    try {
      const { data } = await api.get<ApiResponse<PublicClientInfo>>('/system/client-info')
      clientInfo.value = data.data
      applyThemeFromClient(data.data)
    } catch {
      // Fallback to default Materio styling if backend is temporarily offline
    } finally {
      loaded.value = true
    }
  }

  return {
    clientInfo,
    loaded,
    skin,
    activePrimaryColor,
    branding,
    fetchClientInfo,
    setPrimaryColor,
    setThemeMode,
    setSkin,
    resetBrandingOverrides,
    isModuleEnabled,
    isFeatureEnabled,
  }
})
