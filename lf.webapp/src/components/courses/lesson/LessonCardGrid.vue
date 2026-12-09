<script setup>
defineProps({
  cards: { type: Array, default: () => [] },
});
</script>

<template>
  <ul class="card-grid">
    <li
      v-for="card in cards"
      :key="card.id"
      class="card-grid__card"
    >
      <h3 class="card-grid__title">
        {{ card.title }}
      </h3>
      <p class="card-grid__description">
        {{ card.description }}
      </p>
    </li>
  </ul>
</template>

<style scoped>
.card-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 0.75rem;
  margin: 0;
  padding: 0;
  list-style: none;
}

.card-grid__card {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
  min-width: 0;
  padding: 0.9rem 1rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.75rem;
  background: var(--color-surface-950);
}

.card-grid__title {
  margin: 0;
  color: var(--color-ink);
  font-size: 1rem;
  font-weight: 700;
  line-height: 1.35;
  overflow-wrap: anywhere;
}

.card-grid__description {
  margin: 0;
  color: var(--color-ink-muted);
  font-size: 0.92rem;
  line-height: 1.5;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

@media (max-width: 720px) {
  .card-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
