export const DEBUG = true;

export const TELEGRAM_HANDLE = '@TopTuk88';
export const TELEGRAM_URL = 'https://t.me/TopTuk88';
export const SUPPORT_EMAIL = 'support@pmi.moscow';

export const GA_MEASUREMENT_ID = 'G-KZGF9HH7RL';

// MCP endpoint shown to course authors; must equal the server's OAuthServer:McpResourceUrl.
// Set VITE_MCP_RESOURCE_URL at build time for any deployment other than production (see mcp.md).
export const MCP_RESOURCE_URL = import.meta.env.VITE_MCP_RESOURCE_URL || 'https://mcp.lms.s-sidorov.ru/mcp';
