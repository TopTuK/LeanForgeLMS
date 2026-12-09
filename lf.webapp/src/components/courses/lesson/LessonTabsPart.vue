<script setup>
import { computed, nextTick, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { ChevronLeft, ChevronRight, Plus, Trash2 } from 'lucide-vue-next';
import { MAX_TABS_PER_PART, MIN_TABS_PER_PART } from '@/stores/lessonPartStore';

const props = defineProps({
  tabs: { type: Array, required: true },
  disabled: { type: Boolean, default: false },
  showErrors: { type: Boolean, default: false },
  saveAttempt: { type: Number, default: 0 },
});

const emit = defineEmits(['update:tabs']);

const { t } = useI18n();

const selectedId = ref(props.tabs[0]?.id ?? null);
const tabButtons = ref([]);

const selectedIndex = computed(() => props.tabs.findIndex((tab) => tab.id === selectedId.value));
const selected = computed(() => props.tabs[selectedIndex.value] ?? null);
const canAdd = computed(() => !props.disabled && props.tabs.length < MAX_TABS_PER_PART);
const canRemove = computed(() => !props.disabled && props.tabs.length > MIN_TABS_PER_PART);

watch(
  () => props.tabs.map((tab) => tab.id).join('\0'),
  () => {
    if (!props.tabs.some((tab) => tab.id === selectedId.value)) {
      selectedId.value = props.tabs[0]?.id ?? null;
    }
  },
);

function firstInvalidTab() {
  return props.tabs.find((tab) => !String(tab.title ?? '').trim() || !String(tab.text ?? '').trim());
}

watch(
  () => props.saveAttempt,
  () => {
    if (!props.showErrors) return;
    const invalid = firstInvalidTab();
    if (invalid) selectedId.value = invalid.id;
  },
  { immediate: true },
);

function replace(next) {
  emit('update:tabs', next);
}

function select(index, moveFocus = false) {
  const tab = props.tabs[index];
  if (!tab) return;
  selectedId.value = tab.id;
  if (moveFocus) nextTick(() => tabButtons.value[index]?.focus());
}

function update(id, field, value) {
  replace(props.tabs.map((tab) => (tab.id === id ? { ...tab, [field]: value } : tab)));
}

function add() {
  if (!canAdd.value) return;
  const tab = { id: crypto.randomUUID(), title: '', text: '' };
  selectedId.value = tab.id;
  replace([...props.tabs, tab]);
}

function remove(id) {
  if (!canRemove.value) return;
  const index = props.tabs.findIndex((tab) => tab.id === id);
  const next = props.tabs.filter((tab) => tab.id !== id);
  if (selectedId.value === id) {
    selectedId.value = next[Math.min(index, next.length - 1)]?.id ?? null;
  }
  replace(next);
}

function move(index, direction) {
  const to = direction === 'earlier' ? index - 1 : index + 1;
  if (to < 0 || to >= props.tabs.length) return;
  const next = [...props.tabs];
  const [tab] = next.splice(index, 1);
  next.splice(to, 0, tab);
  replace(next);
}

function fieldError(tab, field) {
  if (!props.showErrors || !tab) return '';
  if (String(tab[field] ?? '').trim()) return '';
  return t(`courses.lessonEditor.parts.tabs.${field}_required`);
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
  <div class="tabs-editor">
    <div class="tabs-editor__bar">
      <div
        class="tabs-editor__list"
        role="tablist"
        :aria-label="t('courses.lessonEditor.parts.tabs.list_label')"
        @keydown="onKeydown"
      >
        <button
          v-for="(tab, index) in tabs"
          :id="`${tab.id}-tab`"
          :key="tab.id"
          type="button"
          class="tabs-editor__tab"
          role="tab"
          :aria-selected="tab.id === selectedId"
          :aria-controls="`${tab.id}-panel`"
          :tabindex="tab.id === selectedId ? 0 : -1"
          :disabled="disabled"
          :ref="(el) => { tabButtons[index] = el }"
          @click="select(index)"
        >
          {{ label(tab, index) }}
        </button>
      </div>
      <button
        type="button"
        class="tabs-editor__add"
        :disabled="!canAdd"
        @click="add"
      >
        <Plus
          :size="16"
          aria-hidden="true"
        />
        {{ t('courses.lessonEditor.parts.tabs.add') }}
      </button>
    </div>

    <div
      v-if="selected"
      :id="`${selected.id}-panel`"
      class="tabs-editor__panel"
      role="tabpanel"
      :aria-labelledby="`${selected.id}-tab`"
    >
      <div class="tabs-editor__toolbar">
        <button
          type="button"
          :disabled="disabled || selectedIndex === 0"
          :aria-label="t('courses.lessonEditor.parts.tabs.move_earlier')"
          @click="move(selectedIndex, 'earlier')"
        >
          <ChevronLeft
            :size="16"
            aria-hidden="true"
          />
        </button>
        <button
          type="button"
          :disabled="disabled || selectedIndex === tabs.length - 1"
          :aria-label="t('courses.lessonEditor.parts.tabs.move_later')"
          @click="move(selectedIndex, 'later')"
        >
          <ChevronRight
            :size="16"
            aria-hidden="true"
          />
        </button>
        <button
          type="button"
          :disabled="!canRemove"
          :aria-label="t('courses.lessonEditor.parts.tabs.remove')"
          @click="remove(selected.id)"
        >
          <Trash2
            :size="16"
            aria-hidden="true"
          />
        </button>
      </div>

      <div class="tabs-editor__field">
        <label :for="`${selected.id}-title`">{{ t('courses.lessonEditor.parts.tabs.title') }}</label>
        <input
          :id="`${selected.id}-title`"
          type="text"
          maxlength="200"
          :value="selected.title"
          :disabled="disabled"
          :placeholder="t('courses.lessonEditor.parts.tabs.title_placeholder')"
          :aria-invalid="Boolean(fieldError(selected, 'title'))"
          :aria-describedby="fieldError(selected, 'title') ? `${selected.id}-title-error` : undefined"
          @input="update(selected.id, 'title', $event.target.value)"
        >
        <span
          v-if="fieldError(selected, 'title')"
          :id="`${selected.id}-title-error`"
          class="tabs-editor__error"
          role="alert"
        >{{ fieldError(selected, 'title') }}</span>
      </div>

      <div class="tabs-editor__field">
        <label :for="`${selected.id}-text`">{{ t('courses.lessonEditor.parts.tabs.text') }}</label>
        <textarea
          :id="`${selected.id}-text`"
          rows="4"
          maxlength="1000"
          :value="selected.text"
          :disabled="disabled"
          :placeholder="t('courses.lessonEditor.parts.tabs.text_placeholder')"
          :aria-invalid="Boolean(fieldError(selected, 'text'))"
          :aria-describedby="fieldError(selected, 'text') ? `${selected.id}-text-error` : undefined"
          @input="update(selected.id, 'text', $event.target.value)"
        />
        <span
          v-if="fieldError(selected, 'text')"
          :id="`${selected.id}-text-error`"
          class="tabs-editor__error"
          role="alert"
        >{{ fieldError(selected, 'text') }}</span>
      </div>
    </div>
  </div>
</template>

<style scoped>
.tabs-editor__bar {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  justify-content: space-between;
  gap: 0.5rem;
  border-bottom: 1px solid var(--color-border-subtle);
}

.tabs-editor__list {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
}

.tabs-editor__tab,
.tabs-editor__add,
.tabs-editor__toolbar button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0.35rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.5rem 0.5rem 0 0;
  background: transparent;
  color: var(--color-ink-muted);
  cursor: pointer;
}

.tabs-editor__tab {
  max-width: 14rem;
  padding: 0.45rem 0.7rem;
  border-bottom: 0;
  font: inherit;
  font-size: 0.85rem;
  font-weight: 600;
  overflow-wrap: anywhere;
}

.tabs-editor__tab[aria-selected='true'] {
  background: var(--color-surface-950);
  color: var(--color-ink);
}

.tabs-editor__add {
  margin-bottom: 0.35rem;
  padding: 0.35rem 0.65rem;
  border-radius: 0.5rem;
  color: var(--color-ink);
  font-size: 0.85rem;
  font-weight: 600;
}

.tabs-editor__panel {
  display: flex;
  flex-direction: column;
  gap: 0.55rem;
  padding: 0.75rem;
  border: 1px solid var(--color-border-subtle);
  border-top: 0;
  border-radius: 0 0 0.75rem 0.75rem;
  background: var(--color-surface-950);
}

.tabs-editor__toolbar {
  display: flex;
  justify-content: flex-end;
  gap: 0.25rem;
}

.tabs-editor__toolbar button {
  width: 1.75rem;
  height: 1.75rem;
  padding: 0;
  border-radius: 0.5rem;
  color: var(--color-ink);
}

.tabs-editor__tab:disabled,
.tabs-editor__add:disabled,
.tabs-editor__toolbar button:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.tabs-editor__field {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
  color: var(--color-ink-muted);
  font-size: 0.75rem;
  font-weight: 600;
}

.tabs-editor__field input,
.tabs-editor__field textarea {
  width: 100%;
  box-sizing: border-box;
  padding: 0.45rem 0.55rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.5rem;
  background: var(--color-surface);
  color: var(--color-ink);
  font: inherit;
  font-size: 0.9rem;
  font-weight: 400;
}

.tabs-editor__field textarea {
  resize: vertical;
}

.tabs-editor__field input[aria-invalid='true'],
.tabs-editor__field textarea[aria-invalid='true'] {
  border-color: var(--color-accent-coral);
}

.tabs-editor__error {
  color: var(--color-accent-coral-dark);
  font-size: 0.75rem;
  font-weight: 600;
}
</style>
