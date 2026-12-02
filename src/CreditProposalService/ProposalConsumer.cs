using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CreditProposalService;

public sealed class ProposalConsumer(RabbitMq rabbit, IServiceScopeFactory scopes, ILogger<ProposalConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await rabbit.ConnectAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await RabbitMq.DeclareAsync(channel, stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);
                var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) => { disconnected.TrySetResult(); return Task.CompletedTask; };
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        for (var attempt = 0; ; attempt++)
                        {
                            try
                            {
                                var message = JsonSerializer.Deserialize<ClienteCadastrado>(delivery.Body.Span, RabbitMq.Json)
                                    ?? throw new InvalidDataException("Evento vazio.");
                                await using var scope = scopes.CreateAsyncScope();
                                await scope.ServiceProvider.GetRequiredService<GenerateProposal>().HandleAsync(message, stoppingToken);
                                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
                                logger.LogInformation("Evento {MessageId} processado", delivery.BasicProperties.MessageId);
                                break;
                            }
                            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
                            catch (Exception ex) when (ex is JsonException or InvalidDataException or ArgumentException)
                            {
                                logger.LogWarning(ex, "Evento {MessageId} inválido; encaminhando para DLQ", delivery.BasicProperties.MessageId);
                                await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                                break;
                            }
                            catch (Exception ex)
                            {
                                if (attempt == 3)
                                {
                                    logger.LogError(ex, "Evento {MessageId} falhou após 4 tentativas; encaminhando para DLQ", delivery.BasicProperties.MessageId);
                                    await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                                    break;
                                }
                                logger.LogWarning(ex, "Retry {Attempt} do evento {MessageId}", attempt + 1, delivery.BasicProperties.MessageId);
                                await Task.Delay(TimeSpan.FromSeconds(1 << attempt), stoppingToken);
                            }
                        }
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Conexão interrompida; entrega sem ack poderá ser reenviada");
                        disconnected.TrySetResult();
                    }
                };
                await channel.BasicConsumeAsync(RabbitMq.ProposalQueue, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
                logger.LogInformation("Consumindo {Queue}", RabbitMq.ProposalQueue);
                await disconnected.Task.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Consumidor desconectado; reconectando em 3 segundos"); }
            try { await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
