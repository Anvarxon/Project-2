using System.Net.Http.Headers;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ProxyOptions>(builder.Configuration);
builder.Services.AddHttpClient("proxy")
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

var app = builder.Build();

app.MapGet("/health", () => Results.Text("Strangler Fig Proxy is healthy", "text/plain"));

app.MapMethods("/api/movies/{**catchAll}", ProxyHttpMethods.All, async (
    HttpContext context,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILoggerFactory loggerFactory) =>
{
    var options = ProxyOptions.FromConfiguration(configuration);
    var logger = loggerFactory.CreateLogger("MoviesProxy");
    var targetBaseUrl = ResolveMoviesTarget(options);

    logger.LogInformation(
        "Forwarding {Method} {Path} to {TargetBaseUrl}",
        context.Request.Method,
        context.Request.Path + context.Request.QueryString,
        targetBaseUrl);

    await ForwardAsync(context, httpClientFactory.CreateClient("proxy"), targetBaseUrl);
});

app.MapMethods("/api/events/{**catchAll}", ProxyHttpMethods.All, async (
    HttpContext context,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory) =>
{
    var options = ProxyOptions.FromConfiguration(configuration);
    await ForwardAsync(context, httpClientFactory.CreateClient("proxy"), options.EventsServiceUrl);
});

app.MapMethods("/api/{**catchAll}", ProxyHttpMethods.All, async (
    HttpContext context,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory) =>
{
    var options = ProxyOptions.FromConfiguration(configuration);
    await ForwardAsync(context, httpClientFactory.CreateClient("proxy"), options.MonolithUrl);
});

app.Run();

static string ResolveMoviesTarget(ProxyOptions options)
{
    if (!options.GradualMigration)
    {
        return options.MoviesServiceUrl;
    }

    if (options.MoviesMigrationPercent <= 0)
    {
        return options.MonolithUrl;
    }

    if (options.MoviesMigrationPercent >= 100)
    {
        return options.MoviesServiceUrl;
    }

    var randomValue = RandomNumberGenerator.GetInt32(0, 100);
    return randomValue < options.MoviesMigrationPercent
        ? options.MoviesServiceUrl
        : options.MonolithUrl;
}

static async Task ForwardAsync(HttpContext context, HttpClient httpClient, string targetBaseUrl)
{
    using var requestMessage = CreateProxyHttpRequest(context, targetBaseUrl);
    using var responseMessage = await httpClient.SendAsync(
        requestMessage,
        HttpCompletionOption.ResponseHeadersRead,
        context.RequestAborted);

    context.Response.StatusCode = (int)responseMessage.StatusCode;

    CopyResponseHeaders(context, responseMessage);

    await using var responseStream = await responseMessage.Content.ReadAsStreamAsync(context.RequestAborted);
    await responseStream.CopyToAsync(context.Response.Body, context.RequestAborted);
}

static HttpRequestMessage CreateProxyHttpRequest(HttpContext context, string targetBaseUrl)
{
    var targetUri = new Uri($"{targetBaseUrl.TrimEnd('/')}{context.Request.Path}{context.Request.QueryString}");
    var requestMessage = new HttpRequestMessage(new HttpMethod(context.Request.Method), targetUri);

    if (HttpMethods.IsPost(context.Request.Method) ||
        HttpMethods.IsPut(context.Request.Method) ||
        HttpMethods.IsPatch(context.Request.Method) ||
        HttpMethods.IsDelete(context.Request.Method))
    {
        requestMessage.Content = new StreamContent(context.Request.Body);
    }

    foreach (var header in context.Request.Headers)
    {
        if (string.Equals(header.Key, "Host", StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        if (!requestMessage.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
        {
            requestMessage.Content ??= new ByteArrayContent(Array.Empty<byte>());
            requestMessage.Content.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
        }
    }

    if (requestMessage.Content is not null &&
        !string.IsNullOrWhiteSpace(context.Request.ContentType) &&
        MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var mediaType))
    {
        requestMessage.Content.Headers.ContentType = mediaType;
    }

    return requestMessage;
}

static void CopyResponseHeaders(HttpContext context, HttpResponseMessage responseMessage)
{
    foreach (var header in responseMessage.Headers)
    {
        context.Response.Headers[header.Key] = header.Value.ToArray();
    }

    foreach (var header in responseMessage.Content.Headers)
    {
        context.Response.Headers[header.Key] = header.Value.ToArray();
    }

    context.Response.Headers.Remove("transfer-encoding");
}

internal sealed class ProxyOptions
{
    public string MonolithUrl { get; init; } = "http://localhost:8080";

    public string MoviesServiceUrl { get; init; } = "http://localhost:8081";

    public string EventsServiceUrl { get; init; } = "http://localhost:8082";

    public bool GradualMigration { get; init; } = true;

    public int MoviesMigrationPercent { get; init; } = 0;

    public static ProxyOptions FromConfiguration(IConfiguration configuration)
    {
        var gradualMigrationRaw = configuration["GRADUAL_MIGRATION"];
        var moviesMigrationPercentRaw = configuration["MOVIES_MIGRATION_PERCENT"];

        return new ProxyOptions
        {
            MonolithUrl = configuration["MONOLITH_URL"] ?? "http://localhost:8080",
            MoviesServiceUrl = configuration["MOVIES_SERVICE_URL"] ?? "http://localhost:8081",
            EventsServiceUrl = configuration["EVENTS_SERVICE_URL"] ?? "http://localhost:8082",
            GradualMigration = string.IsNullOrWhiteSpace(gradualMigrationRaw) ||
                !bool.TryParse(gradualMigrationRaw, out var gradualMigration) ||
                gradualMigration,
            MoviesMigrationPercent = int.TryParse(moviesMigrationPercentRaw, out var percent)
                ? Math.Clamp(percent, 0, 100)
                : 0
        };
    }
}

internal static class ProxyHttpMethods
{
    public static readonly string[] All =
    [
        HttpMethods.Get,
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
        HttpMethods.Head,
        HttpMethods.Options
    ];
}
