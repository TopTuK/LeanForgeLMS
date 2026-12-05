import { describe, it, expect, beforeEach, vi } from 'vitest';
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
}));

import { fetchCategories, fetchCourses, importCourse } from '@/services/courseService';
import { renderComponent } from '@/test/renderComponent';
import CreateCourseView from '@/views/courses/CreateCourseView.vue';

describe('CreateCourseView', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    fetchCategories.mockResolvedValue([{ id: 4, name: 'Backend', isDefault: true }]);
    fetchCourses.mockResolvedValue({ items: [] });
    importCourse.mockResolvedValue({ id: 9 });
  });

  it('imports a SCORM package into the chosen category and opens the editor', async () => {
    const user = userEvent.setup();
    renderComponent(CreateCourseView);

    await user.click(await screen.findByRole('option', { name: 'Backend' }));
    const file = new File(['PK'], 'course.zip', { type: 'application/zip' });
    await user.upload(screen.getByLabelText('SCORM package'), file);
    await user.click(screen.getByRole('button', { name: 'Import SCORM' }));

    await waitFor(() => expect(importCourse).toHaveBeenCalledWith(file, 4));
    expect(routerPush).toHaveBeenCalledWith({ name: 'CourseEdit', params: { id: 9 } });
  });
});
