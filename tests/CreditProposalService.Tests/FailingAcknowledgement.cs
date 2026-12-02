using System.Reflection;
using RabbitMQ.Client;

namespace CreditProposalService.Tests;

public class FailingAcknowledgement : DispatchProxy
{
    public int AckCalls { get; private set; }
    public int NackCalls { get; private set; }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method?.Name == nameof(IChannel.BasicAckAsync)) AckCalls++;
        else if (method?.Name == nameof(IChannel.BasicNackAsync)) NackCalls++;
        else throw new NotSupportedException(method?.Name);
        var failure = new IOException("Conexão interrompida no envio da confirmação");
        return method.ReturnType == typeof(ValueTask)
            ? (object)ValueTask.FromException(failure) : Task.FromException(failure);
    }
}
