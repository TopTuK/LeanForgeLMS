import { describe, it, expect } from 'vitest';
import userEvent from '@testing-library/user-event';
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
    const { queryByRole, getByRole } = renderComponent(LessonTabsPart, {
      props: { tabs, showErrors: false, saveAttempt: 0 },
    });

    expect(queryByRole('alert')).toBeNull();
    expect(getByRole('tab', { name: 'Overview' })).toHaveAttribute('aria-selected', 'true');
  });

  it('opens the first incomplete tab when errors are already revealed', () => {
    const laterBlank = [
      { id: 't1', title: 'Overview', text: 'Hello' },
      { id: 't2', title: 'Details', text: '' },
    ];
    const { getByRole } = renderComponent(LessonTabsPart, {
      props: { tabs: laterBlank, showErrors: true, saveAttempt: 1 },
    });

    expect(getByRole('tab', { name: 'Details' })).toHaveAttribute('aria-selected', 'true');
    expect(getByRole('alert')).toHaveTextContent('Enter the text.');
  });

  it('returns to the first incomplete tab on another failed save', async () => {
    const user = userEvent.setup();
    const { getByRole, rerender } = renderComponent(LessonTabsPart, {
      props: { tabs, showErrors: true, saveAttempt: 1 },
    });

    await user.click(getByRole('tab', { name: 'Details' }));
    expect(getByRole('tab', { name: 'Details' })).toHaveAttribute('aria-selected', 'true');

    await rerender({ tabs, showErrors: true, saveAttempt: 2 });

    expect(getByRole('tab', { name: 'Overview' })).toHaveAttribute('aria-selected', 'true');
  });
});
