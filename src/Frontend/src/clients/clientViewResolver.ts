import type { Component } from 'vue'
import { useClientConfigStore } from '@/stores/clientConfig'

/**
 * Dynamic client view override resolver.
 * Place custom client views inside: src/clients/<client-code-lowercase>/<ViewName>.vue
 * Example: src/clients/materio-hq/DashboardView.vue
 * If no client override exists, automatically falls back to the core view in src/views/.
 */
const clientViewModules = import.meta.glob<{ default: Component }>('./*/*.vue')

export function resolveClientView(viewFileName: string, coreLoader: () => Promise<{ default: Component }>) {
  return async () => {
    const clientStore = useClientConfigStore()
    const clientCode = (clientStore.clientInfo?.clientCode ?? '').toLowerCase()
    if (clientCode) {
      const overridePath = `./${clientCode}/${viewFileName}`
      const loader = clientViewModules[overridePath]
      if (loader) {
        return loader()
      }
    }
    return coreLoader()
  }
}
