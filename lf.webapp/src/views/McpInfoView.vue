<script setup>
import { computed } from 'vue';
import { storeToRefs } from 'pinia';
import { useI18n } from 'vue-i18n';
import { useAuthStore } from '@/stores/authStore';

const { tm, rt } = useI18n();
const authStore = useAuthStore();
const { isAuthenticated, canViewTeachingCourses } = storeToRefs(authStore);

const capabilities = computed(() => {
  const items = tm('mcpInfo.can');
  return Array.isArray(items) ? items : [];
});
</script>

<template>
  <section class="mcp-page">
    <div class="mcp-page__plate">
      <p class="mono-label mcp-page__eyebrow">
        {{ $t('mcpInfo.eyebrow') }}
      </p>
      <h1 class="mcp-page__title font-display">
        {{ $t('mcpInfo.title') }}
      </h1>
      <p class="mcp-page__text">
        {{ $t('mcpInfo.intro') }}
      </p>

      <h2 class="mcp-page__heading">
        {{ $t('mcpInfo.whoTitle') }}
      </h2>
      <p class="mcp-page__text">
        {{ $t('mcpInfo.whoBody') }}
      </p>

      <h2 class="mcp-page__heading">
        {{ $t('mcpInfo.canTitle') }}
      </h2>
      <ul class="mcp-page__list">
        <li
          v-for="(item, index) in capabilities"
          :key="index"
        >
          {{ rt(item) }}
        </li>
      </ul>
      <p class="mcp-page__text">
        {{ $t('mcpInfo.cannot') }}
      </p>

      <div class="mcp-page__actions">
        <router-link
          v-if="!isAuthenticated"
          class="mcp-page__button mcp-page__button--primary"
          :to="{ name: 'Login' }"
        >
          {{ $t('mcpInfo.signIn') }}
        </router-link>
        <router-link
          v-else-if="canViewTeachingCourses"
          class="mcp-page__button mcp-page__button--primary"
          :to="{ name: 'McpConnect' }"
        >
          {{ $t('mcpInfo.connect') }}
        </router-link>
        <p
          v-else
          class="mcp-page__note"
        >
          {{ $t('mcpInfo.studentsOnly') }}
        </p>
      </div>
    </div>
  </section>
</template>

<style scoped>
.mcp-page {
  display: flex;
  flex: 1 0 auto;
  justify-content: center;
  min-height: calc(100vh - var(--header-height));
  padding: clamp(1.25rem, 4vw, 3rem);
  background: var(--band-bg);
  color: var(--band-ink);
}

.mcp-page__plate {
  width: 100%;
  max-width: 42rem;
  padding: clamp(1.25rem, 3vw, 2rem);
  background: var(--color-surface-950);
  border: 1px solid var(--band-line);
  border-radius: 2px;
}

.mcp-page__eyebrow {
  margin: 0 0 1rem;
  color: var(--band-accent);
}

.mcp-page__title {
  margin: 0;
  font-size: clamp(1.75rem, 4vw, 2.4rem);
  font-weight: 500;
  letter-spacing: -0.03em;
  line-height: 1.1;
}

.mcp-page__heading {
  margin: 1.75rem 0 0;
  font-size: 1.05rem;
  font-weight: 600;
}

.mcp-page__text,
.mcp-page__note {
  margin: 0.75rem 0 0;
  color: var(--band-ink-muted);
  font-size: 0.95rem;
  line-height: 1.6;
}

.mcp-page__list {
  margin: 0.75rem 0 0;
  padding-left: 1.2rem;
  font-size: 0.95rem;
  line-height: 1.6;
}

.mcp-page__actions {
  margin-top: 1.75rem;
}

.mcp-page__button {
  display: inline-block;
  padding: 0.6rem 1.25rem;
  border: 1px solid var(--band-line);
  border-radius: 2px;
  font-weight: 600;
  text-decoration: none;
}

.mcp-page__button--primary {
  border-color: var(--band-accent);
  background: var(--band-accent);
  color: var(--band-bg);
}

.mcp-page__button:focus-visible {
  outline: 2px solid var(--band-accent);
  outline-offset: 2px;
}
</style>
