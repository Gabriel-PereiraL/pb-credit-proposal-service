using System.Text.Json;
using RabbitMQ.Client;

namespace CreditProposalService;

public sealed class RabbitMq(IConfiguration configuration)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true
    };
    public const string Exchange = "pb.events";
    public const string DeadExchange = "pb.deadletters";
    public const string ProposalQueue = "pb.proposals";
    public const string CardQueue = "pb.cards";

    public Task<IConnection> ConnectAsync(CancellationToken cancellationToken) => new ConnectionFactory
    {
        HostName = configuration["RabbitMq:Host"] ?? "localhost",
        Port = configuration.GetValue("RabbitMq:Port", 5672),
        UserName = configuration["RabbitMq:Username"] ?? "pb_local",
        Password = configuration["RabbitMq:Password"] ?? "pb_local",
        AutomaticRecoveryEnabled = false,
        RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
    }.CreateConnectionAsync(cancellationToken);

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(DeadExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        foreach (var (queue, key) in new[] { (ProposalQueue, "ClienteCadastrado"), (CardQueue, "PropostaGerada") })
        {
            await channel.QueueDeclareAsync(queue + ".dlq", durable: true, exclusive: false, autoDelete: false,
                cancellationToken: cancellationToken);
            await channel.QueueBindAsync(queue + ".dlq", DeadExchange, queue, cancellationToken: cancellationToken);
            await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
                arguments: new Dictionary<string, object?>
                {
                    ["x-dead-letter-exchange"] = DeadExchange,
                    ["x-dead-letter-routing-key"] = queue
                }, cancellationToken: cancellationToken);
            await channel.QueueBindAsync(queue, Exchange, key, cancellationToken: cancellationToken);
        }
    }

    public async Task PublishAsync<T>(string routingKey, Guid eventId, T message, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await using var connection = await ConnectAsync(timeout.Token);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), timeout.Token);
        await DeclareAsync(channel, timeout.Token);
        await channel.BasicPublishAsync(Exchange, routingKey, mandatory: true,
            basicProperties: new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                Type = routingKey,
                MessageId = eventId.ToString()
            }, body: JsonSerializer.SerializeToUtf8Bytes(message, Json), cancellationToken: timeout.Token);
    }
}
