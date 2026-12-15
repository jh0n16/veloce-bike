# Regras do Projeto — Oficina Veloce Bike

## Stack e Arquitetura
- **Backend:** C# com ASP.NET Core (Minimal APIs ou Controllers) e Entity Framework Core.
- **Banco de Dados:** SQLite (arquivo local `veloce_bike.db`), facilitando backup e execução sem dependências externas.
- **Frontend:** HTML5, CSS3 e JavaScript puro (ES6+ com `fetch`), servidos diretamente pela pasta `wwwroot` do ASP.NET Core.
- **Restrição de Frontend:** NÃO utilize frameworks ou bundlers (sem React, Vue, Angular, TypeScript, Node.js, npm ou Vite). Mantenha o código limpo, modular e responsivo para desktop (balcão) e tablet (oficina).
- **Rede Local:** Configure o servidor para aceitar conexões na rede local (`http://0.0.0.0:5000`) para acesso simultâneo do PC do balcão e do tablet via Wi-Fi.
- **Idioma:** Toda a interface, mensagens de validação e textos exibidos ao usuário devem estar em Português (Brasil). Código (classes, métodos, variáveis) em português consistente.
- **Padrão de entidades do EF Core:** cada model com relacionamento declara **os dois lados** — a chave estrangeira (`int XxxId`) **e** a propriedade de navegação (`Xxx? Xxx`). Isso é intencional e não gera coluna extra no banco (a navegação é só um ponteiro em memória; a coluna é a FK):
  - Sem a FK, filtrar/ordenar exigiria carregar o objeto inteiro (`Where(p => p.OrdemServicoId == id)`) e definir relacionamentos exigiria a instância em memória; a FK obrigatória como valor também é a convenção recomendada da Microsoft (FK obrigatória + navegação `?`).
  - Sem a navegação, não existiria `Include(...)` — as consultas precisariam de joins manuais.
  - O EF mantém os dois em sincronia automaticamente: ao definir a navegação, ele corrige a FK no `SaveChanges`; ao definir a FK, ele corrige a navegação ao rastrear. Nunca atualize os dois na mão.
  - Exemplo: `Pagamento` tem `OrdemServicoId` + `OrdemServico?`, `UsuarioId` + `Usuario?`. Mantenha o mesmo padrão em todas as models (ex.: `ItemOS`, `AtribuicaoMecanico`, `OrdemServico`).

## Escopo e Fidelidade
- Siga estritamente as regras de negócio definidas em `SPEC.md`.
- Não implemente nenhuma funcionalidade listada na seção "Fora do Escopo da V1" (sem link público de cliente, sem cobrança automática de diária após 30 dias e sem cálculo de comissão).
- Isole as regras de negócio em serviços C# dedicados (ex.: `OrdemServicoService`, `EstoqueService`, `FinanceiroService`) em vez de colocar lógica pesada dentro dos endpoints.

## Fluxo de Trabalho e Testes
- Desenvolva de forma incremental: implemente apenas a etapa solicitada no prompt atual.
- Sempre que criar ou alterar regras de negócio críticas, escreva testes automatizados com **xUnit** (usando SQLite em memória) cobrindo:
  1. Conflito pela última unidade em estoque (prioridade para Serviço Direto ou primeiro Orçamento aprovado).
  2. Trava de desconto (até 10% apenas no Pix/Dinheiro para Atendente; acima disso exige Dono).
  3. Abatimento de sinal de 50% no fechamento da OS.
  4. Ordenação da fila dos mecânicos (Serviços Diretos do dia primeiro, depois Orçamentos aprovados por previsão de entrega).
  5. Estorno automático de peças reservadas ao cancelar uma OS e baixa separada para Perda/Defeito.
- Antes de encerrar qualquer tarefa, execute os testes e valide que a compilação passa sem erros.

## Comandos do Projeto
- **Criar estrutura inicial (se ainda não existir):** `dotnet new sln` + projeto Web API + projeto `xUnit`
- **Restaurar e compilar:** `dotnet build`
- **Rodar servidor local:** `dotnet run --project src/VeloceBike.Api`
- **Rodar testes automatizados:** `dotnet test`