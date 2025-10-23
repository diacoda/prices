using Serilog;

public static class HttpClientExtensions
{
    public static IHttpClientBuilder AddHttpClientWithDefault(this IServiceCollection services, IConfiguration config,
        string name, string configKey, string defaultUrl)
    {
        var url = config[configKey] ?? defaultUrl;
        if (config[configKey] == null)
        {
            Log.Warning("{ClientName} URL not set. Using default: {Url}", name, url);
        }

        return services.AddHttpClient(name, client => client.BaseAddress = new Uri(url));
    }
}