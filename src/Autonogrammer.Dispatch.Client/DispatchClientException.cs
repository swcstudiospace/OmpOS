using System.Net;

namespace Autonogrammer.Dispatch.Client;

/// <summary>
/// A failed Dispatch API call. Carries the HTTP status and the stable problem code from the problem <c>type</c>
/// (<c>/problems/{code}</c>), never a request body, a prompt or a credential.
/// </summary>
public sealed class DispatchClientException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="DispatchClientException"/> class.</summary>
    public DispatchClientException()
        : base("Dispatch request failed.")
    {
        StatusCode = HttpStatusCode.InternalServerError;
        Title = Message;
    }

    /// <summary>Initializes a new instance of the <see cref="DispatchClientException"/> class.</summary>
    /// <param name="message">The failure message.</param>
    public DispatchClientException(string message)
        : base(message)
    {
        StatusCode = HttpStatusCode.InternalServerError;
        Title = message;
    }

    /// <summary>Initializes a new instance of the <see cref="DispatchClientException"/> class.</summary>
    /// <param name="message">The failure message.</param>
    /// <param name="innerException">The cause.</param>
    public DispatchClientException(string message, Exception innerException)
        : base(message, innerException)
    {
        StatusCode = HttpStatusCode.InternalServerError;
        Title = message;
    }

    /// <summary>Initializes a new instance of the <see cref="DispatchClientException"/> class.</summary>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="problemCode">The stable problem code, or null when the response named none.</param>
    /// <param name="title">The problem title.</param>
    /// <param name="detail">The problem detail, or null.</param>
    /// <param name="retryAfter">How long the API asked the caller to wait, or null.</param>
    public DispatchClientException(HttpStatusCode statusCode, string? problemCode, string title, string? detail, TimeSpan? retryAfter)
        : base(problemCode is null ? $"Dispatch request failed with {(int)statusCode}: {title}" : $"Dispatch request failed with {(int)statusCode} ({problemCode}): {title}")
    {
        StatusCode = statusCode;
        ProblemCode = problemCode;
        Title = title;
        Detail = detail;
        RetryAfter = retryAfter;
    }

    /// <summary>Gets the HTTP status code.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>Gets the stable problem code (for example <c>command_not_found</c>), or null when the response named none.</summary>
    public string? ProblemCode { get; }

    /// <summary>Gets the problem title.</summary>
    public string Title { get; }

    /// <summary>Gets the problem detail, or null.</summary>
    public string? Detail { get; }

    /// <summary>Gets how long the API asked the caller to wait, or null.</summary>
    public TimeSpan? RetryAfter { get; }
}
