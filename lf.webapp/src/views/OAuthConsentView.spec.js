import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import userEvent from '@testing-library/user-event';
import OAuthConsentView from '@/views/OAuthConsentView.vue';
import { renderComponent } from '@/test/renderComponent';
import { fetchConsent, grantConsent } from '@/services/oauthService';

const route = { query: {} };
vi.mock('vue-router', () => ({ useRoute: () => route }));
vi.mock('@/services/oauthService', () => ({
  fetchConsent: vi.fn(),
  grantConsent: vi.fn(),
}));

const AUTHORIZE_QUERY = {
  client_id: 'client-1',
  scope: 'courses:read courses:write',
  response_type: 'code',
  redirect_uri: 'http://127.0.0.1:9000/callback',
};

describe('OAuthConsentView', () => {
  let originalLocation;

  beforeEach(() => {
    vi.clearAllMocks();
    route.query = { ...AUTHORIZE_QUERY };
    originalLocation = window.location;
    Object.defineProperty(window, 'location', { configurable: true, value: { assign: vi.fn() } });
    fetchConsent.mockResolvedValue({ clientId: 'client-1', clientName: 'Cursor', scopes: ['courses:read', 'courses:write'] });
  });

  afterEach(() => {
    Object.defineProperty(window, 'location', { configurable: true, value: originalLocation });
  });

  it('shows the client and the requested permissions', async () => {
    const { findByRole, getByText } = renderComponent(OAuthConsentView);

    expect(await findByRole('heading', { name: /Connect Cursor\?/i })).toBeInTheDocument();
    expect(getByText(/View the courses you author/i)).toBeInTheDocument();
    expect(getByText(/Add and edit chapters, lessons and lesson parts/i)).toBeInTheDocument();
    expect(fetchConsent).toHaveBeenCalledWith('client-1', 'courses:read courses:write');
  });

  it('records consent and returns to the authorize endpoint on Allow', async () => {
    grantConsent.mockResolvedValue({});
    const user = userEvent.setup();
    const { findByRole } = renderComponent(OAuthConsentView);

    await user.click(await findByRole('button', { name: 'Allow' }));

    expect(grantConsent).toHaveBeenCalledWith('client-1', 'courses:read courses:write');
    expect(window.location.assign).toHaveBeenCalledWith(`/connect/authorize?${new URLSearchParams(AUTHORIZE_QUERY)}`);
  });

  it('returns to the authorize endpoint with a denial on Deny', async () => {
    const user = userEvent.setup();
    const { findByRole } = renderComponent(OAuthConsentView);

    await user.click(await findByRole('button', { name: 'Deny' }));

    expect(grantConsent).not.toHaveBeenCalled();
    expect(window.location.assign).toHaveBeenCalledWith(
      `/connect/authorize?${new URLSearchParams({ ...AUTHORIZE_QUERY, lf_consent: 'denied' })}`,
    );
  });

  it('shows an error when the client is unknown', async () => {
    fetchConsent.mockRejectedValue(new Error('404'));
    const { findByRole } = renderComponent(OAuthConsentView);

    expect(await findByRole('alert')).toHaveTextContent(/invalid or has expired/i);
  });
});
