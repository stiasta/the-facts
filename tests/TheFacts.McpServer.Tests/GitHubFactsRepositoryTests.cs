using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TheFacts.McpServer.Models;
using TheFacts.McpServer.Services;
using Xunit;

namespace TheFacts.McpServer.Tests;

public sealed class GitHubFactsRepositoryTests
{
    private const string BaseUrl = "https://raw.example.test/facts/";

    [Fact]
    public async Task ReadsCatalogFromConfiguredRawContentUrl()
    {
        var expected = new FactsCatalog(1, [TestSupport.Category()]);
        var handler = RespondWith(HttpStatusCode.OK, expected);
        var repository = CreateRepository(handler);

        var catalog = await repository.GetCatalogAsync(CancellationToken.None);

        Assert.Equal(expected.SchemaVersion, catalog.SchemaVersion);
        Assert.Equal(
            expected.Categories.Select(category => category.Id),
            catalog.Categories.Select(category => category.Id));
        Assert.Equal(new Uri($"{BaseUrl}catalog.json"), handler.LastRequest!.RequestUri);
    }

    [Fact]
    public async Task ReadsDatasetAndValidatesItsCategoryId()
    {
        var category = TestSupport.Category();
        var expected = new FactDataset(1, category.Id, []);
        var handler = RespondWith(HttpStatusCode.OK, expected);
        var repository = CreateRepository(handler);

        var dataset = await repository.GetDatasetAsync(category, CancellationToken.None);

        Assert.Equal(expected.SchemaVersion, dataset.SchemaVersion);
        Assert.Equal(expected.CategoryId, dataset.CategoryId);
        Assert.Equal(
            expected.Records.Select(record => record.Id),
            dataset.Records.Select(record => record.Id));
        Assert.Equal(new Uri($"{BaseUrl}{category.DataPath}"), handler.LastRequest!.RequestUri);
    }

    [Fact]
    public async Task ReportsMissingRemoteFileAsFileNotFound()
    {
        var repository = CreateRepository(RespondWith(HttpStatusCode.NotFound, new { }));

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            repository.GetCatalogAsync(CancellationToken.None));
    }

    [Fact]
    public async Task PropagatesOtherHttpFailures()
    {
        var repository = CreateRepository(RespondWith(HttpStatusCode.ServiceUnavailable, new { }));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            repository.GetCatalogAsync(CancellationToken.None));
    }

    [Fact]
    public async Task RejectsRemoteDatasetWithDifferentCategoryId()
    {
        var category = TestSupport.Category();
        var repository = CreateRepository(RespondWith(
            HttpStatusCode.OK,
            new FactDataset(1, "different.category", [])));

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            repository.GetDatasetAsync(category, CancellationToken.None));
    }

    [Fact]
    public async Task RejectsUnsafeDatasetPathBeforeSendingRequest()
    {
        var handler = RespondWith(HttpStatusCode.OK, new FactDataset(1, "any", []));
        var repository = CreateRepository(handler);
        var category = TestSupport.Category(dataPath: "../outside.json");

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            repository.GetDatasetAsync(category, CancellationToken.None));
        Assert.Null(handler.LastRequest);
    }

    [Theory]
    [InlineData("http://raw.example.test/facts/")]
    [InlineData("https://raw.example.test/facts")]
    [InlineData("relative/path/")]
    [InlineData("")]
    public void RequiresAbsoluteHttpsBaseUrlEndingInSlash(string? repositoryUrl)
    {
        using var client = new HttpClient(new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));

        Assert.Throws<InvalidOperationException>(() =>
            new GitHubFactsRepository(client, TestSupport.Configuration(repositoryUrl)));
    }

    [Fact]
    public async Task RejectsJsonNullInsteadOfReturningAnEmptyCatalog()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create<FactsCatalog?>(null),
            }));
        var repository = CreateRepository(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            repository.GetCatalogAsync(CancellationToken.None));
    }

    private static GitHubFactsRepository CreateRepository(StubHttpMessageHandler handler) =>
        new(new HttpClient(handler), TestSupport.Configuration(BaseUrl));

    private static StubHttpMessageHandler RespondWith<T>(HttpStatusCode statusCode, T body) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = JsonContent.Create(body, options: TestSupport.WebJsonOptions),
        }));
}
