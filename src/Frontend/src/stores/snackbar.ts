import { defineStore } from 'pinia'
import { ref } from 'vue'

export const useSnackbarStore = defineStore('snackbar', () => {
  const show = ref(false)
  const text = ref('')
  const color = ref<'success' | 'error' | 'warning' | 'info'>('success')

  const notify = (message: string, variant: 'success' | 'error' | 'warning' | 'info' = 'success') => {
    text.value = message
    color.value = variant
    show.value = true
  }

  return { show, text, color, notify }
})
