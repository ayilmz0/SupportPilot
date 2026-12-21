using SupportPilot.Application.Common.Interfaces;

namespace SupportPilot.Tests.Integration.Infrastructure;

public sealed class FakeMessagePublisher : IMessagePublisher
{
    public Task PublishAsync<T>(
        T message,
        string routingKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.CompletedTask;
    }
}
