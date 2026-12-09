<script setup>
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { ChevronLeft, ChevronRight, Plus, Trash2 } from 'lucide-vue-next';
import { MAX_CARDS_PER_PART } from '@/stores/lessonPartStore';

const props = defineProps({
  cards: { type: Array, required: true },
  disabled: { type: Boolean, default: false },
  showErrors: { type: Boolean, default: false },
});

const emit = defineEmits(['update:cards']);

const { t } = useI18n();

const canAdd = computed(() => !props.disabled && props.cards.length < MAX_CARDS_PER_PART);
const canRemove = computed(() => !props.disabled && props.cards.length > 1);

function replace(next) {
  emit('update:cards', next);
}

function update(id, field, value) {
  replace(props.cards.map((card) => (card.id === id ? { ...card, [field]: value } : card)));
}

function add() {
  if (!canAdd.value) return;
  replace([...props.cards, { id: crypto.randomUUID(), title: '', description: '' }]);
}

function remove(id) {
  if (!canRemove.value) return;
  replace(props.cards.filter((card) => card.id !== id));
}

function fieldError(card, field) {
  if (!props.showErrors) return '';
  if (String(card[field] ?? '').trim()) return '';
  return t(`courses.lessonEditor.parts.cards.${field}_required`);
}

function move(index, direction) {
  const to = direction === 'earlier' ? index - 1 : index + 1;
  if (to < 0 || to >= props.cards.length) return;
  const next = [...props.cards];
  const [card] = next.splice(index, 1);
  next.splice(to, 0, card);
  replace(next);
}
</script>

<template>
  <div class="card-editor">
    <ul class="card-editor__grid">
      <li
        v-for="(card, index) in cards"
        :key="card.id"
        class="card-editor__card"
      >
        <div class="card-editor__toolbar">
          <button
            type="button"
            :disabled="disabled || index === 0"
            :aria-label="t('courses.lessonEditor.parts.cards.move_earlier')"
            @click="move(index, 'earlier')"
          >
            <ChevronLeft
              :size="16"
              aria-hidden="true"
            />
          </button>
          <button
            type="button"
            :disabled="disabled || index === cards.length - 1"
            :aria-label="t('courses.lessonEditor.parts.cards.move_later')"
            @click="move(index, 'later')"
          >
            <ChevronRight
              :size="16"
              aria-hidden="true"
            />
          </button>
          <button
            type="button"
            :disabled="!canRemove"
            :aria-label="t('courses.lessonEditor.parts.cards.remove')"
            @click="remove(card.id)"
          >
            <Trash2
              :size="16"
              aria-hidden="true"
            />
          </button>
        </div>
        <div class="card-editor__field">
          <label :for="`${card.id}-title`">{{ t('courses.lessonEditor.parts.cards.title') }}</label>
          <input
            :id="`${card.id}-title`"
            type="text"
            maxlength="200"
            :value="card.title"
            :disabled="disabled"
            :placeholder="t('courses.lessonEditor.parts.cards.title_placeholder')"
            :aria-invalid="Boolean(fieldError(card, 'title'))"
            :aria-describedby="fieldError(card, 'title') ? `${card.id}-title-error` : undefined"
            @input="update(card.id, 'title', $event.target.value)"
          >
          <span
            v-if="fieldError(card, 'title')"
            :id="`${card.id}-title-error`"
            class="card-editor__error"
            role="alert"
          >{{ fieldError(card, 'title') }}</span>
        </div>
        <div class="card-editor__field">
          <label :for="`${card.id}-description`">{{ t('courses.lessonEditor.parts.cards.description') }}</label>
          <textarea
            :id="`${card.id}-description`"
            rows="3"
            maxlength="1000"
            :value="card.description"
            :disabled="disabled"
            :placeholder="t('courses.lessonEditor.parts.cards.description_placeholder')"
            :aria-invalid="Boolean(fieldError(card, 'description'))"
            :aria-describedby="fieldError(card, 'description') ? `${card.id}-description-error` : undefined"
            @input="update(card.id, 'description', $event.target.value)"
          />
          <span
            v-if="fieldError(card, 'description')"
            :id="`${card.id}-description-error`"
            class="card-editor__error"
            role="alert"
          >{{ fieldError(card, 'description') }}</span>
        </div>
      </li>
    </ul>
    <button
      type="button"
      class="card-editor__add"
      :disabled="!canAdd"
      @click="add"
    >
      <Plus
        :size="16"
        aria-hidden="true"
      />
      {{ t('courses.lessonEditor.parts.cards.add') }}
    </button>
  </div>
</template>

<style scoped>
.card-editor__grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 0.75rem;
  margin: 0;
  padding: 0;
  list-style: none;
}

.card-editor__card {
  display: flex;
  flex-direction: column;
  gap: 0.55rem;
  min-width: 0;
  padding: 0.75rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.75rem;
  background: var(--color-surface-950);
}

.card-editor__toolbar {
  display: flex;
  justify-content: flex-end;
  gap: 0.25rem;
}

.card-editor__toolbar button,
.card-editor__add {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0.35rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.5rem;
  background: transparent;
  color: var(--color-ink);
  cursor: pointer;
}

.card-editor__toolbar button {
  width: 1.75rem;
  height: 1.75rem;
  padding: 0;
}

.card-editor__toolbar button:disabled,
.card-editor__add:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.card-editor__field {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
  color: var(--color-ink-muted);
  font-size: 0.75rem;
  font-weight: 600;
}

.card-editor__field input,
.card-editor__field textarea {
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

.card-editor__field textarea {
  resize: vertical;
}

.card-editor__field input[aria-invalid='true'],
.card-editor__field textarea[aria-invalid='true'] {
  border-color: var(--color-accent-coral);
}

.card-editor__error {
  color: var(--color-accent-coral-dark);
  font-size: 0.75rem;
  font-weight: 600;
}

.card-editor__add {
  margin-top: 0.75rem;
  padding: 0.4rem 0.7rem;
  font-size: 0.85rem;
  font-weight: 600;
}

@media (max-width: 720px) {
  .card-editor__grid {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
