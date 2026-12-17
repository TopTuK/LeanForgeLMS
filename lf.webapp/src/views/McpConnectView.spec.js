import { describe, it, expect } from 'vitest';
import McpConnectView from '@/views/McpConnectView.vue';
import { renderComponent } from '@/test/renderComponent';
import { MCP_RESOURCE_URL } from '@/config';

describe('McpConnectView', () => {
  it('shows the endpoint and the client steps', () => {
    const { getByRole, getByText } = renderComponent(McpConnectView);

    expect(getByRole('heading', { name: 'Connect your app' })).toBeInTheDocument();
    expect(getByText(MCP_RESOURCE_URL)).toBeInTheDocument();
    expect(getByRole('heading', { name: 'Cursor' })).toBeInTheDocument();
    expect(getByRole('heading', { name: 'Claude' })).toBeInTheDocument();
    expect(getByRole('heading', { name: 'VS Code' })).toBeInTheDocument();
    expect(getByText(/"type": "http"/)).toBeInTheDocument();
    expect(getByText(new RegExp(`"url": "${MCP_RESOURCE_URL.replace(/[.]/g, '\\.')}"`))).toBeInTheDocument();
  });
});
