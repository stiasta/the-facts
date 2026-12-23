using System.Text.Json;
using TheFacts.McpServer.Models;
using TheFacts.McpServer.Services;
using Xunit;

namespace TheFacts.McpServer.Tests;

public sealed class FactServiceTests
{
    private static readonly FactCategory NoCategory = TestSupport.Category(
        filters: ["year", "region"]);

    private static readonly FactCategory SeCategory = TestSupport.Category(
        id: "se.test.sample",
        dataPath: "se/test/sample.json",
        country: "SE",
        filters: ["year", "region"]);

    private static readonly FactRecord[] SampleRecords =
    [
        TestSupport.Record("later", new DateOnly(2022, 1, 1),
            new Dictionary<string, string> { ["year"] = "2022", ["region"] = "South" }),
        TestSupport.Record("first", new DateOnly(2020, 1, 1),
            new Dictionary<string, string> { ["year"] = "2020", ["region"] = "North" }),
        TestSupport.Record("middle", new DateOnly(2021, 1, 1),
            new Dictionary<string, string> { ["year"] = "2021", ["region"] = "North" }),
    ];

    private static FactService CreateService() =>
        new(new InMemoryFactsRepository(
            new FactsCatalog(1, [SeCategory, NoCategory]),
            new Dictionary<string, FactDataset>
            {
                [NoCategory.Id] = new FactDataset(1, NoCategory.Id, SampleRecords),
                [SeCategory.Id] = new FactDataset(1, SeCategory.Id, SampleRecords),
            }));

    [Fact]
    public async Task ListCategoriesReturnsAllSortedAndFiltersCountryWithoutCaseSensitivity()
    {
        var service = CreateService();

        var all = JsonSerializer.Deserialize<FactCategory[]>(
            await service.ListCategoriesAsync(null, CancellationToken.None),
            TestSupport.WebJsonOptions)!;
        var norwegian = JsonSerializer.Deserialize<FactCategory[]>(
            await service.ListCategoriesAsync("no", CancellationToken.None),
            TestSupport.WebJsonOptions)!;

        Assert.Equal(["no.test.sample", "se.test.sample"], all.Select(category => category.Id));
        Assert.Equal(["no.test.sample"], norwegian.Select(category => category.Id));
    }

    [Fact]
    public async Task DetailCategoriesReturnsRequestedCategoriesInRequestOrder()
    {
        var service = CreateService();

        var result = JsonSerializer.Deserialize<FactCategory[]>(
            await service.DetailCategoriesAsync(
                ["se.test.sample", "no.test.sample"],
                CancellationToken.None),
            TestSupport.WebJsonOptions)!;

        Assert.Equal(["se.test.sample", "no.test.sample"], result.Select(category => category.Id));
        Assert.Equal(["year", "region"], result[1].Filters.Select(filter => filter.Name));
    }

    [Fact]
    public async Task DetailCategoriesRejectsUnknownEmptyAndDuplicateIds()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.DetailCategoriesAsync(["missing"], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.DetailCategoriesAsync([], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.DetailCategoriesAsync([" "], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.DetailCategoriesAsync(["no.test.sample", "no.test.sample"], CancellationToken.None));
    }

    [Fact]
    public async Task GetFactsReturnsRecordsOrderedByEffectiveDate()
    {
        var result = await GetResultsAsync(filters: null, limit: 100);

        Assert.Equal(3, result.TotalMatches);
        Assert.Equal(["first", "middle", "later"], result.Records.Select(record => record.Id));
        Assert.False(result.Truncated);
    }

    [Fact]
    public async Task GetFactsCombinesFiltersAndSupportsMultipleValuesAndCaseInsensitiveNames()
    {
        var result = await GetResultsAsync(
            new Dictionary<string, string[]>
            {
                ["YEAR"] = ["2020", "2021"],
                ["Region"] = ["north"],
            },
            limit: 100);

        Assert.Equal(["first", "middle"], result.Records.Select(record => record.Id));
    }

    [Fact]
    public async Task GetFactsReportsTotalMatchesAndTruncatesAtRequestedLimit()
    {
        var result = await GetResultsAsync(filters: null, limit: 2);

        Assert.Equal(3, result.TotalMatches);
        Assert.Equal(2, result.Limit);
        Assert.True(result.Truncated);
        Assert.Equal(["first", "middle"], result.Records.Select(record => record.Id));
    }

    [Fact]
    public async Task GetFactsIsNotTruncatedWhenMatchesEqualLimit()
    {
        var result = await GetResultsAsync(
            new Dictionary<string, string[]> { ["year"] = ["2020", "2021"] },
            limit: 2);

        Assert.Equal(2, result.TotalMatches);
        Assert.False(result.Truncated);
    }

    [Fact]
    public async Task GetFactsAcceptsMaximumLimitAndReturnsOneResultPerCategory()
    {
        var json = await CreateService().GetFactsAsync(
            ["se.test.sample", "no.test.sample"],
            null,
            500,
            CancellationToken.None);
        var results = JsonSerializer.Deserialize<FactQueryResult[]>(json, TestSupport.WebJsonOptions)!;

        Assert.Equal(["se.test.sample", "no.test.sample"], results.Select(result => result.CategoryId));
        Assert.All(results, result =>
        {
            Assert.Equal(500, result.Limit);
            Assert.Equal(3, result.TotalMatches);
            Assert.False(result.Truncated);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(501)]
    public async Task GetFactsRejectsLimitsOutsideSupportedRange(int limit)
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.GetFactsAsync(["no.test.sample"], null, limit, CancellationToken.None));
    }

    [Fact]
    public async Task GetFactsRejectsUnknownCategoriesFiltersAndEmptyFilterValues()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.GetFactsAsync(["missing"], null, 100, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetFactsAsync(
                ["no.test.sample"],
                new Dictionary<string, string[]> { ["unknown"] = ["value"] },
                100,
                CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetFactsAsync(
                ["no.test.sample"],
                new Dictionary<string, string[]> { ["year"] = [] },
                100,
                CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetFactsAsync(
                ["no.test.sample"],
                new Dictionary<string, string[]> { ["year"] = null! },
                100,
                CancellationToken.None));
    }

    [Fact]
    public async Task GetFactsRejectsEmptyAndDuplicateCategoryIds()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetFactsAsync([], null, 100, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetFactsAsync(["no.test.sample", ""], null, 100, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetFactsAsync(
                ["no.test.sample", "no.test.sample"],
                null,
                100,
                CancellationToken.None));
    }

    private static async Task<FactQueryResult> GetResultsAsync(
        IReadOnlyDictionary<string, string[]>? filters,
        int limit)
    {
        var json = await CreateService().GetFactsAsync(
            ["no.test.sample"],
            filters,
            limit,
            CancellationToken.None);
        return JsonSerializer.Deserialize<FactQueryResult[]>(json, TestSupport.WebJsonOptions)![0];
    }
}
