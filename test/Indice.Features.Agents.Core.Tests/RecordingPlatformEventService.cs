using Indice.Events;

namespace Indice.Features.Agents.Core.Tests;

/// <summary>An <see cref="IPlatformEventService"/> that records the events published instead of handling them.</summary>
internal sealed class RecordingPlatformEventService : IPlatformEventService
{
    public List<IPlatformEvent> Events { get; } = [];

    public Task Publish(IPlatformEvent @event) {
        Events.Add(@event);
        return Task.CompletedTask;
    }
}
