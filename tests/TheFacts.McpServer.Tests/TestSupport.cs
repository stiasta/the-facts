using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TheFacts.McpServer.Models;
using TheFacts.McpServer.Services;

namespace TheFacts.McpServer.Tests;

internal static class TestSupport
{
    public static FactCategory Category(
        string id = "no.test.sample",
        string dataPath = "no/test/sample.json",
        string country = "NO",
        params string[] filters) =>
        new(
            id,
            country,
            $"Category {id}",
            "Test category",
            dataPath,
            [new FactField("amount", "integer", "NOK", "Test amount.")],
            filters.Select(filter => new FactFilter(filter, "string", $"Filter {filter}.")).ToArray());

    public static FactRecord Record(
        string id,
        DateOnly validFrom,
        IReadOnlyDictionary<string, string> dimensions,
        int amount = 1,
        DateOnly? validTo = null)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(new { amount }));
        return new FactRecord(
            id,
            dimensions,
            validFrom,
            validTo,
            document.RootElement.Clone(),
            new FactSource("Test source", "https://example.test/source", null, new DateOnly(2026, 1, 1), "test"));
    }

    public static IConfiguration Configuration(string? repositoryUrl) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FACTS_REPOSITORY_URL"] = repositoryUrl
            })
            .Build();

    public static JsonSerializerOptions WebJsonOptions { get; } = new(JsonSerializerDefaults.Web);
}

internal sealed class InMemoryFactsRepository(
    FactsCatalog catalog,
    IReadOnlyDictionary<string, FactDataset> datasets) : IFactsRepository
{
    public Task<FactsCatalog> GetCatalogAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(catalog);
    }

    public Task<FactDataset> GetDatasetAsync(
        FactCategory category,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(datasets[category.Id]);
    }
}

internal sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync) : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        LastRequest = request;
        return sendAsync(request, cancellationToken);
    }
}
