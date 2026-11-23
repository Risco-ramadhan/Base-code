<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router'

const route = useRoute()
const router = useRouter()
</script>

<template>
  <v-card class="materio-card pa-10 text-center mx-auto mt-8" max-width="540">
    <v-avatar color="error" variant="tonal" size="72" class="mb-4">
      <v-icon color="error" size="38">mdi-shield-lock-outline</v-icon>
    </v-avatar>
    <div class="text-h5 font-weight-bold mb-2">Access Restricted (403)</div>
    <p class="text-body-2 text-medium-emphasis mb-6">
      {{ route.query.reason || 'You do not have sufficient RBAC permissions or the required client module is disabled.' }}
    </p>
    <v-btn color="primary" prepend-icon="mdi-arrow-left" @click="router.push('/dashboard')">
      Back to Dashboard
    </v-btn>
  </v-card>
</template>
