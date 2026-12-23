using System.ComponentModel;
using ModelContextProtocol.Server;
using TheFacts.McpServer.Services;

namespace TheFacts.McpServer.Tools;

[McpServerToolType]
public sealed class FactTools(FactService facts)
{
    [McpServerTool, Description("Lists available fact categories, optionally filtered by ISO 3166-1 alpha-2 country code.")]
    public Task<string> ListCategories(
        [Description("Country code such as NO. Omit to list all countries.")] string? countryCode = null,
        CancellationToken cancellationToken = default) =>
        facts.ListCategoriesAsync(countryCode, cancellationToken);

    [McpServerTool, Description("Returns category descriptions, payload fields, and supported filters for one or more category IDs.")]
    public Task<string> DetailCategory(
        [Description("One or more stable category IDs returned by list_categories.")] string[] categoryIds,
        CancellationToken cancellationToken = default) =>
        facts.DetailCategoriesAsync(categoryIds, cancellationToken);

    [McpServerTool, Description("Fetches fact records for one or more category IDs. Filter names must be supported by every requested category; use detail_category to inspect them first.")]
    public Task<string> GetFact(
        [Description("One or more stable category IDs returned by list_categories.")] string[] categoryIds,
        [Description("Optional filter values, for example {\"year\":[\"2024\",\"2025\"]}. Filter names are defined by detail_category.")] Dictionary<string, string[]>? filters = null,
        [Description("Maximum records returned per category (1-500).")] int limit = 100,
        CancellationToken cancellationToken = default) =>
        facts.GetFactsAsync(categoryIds, filters, limit, cancellationToken);
}
