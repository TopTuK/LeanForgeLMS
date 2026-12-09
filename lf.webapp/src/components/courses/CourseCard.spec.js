import { describe, it, expect } from 'vitest';
import userEvent from '@testing-library/user-event';
import CourseCard from '@/components/courses/CourseCard.vue';
import { renderComponent } from '@/test/renderComponent';

const base = {
  title: 'Intro to Lean',
  description: 'A short course',
  category: 'Management',
};

describe('CourseCard', () => {
  it('renders the available state with a view-details action', async () => {
    const { getByRole, emitted } = renderComponent(CourseCard, {
      props: { ...base, status: 'available' },
    });
    const button = getByRole('button', { name: /view details/i });
    await userEvent.click(button);
    expect(emitted()['view-details']).toHaveLength(1);
  });

  it('renders progress and a continue action in the active state', async () => {
    const { getByText, getByRole, emitted } = renderComponent(CourseCard, {
      props: { ...base, status: 'active', progress: 50 },
    });
    expect(getByText('50% complete')).toBeInTheDocument();
    await userEvent.click(getByRole('button', { name: /continue/i }));
    expect(emitted().continue).toHaveLength(1);
  });

  it('renders the completion date and a review action in the finished state', async () => {
    const { getByText, getByRole, emitted } = renderComponent(CourseCard, {
      props: { ...base, status: 'finished', completedOn: '2024-03-01' },
    });
    expect(getByText('Completed 2024-03-01')).toBeInTheDocument();
    await userEvent.click(getByRole('button', { name: /review/i }));
    expect(emitted().continue).toHaveLength(1);
  });

  it('warns and disables continue when the course has been unpublished', async () => {
    const { getByRole, emitted } = renderComponent(CourseCard, {
      props: { ...base, status: 'active', progress: 50, unavailable: true },
    });
    expect(getByRole('status')).toHaveTextContent('Temporarily unavailable. Access will be restored soon.');
    const button = getByRole('button', { name: /continue/i });
    expect(button).toBeDisabled();
    await userEvent.click(button);
    expect(emitted().continue).toBeUndefined();
  });

  it('warns and disables review on a finished course that has been unpublished', () => {
    const { getByRole } = renderComponent(CourseCard, {
      props: { ...base, status: 'finished', completedOn: '2024-03-01', unavailable: true },
    });
    expect(getByRole('status')).toHaveTextContent('Temporarily unavailable');
    expect(getByRole('button', { name: /review/i })).toBeDisabled();
  });

  it('renders the student count, a manage action and a status badge in the teaching state', async () => {
    const { getByText, getByRole, emitted } = renderComponent(CourseCard, {
      props: { ...base, status: 'teaching', studentsCount: 3, isPublished: false },
    });
    expect(getByText('3 students')).toBeInTheDocument();
    expect(getByText('Draft')).toBeInTheDocument();
    await userEvent.click(getByRole('button', { name: /manage/i }));
    expect(emitted().manage).toHaveLength(1);
  });

  it('paints a colour cover from coverColor', () => {
    const { container } = renderComponent(CourseCard, {
      props: { ...base, status: 'available', coverType: 'Color', coverColor: 'Amber' },
    });
    // Asserted on the inline declaration: jsdom 31+ resolves var() in computed styles, and the
    // design tokens are not loaded in tests, so computed style would only show the fallback.
    expect(container.querySelector('.course-card__cover').style.backgroundColor).toBe('var(--color-cover-amber)');
  });

  it('shows a Free pill for a free course', () => {
    const { getByText } = renderComponent(CourseCard, {
      props: { ...base, status: 'available', pricingType: 'Free' },
    });
    expect(getByText('Free')).toBeInTheDocument();
  });

  it('shows a formatted ruble price for a paid course', () => {
    const { getByText } = renderComponent(CourseCard, {
      props: { ...base, status: 'available', pricingType: 'Paid', price: 1990 },
    });
    expect(getByText(/1[\s ]?990\s*₽/)).toBeInTheDocument();
  });

  it('renders a cover image when coverType is Image', () => {
    const { container } = renderComponent(CourseCard, {
      props: { ...base, status: 'available', coverType: 'Image', coverImageUrl: 'blob:cover' },
    });
    const img = container.querySelector('img.course-card__cover-image');
    expect(img).toHaveAttribute('src', 'blob:cover');
  });
});
