using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LF.McpServer.Tools;

// Expected tool failures (not found, not the owner, invalid content) are thrown as McpException by
// CourseToolErrors. Turning them into error results here keeps the SDK from logging each one as an
// unhandled exception; anything else still reaches the SDK's own handling.
internal static class ToolErrorFilter
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Create(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
        async (context, cancellationToken) =>
        {
            try
            {
                return await next(context, cancellationToken);
            }
            catch (McpException ex) when (ex is not McpProtocolException)
            {
                return new CallToolResult
                {
                    IsError = true,
                    Content = [new TextContentBlock { Text = ex.Message }],
                };
            }
        };
}
