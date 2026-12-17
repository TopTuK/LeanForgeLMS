import api from '@/services/api';

// Client name and requested scopes for the OAuth consent page (MCP clients).
export const fetchConsent = (clientId, scope) =>
    api.get('/oauth/consent', { params: { clientId, scope } }).then((r) => r.data);

export const grantConsent = (clientId, scope) =>
    api.post('/oauth/consent', { clientId, scope });
