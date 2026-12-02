using CreditProposalService;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CreditProposalService.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseConstraintsTests
{
    [Fact]
    public async Task Banco_rejeita_chave_de_negocio_duplicada_com_outro_id()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProposalDb>().UseSqlite(connection).Options;
        var key = Guid.NewGuid();
        var first = new Proposal { ClienteId = key };
        var second = new Proposal { ClienteId = key };
        Assert.NotEqual(first.Id, second.Id);
        await using (var db = new ProposalDb(options))
        {
            await db.Database.EnsureCreatedAsync();
            db.Add(first);
            await db.SaveChangesAsync();
        }
        await using (var db = new ProposalDb(options))
        {
            db.Add(second);
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(2067, Assert.IsType<SqliteException>(exception.InnerException).SqliteExtendedErrorCode);
        }
        await using var check = new ProposalDb(options);
        Assert.Equal(1, await check.Set<Proposal>().CountAsync());
    }
}
