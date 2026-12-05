/* eslint-disable vue/one-component-per-file -- the editor stub is a test double, not an app component */
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { defineComponent, h } from 'vue';
import { screen, waitFor } from '@testing-library/vue';
import userEvent from '@testing-library/user-event';

const routerPush = vi.fn();

vi.mock('vue-router', () => ({
  useRouter: () => ({ push: routerPush }),
}));

vi.mock('@/services/courseService', () => ({
  fetchCategories: vi.fn(),
  fetchCourses: vi.fn(),
  createCourse: vi.fn(),
  importCourse: vi.fn(),
  uploadCourseCoverImage: vi.fn(),
}));

vi.mock('@/components/courses/form/RichEditor.vue', () => ({
  default: defineComponent({
    name: 'RichEditorStub',
    props: { modelValue: { type: String, default: '' } },
    emits: ['update:modelValue'],
    setup(props, { emit }) {
      return () => h('textarea', {
        'aria-label': 'Description',
        value: props.modelValue,
        onInput: (event) => emit('update:modelValue', event.target.value),
      });
    },
  }),
}));

import { fetchCategories, fetchCourses, createCourse, importCourse } from '@/services/courseService';
import { renderComponent } from '@/test/renderComponent';
import CreateCourseView from '@/views/courses/CreateCourseView.vue';

const courseDetails = {
  title: 'Safety',
  shortIntroduction: 'Stay safe',
  description: 'Hello course',
  categoryId: 4,
  pricingType: 'Free',
  price: null,
  enrollmentMode: 'Open',
  coverType: 'Color',
  coverColor: 'Coral',
  coverImageStorageObjectId: null,
};

async function fillRequiredDetails(user) {
  await user.type(screen.getByLabelText('Title'), 'Safety');
  await user.type(screen.getByLabelText('Short introduction'), 'Stay safe');
  await user.type(screen.getByLabelText('Description'), 'Hello course');
  await user.click(await screen.findByRole('option', { name: 'Backend' }));
}

describe('CreateCourseView', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    fetchCategories.mockResolvedValue([{ id: 4, name: 'Backend', isDefault: true }]);
    fetchCourses.mockResolvedValue({ items: [] });
    createCourse.mockResolvedValue({ id: 8 });
    importCourse.mockResolvedValue({ id: 9 });
  });

  it('keeps Continue disabled until the required details are filled', async () => {
    const user = userEvent.setup();
    renderComponent(CreateCourseView);

    const continueButton = await screen.findByRole('button', { name: 'Continue' });
    expect(continueButton).toBeDisabled();

    await fillRequiredDetails(user);

    expect(continueButton).toBeEnabled();
    expect(screen.queryByRole('heading', { name: 'Create manually' })).not.toBeInTheDocument();
  });

  it('creates an empty course from the entered details', async () => {
    const user = userEvent.setup();
    renderComponent(CreateCourseView);

    await fillRequiredDetails(user);
    await user.click(screen.getByRole('button', { name: 'Continue' }));
    await user.click(screen.getByRole('button', { name: 'Create course' }));

    await waitFor(() => expect(createCourse).toHaveBeenCalledWith(courseDetails));
    expect(importCourse).not.toHaveBeenCalled();
    expect(routerPush).toHaveBeenCalledWith({ name: 'CourseEdit', params: { id: 8 } });
  });

  it('imports a SCORM package with the entered details and opens the editor', async () => {
    const user = userEvent.setup();
    renderComponent(CreateCourseView);

    await fillRequiredDetails(user);
    await user.click(screen.getByRole('button', { name: 'Continue' }));

    const file = new File(['PK'], 'course.zip', { type: 'application/zip' });
    await user.upload(screen.getByLabelText('SCORM package'), file);
    await user.click(screen.getByRole('button', { name: 'Import SCORM' }));

    await waitFor(() => expect(importCourse).toHaveBeenCalledWith(file, courseDetails));
    expect(createCourse).not.toHaveBeenCalled();
    expect(routerPush).toHaveBeenCalledWith({ name: 'CourseEdit', params: { id: 9 } });
  });

  it('asks for a package before importing', async () => {
    const user = userEvent.setup();
    renderComponent(CreateCourseView);

    await fillRequiredDetails(user);
    await user.click(screen.getByRole('button', { name: 'Continue' }));
    await user.click(screen.getByRole('button', { name: 'Import SCORM' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Choose a SCORM .zip package.');
    expect(importCourse).not.toHaveBeenCalled();
  });
});
