<script setup lang="ts">
withDefaults(
  defineProps<{
    icon?: string
    title: string
    description?: string
    actionLabel?: string
  }>(),
  {
    icon: 'mdi-inbox-outline',
  },
)

const emit = defineEmits<{
  (e: 'action'): void
}>()
</script>

<template>
  <div class="text-center py-10 px-4">
    <v-icon size="28" color="medium-emphasis" class="mb-2">{{ icon }}</v-icon>
    <div class="text-body-2 font-weight-medium">{{ title }}</div>
    <div v-if="description" class="text-caption text-medium-emphasis mt-1 mb-4">
      {{ description }}
    </div>
    <v-btn
      v-if="actionLabel"
      variant="outlined"
      color="secondary"
      size="small"
      @click="emit('action')"
    >
      {{ actionLabel }}
    </v-btn>
  </div>
</template>
