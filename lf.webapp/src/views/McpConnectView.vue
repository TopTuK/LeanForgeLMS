<script setup>
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import { MCP_RESOURCE_URL } from '@/config';

const { tm, rt } = useI18n();

const steps = computed(() => {
  const items = tm('mcpConnect.steps');
  return Array.isArray(items) ? items : [];
});

const vscodeConfig = computed(() => JSON.stringify({
  servers: {
    leanforge: {
      type: 'http',
      url: MCP_RESOURCE_URL,
    },
  },
}, null, 2));
</script>

<template>
  <section class="mcp-page">
    <div class="mcp-page__plate">
      <p class="mono-label mcp-page__eyebrow">
        {{ $t('mcpConnect.eyebrow') }}
      </p>
      <h1 class="mcp-page__title font-display">
        {{ $t('mcpConnect.title') }}
      </h1>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.intro') }}
      </p>

      <h2 class="mcp-page__heading">
        {{ $t('mcpConnect.endpointLabel') }}
      </h2>
      <p class="mcp-page__endpoint">
        <code>{{ MCP_RESOURCE_URL }}</code>
      </p>

      <h2 class="mcp-page__heading">
        {{ $t('mcpConnect.stepsTitle') }}
      </h2>
      <ol class="mcp-page__steps">
        <li
          v-for="(step, index) in steps"
          :key="index"
        >
          <strong>{{ rt(step.title) }}</strong>
          <span>{{ rt(step.body) }}</span>
        </li>
      </ol>

      <h2 class="mcp-page__heading">
        {{ $t('mcpConnect.clientsTitle') }}
      </h2>

      <h3 class="mcp-page__client">
        {{ $t('mcpConnect.cursor.title') }}
      </h3>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.cursor.body') }}
      </p>

      <h3 class="mcp-page__client">
        {{ $t('mcpConnect.claude.title') }}
      </h3>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.claude.body') }}
      </p>

      <h3 class="mcp-page__client">
        {{ $t('mcpConnect.vscode.title') }}
      </h3>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.vscode.body') }}
      </p>
      <pre class="mcp-page__code"><code>{{ vscodeConfig }}</code></pre>

      <h2 class="mcp-page__heading">
        {{ $t('mcpConnect.toolsTitle') }}
      </h2>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.readTools') }}
      </p>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.writeTools') }}
      </p>
      <p class="mcp-page__text">
        {{ $t('mcpConnect.limits') }}
      </p>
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
  max-width: 46rem;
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

.mcp-page__client {
  margin: 1.25rem 0 0;
  font-size: 0.95rem;
  font-weight: 600;
}

.mcp-page__text {
  margin: 0.6rem 0 0;
  color: var(--band-ink-muted);
  font-size: 0.95rem;
  line-height: 1.6;
}

.mcp-page__endpoint code,
.mcp-page__code {
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-size: 0.85rem;
}

.mcp-page__endpoint {
  margin: 0.75rem 0 0;
}

.mcp-page__endpoint code {
  display: inline-block;
  padding: 0.45rem 0.7rem;
  background: var(--band-bg);
  border: 1px solid var(--band-line);
  overflow-wrap: anywhere;
}

.mcp-page__steps {
  margin: 0.75rem 0 0;
  padding-left: 1.2rem;
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
  font-size: 0.95rem;
  line-height: 1.55;
}

.mcp-page__steps span {
  display: block;
  color: var(--band-ink-muted);
}

.mcp-page__code {
  margin: 0.75rem 0 0;
  padding: 0.85rem 1rem;
  overflow-x: auto;
  background: var(--band-bg);
  border: 1px solid var(--band-line);
  line-height: 1.5;
}
</style>
