<script setup lang="ts">
import { ref, computed } from 'vue'
import type { PositionHierarchyNode } from '@/types/hris'

defineOptions({ name: 'PositionHierarchyNode' })

const props = defineProps<{
  node: PositionHierarchyNode
  searchQuery?: string
}>()

const emit = defineEmits<{
  select: [node: PositionHierarchyNode]
}>()

const expanded = ref(true)

const isMatched = computed(() => {
  const q = (props.searchQuery || '').trim().toLowerCase()
  if (!q) return false
  return (
    props.node.name.toLowerCase().includes(q) ||
    props.node.code.toLowerCase().includes(q) ||
    (props.node.departmentName || '').toLowerCase().includes(q) ||
    props.node.occupants.some(
      (o) => o.fullName.toLowerCase().includes(q) || o.employeeNo.toLowerCase().includes(q),
    )
  )
})

const headcountColor = computed(() => {
  if (props.node.filledHeadcount >= props.node.budgetHeadcount) return 'success'
  if (props.node.filledHeadcount === 0) return 'error'
  return 'warning'
})

const initials = (name: string) =>
  name
    .split(' ')
    .slice(0, 2)
    .map((p) => p[0])
    .join('')
    .toUpperCase()
</script>

<template>
  <div class="org-tree-branch">
    <div class="org-node-wrapper">
      <v-card
        class="org-node-card cursor-pointer text-left"
        :class="{ 'org-node-matched': isMatched }"
        :elevation="isMatched ? 6 : 2"
        width="268"
        @click="emit('select', node)"
      >
        <div class="org-node-accent" />
        <v-card-text class="pa-3 pt-2">
          <div class="d-flex align-center justify-space-between ga-1 mb-1">
            <span class="text-caption font-weight-bold text-primary">{{ node.code }}</span>
            <v-chip size="x-small" color="primary" variant="tonal" class="font-weight-bold">
              {{ node.gradeCode }} • L{{ node.gradeLevel }}
            </v-chip>
          </div>

          <div class="text-subtitle-2 font-weight-bold text-truncate" :title="node.name">
            {{ node.name }}
          </div>
          <div class="text-caption text-medium-emphasis text-truncate mb-2">
            {{ node.departmentName || 'Corporate' }} • {{ node.companyName }}
          </div>

          <v-divider class="mb-2" />

          <!-- Occupants List -->
          <div v-if="node.occupants.length > 0" class="d-flex flex-column ga-1 mb-2">
            <div
              v-for="occ in node.occupants.slice(0, 3)"
              :key="occ.employeeId"
              class="d-flex align-center ga-2"
            >
              <v-avatar size="22" color="primary" variant="tonal">
                <span style="font-size: 10px" class="font-weight-bold">{{ initials(occ.fullName) }}</span>
              </v-avatar>
              <span class="text-caption font-weight-medium text-truncate">{{ occ.fullName }}</span>
            </div>
            <div v-if="node.occupants.length > 3" class="text-caption text-primary ps-7">
              +{{ node.occupants.length - 3 }} more employees
            </div>
          </div>
          <div v-else class="text-caption text-error font-weight-medium mb-2 d-flex align-center ga-1">
            <v-icon icon="mdi-account-alert-outline" size="14" />
            <span>Vacant Position (Unfilled)</span>
          </div>

          <div class="d-flex align-center justify-space-between">
            <v-chip :color="headcountColor" size="x-small" variant="tonal">
              {{ node.filledHeadcount }} / {{ node.budgetHeadcount }} Filled
            </v-chip>
            <span v-if="node.children.length > 0" class="text-caption text-medium-emphasis">
              {{ node.children.length }} Direct {{ node.children.length === 1 ? 'Unit' : 'Units' }}
            </span>
          </div>
        </v-card-text>
      </v-card>

      <!-- Expand/Collapse Subtree Button -->
      <v-btn
        v-if="node.children.length > 0"
        size="x-small"
        variant="elevated"
        color="primary"
        icon
        class="org-toggle-btn"
        :title="expanded ? 'Collapse subtree' : 'Expand subtree'"
        @click.stop="expanded = !expanded"
      >
        <v-icon size="14">{{ expanded ? 'mdi-minus' : 'mdi-plus' }}</v-icon>
      </v-btn>
    </div>

    <!-- Recursive Children -->
    <div v-if="expanded && node.children.length > 0" class="org-children-row">
      <div
        v-for="(child, idx) in node.children"
        :key="child.id"
        class="org-child-slot"
        :class="{
          'is-only': node.children.length === 1,
          'is-first': idx === 0 && node.children.length > 1,
          'is-last': idx === node.children.length - 1 && node.children.length > 1,
          'is-middle': idx > 0 && idx < node.children.length - 1,
        }"
      >
        <PositionHierarchyNode
          :node="child"
          :search-query="searchQuery"
          @select="emit('select', $event)"
        />
      </div>
    </div>
  </div>
</template>

<style scoped>
.org-tree-branch {
  display: flex;
  flex-direction: column;
  align-items: center;
}

.org-node-wrapper {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  padding-bottom: 18px;
}

.org-node-card {
  position: relative;
  overflow: hidden;
  border: 1px solid rgba(var(--v-border-color), 0.24);
  transition: transform 0.15s ease, box-shadow 0.15s ease, border-color 0.15s ease;
}

.org-node-card:hover {
  transform: translateY(-2px);
  border-color: rgb(var(--v-theme-primary));
}

.org-node-matched {
  border: 2px solid rgb(var(--v-theme-warning)) !important;
  box-shadow: 0 0 0 3px rgba(var(--v-theme-warning), 0.25) !important;
}

.org-node-accent {
  height: 4px;
  width: 100%;
  background: linear-gradient(90deg, rgb(var(--v-theme-primary)), rgba(var(--v-theme-info), 0.85));
}

.org-toggle-btn {
  position: absolute;
  bottom: 6px;
  z-index: 2;
  width: 22px !important;
  height: 22px !important;
}

.org-children-row {
  display: flex;
  justify-content: center;
  align-items: flex-start;
  position: relative;
  padding-top: 16px;
}

.org-children-row::before {
  content: '';
  position: absolute;
  top: 0;
  left: 50%;
  width: 2px;
  height: 16px;
  background: rgba(var(--v-theme-primary), 0.4);
  transform: translateX(-50%);
}

.org-child-slot {
  position: relative;
  padding: 16px 12px 0 12px;
  display: flex;
  justify-content: center;
}

.org-child-slot::before {
  content: '';
  position: absolute;
  top: 0;
  left: 50%;
  width: 2px;
  height: 16px;
  background: rgba(var(--v-theme-primary), 0.4);
  transform: translateX(-50%);
}

.org-child-slot::after {
  content: '';
  position: absolute;
  top: 0;
  height: 2px;
  background: rgba(var(--v-theme-primary), 0.4);
}

.org-child-slot.is-only::after {
  display: none;
}

.org-child-slot.is-first::after {
  left: 50%;
  right: 0;
}

.org-child-slot.is-last::after {
  left: 0;
  right: 50%;
}

.org-child-slot.is-middle::after {
  left: 0;
  right: 0;
}
</style>
