using System.Text.Json;
using TheFacts.McpServer.Models;
using TheFacts.McpServer.Services;
using Xunit;

namespace TheFacts.McpServer.Tests;

public sealed class LocalFactsRepositoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"the-facts-tests-{Guid.NewGuid():N}");

    public LocalFactsRepositoryTests() => Directory.CreateDirectory(_root);

    [Fact]
    public async Task ReadsCatalogAndMatchingDataset()
    {
        var category = TestSupport.Category();
        WriteJson("catalog.json", new FactsCatalog(1, [category]));
        var dataset = new FactDataset(1, category.Id,
            [TestSupport.Record("record-1", new DateOnly(2025, 1, 1), new Dictionary<string, string>())]);
        WriteJson(category.DataPath, dataset);
        var repository = new LocalFactsRepository(_root);

        var catalog = await repository.GetCatalogAsync(CancellationToken.None);
        var actualDataset = await repository.GetDatasetAsync(catalog.Categories[0], CancellationToken.None);

        Assert.Single(catalog.Categories);
        Assert.Equal("record-1", Assert.Single(actualDataset.Records).Id);
    }

    [Theory]
    [InlineData("../outside.json")]
    [InlineData("no/../outside.json")]
    [InlineData("/outside.json")]
    [InlineData(@"..\outside.json")]
    public async Task RejectsUnsafeDataPaths(string dataPath)
    {
        var category = TestSupport.Category(dataPath: dataPath);
        var repository = new LocalFactsRepository(_root);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            repository.GetDatasetAsync(category, CancellationToken.None));
    }

    [Fact]
    public async Task RejectsRootedWindowsDataPathThatEscapesRepository()
    {
        var category = TestSupport.Category(dataPath: @"C:\outside.json");
        var repository = new LocalFactsRepository(_root);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            repository.GetDatasetAsync(category, CancellationToken.None));
    }

    [Fact]
    public async Task RejectsDatasetWithDifferentCategoryId()
    {
        var category = TestSupport.Category();
        WriteJson(category.DataPath, new FactDataset(1, "other.category", []));

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new LocalFactsRepository(_root).GetDatasetAsync(category, CancellationToken.None));
    }

    [Fact]
    public async Task ReportsMissingDatasetFile()
    {
        var category = TestSupport.Category();
        Directory.CreateDirectory(Path.Combine(_root, "no", "test"));

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            new LocalFactsRepository(_root).GetDatasetAsync(category, CancellationToken.None));
    }

    [Fact]
    public async Task RejectsJsonNullInsteadOfReturningAnEmptyDataset()
    {
        File.WriteAllText(Path.Combine(_root, "catalog.json"), "null");

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new LocalFactsRepository(_root).GetCatalogAsync(CancellationToken.None));
    }

    private void WriteJson<T>(string relativePath, T value)
    {
        var path = Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(value, TestSupport.WebJsonOptions));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
