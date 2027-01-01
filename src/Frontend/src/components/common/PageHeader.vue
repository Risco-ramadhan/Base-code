<script setup lang="ts">
defineProps<{
  title: string
  subtitle?: string
}>()
</script>

<template>
  <div class="eb-page-header">
    <div>
      <h1 class="eb-page-title">{{ title }}</h1>
      <p v-if="subtitle" class="eb-page-subtitle">{{ subtitle }}</p>
      <slot name="subtitle" />
    </div>
    <div v-if="$slots.actions" class="d-flex flex-wrap ga-2">
      <slot name="actions" />
    </div>
  </div>
</template>
