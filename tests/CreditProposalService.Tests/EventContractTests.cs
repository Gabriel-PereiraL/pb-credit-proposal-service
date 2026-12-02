using System.Text.Json;
using CreditProposalService;

namespace CreditProposalService.Tests;

[Trait("Category", "Unit")]
public sealed class EventContractTests
{
    [Theory]
    [InlineData("eventId")]
    [InlineData("version")]
    [InlineData("clienteId")]
    [InlineData("occurredAt")]
    public void Campo_obrigatorio_ausente_e_rejeitado(string field)
    {
        var message = new ClienteCadastrado(Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var json = JsonSerializer.SerializeToNode(message, RabbitMq.Json)!.AsObject();
        Assert.True(json.Remove(field));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ClienteCadastrado>(json.ToJsonString(), RabbitMq.Json));
    }
}
