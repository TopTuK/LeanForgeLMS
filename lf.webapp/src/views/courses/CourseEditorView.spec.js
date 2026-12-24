import { describe, it, expect, beforeEach, vi } from 'vitest';
import { screen, waitFor } from '@testing-library/vue';
import userEvent from '@testing-library/user-event';

const routerPush = vi.fn();

vi.mock('vue-router', () => ({
  useRouter: () => ({ push: routerPush }),
  useRoute: () => ({ params: { id: '5' } }),
}));

vi.mock('@/services/courseService', () => ({
  fetchCourse: vi.fn(),
  fetchCourseCoverImageObjectUrl: vi.fn(),
  addChapter: vi.fn(),
  renameChapter: vi.fn(),
  moveChapter: vi.fn(),
  removeChapter: vi.fn(),
  addLesson: vi.fn(),
  moveLesson: vi.fn(),
  removeLesson: vi.fn(),
  publishCourse: vi.fn(),
  updateCourse: vi.fn(),
  downloadCoursePreviewPdf: vi.fn(),
}));

import { downloadCoursePreviewPdf, fetchCourse, updateCourse } from '@/services/courseService';
import { renderComponent } from '@/test/renderComponent';
import CourseEditorView from '@/views/courses/CourseEditorView.vue';

const draftCourse = {
  id: 5,
  title: 'Async in C#',
  shortIntroduction: 'Learn async',
  description: '<p>Course body</p>',
  coverType: 'Color',
  coverColor: 'Ocean',
  coverImageUrl: null,
  isPublished: false,
  categoryId: 2,
  categoryName: 'Backend',
  createdByUserId: 7,
  createdAt: '2026-01-01T00:00:00Z',
  chapters: [],
  pricingType: 'Paid',
  price: 1990,
  enrollmentMode: 'Managed',
};

function renderEditor() {
  return renderComponent(CourseEditorView);
}

describe('CourseEditorView', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    fetchCourse.mockResolvedValue({ ...draftCourse });
    updateCourse.mockResolvedValue({ ...draftCourse, title: 'Async in depth' });
  });

  it('renames a draft course inline without changing its other details', async () => {
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Async in C#' }));
    const input = screen.getByRole('textbox', { name: 'Title' });
    await user.clear(input);
    await user.type(input, '  Async in depth  ');
    await user.keyboard('{Enter}');

    await waitFor(() => expect(updateCourse).toHaveBeenCalledTimes(1));
    expect(updateCourse).toHaveBeenCalledWith(5, {
      title: 'Async in depth',
      shortIntroduction: 'Learn async',
      description: '<p>Course body</p>',
      categoryId: 2,
      coverType: 'Color',
      coverColor: 'Ocean',
      coverImageStorageObjectId: null,
      pricingType: 'Paid',
      price: 1990,
      enrollmentMode: 'Managed',
    });
    expect(await screen.findByRole('heading', { level: 1, name: 'Async in depth' })).toBeInTheDocument();
    expect(screen.queryByRole('textbox', { name: 'Title' })).not.toBeInTheDocument();
  });

  it('cancels editing on Escape without saving', async () => {
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Async in C#' }));
    const input = screen.getByRole('textbox', { name: 'Title' });
    await user.type(input, ' changed');
    await user.keyboard('{Escape}');

    expect(updateCourse).not.toHaveBeenCalled();
    expect(screen.getByRole('heading', { level: 1, name: 'Async in C#' })).toBeInTheDocument();
    expect(screen.queryByRole('textbox', { name: 'Title' })).not.toBeInTheDocument();
  });

  it('does not save a blank title', async () => {
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Async in C#' }));
    const input = screen.getByRole('textbox', { name: 'Title' });
    await user.clear(input);
    await user.tab();

    expect(updateCourse).not.toHaveBeenCalled();
    expect(screen.getByRole('heading', { level: 1, name: 'Async in C#' })).toBeInTheDocument();
  });

  it('does not save an unchanged title', async () => {
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Async in C#' }));
    await user.keyboard('{Enter}');

    expect(updateCourse).not.toHaveBeenCalled();
    expect(screen.queryByRole('textbox', { name: 'Title' })).not.toBeInTheDocument();
  });

  it('keeps the title input open and shows a conflict message when saving fails', async () => {
    updateCourse.mockRejectedValue({ response: { status: 409 } });
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Async in C#' }));
    const input = screen.getByRole('textbox', { name: 'Title' });
    await user.clear(input);
    await user.type(input, 'Async in depth');
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('alert')).toHaveTextContent('This course has been published');
    expect(screen.getByRole('textbox', { name: 'Title' })).toHaveValue('Async in depth');
  });

  it('keeps a published course title read-only', async () => {
    fetchCourse.mockResolvedValue({ ...draftCourse, isPublished: true });
    renderEditor();

    expect(await screen.findByRole('heading', { level: 1, name: 'Async in C#' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Async in C#' })).not.toBeInTheDocument();
    expect(screen.queryByRole('textbox', { name: 'Title' })).not.toBeInTheDocument();
  });

  it('downloads a PDF preview of the draft in the current locale', async () => {
    downloadCoursePreviewPdf.mockResolvedValue();
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Preview PDF' }));

    expect(downloadCoursePreviewPdf).toHaveBeenCalledWith(5, 'en');
  });

  it('shows an error when the PDF preview cannot be prepared', async () => {
    downloadCoursePreviewPdf.mockRejectedValue(new Error('boom'));
    const user = userEvent.setup();
    renderEditor();

    await user.click(await screen.findByRole('button', { name: 'Preview PDF' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not prepare the PDF. Please try again.',
    );
  });
});
