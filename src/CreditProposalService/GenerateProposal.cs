using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CreditProposalService;

public sealed class GenerateProposal(ProposalDb db, RabbitMq rabbit, ILogger<GenerateProposal> logger)
{
    public async Task HandleAsync(ClienteCadastrado message, CancellationToken cancellationToken)
    {
        if (message.Version != 1 || message.EventId == Guid.Empty || message.ClienteId == Guid.Empty)
            throw new InvalidDataException("Contrato ClienteCadastrado inválido ou incompatível.");
        var proposal = await db.Proposals.SingleOrDefaultAsync(x => x.ClienteId == message.ClienteId, cancellationToken);
        if (proposal is null)
        {
            var score = CreditScore.Calculate(message.ClienteId);
            proposal = new Proposal { ClienteId = message.ClienteId, Score = score, Status = CreditScore.StatusFor(score) };
            db.Proposals.Add(proposal);
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
            {
                db.ChangeTracker.Clear();
                proposal = await db.Proposals.SingleAsync(x => x.ClienteId == message.ClienteId, cancellationToken);
            }
        }
        await rabbit.PublishAsync("PropostaGerada", proposal.Id,
            new PropostaGerada(proposal.Id, 1, proposal.Id, proposal.ClienteId, proposal.Score, proposal.Status, proposal.CriadoEm),
            cancellationToken);
        logger.LogInformation("Proposta {PropostaId} do cliente {ClienteId} publicada com score {Score}",
            proposal.Id, proposal.ClienteId, proposal.Score);
    }
}
