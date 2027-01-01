namespace AgentApi.Services;

public sealed class WrapperChatHandler : DelegatingHandler
{
    public WrapperChatHandler() : base(new HttpClientHandler()) { }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Post && request.RequestUri is { } uri
            && uri.AbsolutePath.EndsWith("/api/chat", StringComparison.Ordinal))
        {
            var builder = new UriBuilder(uri)
            {
                Path = uri.AbsolutePath[..^"/api/chat".Length] + "/api/ollama/chat"
            };
            request.RequestUri = builder.Uri;
        }
        return base.SendAsync(request, cancellationToken);
    }
}
