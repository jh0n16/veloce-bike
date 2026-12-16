# 🚲 Oficina Veloce Bike

Sistema web para gerenciar o fluxo completo de serviços e estoque de uma loja e oficina de bicicletas, substituindo fichas de papel e planilhas manuais.

## O que o sistema faz

- **Cadastros:** clientes (com WhatsApp), bicicletas e peças (com entrada de mercadoria e controle de preços de custo/venda).
- **Ordens de Serviço (OS):** abertura em 3 tipos — *Serviço Direto*, *Para Orçamento* e *Retorno em Garantia* — com fluxo de status completo (avaliação, aprovação do cliente, execução, pausa por imprevisto, pronta para retirada e encerramento), itens de peças e mão de obra, checklist de retirada e envio de mensagens via WhatsApp (`wa.me`).
- **Fila da oficina:** interface simplificada para tablet/celular na bancada, com prioridade automática (Serviço Direto do dia primeiro, depois orçamentos aprovados por previsão de entrega).
- **Controle de estoque:** reserva de peças na abertura da OS, baixa no encerramento, estorno no cancelamento e baixa separada por perda/defeito.
- **Financeiro:** descontos (até 10% no Pix/Dinheiro para o Atendente; acima disso só o Dono), sinal de encomenda de 50%, formas de pagamento e encerramento somente com pagamento total.
- **Relatórios gerenciais (painel do Dono):** faturamento e descontos por forma de pagamento, prejuízos e garantias, produtividade dos mecânicos e dinheiro parado.
- **Perfis de acesso:** Dono (acesso total), Atendente (balcão) e Mecânicos (fila e execução) — com login individual, sessão por cookie e troca de senha.

## Tecnologias

| Camada | Tecnologia |
|---|---|
| Backend | C# com ASP.NET Core (Minimal APIs/Controllers) — .NET 10 |
| ORM / Banco | Entity Framework Core com SQLite (arquivo local `veloce_bike.db`) |
| Frontend | HTML5, CSS3 e JavaScript puro (ES6+ com `fetch`) — sem frameworks ou bundlers |
| Testes | xUnit (incluindo testes de integração HTTP com `Microsoft.AspNetCore.Mvc.Testing`) |
| Rede | Servidor escutando em `0.0.0.0:5000` para acesso simultâneo do PC do balcão e do tablet via Wi-Fi |

## Como baixar e iniciar

### Requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Git

### Passo a passo

```bash
# 1. Baixar o repositório
git clone <url-do-repositorio>
cd VeloceBike

# 2. Restaurar dependências e compilar
dotnet build

# 3. Rodar os testes automatizados (opcional, mas recomendado)
dotnet test

# 4. Iniciar o servidor
dotnet run --project src/VeloceBike.Api
```

Após iniciar, abra no navegador:

- **Balcão (desktop):** [http://localhost:5000](http://localhost:5000)
- **Tablet/celular na oficina (via Wi-Fi):** `http://<ip-do-pc>:5000` (o servidor aceita conexões na rede local)

> O banco de dados SQLite é criado automaticamente na primeira execução, já com dados de exemplo (seed).

### Usuários de exemplo (seed)

| Usuário | Perfil | Senha |
|---|---|---|
| `Dono` | Dono | `1234` |
| `Atendente` | Atendente | `1234` |
| `Mecanico 1` | Mecânico | `1234` |
| `Mecanico 2` | Mecânico | `1234` |
| `Mecanico 3` | Mecânico | `1234` |

> ⚠️ Altere as senhas após o primeiro acesso (o sistema possui a opção "Alterar senha" no cabeçalho).

## Estrutura do projeto

```
VeloceBike/
├── VeloceBike.slnx          # Solução .NET
├── SPEC.md                  # Especificação funcional do sistema
├── PLAN.md                  # Plano de desenvolvimento por etapas
├── AGENTS.md                # Regras do projeto
├── src/
│   └── VeloceBike.Api/      # Aplicação web (API + front-end em wwwroot/)
│       ├── Controllers/     # Endpoints da API
│       ├── Servicos/        # Regras de negócio
│       ├── Dtos/            # Modelos de requisição/resposta
│       ├── Excecoes/        # Exceções personalizadas
│       └── wwwroot/         # Front-end (index.html, css/, js/)
└── tests/
    └── VeloceBike.Tests/    # Testes automatizados xUnit
```

## Comandos úteis

| Comando | Descrição |
|---|---|
| `dotnet build` | Compila o projeto |
| `dotnet test` | Executa os testes automatizados |
| `dotnet run --project src/VeloceBike.Api` | Inicia o servidor |

---

> 🤖 **Observação:** todo este sistema foi criado utilizando um agente de IA, para fins de estudo.
