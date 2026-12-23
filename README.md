# OrderFlow

[![CI](https://github.com/DanielMeirelesSi/orderflow/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/DanielMeirelesSi/orderflow/actions/workflows/ci.yml)

O OrderFlow é uma aplicação web de catálogo e reservas de estoque, construída como um monólito modular com ASP.NET Core, React, TypeScript e PostgreSQL.

Cadastre produtos com SKU único, registre entradas de estoque, acompanhe os saldos e confirme ou cancele reservas. A interface exibe o histórico de reservas e movimentações de cada produto. O ciclo de pedidos e os pagamentos fazem parte da evolução do projeto.

## Como rodar localmente

Você precisa de Git, PowerShell 7 e Docker com Docker Compose v2 e um engine Linux em execução. Execute os comandos abaixo na raiz do repositório.

```powershell
# Execute a primeira linha apenas se ainda não houver um .env.
./scripts/Initialize-Local.ps1
./scripts/Start-InventoryPreview.ps1
```

Abra a [interface web](http://localhost:8081). Crie um produto, clique em **Manage stock** e registre a entrada de cinco unidades. Reserve duas e cancele a reserva. Em seguida, reserve três e confirme. O saldo final esperado é **2 físicas, 0 reservadas e 2 disponíveis**. A lista de movimentações registra as cinco operações.

A API expõe [OpenAPI](http://localhost:5081/openapi/v1.json) e [readiness](http://localhost:5081/health/ready). A prévia usa o schema `inventory_preview` no PostgreSQL local de testes, na porta 55433. Os dados são descartáveis.

```powershell
# Reinicie com as imagens já construídas.
./scripts/Start-InventoryPreview.ps1 -SkipBuild

# Pare os contêineres da prévia.
./scripts/Start-InventoryPreview.ps1 -Stop
```

## Arquitetura e decisões

```text
React → servidor web Node.js → API ASP.NET Core → Catalog e Inventory → PostgreSQL
```

- **Catalog** gerencia produtos e usa uma restrição única no PostgreSQL para impedir SKUs duplicados, inclusive em cadastros simultâneos.
- **Inventory** gerencia saldos, reservas e movimentações. Quando duas requisições disputam a última unidade, a atualização condicional do saldo permite que apenas uma reserve o estoque. Saldo, reserva, movimentação e resposta idempotente são gravados na mesma transação.
- **Retentativas** usam o cabeçalho `Idempotency-Key`. Repetir a mesma operação com a mesma chave devolve a resposta original. Reutilizar a chave com dados diferentes devolve HTTP 409. A interface guarda a operação pendente na sessão da aba para recuperar o resultado após uma falha de rede.

Os módulos compartilham o PostgreSQL e mantêm seus próprios contextos e históricos de migração. As migrações são explícitas, e o readiness verifica se o schema esperado está disponível. Consulte a [arquitetura](docs/architecture.md) e a [decisão sobre transações do Inventory](docs/adr/0003-inventory-atomic-transactions.md).

## Exemplo de API

Com a prévia em execução, cadastre um produto pela API e registre a entrada de cinco unidades.

```powershell
$api = 'http://localhost:5081/api'
$sku = 'KEY-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$productBody = @{ sku = $sku; name = 'Teclado mecânico'; price = 199.90 } | ConvertTo-Json
$product = Invoke-RestMethod "$api/products" -Method Post -ContentType 'application/json' -Body $productBody

$receiptBody = @{ quantity = 5 } | ConvertTo-Json
$headers = @{ 'Idempotency-Key' = [Guid]::NewGuid().ToString('N') }
Invoke-RestMethod "$api/inventory/products/$($product.id)/receipts" -Method Post -ContentType 'application/json' -Headers $headers -Body $receiptBody
Invoke-RestMethod "$api/inventory/products/$($product.id)"
```

Repetir a solicitação de entrada com a mesma chave e o mesmo corpo mantém o saldo em cinco unidades. O [relatório do Inventory](docs/inventory-verification.md#try-it-manually) também contém exemplos de reserva e cancelamento.

## Desenvolvimento e testes

Para executar os verificadores localmente, use .NET SDK **10.0.404**, Node.js **24.23.0**, npm **11.21.3** e PowerShell 7. Com o `.env` criado, execute os comandos abaixo na raiz.

```powershell
docker compose --profile test up -d --wait db-test
. ./scripts/Set-LocalEnvironment.ps1
./scripts/Verify-Backend.ps1
./scripts/Verify-Frontend.ps1
```

As quatro suítes somaram **149 testes aprovados** na validação do Inventory.

| Suíte | Testes | O que verifica |
| --- | ---: | --- |
| Regras de domínio | 44 | Validação de produtos, quantidades e transições de reserva |
| Integração HTTP com PostgreSQL real | 71 | Migrações, concorrência, idempotência e rollback |
| Interface React com HTTP simulado | 27 | Formulários, estados da interface e recuperação de falhas |
| Servidor HTTP Node.js | 7 | Arquivos estáticos e encaminhamento de requisições pelo proxy |

O GitHub Actions executa os mesmos verificadores no Linux. O check **CI / Required** exige sucesso de Backend e Frontend. Veja a [CI após a integração do Inventory](https://github.com/DanielMeirelesSi/orderflow/actions/runs/51349138478) e o [relatório de verificação](docs/inventory-verification.md#actual-checks-and-coverage).

<details>
<summary>Ambiente de desenvolvimento com dados persistentes</summary>

Com o `.env` criado, suba o banco de desenvolvimento, construa as imagens e aplique as migrações antes de iniciar a aplicação.

```powershell
docker compose up -d --wait db-dev
docker compose build api web
docker compose run --rm --no-deps api --migrate
docker compose up -d --wait api web
```

Acesse a [aplicação](http://localhost:8080) e o [OpenAPI](http://localhost:5080/openapi/v1.json). O PostgreSQL de desenvolvimento usa a porta 55432 e mantém os dados em um volume. Para parar os serviços preservando os dados, use `docker compose stop api web db-dev`.

Para trabalhar com recarga automática, pare os contêineres da API e da web com `docker compose stop api web`. Com o banco iniciado e migrado, inicie a API com os comandos abaixo.

```powershell
. ./scripts/Use-Toolchain.ps1
. ./scripts/Set-LocalEnvironment.ps1
dotnet restore OrderFlow.slnx --locked-mode --configfile NuGet.Config
dotnet watch --project src/OrderFlow.Api run
```

Em outro terminal, inicie a interface web.

```powershell
. ./scripts/Use-Toolchain.ps1 -SkipDotnet
Set-Location apps/web
npm ci --ignore-scripts --no-audit --no-fund
npm run dev
```

O [Vite](http://127.0.0.1:5173) encaminha as chamadas da API para a porta 5080. Consulte a [documentação de arquitetura](docs/architecture.md) e a [decisão sobre isolamento de bancos](docs/adr/0002-postgresql-test-isolation.md).

</details>

## Licença

[MIT](LICENSE) · DanielMeirelesSi
