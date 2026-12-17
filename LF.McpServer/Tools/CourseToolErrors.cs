using System.Text.RegularExpressions;
using LF.Application.Common.Exceptions;
using ModelContextProtocol;

namespace LF.McpServer.Tools;

// The SDK returns an McpException's message to the model as a tool error and hides every other
// exception behind a generic message, so expected failures are translated here.
internal static partial class CourseToolErrors
{
    public static async Task<T> RunAsync<T>(Func<Task<T?>> action, string notFoundMessage) where T : class
    {
        try
        {
            return await action() ?? throw new McpException(notFoundMessage);
        }
        catch (CourseAuthorizationException)
        {
            throw new McpException("You can only edit courses you created.");
        }
        catch (ArgumentException ex)
        {
            throw new McpException(Clean(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            throw new McpException(Clean(ex.Message));
        }
    }

    // Domain ArgumentExceptions carry a " (Parameter 'x')" suffix that means nothing to the client.
    internal static string Clean(string message) => ParameterSuffix().Replace(message, string.Empty);

    [GeneratedRegex(@" \(Parameter '[^']*'\)$")]
    private static partial Regex ParameterSuffix();
}
