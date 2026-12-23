using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using ModelContextProtocol.Server;
using TheFacts.McpServer.Models;
using TheFacts.McpServer.Services;
using TheFacts.McpServer.Tools;
using Xunit;

namespace TheFacts.McpServer.Tests;

public sealed class FactToolsTests
{
    [Fact]
    public void ExposesDocumentedMcpTools()
    {
        Assert.NotNull(typeof(FactTools).GetCustomAttribute<McpServerToolTypeAttribute>());
        var tools = typeof(FactTools)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null)
            .ToArray();

        Assert.Equal(
            ["DetailCategory", "GetFact", "ListCategories"],
            tools.Select(method => method.Name).Order(StringComparer.Ordinal));
        Assert.All(tools, method =>
        {
            Assert.False(string.IsNullOrWhiteSpace(method.GetCustomAttribute<DescriptionAttribute>()?.Description));
            Assert.All(
                method.GetParameters().Where(parameter => parameter.ParameterType != typeof(CancellationToken)),
                parameter => Assert.False(
                    string.IsNullOrWhiteSpace(parameter.GetCustomAttribute<DescriptionAttribute>()?.Description)));
        });
    }

    [Fact]
    public async Task ExposesCategoryDiscoveryDetailsAndFactQueries()
    {
        var category = TestSupport.Category(filters: ["year"]);
        var record = TestSupport.Record(
            "record-2025",
            new DateOnly(2025, 1, 1),
            new Dictionary<string, string> { ["year"] = "2025" });
        var repository = new InMemoryFactsRepository(
            new FactsCatalog(1, [category]),
            new Dictionary<string, FactDataset>
            {
                [category.Id] = new FactDataset(1, category.Id, [record]),
            });
        var tools = new FactTools(new FactService(repository));

        var listed = JsonSerializer.Deserialize<FactCategory[]>(
            await tools.ListCategories("NO"),
            TestSupport.WebJsonOptions)!;
        var detailed = JsonSerializer.Deserialize<FactCategory[]>(
            await tools.DetailCategory([category.Id]),
            TestSupport.WebJsonOptions)!;
        var queried = JsonSerializer.Deserialize<FactQueryResult[]>(
            await tools.GetFact(
                [category.Id],
                new Dictionary<string, string[]> { ["year"] = ["2025"] },
                limit: 1),
            TestSupport.WebJsonOptions)!;

        Assert.Equal(category.Id, Assert.Single(listed).Id);
        Assert.Equal("year", Assert.Single(Assert.Single(detailed).Filters).Name);
        Assert.Equal("record-2025", Assert.Single(Assert.Single(queried).Records).Id);
    }
}
