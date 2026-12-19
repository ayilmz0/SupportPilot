using NSubstitute;
using RabbitMQ.Client;
using SupportPilot.Worker.Messaging;

namespace SupportPilot.Tests.Worker.Messaging;

public sealed class TicketEventMessageAcknowledgerTests
{
    private readonly ITicketEventMessageAcknowledger _acknowledger =
        new TicketEventMessageAcknowledger();

    [Fact]
    public async Task AcknowledgeAsync_CallsBasicAckAsync()
    {
        var channel = Substitute.For<IChannel>();
        using var cts = new CancellationTokenSource();

        await _acknowledger.AcknowledgeAsync(
            channel,
            deliveryTag: 10,
            cts.Token);

        await channel.Received(1).BasicAckAsync(
            10,
            multiple: false,
            cancellationToken: cts.Token);
    }

    [Fact]
    public async Task RejectAsync_WithRequeueFalse_CallsBasicNackAsync()
    {
        var channel = Substitute.For<IChannel>();
        using var cts = new CancellationTokenSource();

        await _acknowledger.RejectAsync(
            channel,
            deliveryTag: 20,
            requeue: false,
            cts.Token);

        await channel.Received(1).BasicNackAsync(
            20,
            multiple: false,
            requeue: false,
            cancellationToken: cts.Token);
    }

    [Fact]
    public async Task RejectAsync_WithRequeueTrue_CallsBasicNackAsync()
    {
        var channel = Substitute.For<IChannel>();
        using var cts = new CancellationTokenSource();

        await _acknowledger.RejectAsync(
            channel,
            deliveryTag: 30,
            requeue: true,
            cts.Token);

        await channel.Received(1).BasicNackAsync(
            30,
            multiple: false,
            requeue: true,
            cancellationToken: cts.Token);
    }
}
