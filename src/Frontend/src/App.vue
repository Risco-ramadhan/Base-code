<script setup lang="ts">
import { computed } from 'vue'
import { useClientConfigStore } from '@/stores/clientConfig'
import { useSnackbarStore } from '@/stores/snackbar'

const clientStore = useClientConfigStore()
const snackbar = useSnackbarStore()

const appClasses = computed(() => ({
  'materio-skin-bordered': clientStore.skin === 'bordered',
  'materio-skin-default': clientStore.skin === 'default',
  'eb-density-compact': clientStore.density === 'compact',
}))
</script>

<template>
  <v-app :class="appClasses">
    <router-view />

    <v-snackbar
      v-model="snackbar.show"
      :color="snackbar.color"
      location="top right"
      rounded="lg"
      :timeout="3200"
    >
      <div class="d-flex align-center gap-2">
        <v-icon size="18">
          {{ snackbar.color === 'error' ? 'mdi-alert-circle' : snackbar.color === 'warning' ? 'mdi-alert' : 'mdi-check-circle' }}
        </v-icon>
        <span class="ms-2 font-weight-medium">{{ snackbar.text }}</span>
      </div>
    </v-snackbar>
  </v-app>
</template>
