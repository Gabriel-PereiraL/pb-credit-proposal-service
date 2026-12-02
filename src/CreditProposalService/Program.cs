using CreditProposalService;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var databasePath = builder.Configuration["Database:Path"] ?? "data/proposals.db";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
builder.Services.AddDbContext<ProposalDb>(options => options.UseSqlite(new SqliteConnectionStringBuilder
    { DataSource = databasePath, DefaultTimeout = 5 }.ToString()));
builder.Services.AddSingleton<RabbitMq>();
builder.Services.AddScoped<GenerateProposal>(services => new GenerateProposal(
    services.GetRequiredService<ProposalDb>(),
    (message, cancellationToken) => services.GetRequiredService<RabbitMq>()
        .PublishAsync("PropostaGerada", message.EventId, message, cancellationToken),
    services.GetRequiredService<ILogger<GenerateProposal>>()));
builder.Services.AddHostedService<ProposalConsumer>();
var app = builder.Build();
using (var scope = app.Services.CreateScope()) scope.ServiceProvider.GetRequiredService<ProposalDb>().Database.EnsureCreated();
app.MapGet("/api/v1/propostas/{clienteId:guid}", async Task<IResult> (Guid clienteId, ProposalDb db, CancellationToken cancellationToken) =>
    await db.Proposals.AsNoTracking().SingleOrDefaultAsync(x => x.ClienteId == clienteId, cancellationToken) is { } proposal
        ? Results.Ok(proposal) : Results.NotFound());
app.Run();
