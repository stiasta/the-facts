using TheFacts.McpServer.Services;
using Xunit;

namespace TheFacts.McpServer.Tests;

public sealed class CheckedInFactsTests
{
    [Fact]
    public async Task EveryCatalogCategoryHasAReadableMatchingDataset()
    {
        var repository = new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"));
        var catalog = await repository.GetCatalogAsync(CancellationToken.None);

        Assert.NotEmpty(catalog.Categories);
        foreach (var category in catalog.Categories)
        {
            var dataset = await repository.GetDatasetAsync(category, CancellationToken.None);
            Assert.Equal(category.Id, dataset.CategoryId);
            Assert.NotEmpty(dataset.Records);
        }
    }

    [Fact]
    public async Task EveryMonetaryFieldUsesAmountAndCurrencyProperties()
    {
        var repository = new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"));
        var catalog = await repository.GetCatalogAsync(CancellationToken.None);

        foreach (var category in catalog.Categories)
        {
            var moneyFields = category.Fields.Where(field => field.Type == "money").ToArray();
            if (moneyFields.Length == 0)
            {
                continue;
            }

            var dataset = await repository.GetDatasetAsync(category, CancellationToken.None);
            foreach (var record in dataset.Records)
            {
                foreach (var field in moneyFields)
                {
                    Assert.True(record.Data.TryGetProperty(field.Name, out var value), field.Name);
                    if (value.ValueKind == System.Text.Json.JsonValueKind.Null)
                    {
                        Assert.True(field.Nullable, $"{category.Id}.{field.Name} unexpectedly contains null.");
                        continue;
                    }

                    Assert.Equal(System.Text.Json.JsonValueKind.Object, value.ValueKind);
                    Assert.True(value.TryGetProperty("amount", out var amount));
                    Assert.Equal(System.Text.Json.JsonValueKind.Number, amount.ValueKind);
                    Assert.True(value.TryGetProperty("currency", out var currency));
                    Assert.Equal(System.Text.Json.JsonValueKind.String, currency.ValueKind);
                    Assert.Matches("^[A-Z]{3}$", currency.GetString()!);
                }
            }
        }
    }

    [Fact]
    public async Task TravelDietRatesRetainMidYearAndKnownCoverageBoundaries()
    {
        var category = (await new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"))
            .GetCatalogAsync(CancellationToken.None))
            .Categories.Single(item => item.Id == "no.travel.foreign-diet-rates");
        var result = await new TheFacts.McpServer.Services.FactService(
                new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts")))
            .GetFactsAsync(
                [category.Id],
                new Dictionary<string, string[]> { ["year"] = ["2018"] },
                500,
                CancellationToken.None);

        using var document = System.Text.Json.JsonDocument.Parse(result);
        var records = document.RootElement[0].GetProperty("records");
        Assert.Contains(records.EnumerateArray(), record =>
            record.GetProperty("validFrom").GetString() == "2018-01-01" &&
            record.GetProperty("validTo").GetString() == "2018-06-21");
        Assert.Contains(records.EnumerateArray(), record =>
            record.GetProperty("validFrom").GetString() == "2018-06-22" &&
            record.GetProperty("validTo").GetString() == "2018-12-31");
    }

    [Fact]
    public async Task TravelDietRatesIncludeVerifiedGovernmentPdfYears()
    {
        var repository = new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"));
        var category = (await repository.GetCatalogAsync(CancellationToken.None))
            .Categories.Single(item => item.Id == "no.travel.foreign-diet-rates");
        var dataset = await repository.GetDatasetAsync(category, CancellationToken.None);
        var coveredYears = dataset.Records
            .Select(record => record.Dimensions["year"])
            .ToHashSet();

        Assert.Contains("2004", coveredYears);
        Assert.Contains("2005", coveredYears);
        Assert.Contains("2009", coveredYears);
        Assert.Contains("2010", coveredYears);
        Assert.Contains("2013", coveredYears);
        Assert.Contains("2014", coveredYears);
        Assert.Contains("2015", coveredYears);
        Assert.DoesNotContain("2006", coveredYears);
        Assert.DoesNotContain("2007", coveredYears);
        Assert.DoesNotContain("2008", coveredYears);
    }

    [Fact]
    public async Task TravelDietRatesIncludeLatestVerifiedArchiveYears()
    {
        var repository = new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"));
        var category = (await repository.GetCatalogAsync(CancellationToken.None))
            .Categories.Single(item => item.Id == "no.travel.foreign-diet-rates");
        var dataset = await repository.GetDatasetAsync(category, CancellationToken.None);
        var coveredYears = dataset.Records
            .Select(record => record.Dimensions["year"])
            .ToHashSet();

        Assert.Contains("2016", coveredYears);
        Assert.Contains("2017", coveredYears);
        Assert.Contains("2018", coveredYears);
        Assert.Contains("2019", coveredYears);
    }

    [Fact]
    public async Task TrinnskattHistoryPreservesBracketsAndRegionalRate()
    {
        var repository = new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"));
        var category = (await repository.GetCatalogAsync(CancellationToken.None))
            .Categories.Single(item => item.Id == "no.tax.trinnskatt");
        var dataset = await repository.GetDatasetAsync(category, CancellationToken.None);

        Assert.Equal(49, dataset.Records.Count);
        Assert.Equal(4, dataset.Records.Count(record => record.Dimensions["year"] == "2016"));
        Assert.Equal(5, dataset.Records.Count(record => record.Dimensions["year"] == "2026"));

        var regionalBracket = dataset.Records.Single(record =>
            record.Dimensions["year"] == "2016" && record.Dimensions["tier"] == "3");
        Assert.Equal(10.7, regionalBracket.Data.GetProperty("ratePercent").GetDouble());
        Assert.Equal(8.7, regionalBracket.Data.GetProperty("regionalRatePercent").GetDouble());
        Assert.Equal(
            "Finnmark og Nord-Troms",
            regionalBracket.Data.GetProperty("regionalException").GetString());

        var finalBracket = dataset.Records.Single(record =>
            record.Dimensions["year"] == "2026" && record.Dimensions["tier"] == "5");
        Assert.Equal(1_467_201, finalBracket.Data.GetProperty("incomeFromNok").GetInt32());
        Assert.Equal(17.8, finalBracket.Data.GetProperty("ratePercent").GetDouble());
        Assert.Equal(
            "from-and-including",
            finalBracket.Data.GetProperty("incomeRangeQualifier").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, finalBracket.Data.GetProperty("incomeToNok").ValueKind);
    }
}
