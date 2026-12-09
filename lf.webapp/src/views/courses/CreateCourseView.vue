<script setup>
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { Package, PenLine, Upload, X } from 'lucide-vue-next';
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
const scormInput = ref(null);
const dragging = ref(false);
const importing = ref(false);

const scormSizeLabel = computed(() => formatFileSize(scormFile.value?.size));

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

function formatFileSize(bytes) {
  if (!Number.isFinite(bytes) || bytes < 0) return '';
  if (bytes < 1024) return `${bytes} B`;
  const units = ['KB', 'MB'];
  let value = bytes / 1024;
  let unitIndex = 0;
  while (value >= 1024 && unitIndex < units.length - 1) {
    value /= 1024;
    unitIndex += 1;
  }
  return `${value.toFixed(value >= 10 ? 0 : 1)} ${units[unitIndex]}`;
}

function isZip(file) {
  return file?.type === 'application/zip'
    || file?.type === 'application/x-zip-compressed'
    || file?.name?.toLowerCase().endsWith('.zip');
}

function assignScormFile(file) {
  if (!file) {
    scormFile.value = null;
    return;
  }
  if (!isZip(file)) {
    errorMessage.value = t('courses.create.scorm_invalid');
    scormFile.value = null;
    return;
  }
  errorMessage.value = '';
  scormFile.value = file;
}

function resetScormPicker() {
  if (scormInput.value) scormInput.value.value = '';
}

function handleScormFile(event) {
  assignScormFile(event.target.files?.[0] ?? null);
}

function onScormDrop(event) {
  dragging.value = false;
  if (importing.value || submitting.value) return;
  resetScormPicker();
  assignScormFile(event.dataTransfer?.files?.[0] ?? null);
}

function clearScormFile() {
  scormFile.value = null;
  resetScormPicker();
}

function routeAfterImport(course) {
  if (course?.isScormCourse) {
    router.push({ name: 'CourseScorm', params: { id: course.id } });
    return;
  }

  router.push({ name: 'CourseEdit', params: { id: course.id } });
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
              class="choice"
              aria-labelledby="manual-create-title"
            >
              <span
                class="choice__icon"
                aria-hidden="true"
              >
                <PenLine :size="18" />
              </span>
              <div class="choice__copy">
                <h3 id="manual-create-title">
                  {{ $t('courses.create.manual_title') }}
                </h3>
                <p>{{ $t('courses.create.manual_hint') }}</p>
              </div>
              <StudioButton
                class="choice__action"
                variant="primary"
                :disabled="submitting || importing"
                @click="handleSubmit"
              >
                {{ submitting ? $t('courses.create.submitting') : $t('courses.create.submit') }}
              </StudioButton>
            </section>

            <section
              class="choice"
              aria-labelledby="scorm-import-title"
            >
              <span
                class="choice__icon"
                aria-hidden="true"
              >
                <Package :size="18" />
              </span>
              <div class="choice__copy">
                <h3 id="scorm-import-title">
                  {{ $t('courses.create.scorm_title') }}
                </h3>
                <p>{{ $t('courses.create.scorm_hint') }}</p>
              </div>

              <div class="choice__drop">
                <label
                  class="drop"
                  :class="{ 'drop--active': dragging, 'drop--filled': scormFile }"
                  @dragover.prevent="dragging = !importing && !submitting"
                  @dragleave.self="dragging = false"
                  @drop.prevent="onScormDrop"
                >
                  <input
                    ref="scormInput"
                    class="drop__input"
                    type="file"
                    accept=".zip,application/zip"
                    :aria-label="$t('courses.create.scorm_file')"
                    :disabled="importing || submitting"
                    @change="handleScormFile"
                  >
                  <Upload
                    v-if="!scormFile"
                    :size="18"
                    aria-hidden="true"
                  />
                  <span class="drop__title">
                    {{ scormFile ? scormFile.name : $t('courses.create.scorm_drop') }}
                  </span>
                  <span class="drop__meta">
                    {{ scormFile ? scormSizeLabel : $t('courses.create.scorm_browse') }}
                  </span>
                </label>
                <button
                  v-if="scormFile"
                  type="button"
                  class="drop__clear"
                  :aria-label="$t('courses.create.scorm_remove')"
                  :disabled="importing || submitting"
                  @click="clearScormFile"
                >
                  <X
                    :size="14"
                    aria-hidden="true"
                  />
                </button>
              </div>

              <StudioButton
                class="choice__action"
                :variant="scormFile ? 'primary' : 'ghost'"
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
  gap: 0.4rem;
  margin: 0 0 1.35rem;
}

.create-recap span {
  padding: 0.2rem 0.6rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 999px;
  background: var(--color-surface-900);
  color: var(--color-ink);
  font-size: 0.78rem;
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
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.choice {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  column-gap: 0.85rem;
  row-gap: 0.2rem;
  padding: 1rem 1.05rem 1.05rem;
  border: 1px solid var(--color-border-subtle);
  border-radius: 0.9rem;
  background: var(--color-surface-950);
}

.choice__icon {
  grid-row: 1;
  display: grid;
  place-items: center;
  width: 2.25rem;
  height: 2.25rem;
  border-radius: 0.65rem;
  background: var(--color-surface-900);
  color: var(--color-ink);
}

.choice__copy h3 {
  margin: 0.15rem 0 0;
  color: var(--color-ink);
  font-size: 0.98rem;
  font-weight: 700;
  letter-spacing: -0.01em;
}

.choice__copy p {
  margin: 0.25rem 0 0;
  color: var(--color-ink-muted);
  font-size: 0.86rem;
  line-height: 1.45;
}

.choice__action {
  grid-column: 2;
  justify-self: start;
  margin-top: 0.7rem;
}

.choice__drop {
  position: relative;
  grid-column: 1 / -1;
  margin-top: 0.75rem;
}

.drop {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 0.2rem;
  min-height: 6.25rem;
  padding: 1rem 2.25rem;
  border: 1px dashed var(--color-border-subtle);
  border-radius: 0.75rem;
  background: var(--color-surface-900);
  color: var(--color-ink-muted);
  text-align: center;
  cursor: pointer;
  transition: border-color 0.12s ease, background-color 0.12s ease, color 0.12s ease;
}

.drop:hover,
.drop--active {
  border-color: var(--color-ink-faint, var(--color-ink-muted));
  background: var(--color-surface-950);
  color: var(--color-ink);
}

.drop:focus-within {
  outline: 2px solid var(--color-ring);
  outline-offset: 2px;
}

.drop--filled {
  align-items: flex-start;
  text-align: left;
  border-style: solid;
  background: var(--color-surface-950);
  color: var(--color-ink);
}

.drop__input {
  position: absolute;
  width: 1px;
  height: 1px;
  padding: 0;
  margin: -1px;
  overflow: hidden;
  clip: rect(0, 0, 0, 0);
  white-space: nowrap;
  border: 0;
}

.drop__title {
  max-width: 100%;
  color: var(--color-ink);
  font-size: 0.9rem;
  font-weight: 600;
  overflow-wrap: anywhere;
}

.drop__meta {
  font-size: 0.78rem;
  font-weight: 600;
}

.drop__clear {
  position: absolute;
  top: 0.55rem;
  right: 0.55rem;
  display: grid;
  place-items: center;
  width: 1.7rem;
  height: 1.7rem;
  padding: 0;
  border: 0;
  border-radius: 999px;
  background: transparent;
  color: var(--color-ink-muted);
  cursor: pointer;
}

.drop__clear:hover:not(:disabled) {
  background: var(--color-surface-900);
  color: var(--color-ink);
}

.drop__clear:disabled {
  opacity: 0.45;
  cursor: not-allowed;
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
