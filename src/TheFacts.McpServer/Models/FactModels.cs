using System.Text.Json;

namespace TheFacts.McpServer.Models;

public sealed record FactsCatalog(
    int SchemaVersion,
    IReadOnlyList<FactCategory> Categories);

public sealed record FactCategory(
    string Id,
    string Country,
    string Name,
    string Description,
    string DataPath,
    IReadOnlyList<FactField> Fields,
    IReadOnlyList<FactFilter> Filters);

public sealed record FactField(
    string Name,
    string Type,
    string? Unit,
    string Description,
    bool Nullable = false);

public sealed record FactFilter(
    string Name,
    string Type,
    string Description);

public sealed record FactDataset(
    int SchemaVersion,
    string CategoryId,
    IReadOnlyList<FactRecord> Records);

public sealed record FactRecord(
    string Id,
    IReadOnlyDictionary<string, string> Dimensions,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    JsonElement Data,
    FactSource Source);

public sealed record FactSource(
    string Publisher,
    string Url,
    DateOnly? LastUpdated,
    DateOnly VerifiedOn,
    string LicenseStatus);

public sealed record FactQueryResult(
    string CategoryId,
    int TotalMatches,
    int Limit,
    bool Truncated,
    IReadOnlyList<FactRecord> Records);
