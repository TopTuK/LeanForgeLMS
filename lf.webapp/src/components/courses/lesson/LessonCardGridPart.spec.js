import { describe, it, expect } from 'vitest';
import LessonCardGridPart from '@/components/courses/lesson/LessonCardGridPart.vue';
import { renderComponent } from '@/test/renderComponent';

const cards = [{ id: 'c1', title: 'Focus', description: '' }];

describe('LessonCardGridPart', () => {
  it('shows which blank field blocks saving', () => {
    const { getByRole, queryByText } = renderComponent(LessonCardGridPart, {
      props: { cards, showErrors: true },
    });

    expect(queryByText('Enter a title.')).toBeNull();
    expect(getByRole('alert')).toHaveTextContent('Enter a description.');
    expect(getByRole('textbox', { name: 'Description' })).toHaveAttribute('aria-invalid', 'true');
  });

  it('keeps field errors hidden until saving is attempted', () => {
    const { queryByRole } = renderComponent(LessonCardGridPart, {
      props: { cards, showErrors: false },
    });

    expect(queryByRole('alert')).toBeNull();
  });
});
