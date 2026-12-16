using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Indice.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Tests;

public class CategoryRefreshHostedServiceTests
{
    [Fact]
    public async Task ExecuteAsync_SweepsAndSynchronizesOnSchedule_WhileHintsKeepComing() {
        var options = Options.Create(new AgentsOptions());
        options.Value.Discovery.CategoryRefresh.SweepInterval = TimeSpan.FromMilliseconds(200);
        options.Value.Discovery.CategoryRefresh.BatchTimeout = TimeSpan.FromMilliseconds(5);
        var catalog = new RecordingCatalog();
        var services = new ServiceCollection().AddSingleton<ICategoryCatalogService>(catalog).BuildServiceProvider();
        var queue = new CategoryRefreshQueue(options);
        using var service = new CategoryRefreshHostedService(queue, services.GetRequiredService<IServiceScopeFactory>(), options, NullLogger<CategoryRefreshHostedService>.Instance);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        await service.StartAsync(timeout.Token);
        try {
            // Hinted far more often than the sweep interval, which used to postpone the sweep for as long as the hints kept coming.
            while (catalog.FullSyncs < 3) {
                queue.TryEnqueue("Acme");
                await Task.Delay(20, timeout.Token);
            }
        } finally {
            await service.StopAsync(CancellationToken.None);
        }

        Assert.True(catalog.HintedRefreshes > 0);
    }

    private sealed class RecordingCatalog : ICategoryCatalogService
    {
        private int _fullSyncs;
        private int _hintedRefreshes;

        public int FullSyncs => Volatile.Read(ref _fullSyncs);
        public int HintedRefreshes => Volatile.Read(ref _hintedRefreshes);

        public Task<IReadOnlyList<string>> SyncAsync(IReadOnlyCollection<string>? categories, CancellationToken cancellationToken = default) {
            if (categories is null) {
                Interlocked.Increment(ref _fullSyncs);
            }
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        public Task<CategoryRefreshReport> RefreshAsync(IReadOnlyCollection<string>? paths = null, bool force = false, CancellationToken cancellationToken = default) {
            if (paths is not null) {
                Interlocked.Increment(ref _hintedRefreshes);
            }
            return Task.FromResult(new CategoryRefreshReport());
        }

        public Task<ResultSet<KnowledgeCategory>> ListAsync(ListOptions options, string? category = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<KnowledgeCategory?> UpdateAsync(Guid id, string? description, IEnumerable<string>? keywords, bool isLocked, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<KnowledgeCategorySummaries> GetSummariesAsync(string? categoryScope, bool includePrivate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CategoryMatch>> MatchAsync(ReadOnlyMemory<float> queryVector, string? text, string? categoryScope, bool includeScope, bool includePrivate, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
