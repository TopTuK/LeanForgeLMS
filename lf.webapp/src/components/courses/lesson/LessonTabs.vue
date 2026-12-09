<script setup>
import { computed, nextTick, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';

const props = defineProps({
  tabs: { type: Array, default: () => [] },
});

const { t } = useI18n();

const selectedId = ref(null);
const tabButtons = ref([]);

const selectedIndex = computed(() => props.tabs.findIndex((tab) => tab.id === selectedId.value));
const selected = computed(() => props.tabs[selectedIndex.value] ?? null);

watch(
  () => props.tabs.map((tab) => tab.id).join('\0'),
  () => {
    if (!props.tabs.some((tab) => tab.id === selectedId.value)) {
      selectedId.value = props.tabs[0]?.id ?? null;
    }
  },
  { immediate: true },
);

function select(index, moveFocus = false) {
  const tab = props.tabs[index];
  if (!tab) return;
  selectedId.value = tab.id;
  if (moveFocus) nextTick(() => tabButtons.value[index]?.focus());
}

function label(tab, index) {
  const title = String(tab.title ?? '').trim();
  return title || t('courses.lessonEditor.parts.tabs.untitled', { number: index + 1 });
}

function onKeydown(event) {
  const count = props.tabs.length;
  if (count === 0) return;
  const current = selectedIndex.value < 0 ? 0 : selectedIndex.value;
  if (event.key === 'ArrowRight') {
    event.preventDefault();
    select((current + 1) % count, true);
  } else if (event.key === 'ArrowLeft') {
    event.preventDefault();
    select((current - 1 + count) % count, true);
  } else if (event.key === 'Home') {
    event.preventDefault();
    select(0, true);
  } else if (event.key === 'End') {
    event.preventDefault();
    select(count - 1, true);
  }
}
</script>

<template>
  <div
    v-if="tabs.length > 0"
    class="lesson-tabs"
  >
    <div
      class="lesson-tabs__list"
      role="tablist"
      :aria-label="t('courses.lessonEditor.parts.tabs.list_label')"
      @keydown="onKeydown"
    >
      <button
        v-for="(tab, index) in tabs"
        :id="`lesson-tab-${tab.id}`"
        :key="tab.id"
        type="button"
        class="lesson-tabs__tab"
        role="tab"
        :aria-selected="tab.id === selectedId"
        :aria-controls="`lesson-tabpanel-${tab.id}`"
        :tabindex="tab.id === selectedId ? 0 : -1"
        :ref="(el) => { tabButtons[index] = el }"
        @click="select(index)"
      >
        {{ label(tab, index) }}
      </button>
    </div>
    <div
      v-if="selected"
      :id="`lesson-tabpanel-${selected.id}`"
      class="lesson-tabs__panel"
      role="tabpanel"
      tabindex="0"
      :aria-labelledby="`lesson-tab-${selected.id}`"
    >
      <p class="lesson-tabs__text">
        {{ selected.text }}
      </p>
    </div>
  </div>
</template>

<style scoped>
.lesson-tabs__list {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem;
  border-bottom: 1px solid var(--color-border-subtle);
}

.lesson-tabs__tab {
  max-width: 16rem;
  padding: 0.55rem 0.85rem;
  border: 0;
  border-bottom: 2px solid transparent;
  background: transparent;
  color: var(--color-ink-muted);
  font: inherit;
  font-size: 0.92rem;
  font-weight: 600;
  cursor: pointer;
  overflow-wrap: anywhere;
}

.lesson-tabs__tab[aria-selected='true'] {
  border-bottom-color: var(--color-ink);
  color: var(--color-ink);
}

.lesson-tabs__panel {
  padding: 0.9rem 0.15rem 0.2rem;
}

.lesson-tabs__text {
  margin: 0;
  color: var(--color-ink);
  font-size: 0.95rem;
  line-height: 1.55;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}
</style>
