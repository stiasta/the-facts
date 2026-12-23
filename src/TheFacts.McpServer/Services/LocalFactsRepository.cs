using System.Text.Json;
using TheFacts.McpServer.Models;

namespace TheFacts.McpServer.Services;

public sealed class LocalFactsRepository(string rootPath) : IFactsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _rootPath = Path.GetFullPath(rootPath);

    public Task<FactsCatalog> GetCatalogAsync(CancellationToken cancellationToken) =>
        ReadJsonAsync<FactsCatalog>("catalog.json", cancellationToken);

    public async Task<FactDataset> GetDatasetAsync(
        FactCategory category,
        CancellationToken cancellationToken)
    {
        ValidateDataPath(category.DataPath);
        var dataset = await ReadJsonAsync<FactDataset>(category.DataPath, cancellationToken);
        if (!string.Equals(dataset.CategoryId, category.Id, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Dataset '{category.DataPath}' declares category '{dataset.CategoryId}', not '{category.Id}'.");
        }

        return dataset;
    }

    private async Task<T> ReadJsonAsync<T>(string relativePath, CancellationToken cancellationToken)
    {
        ValidateDataPath(relativePath);
        var path = Path.GetFullPath(Path.Combine(_rootPath, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootPrefix = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Facts path escapes the repository root: '{relativePath}'.");
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, cancellationToken)
            ?? throw new InvalidDataException($"Facts file was empty or invalid JSON: '{path}'.");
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
