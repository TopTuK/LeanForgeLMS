import { describe, it, expect } from 'vitest';
import LessonTabsPart from '@/components/courses/lesson/LessonTabsPart.vue';
import { renderComponent } from '@/test/renderComponent';

const tabs = [
  { id: 't1', title: 'Overview', text: '' },
  { id: 't2', title: 'Details', text: 'More' },
];

describe('LessonTabsPart', () => {
  it('shows which blank field blocks saving', () => {
    const { getByRole, queryByText } = renderComponent(LessonTabsPart, {
      props: { tabs, showErrors: true },
    });

    expect(queryByText('Enter a title.')).toBeNull();
    expect(getByRole('alert')).toHaveTextContent('Enter the text.');
    expect(getByRole('textbox', { name: 'Text' })).toHaveAttribute('aria-invalid', 'true');
  });

  it('keeps field errors hidden until saving is attempted', () => {
    const { queryByRole } = renderComponent(LessonTabsPart, {
      props: { tabs, showErrors: false },
    });

    expect(queryByRole('alert')).toBeNull();
  });
});
