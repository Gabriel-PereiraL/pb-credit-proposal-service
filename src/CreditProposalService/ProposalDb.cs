using Microsoft.EntityFrameworkCore;

namespace CreditProposalService;

public sealed class ProposalDb(DbContextOptions<ProposalDb> options) : DbContext(options)
{
    public DbSet<Proposal> Proposals => Set<Proposal>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<Proposal>().HasIndex(proposal => proposal.ClienteId).IsUnique();
}
