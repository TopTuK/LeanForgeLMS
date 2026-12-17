import api from '@/services/api';

// The consent page handles 401 itself: the shared redirect to /login would drop the authorize returnUrl.
const consentConfig = { skipAuthRedirect: true };

// Client name and requested scopes for the OAuth consent page (MCP clients).
export const fetchConsent = (clientId, scope) =>
    api.get('/oauth/consent', { ...consentConfig, params: { clientId, scope } }).then((r) => r.data);

export const grantConsent = (clientId, scope) =>
    api.post('/oauth/consent', { clientId, scope }, consentConfig);
