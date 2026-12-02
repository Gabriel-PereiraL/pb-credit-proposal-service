using System.Reflection;
using System.Text.Json;
using CreditProposalService;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CreditProposalService.Tests;

public sealed class ProposalConsumerTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Falha_de_ack_sinaliza_recuperacao_sem_reprocessar_proposta()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var calls = 0;
        var services = new ServiceCollection().AddLogging()
            .AddDbContext<ProposalDb>(options => options.UseSqlite(connection))
            .AddScoped<GenerateProposal>(provider => new GenerateProposal(provider.GetRequiredService<ProposalDb>(),
                (_, _) => { calls++; return Task.CompletedTask; }, NullLogger<GenerateProposal>.Instance));
        await using var provider = services.BuildServiceProvider();
        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ProposalDb>().Database.EnsureCreatedAsync();
        var consumer = new ProposalConsumer(new RabbitMq(new ConfigurationBuilder().Build()),
            provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ProposalConsumer>.Instance);
        var channel = DispatchProxy.Create<IChannel, FailingAcknowledgement>();
        var failed = (FailingAcknowledgement)(object)channel;
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var message = new ClienteCadastrado(Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var delivery = new BasicDeliverEventArgs("test", 1, false, RabbitMq.Exchange, "ClienteCadastrado",
            new BasicProperties { MessageId = message.EventId.ToString() }, JsonSerializer.SerializeToUtf8Bytes(message, RabbitMq.Json));

        await consumer.HandleDeliveryAsync(channel, disconnected, delivery, CancellationToken.None);

        Assert.True(disconnected.Task.IsCompletedSuccessfully);
        Assert.Equal(1, calls);
        Assert.Equal(1, failed.AckCalls);
        Assert.Equal(0, failed.NackCalls);
        await using var check = provider.CreateAsyncScope();
        Assert.Equal(1, await check.ServiceProvider.GetRequiredService<ProposalDb>().Proposals.CountAsync());
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task Falha_de_nack_sinaliza_recuperacao_sem_ack_ou_retry()
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var consumer = new ProposalConsumer(new RabbitMq(new ConfigurationBuilder().Build()),
            provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ProposalConsumer>.Instance);
        var channel = DispatchProxy.Create<IChannel, FailingAcknowledgement>();
        var failed = (FailingAcknowledgement)(object)channel;
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delivery = new BasicDeliverEventArgs("test", 1, false, RabbitMq.Exchange, "invalid",
            new BasicProperties { MessageId = "invalid" }, "{"u8.ToArray());

        await consumer.HandleDeliveryAsync(channel, disconnected, delivery, CancellationToken.None);

        Assert.True(disconnected.Task.IsCompletedSuccessfully);
        Assert.Equal(0, failed.AckCalls);
        Assert.Equal(1, failed.NackCalls);
    }

}
