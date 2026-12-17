using LF.McpServer.Tools;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace LF.McpServerTests.Tools;

public class ToolErrorFilterTests
{
    [Fact]
    public async Task ToolErrors_BecomeErrorResultsWithTheirMessage()
    {
        var handler = ToolErrorFilter.Create((_, _) => throw new McpException("Course 9 was not found."));

        var result = await handler(null!, TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Equal("Course 9 was not found.", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    [Fact]
    public async Task ProtocolErrorsAndOtherExceptions_AreNotSwallowed()
    {
        var protocol = ToolErrorFilter.Create((_, _) => throw new McpProtocolException("bad", McpErrorCode.InvalidParams));
        var other = ToolErrorFilter.Create((_, _) => throw new TimeoutException());

        await Assert.ThrowsAsync<McpProtocolException>(() => protocol(null!, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<TimeoutException>(() => other(null!, TestContext.Current.CancellationToken).AsTask());
    }
}
