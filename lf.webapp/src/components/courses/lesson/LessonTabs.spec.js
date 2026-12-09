import { describe, it, expect } from 'vitest';
import userEvent from '@testing-library/user-event';
import LessonTabs from '@/components/courses/lesson/LessonTabs.vue';
import { renderComponent } from '@/test/renderComponent';

const tabs = [
  { id: 't1', title: 'Overview', text: 'The first panel' },
  { id: 't2', title: 'Details', text: 'The second panel' },
];

describe('LessonTabs', () => {
  it('shows the selected tab text and switches when another tab is chosen', async () => {
    const user = userEvent.setup();
    const { getByRole } = renderComponent(LessonTabs, { props: { tabs } });

    expect(getByRole('tabpanel')).toHaveTextContent('The first panel');
    expect(getByRole('tabpanel')).toHaveAttribute('tabindex', '0');

    await user.click(getByRole('tab', { name: 'Details' }));

    expect(getByRole('tab', { name: 'Details' })).toHaveAttribute('aria-selected', 'true');
    expect(getByRole('tabpanel')).toHaveTextContent('The second panel');
  });

  it('moves to the next tab with the right arrow key', async () => {
    const user = userEvent.setup();
    const { getByRole } = renderComponent(LessonTabs, { props: { tabs } });

    getByRole('tab', { name: 'Overview' }).focus();
    await user.keyboard('{ArrowRight}');

    expect(getByRole('tab', { name: 'Details' })).toHaveAttribute('aria-selected', 'true');
    expect(getByRole('tabpanel')).toHaveTextContent('The second panel');
  });
});
