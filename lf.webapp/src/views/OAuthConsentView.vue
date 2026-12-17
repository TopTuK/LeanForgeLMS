<script setup>
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { fetchConsent, grantConsent } from '@/services/oauthService';

const SCOPE_LABEL_KEYS = {
  'courses:read': 'oauthConsent.scopes.coursesRead',
  'courses:write': 'oauthConsent.scopes.coursesWrite',
};
const DECISION_PARAM = 'lf_consent';

const route = useRoute();

const consent = ref(null);
const isLoading = ref(true);
const isSubmitting = ref(false);
const hasError = ref(false);

const scope = computed(() => (typeof route.query.scope === 'string' ? route.query.scope : undefined));

// After the decision the browser goes back to the authorize endpoint with the original request,
// which then redirects to the app. A plain navigation is used because the CSP's form-action
// would block a form post that ends in a redirect to the app.
function authorizeUrl(extraParams = {}) {
  const params = new URLSearchParams();
  for (const [name, value] of Object.entries(route.query)) {
    if (name !== DECISION_PARAM && typeof value === 'string') params.append(name, value);
  }
  for (const [name, value] of Object.entries(extraParams)) params.append(name, value);
  return `/connect/authorize?${params}`;
}

// An expired session sends the user through login and back into the same authorize request.
function redirectToLoginIfSignedOut(error) {
  if (error?.response?.status !== 401) return false;
  window.location.assign(`/login?returnUrl=${encodeURIComponent(authorizeUrl())}`);
  return true;
}

async function handleAllow() {
  isSubmitting.value = true;
  try {
    await grantConsent(route.query.client_id, scope.value);
    window.location.assign(authorizeUrl());
  } catch (error) {
    if (redirectToLoginIfSignedOut(error)) return;
    hasError.value = true;
    isSubmitting.value = false;
  }
}

function handleDeny() {
  isSubmitting.value = true;
  window.location.assign(authorizeUrl({ [DECISION_PARAM]: 'denied' }));
}

onMounted(async () => {
  const clientId = route.query.client_id;
  if (typeof clientId !== 'string' || !clientId) {
    hasError.value = true;
    isLoading.value = false;
    return;
  }

  try {
    consent.value = await fetchConsent(clientId, scope.value);
  } catch (error) {
    if (redirectToLoginIfSignedOut(error)) return;
    hasError.value = true;
  }
  isLoading.value = false;
});
</script>

<template>
  <section class="consent">
    <div class="consent__plate">
      <p class="mono-label consent__eyebrow">
        {{ $t('oauthConsent.eyebrow') }}
      </p>

      <p
        v-if="isLoading"
        class="consent__text"
      >
        {{ $t('oauthConsent.loading') }}
      </p>

      <p
        v-else-if="hasError"
        role="alert"
        class="consent__error"
      >
        {{ $t('oauthConsent.invalid') }}
      </p>

      <template v-else>
        <h1 class="consent__title font-display">
          {{ $t('oauthConsent.title', { client: consent.clientName }) }}
        </h1>
        <p class="consent__text">
          {{ $t('oauthConsent.subtitle') }}
        </p>

        <p class="consent__scopes-title">
          {{ $t('oauthConsent.scopesTitle') }}
        </p>
        <ul class="consent__scopes">
          <li
            v-for="grantedScope in consent.scopes"
            :key="grantedScope"
          >
            {{ SCOPE_LABEL_KEYS[grantedScope] ? $t(SCOPE_LABEL_KEYS[grantedScope]) : grantedScope }}
          </li>
        </ul>

        <div class="consent__actions">
          <button
            type="button"
            class="consent__button"
            :disabled="isSubmitting"
            @click="handleDeny"
          >
            {{ $t('oauthConsent.deny') }}
          </button>
          <button
            type="button"
            class="consent__button consent__button--primary"
            :disabled="isSubmitting"
            @click="handleAllow"
          >
            {{ $t('oauthConsent.allow') }}
          </button>
        </div>

        <p class="consent__note">
          {{ $t('oauthConsent.note') }}
        </p>
      </template>
    </div>
  </section>
</template>

<style scoped>
.consent {
  display: flex;
  flex: 1 0 auto;
  align-items: center;
  justify-content: center;
  min-height: calc(100vh - var(--header-height));
  padding: clamp(1.25rem, 4vw, 3rem);
  background: var(--band-bg);
  color: var(--band-ink);
}

.consent__plate {
  width: 100%;
  max-width: 34rem;
  padding: clamp(1.25rem, 3vw, 2rem);
  background: var(--color-surface-950);
  border: 1px solid var(--band-line);
  border-radius: 2px;
}

.consent__eyebrow {
  margin: 0 0 1rem;
  color: var(--band-accent);
}

.consent__title {
  margin: 0;
  font-size: clamp(1.75rem, 4vw, 2.4rem);
  font-weight: 500;
  letter-spacing: -0.03em;
  line-height: 1.1;
  overflow-wrap: anywhere;
}

.consent__text,
.consent__note {
  margin: 1rem 0 0;
  color: var(--band-ink-muted);
  font-size: 0.92rem;
  line-height: 1.6;
}

.consent__scopes-title {
  margin: 1.5rem 0 0.5rem;
  font-weight: 600;
  font-size: 0.92rem;
}

.consent__scopes {
  margin: 0;
  padding-left: 1.2rem;
  font-size: 0.9rem;
  line-height: 1.6;
}

.consent__error {
  margin: 0;
  padding: 0.85rem 1rem;
  border-left: 2px solid var(--color-accent-coral);
  background: color-mix(in srgb, var(--color-accent-coral) 10%, transparent);
  font-size: 0.9rem;
  line-height: 1.5;
}

.consent__actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
  margin-top: 1.75rem;
}

.consent__button {
  padding: 0.6rem 1.25rem;
  border: 1px solid var(--band-line);
  border-radius: 2px;
  background: transparent;
  color: var(--band-ink);
  font-weight: 600;
  cursor: pointer;
}

.consent__button--primary {
  border-color: var(--band-accent);
  background: var(--band-accent);
  color: var(--band-bg);
}

.consent__button:focus-visible {
  outline: 2px solid var(--band-accent);
  outline-offset: 2px;
}
</style>
