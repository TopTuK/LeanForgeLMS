<script setup>
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { fetchCategories, fetchCourses, createCourse, importCourse } from '@/services/courseService';
import CourseDetailsForm from '@/components/courses/form/CourseDetailsForm.vue';
import StudioShell from '@/components/courses/studio/StudioShell.vue';
import StudioButton from '@/components/courses/studio/StudioButton.vue';

const { t } = useI18n();
const router = useRouter();

const details = ref({
  title: '',
  shortIntroduction: '',
  description: '',
  categoryId: null,
  pricingType: 'Free',
  price: null,
  enrollmentMode: 'Open',
  coverType: 'Color',
  coverColor: 'Coral',
  coverImageStorageObjectId: null,
});
const categories = ref([]);
const step = ref('details');

const submitting = ref(false);
const errorMessage = ref('');
const scormFile = ref(null);
const importing = ref(false);

const drafts = ref([]);
const draftsLoading = ref(false);
const draftsError = ref('');

const selectedCategoryName = computed(() =>
  categories.value.find((item) => item.id === details.value.categoryId)?.name ?? '');

const pricingLabel = computed(() => {
  if (details.value.pricingType !== 'Paid') return t('courses.create.pricing_free');
  return t('courses.create.recap_price', { price: details.value.price });
});

function toPayload(source) {
  return {
    title: source.title,
    shortIntroduction: source.shortIntroduction,
    description: source.description,
    categoryId: source.categoryId,
    pricingType: source.pricingType,
    price: source.pricingType === 'Paid' ? Number(source.price) : null,
    enrollmentMode: source.enrollmentMode,
    coverType: source.coverType,
    coverColor: source.coverType === 'Color' ? source.coverColor : null,
    coverImageStorageObjectId: source.coverType === 'Image' ? source.coverImageStorageObjectId : null,
  };
}

async function loadCategories() {
  try {
    categories.value = await fetchCategories();
  } catch {
    errorMessage.value = t('courses.create.load_error');
  }
}

async function loadDrafts() {
  draftsLoading.value = true;
  draftsError.value = '';
  try {
    const result = await fetchCourses({ page: 1, pageSize: 50 });
    drafts.value = result.items.filter((c) => !c.isPublished);
  } catch {
    draftsError.value = t('courses.create.load_error');
  } finally {
    draftsLoading.value = false;
  }
}

onMounted(() => {
  loadCategories();
  loadDrafts();
});

function handleInvalid() {
  errorMessage.value = t('courses.create.validation_error');
}

function showMethodStep() {
  errorMessage.value = '';
  step.value = 'method';
}

async function handleSubmit() {
  errorMessage.value = '';
  submitting.value = true;
  try {
    const course = await createCourse(toPayload(details.value));
    router.push({ name: 'CourseEdit', params: { id: course.id } });
  } catch (err) {
    errorMessage.value = err.response?.status === 400
      ? t('courses.create.validation_error')
      : t('courses.create.load_error');
  } finally {
    submitting.value = false;
  }
}

function routeAfterImport(course) {
  if (course?.isScormCourse) {
    router.push({ name: 'CourseScorm', params: { id: course.id } });
    return;
  }

  router.push({ name: 'CourseEdit', params: { id: course.id } });
}

function handleScormFile(event) {
  scormFile.value = event.target.files?.[0] ?? null;
}

async function handleImport() {
  errorMessage.value = '';
  if (!scormFile.value) {
    errorMessage.value = t('courses.create.scorm_file_required');
    return;
  }

  importing.value = true;
  try {
    const course = await importCourse(scormFile.value, toPayload(details.value));
    routeAfterImport(course);
  } catch (err) {
    const status = err.response?.status;
    const fieldErrors = err.response?.data?.errors;
    if (status !== 400) {
      errorMessage.value = t('courses.create.scorm_error');
    } else if (fieldErrors?.file) {
      errorMessage.value = t('courses.create.scorm_invalid');
    } else {
      // The course details were rejected (stale category, title too long, ...), not the package:
      // send the author back to the form with the server's reason instead of blaming the file.
      errorMessage.value = Object.values(fieldErrors ?? {})[0]?.[0] ?? t('courses.create.validation_error');
      step.value = 'details';
    }
  } finally {
    importing.value = false;
  }
}
</script>

<template>
  <StudioShell>
    <header class="create-header">
      <router-link
        :to="{ name: 'CoursesAvailable' }"
        class="create-header__back"
      >
        {{ $t('courses.create.back') }}
      </router-link>
      <h1>{{ $t('courses.create.title') }}</h1>
      <p class="create-header__subtitle">
        {{ step === 'details' ? $t('courses.create.subtitle') : $t('courses.create.method_hint') }}
      </p>
    </header>

    <ol class="create-steps">
      <li :aria-current="step === 'details' ? 'step' : undefined">
        {{ $t('courses.create.step_details') }}
      </li>
      <li :aria-current="step === 'method' ? 'step' : undefined">
        {{ $t('courses.create.step_method') }}
      </li>
    </ol>

    <div
      v-if="errorMessage"
      class="create-alert"
      role="alert"
    >
      <span>{{ errorMessage }}</span>
      <button
        type="button"
        class="create-alert__close"
        :aria-label="$t('courses.create.dismiss_error')"
        @click="errorMessage = ''"
      >
        ×
      </button>
    </div>

    <div class="create-layout">
      <div>
        <div v-show="step === 'details'">
          <CourseDetailsForm
            v-model="details"
            :categories="categories"
            :submitting="submitting"
            :submit-label="$t('courses.create.continue')"
            :submitting-label="$t('courses.create.continue')"
            @submit="showMethodStep"
            @invalid="handleInvalid"
          />
        </div>

        <!-- v-show, not v-if: the step is revisited after "Edit details" and must keep the selected
             package (a recreated file input would show no file while scormFile still holds one). -->
        <div v-show="step === 'method'">
          <button
            type="button"
            class="create-back"
            @click="step = 'details'"
          >
            {{ $t('courses.create.back_to_details') }}
          </button>

          <p class="create-recap">
            <span>{{ details.title }}</span>
            <span>{{ selectedCategoryName }}</span>
            <span>{{ pricingLabel }}</span>
          </p>

          <h2 class="create-method-heading">
            {{ $t('courses.create.method_title') }}
          </h2>

          <div class="create-methods">
            <section
              class="create-method"
              aria-labelledby="manual-create-title"
            >
              <h3 id="manual-create-title">
                {{ $t('courses.create.manual_title') }}
              </h3>
              <p>{{ $t('courses.create.manual_hint') }}</p>
              <StudioButton
                variant="primary"
                :disabled="submitting || importing"
                @click="handleSubmit"
              >
                {{ submitting ? $t('courses.create.submitting') : $t('courses.create.submit') }}
              </StudioButton>
            </section>

            <section
              class="create-method"
              aria-labelledby="scorm-import-title"
            >
              <h3 id="scorm-import-title">
                {{ $t('courses.create.scorm_title') }}
              </h3>
              <p>{{ $t('courses.create.scorm_hint') }}</p>
              <p>{{ $t('courses.create.scorm_launch_mode') }}</p>
              <label class="scorm-import__file">
                <span>{{ $t('courses.create.scorm_file') }}</span>
                <input
                  type="file"
                  accept=".zip,application/zip"
                  :disabled="importing || submitting"
                  @change="handleScormFile"
                >
              </label>
              <StudioButton
                variant="primary"
                :disabled="importing || submitting"
                @click="handleImport"
              >
                {{ importing ? $t('courses.create.scorm_importing') : $t('courses.create.scorm_import') }}
              </StudioButton>
            </section>
          </div>
        </div>
      </div>

      <aside class="create-rail">
        <h2>{{ $t('courses.create.your_drafts_title') }}</h2>
        <p
          v-if="draftsError"
          class="create-hint create-hint--error"
        >
          {{ draftsError }}
        </p>
        <p
          v-else-if="draftsLoading"
          class="create-hint"
        >
          {{ $t('courses.create.drafts_loading') }}
        </p>
        <p
          v-else-if="drafts.length === 0"
          class="create-hint"
        >
          {{ $t('courses.create.your_drafts_empty') }}
        </p>
        <ul
          v-else
          class="create-drafts"
        >
          <li
            v-for="draft in drafts"
            :key="draft.id"
          >
            <router-link
              :to="{ name: 'CourseEdit', params: { id: draft.id } }"
              class="create-draft"
            >
              <span class="create-draft__title">{{ draft.title }}</span>
              <span class="create-draft__action">{{ $t('courses.create.edit_action') }}</span>
            </router-link>
          </li>
        </ul>
      </aside>
    </div>
  </StudioShell>
</template>

<style scoped>
.create-header {
  margin-bottom: 1.75rem;
  padding-bottom: 1.25rem;
  border-bottom: 1px solid var(--color-border-subtle);
}

.create-header__back {
  display: inline-block;
  margin-bottom: 0.65rem;
  color: var(--color-ink-muted);
  font-size: 0.88rem;
  font-weight: 600;
  text-decoration: none;
}

.create-header__back:hover {
  color: var(--color-ink);
  text-decoration: underline;
  text-underline-offset: 0.15em;
}

.create-header h1 {
  margin: 0;
  color: var(--color-ink);
  font-size: clamp(1.6rem, 3vw, 2.1rem);
  font-weight: 800;
  letter-spacing: -0.03em;
  line-height: 1.15;
}

.create-header__subtitle {
  max-width: 36rem;
  margin: 0.65rem 0 0;
  color: var(--color-ink-muted);
  font-size: 0.95rem;
  line-height: 1.6;
}

.create-alert {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 1.15rem;
  padding: 0.8rem 1rem;
  border: 1px solid var(--color-accent-coral);
  border-radius: 0.6rem;
  background: var(--color-accent-soft);
  color: var(--color-accent-coral-dark);
  font-size: 0.9rem;
  font-weight: 600;
}

.create-alert__close {
  border: 0;
  background: transparent;
  color: inherit;
  font-size: 1.2rem;
  cursor: pointer;
}

.create-layout {
  display: grid;
  gap: 1.75rem;
}

@media (min-width: 960px) {
  .create-layout {
    grid-template-columns: minmax(0, 1.5fr) minmax(14rem, 0.7fr);
    align-items: start;
  }
}

.create-hint {
  margin: 0;
  color: var(--color-ink-muted);
  font-size: 0.88rem;
}

.create-hint--error {
  color: var(--color-accent-coral-dark);
}

.create-rail {
  padding: 1.15rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.75rem;
  background: var(--color-surface-900);
}

.create-rail h2 {
  margin: 0 0 0.85rem;
  color: var(--color-ink);
  font-size: 0.95rem;
  font-weight: 700;
}

.create-steps {
  display: flex;
  gap: 1.25rem;
  margin: 0 0 1.5rem;
  padding: 0;
  list-style: none;
}

.create-steps li {
  color: var(--color-ink-muted);
  font-size: 0.82rem;
  font-weight: 700;
  letter-spacing: 0.01em;
}

.create-steps li[aria-current='step'] {
  color: var(--color-ink);
}

.create-back {
  display: inline-block;
  margin-bottom: 0.85rem;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--color-ink-muted);
  font: inherit;
  font-size: 0.88rem;
  font-weight: 600;
  cursor: pointer;
}

.create-back:hover {
  color: var(--color-ink);
  text-decoration: underline;
  text-underline-offset: 0.15em;
}

.create-recap {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem 0.85rem;
  margin: 0 0 1.25rem;
  color: var(--color-ink);
  font-size: 0.95rem;
  font-weight: 700;
}

.create-recap span + span::before {
  content: '·';
  margin-right: 0.85rem;
  color: var(--color-ink-muted);
  font-weight: 600;
}

.create-method-heading {
  margin: 0 0 0.9rem;
  color: var(--color-ink);
  font-size: 1.15rem;
  font-weight: 700;
  letter-spacing: -0.02em;
}

.create-methods {
  display: grid;
  gap: 1rem;
}

@media (min-width: 720px) {
  .create-methods {
    grid-template-columns: 1fr 1fr;
  }
}

.create-method {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 0.75rem;
  padding: 1.15rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.75rem;
  background: var(--color-surface-900);
}

.create-method h3 {
  margin: 0;
  color: var(--color-ink);
  font-size: 1.02rem;
  font-weight: 700;
}

.create-method p {
  margin: 0;
  color: var(--color-ink-muted);
  font-size: 0.9rem;
  line-height: 1.5;
}

.scorm-import__file {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
  color: var(--color-ink);
  font-size: 0.88rem;
  font-weight: 600;
}

.create-drafts {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
}

.create-draft {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  padding: 0.55rem 0.65rem;
  border-radius: 0.45rem;
  color: var(--color-ink);
  text-decoration: none;
}

.create-draft:hover {
  background: var(--color-surface-950);
}

.create-draft__title {
  font-size: 0.88rem;
  font-weight: 600;
  overflow-wrap: anywhere;
}

.create-draft__action {
  flex-shrink: 0;
  color: var(--color-ink-muted);
  font-size: 0.78rem;
  font-weight: 600;
}
</style>
