using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// The hints of the categories of the knowledge base to regenerate, written when documents are ingested and read by
/// <see cref="CategoryRefreshHostedService"/>. Bounded by <see cref="AgentsOptions.CategoryRefreshOptions.QueueCapacity"/>: once full, hints
/// are dropped, which loses nothing, as the categories stay flagged stale until regenerated.
/// </summary>
public sealed class CategoryRefreshQueue
{
    private readonly Channel<string> _channel;

    /// <summary>Creates a new <see cref="CategoryRefreshQueue"/>.</summary>
    public CategoryRefreshQueue(IOptions<AgentsOptions> options) {
        ArgumentNullException.ThrowIfNull(options);
        var capacity = Math.Max(options.Value.Discovery.CategoryRefresh.QueueCapacity, 1);
        _channel = Channel.CreateBounded<string>(new BoundedChannelOptions(capacity) {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    /// <summary>The hints, read by the worker.</summary>
    public ChannelReader<string> Reader => _channel.Reader;

    /// <summary>Hints that the category of <paramref name="path"/> is stale, without waiting; <c>false</c> when the queue is full.</summary>
    public bool TryEnqueue(string path) => !string.IsNullOrWhiteSpace(path) && _channel.Writer.TryWrite(path);
}
