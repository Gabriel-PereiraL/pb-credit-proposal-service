# Proposta de crédito

Consome `ClienteCadastrado`, simula score, persiste proposta e publica `PropostaGerada`.

Tecnologias: ASP.NET Core/.NET 10, EF Core, SQLite, RabbitMQ.Client e xUnit.

## Execução

A solução completa requer os três repositórios irmãos e Docker Compose v2 com containers Linux. Consulte o [procedimento central](https://github.com/Gabriel-PereiraL/pb-customer-service#execução-completa). O Compose está no serviço de clientes.

Para executar individualmente, com SDK .NET 10 e RabbitMQ disponível:

```sh
dotnet run --project src/CreditProposalService --urls http://localhost:5082
dotnet build -c Release
dotnet test -c Release
```

## Endpoint

`GET /api/v1/propostas/{clienteId}`

Retorna 200 com proposta ou 404 se ainda não houver resultado local.

## Configuração

| Variável | Padrão fora do Docker |
|---|---|
| `Database__Path` | `data/proposals.db` |
| `RabbitMq__Host` | `localhost` |
| `RabbitMq__Port` | `5672` |
| `RabbitMq__Username` | `pb_local` |
| `RabbitMq__Password` | `pb_local` |
| `ASPNETCORE_URLS` | Definido pela execução |

O caminho SQLite é relativo ao diretório de execução. O Compose usa volume próprio em `/data`. Credenciais padrão são descartáveis para uso local.

## Decisões e hipóteses

- Uma proposta por cliente, protegida por índice único.
- Score simulado: SHA-256 do identificador do cliente no formato `D`; primeiros quatro bytes interpretados como inteiro sem sinal big-endian, módulo 1001. Não representa modelo de risco financeiro.
- 0–100: negado; 101–1000: aprovado. Não existem reavaliações neste escopo.
- Numa reentrega, reutiliza a proposta persistida e republica o resultado com a mesma identidade. O ack da entrada ocorre depois da publicação confirmada.
- Retry: tentativa inicial e três retentativas em 1, 2 e 4 segundos. Contrato inválido segue diretamente à DLQ; demais exceções recebem tentativas limitadas.
- Fila `pb.proposals`; DLQ `pb.proposals.dlq`.

## Mensageria e testes

O consumidor usa ack manual, prefetch 1 e um escopo de dependências por tentativa. O retry cobre o processamento; falhas de ack/nack sinalizam a recriação da conexão, sem repetir o processamento dentro do mesmo callback. Campos obrigatórios ausentes no JSON são rejeitados. Reconecta após desconexão, com intervalo de três segundos. O contador de tentativas é local à entrega e reinicia após queda do processo. A mensagem rejeitada sem requeue é encaminhada pelo DLX à DLQ.

Os [contratos e a topologia](https://github.com/Gabriel-PereiraL/pb-customer-service/blob/main/docs/contratos.md) e o [roteiro manual](https://github.com/Gabriel-PereiraL/pb-customer-service/blob/main/docs/verificacao-manual.md) ficam centralizados. A suíte contém testes unitários e de integração local com SQLite em memória, identificados pela categoria Integration. As falhas de ack/nack são simuladas com recursos nativos do .NET, sem broker. Testes automatizados não substituem a verificação do broker real.

## Limitações

Sem outbox ou inbox dedicada. A idempotência protege os registros locais por chaves de negócio, sem promessa de transporte exatamente uma vez. A mensagem de cadastro não recebe ack antes de a publicação da proposta ser confirmada; uma reentrega permite retomar essa etapa. Esgotamento exige replay da DLQ. O cadastro inicial ainda possui janela entre commit e publicação, descrita no serviço de clientes.

SQLite e `EnsureCreated` simplificam a execução, mas não fornecem estratégia de evolução de schema ou escala horizontal. Não há autenticação nem infraestrutura de produção. Falhas permanentes não classificadas especificamente também recebem as tentativas limitadas antes da DLQ.
