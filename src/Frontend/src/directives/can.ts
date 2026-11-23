import type { Directive } from 'vue'
import { useAuthStore } from '@/stores/auth'

/**
 * Declarative RBAC directive:
 * Usage: <v-btn v-can="'Identity.Users.Create'">Add User</v-btn>
 */
export const vCan: Directive<HTMLElement, string | undefined> = {
  mounted(el, binding) {
    applyPermission(el, binding.value)
  },
  updated(el, binding) {
    applyPermission(el, binding.value)
  },
}

function applyPermission(el: HTMLElement, permissionCode?: string) {
  const auth = useAuthStore()
  if (permissionCode && !auth.hasPermission(permissionCode)) {
    el.style.display = 'none'
  } else {
    el.style.display = ''
  }
}
