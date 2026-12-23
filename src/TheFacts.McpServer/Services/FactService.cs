using System.Text.Json;
using TheFacts.McpServer.Models;

namespace TheFacts.McpServer.Services;

public sealed class FactService(IFactsRepository repository)
{
    private static readonly JsonSerializerOptions OutputOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public async Task<string> ListCategoriesAsync(
        string? countryCode,
        CancellationToken cancellationToken)
    {
        var catalog = await repository.GetCatalogAsync(cancellationToken);
        var categories = catalog.Categories
            .Where(category => string.IsNullOrWhiteSpace(countryCode) ||
                string.Equals(category.Country, countryCode, StringComparison.OrdinalIgnoreCase))
            .OrderBy(category => category.Id, StringComparer.Ordinal)
            .ToArray();

        return JsonSerializer.Serialize(categories, OutputOptions);
    }

    public async Task<string> DetailCategoriesAsync(
        IReadOnlyList<string> categoryIds,
        CancellationToken cancellationToken)
    {
        ValidateCategoryIds(categoryIds);
        var catalog = await repository.GetCatalogAsync(cancellationToken);
        var categories = ResolveCategories(catalog, categoryIds);
        return JsonSerializer.Serialize(categories, OutputOptions);
    }

    public async Task<string> GetFactsAsync(
        IReadOnlyList<string> categoryIds,
        IReadOnlyDictionary<string, string[]>? filters,
        int limit,
        CancellationToken cancellationToken)
    {
        ValidateCategoryIds(categoryIds);
        if (limit is < 1 or > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be between 1 and 500.");
        }

        var catalog = await repository.GetCatalogAsync(cancellationToken);
        var categories = ResolveCategories(catalog, categoryIds);
        var results = new List<FactQueryResult>(categories.Count);

        foreach (var category in categories)
        {
            ValidateFilters(category, filters);
            var dataset = await repository.GetDatasetAsync(category, cancellationToken);
            var matches = dataset.Records
                .Where(record => Matches(record, filters))
                .OrderBy(record => record.ValidFrom)
                .ToArray();
            results.Add(new FactQueryResult(
                category.Id,
                matches.Length,
                limit,
                matches.Length > limit,
                matches.Take(limit).ToArray()));
        }

        return JsonSerializer.Serialize(results, OutputOptions);
    }

    private static IReadOnlyList<FactCategory> ResolveCategories(
        FactsCatalog catalog,
        IReadOnlyList<string> categoryIds)
    {
        var byId = catalog.Categories.ToDictionary(category => category.Id, StringComparer.Ordinal);
        return categoryIds.Select(id =>
        {
            if (!byId.TryGetValue(id, out var category))
            {
                throw new KeyNotFoundException($"Unknown fact category '{id}'.");
            }

            return category;
        }).ToArray();
    }

    private static bool Matches(
        FactRecord record,
        IReadOnlyDictionary<string, string[]>? filters)
    {
        if (filters is null)
        {
            return true;
        }

        return filters.All(filter => record.Dimensions.Any(dimension =>
            string.Equals(dimension.Key, filter.Key, StringComparison.OrdinalIgnoreCase) &&
            filter.Value.Contains(dimension.Value, StringComparer.OrdinalIgnoreCase)));
    }

    private static void ValidateFilters(
        FactCategory category,
        IReadOnlyDictionary<string, string[]>? filters)
    {
        if (filters is null)
        {
            return;
        }

        var supportedFilters = category.Filters
            .Select(filter => filter.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unsupported = filters.Keys.Where(key => !supportedFilters.Contains(key)).ToArray();
        if (unsupported.Length > 0)
        {
            throw new ArgumentException(
                $"Category '{category.Id}' does not support filter(s): {string.Join(", ", unsupported)}.");
        }

        if (filters.Any(filter => filter.Value is null || filter.Value.Length == 0))
        {
            throw new ArgumentException("Each filter must contain at least one value.");
        }
    }

    private static void ValidateCategoryIds(IReadOnlyList<string> categoryIds)
    {
        if (categoryIds.Count == 0 || categoryIds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Provide at least one non-empty category ID.", nameof(categoryIds));
        }

        if (categoryIds.Distinct(StringComparer.Ordinal).Count() != categoryIds.Count)
        {
            throw new ArgumentException("Category IDs must not contain duplicates.", nameof(categoryIds));
        }
    }
}
