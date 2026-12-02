using CreditProposalService;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CreditProposalService.Tests;

[Trait("Category", "Integration")]
public sealed class GenerateProposalTests
{
    [Fact]
    public async Task Primeira_entrega_persiste_e_publica_o_mesmo_resultado()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ProposalDb(new DbContextOptionsBuilder<ProposalDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        PropostaGerada? published = null;
        var handler = new GenerateProposal(db, (message, _) => { published = message; return Task.CompletedTask; }, NullLogger<GenerateProposal>.Instance);
        var input = new ClienteCadastrado(Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow);

        await handler.HandleAsync(input, CancellationToken.None);

        var saved = await db.Proposals.AsNoTracking().SingleAsync();
        Assert.Equal(new PropostaGerada(saved.Id, 1, saved.Id, saved.ClienteId, saved.Score, saved.Status, saved.CriadoEm), published);
        Assert.Equal(CreditScore.Calculate(input.ClienteId), saved.Score);
    }

    [Fact]
    public async Task Reentrega_em_novo_escopo_republica_sem_criar_outra_proposta()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProposalDb>().UseSqlite(connection).Options;
        var messages = new List<PropostaGerada>();
        var input = new ClienteCadastrado(Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow);
        foreach (var eventId in new[] { input.EventId, Guid.NewGuid() })
        {
            await using var db = new ProposalDb(options);
            await db.Database.EnsureCreatedAsync();
            var handler = new GenerateProposal(db, (message, _) => { messages.Add(message); return Task.CompletedTask; }, NullLogger<GenerateProposal>.Instance);
            await handler.HandleAsync(input with { EventId = eventId }, CancellationToken.None);
        }

        await using var check = new ProposalDb(options);
        Assert.Equal(1, await check.Proposals.CountAsync());
        Assert.Equal(2, messages.Count);
        Assert.Equal(messages[0], messages[1]);
    }

    [Fact]
    public async Task Falha_de_publicacao_e_propagada_sem_desfazer_proposta()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProposalDb>().UseSqlite(connection).Options;
        await using (var db = new ProposalDb(options))
        {
            await db.Database.EnsureCreatedAsync();
            var handler = new GenerateProposal(db, (_, _) => Task.FromException(new IOException("Publicação indisponível")), NullLogger<GenerateProposal>.Instance);
            await Assert.ThrowsAsync<IOException>(() => handler.HandleAsync(
                new ClienteCadastrado(Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow), CancellationToken.None));
        }
        await using var check = new ProposalDb(options);
        Assert.Equal(1, await check.Proposals.CountAsync());
    }

    [Fact]
    public async Task Retentativa_apos_falha_de_publicacao_preserva_identidade_e_resultado()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProposalDb>().UseSqlite(connection).Options;
        var input = new ClienteCadastrado(Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var messages = new List<PropostaGerada>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var db = new ProposalDb(options);
            await db.Database.EnsureCreatedAsync();
            var shouldFail = attempt == 0;
            var handler = new GenerateProposal(db, (message, _) =>
            {
                messages.Add(message);
                return shouldFail ? Task.FromException(new IOException("Falha antes da confirmação")) : Task.CompletedTask;
            }, NullLogger<GenerateProposal>.Instance);
            if (shouldFail) await Assert.ThrowsAsync<IOException>(() => handler.HandleAsync(input, CancellationToken.None));
            else await handler.HandleAsync(input, CancellationToken.None);
        }

        await using var check = new ProposalDb(options);
        Assert.Equal(1, await check.Proposals.CountAsync());
        Assert.Equal(2, messages.Count);
        Assert.Equal(messages[0], messages[1]);
    }
}
