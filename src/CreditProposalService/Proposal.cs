namespace CreditProposalService;

public sealed class Proposal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClienteId { get; set; }
    public int Score { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record ClienteCadastrado(Guid EventId, int Version, Guid ClienteId, DateTimeOffset OccurredAt);
public sealed record PropostaGerada(Guid EventId, int Version, Guid PropostaId, Guid ClienteId,
    int Score, string Status, DateTimeOffset OccurredAt);
