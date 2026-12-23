using TheFacts.McpServer.Models;

namespace TheFacts.McpServer.Services;

public interface IFactsRepository
{
    Task<FactsCatalog> GetCatalogAsync(CancellationToken cancellationToken);

    Task<FactDataset> GetDatasetAsync(
        FactCategory category,
        CancellationToken cancellationToken);
}
