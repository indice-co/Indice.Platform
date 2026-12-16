using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace Indice.Hosting.Tests;

/// <summary>Hosts using the default Quartz scheduler name share one scheduler per process, so they must not run in parallel.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class DefaultQuartzSchedulerCollection
{
    public const string Name = "Default Quartz scheduler";
}

[Collection(DefaultQuartzSchedulerCollection.Name)]
public class WorkerHostSchedulerNameTests
{
    private const string EverySecondCronExpression = "* * * ? * * *";

    [Fact]
    public async Task Hosts_With_Distinct_SchedulerNames_Run_Independently() {
        var cancellationToken = TestContext.Current.CancellationToken;
        var schedulerNameA = $"TestScheduler-{Guid.NewGuid():N}";
        var schedulerNameB = $"TestScheduler-{Guid.NewGuid():N}";
        using var hostA = BuildHost(schedulerNameA);
        using var hostB = BuildHost(schedulerNameB);
        var counterA = hostA.Services.GetRequiredService<ExecutionCounter>();
        var counterB = hostB.Services.GetRequiredService<ExecutionCounter>();

        try {
            await hostA.StartAsync(cancellationToken);
            await hostB.StartAsync(cancellationToken);

            var schedulerA = await hostA.Services.GetRequiredService<ISchedulerFactory>().GetScheduler(cancellationToken);
            var schedulerB = await hostB.Services.GetRequiredService<ISchedulerFactory>().GetScheduler(cancellationToken);
            Assert.Equal(schedulerNameA, schedulerA.SchedulerName);
            Assert.Equal(schedulerNameB, schedulerB.SchedulerName);
            Assert.NotSame(schedulerA, schedulerB);

            // Both hosts execute the same trigger key, each resolving its own dependencies.
            await WaitUntil(() => counterA.Count >= 1 && counterB.Count >= 1, cancellationToken);

            await hostA.StopAsync(cancellationToken);
            Assert.True(schedulerA.IsShutdown);
            Assert.False(schedulerB.IsShutdown);

            // The remaining host keeps processing work.
            var countB = counterB.Count;
            await WaitUntil(() => counterB.Count > countB, cancellationToken);
        } finally {
            try {
                await hostA.StopAsync(CancellationToken.None);
            } finally {
                await hostB.StopAsync(CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task Host_Without_SchedulerName_Uses_Default_Quartz_Name() {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = BuildHost(schedulerName: null);
        var counter = host.Services.GetRequiredService<ExecutionCounter>();

        IScheduler scheduler;
        try {
            await host.StartAsync(cancellationToken);
            scheduler = await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler(cancellationToken);
            Assert.Equal("QuartzScheduler", scheduler.SchedulerName);
            await WaitUntil(() => counter.Count >= 1, cancellationToken);
        } finally {
            await host.StopAsync(CancellationToken.None);
        }
        Assert.True(scheduler.IsShutdown);
    }

    private static IHost BuildHost(string? schedulerName) =>
        new HostBuilder()
            .ConfigureServices(services => {
                services.AddSingleton<ExecutionCounter>();
                services.AddWorkerHost(options => {
                    options.SchedulerName = schedulerName;
                    options.UseScheduledTaskStoreInMemory();
                })
                .AddJob<CountingTask>()
                .WithScheduleTrigger(EverySecondCronExpression, options => {
                    options.Name = nameof(CountingTask);
                    options.Group = nameof(CountingTask);
                });
            })
            .Build();

    private static async Task WaitUntil(Func<bool> condition, CancellationToken cancellationToken) {
        var timeout = DateTime.UtcNow.AddSeconds(15);
        while (!condition()) {
            Assert.True(DateTime.UtcNow < timeout, "Timed out waiting for the condition to be met.");
            await Task.Delay(100, cancellationToken);
        }
    }

    private sealed class ExecutionCounter
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public void Increment() => Interlocked.Increment(ref _count);
    }

    private sealed class CountingTask(ExecutionCounter counter)
    {
        public Task Process() {
            counter.Increment();
            return Task.CompletedTask;
        }
    }
}
