namespace DynaDocs.Tests.Map;

/// <summary>The page's side of <c>dydo map</c>: plain HTTP requests to the served URL, through no proxy.</summary>
internal sealed class MapBrowser(Uri url) : IDisposable
{
    private readonly HttpClient _http = new(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(30) };

    public Uri Url { get; } = url;

    public Task<Answer> Get(string path) => Send(HttpMethod.Get, path);

    public async Task<Answer> Send(HttpMethod method, string path, string? host = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(Url, path));
        if (host != null)
            request.Headers.Host = host;
        using var response = await _http.SendAsync(request);
        return new Answer(response.StatusCode, response.Content.Headers.ContentType?.MediaType,
            await response.Content.ReadAsStringAsync());
    }

    public Task<Answer> Graph(string project = LinearJson.ProjectId) => Get($"/api/graph?project={project}");

    public Task<Answer> Saved(string project = LinearJson.ProjectId) => Get($"/api/saved?project={project}");

    public void Dispose() => _http.Dispose();
}
