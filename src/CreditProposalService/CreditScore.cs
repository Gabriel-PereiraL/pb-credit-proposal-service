using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace CreditProposalService;

public static class CreditScore
{
    public static int Calculate(Guid clienteId)
    {
        if (clienteId == Guid.Empty) throw new ArgumentException("Cliente inválido.", nameof(clienteId));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(clienteId.ToString("D")));
        return (int)(BinaryPrimitives.ReadUInt32BigEndian(hash) % 1001);
    }

    public static string StatusFor(int score)
    {
        if (score is < 0 or > 1000) throw new ArgumentOutOfRangeException(nameof(score));
        return score <= 100 ? "Negado" : "Aprovado";
    }
}
