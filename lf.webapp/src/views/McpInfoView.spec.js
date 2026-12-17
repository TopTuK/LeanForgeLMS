import { describe, it, expect, vi } from 'vitest';
import { setActivePinia } from 'pinia';
import { createTestingPinia } from '@pinia/testing';
import McpInfoView from '@/views/McpInfoView.vue';
import { renderComponent } from '@/test/renderComponent';
import { useAuthStore } from '@/stores/authStore';

vi.mock('vue-router', () => ({
  useRouter: () => ({ push: vi.fn(), currentRoute: { value: { meta: {} } } }),
  useRoute: () => ({ query: {} }),
}));

const RouterLinkStub = {
  props: ['to'],
  template: '<a href="#" :data-route-name="to.name"><slot /></a>',
};

function renderInfo(user) {
  const pinia = createTestingPinia({ createSpy: vi.fn, stubActions: false });
  setActivePinia(pinia);
  useAuthStore().user = user;
  return renderComponent(McpInfoView, {
    pinia,
    global: { stubs: { RouterLink: RouterLinkStub } },
  });
}

describe('McpInfoView', () => {
  it('explains MCP support and offers sign-in to a visitor', () => {
    const { getByRole, queryByRole } = renderInfo(null);

    expect(getByRole('heading', { name: 'Edit courses from your AI tools' })).toBeInTheDocument();
    expect(getByRole('link', { name: 'Sign in' })).toHaveAttribute('data-route-name', 'Login');
    expect(queryByRole('link', { name: 'How to connect' })).not.toBeInTheDocument();
  });

  it('tells a student that connecting is limited to authors', () => {
    const { getByText, queryByRole } = renderInfo({ role: 'Student' });

    expect(getByText('Connecting an app is available to instructors, course creators and administrators.')).toBeInTheDocument();
    expect(queryByRole('link', { name: 'How to connect' })).not.toBeInTheDocument();
    expect(queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument();
  });

  it('links an author to the connection guide', () => {
    const { getByRole } = renderInfo({ role: 'CourseCreator' });

    expect(getByRole('link', { name: 'How to connect' })).toHaveAttribute('data-route-name', 'McpConnect');
  });
});
