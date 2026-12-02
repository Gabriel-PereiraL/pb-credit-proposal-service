using CreditProposalService;

namespace CreditProposalService.Tests;

public sealed class CreditScoreTests
{
    [Theory]
    [InlineData(0, "Negado")]
    [InlineData(100, "Negado")]
    [InlineData(101, "Aprovado")]
    [InlineData(500, "Aprovado")]
    [InlineData(501, "Aprovado")]
    [InlineData(1000, "Aprovado")]
    public void Classificacao_respeita_fronteiras(int score, string expected)
        => Assert.Equal(expected, CreditScore.StatusFor(score));

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void Score_fora_da_faixa_e_rejeitado(int score)
        => Assert.Throws<ArgumentOutOfRangeException>(() => CreditScore.StatusFor(score));

    [Fact]
    public void Simulacao_e_estavel_para_o_mesmo_cliente()
    {
        var id = Guid.Parse("10000000-0000-0000-0000-000000000001");
        Assert.Equal(CreditScore.Calculate(id), CreditScore.Calculate(id));
        Assert.InRange(CreditScore.Calculate(id), 0, 1000);
    }

    [Fact]
    public void Cliente_vazio_nao_pode_receber_score()
        => Assert.Throws<ArgumentException>(() => CreditScore.Calculate(Guid.Empty));
}
