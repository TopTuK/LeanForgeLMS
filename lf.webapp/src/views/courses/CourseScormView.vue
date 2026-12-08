<script setup>
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRoute } from 'vue-router';
import { fetchCourse } from '@/services/courseService';
import StudioShell from '@/components/courses/studio/StudioShell.vue';

const { t } = useI18n();
const route = useRoute();
const courseId = computed(() => Number(route.params.id));

const course = ref(null);
const loading = ref(true);
const notFound = ref(false);
const forbidden = ref(false);
const errorMessage = ref('');

async function load() {
  loading.value = true;
  notFound.value = false;
  forbidden.value = false;
  errorMessage.value = '';

  try {
    course.value = await fetchCourse(courseId.value);
    if (!course.value?.isScormCourse || !course.value?.scormLaunchUrl) {
      notFound.value = true;
      course.value = null;
    }
  } catch (err) {
    if (err.response?.status === 404) notFound.value = true;
    else if (err.response?.status === 403) forbidden.value = true;
    else errorMessage.value = t('courses.scorm.load_error');
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <StudioShell>
    <p
      v-if="loading"
      class="scorm-view__state"
    >
      {{ $t('courses.editor.loading') }}
    </p>

    <div
      v-else-if="notFound || forbidden"
      class="scorm-view__state"
    >
      <h1>{{ notFound ? $t('courses.editor.not_found') : $t('courses.editor.forbidden') }}</h1>
      <router-link
        :to="{ name: 'CoursesCreate' }"
        class="scorm-view__link"
      >
        {{ $t('courses.editor.back_to_courses') }}
      </router-link>
    </div>

    <template v-else-if="course">
      <header class="scorm-view__header">
        <div>
          <router-link
            :to="{ name: 'CourseEdit', params: { id: course.id } }"
            class="scorm-view__back"
          >
            {{ $t('courses.settings.back') }}
          </router-link>
          <h1>{{ course.title }}</h1>
          <p>{{ $t('courses.scorm.subtitle') }}</p>
        </div>
        <router-link
          :to="{ name: 'CourseSettings', params: { id: course.id } }"
          class="scorm-view__link"
        >
          {{ $t('courses.scorm.settings') }}
        </router-link>
      </header>

      <p
        v-if="errorMessage"
        class="scorm-view__alert"
        role="alert"
      >
        {{ errorMessage }}
      </p>

      <iframe
        :src="course.scormLaunchUrl"
        class="scorm-view__frame"
        :title="course.title"
        allowfullscreen
      />
    </template>
  </StudioShell>
</template>

<style scoped>
.scorm-view__state {
  margin: 2rem 0;
  color: var(--color-ink-muted);
}

.scorm-view__header {
  display: flex;
  justify-content: space-between;
  gap: 1rem;
  align-items: flex-start;
  margin-bottom: 1rem;
}

.scorm-view__header h1 {
  margin: 0.35rem 0 0.5rem;
  color: var(--color-ink);
}

.scorm-view__header p {
  margin: 0;
  color: var(--color-ink-muted);
}

.scorm-view__back,
.scorm-view__link {
  color: var(--color-accent-coral-dark);
  text-decoration: none;
  font-weight: 600;
}

.scorm-view__back:hover,
.scorm-view__link:hover {
  text-decoration: underline;
  text-underline-offset: 0.15em;
}

.scorm-view__alert {
  margin: 0 0 1rem;
  color: var(--color-danger-500);
}

.scorm-view__frame {
  width: 100%;
  min-height: 70vh;
  border: 1px solid var(--color-border-subtle);
  border-radius: 1rem;
  background: #fff;
}
</style>
