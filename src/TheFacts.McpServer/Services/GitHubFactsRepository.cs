using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TheFacts.McpServer.Models;

namespace TheFacts.McpServer.Services;

public sealed class GitHubFactsRepository(
    HttpClient httpClient,
    IConfiguration configuration) : IFactsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Uri _baseUri = GetBaseUri(configuration);

    public Task<FactsCatalog> GetCatalogAsync(CancellationToken cancellationToken) =>
        GetJsonAsync<FactsCatalog>("catalog.json", cancellationToken);

    public async Task<FactDataset> GetDatasetAsync(
        FactCategory category,
        CancellationToken cancellationToken)
    {
        ValidateDataPath(category.DataPath);
        var dataset = await GetJsonAsync<FactDataset>(category.DataPath, cancellationToken);
        if (!string.Equals(dataset.CategoryId, category.Id, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Dataset '{category.DataPath}' declares category '{dataset.CategoryId}', not '{category.Id}'.");
        }

        return dataset;
    }

    private async Task<T> GetJsonAsync<T>(string relativePath, CancellationToken cancellationToken)
    {
        var uri = new Uri(_baseUri, relativePath);
        using var response = await httpClient.GetAsync(uri, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException($"GitHub facts file was not found: {uri}");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
            ?? throw new InvalidDataException($"GitHub facts file was empty or invalid JSON: {uri}");
    }

    private static Uri GetBaseUri(IConfiguration configuration)
    {
        var value = configuration["FACTS_REPOSITORY_URL"];
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !uri.AbsolutePath.EndsWith("/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "FACTS_REPOSITORY_URL must be an HTTPS raw-content URL ending in '/'.");
        }

        return uri;
    }

    private static void ValidateDataPath(string dataPath)
    {
        if (string.IsNullOrWhiteSpace(dataPath) ||
            dataPath.StartsWith('/', StringComparison.Ordinal) ||
            dataPath.Contains('\\', StringComparison.Ordinal) ||
            dataPath.Split('/').Any(segment => segment is "" or "." or ".."))
        {
            throw new InvalidDataException($"Invalid category data path: '{dataPath}'.");
        }
    }
}
