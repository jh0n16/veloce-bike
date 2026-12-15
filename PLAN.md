# PLANO DE IMPLEMENTACAO — Oficina Veloce Bike (MVP)

## 1. Stack Tecnológica Recomendada

- **Backend:** ASP.NET Core Web API (.NET 10) com Minimal APIs
- **Banco de Dados:** SQLite (arquivo `veloce_bike.db`) via Entity Framework Core
- **Frontend:** HTML5, CSS3 e JavaScript puro (ES6+) servidos da pasta `wwwroot`
- **Autenticação:** Cookie de sessão + tabela `Usuario` (senha em hash SHA-256), sem provedor externo na V1
- **Rede:** Kestrel ouvindo em `http://0.0.0.0:5000` para acesso local Wi-Fi
- **Testes:** xUnit com SQLite em memória
- **Ferramentas:** `dotnet new`, `dotnet build`, `dotnet test` — tudo gratuito e rodando localmente

## 2. Modelagem de Entidades (EF Core)

### Entidades Principais

1. **Usuario** — perfis de acesso (Dono, Atendente, Mecânico)
   - Id, Nome, Senha (hash rápido), Perfil, Ativo

2. **Peca** — cadastro de peças no estoque
   - Id, Nome, Marca, PrecoCusto, PrecoVenda, QuantidadeTotal, QuantidadeReservada, EstoqueMinimo

3. **Bicicleta** — dados da bicicleta na OS
   - Id, Marca, Modelo, Cor, DataEntrada

4. **Cliente** — cadastro de cliente
   - Id, NomeCompleto, TelefoneWhatsApp

5. **StatusOS** — enum dos status da OS
   - Aguardando Avaliacao, Aguardando Aprovacao, PausadaImprevisto, EmExecucao, ProntaParaRetirada, Encerrada, Cancelada

6. **TipoOS** — tipo de OS
   - ServicoDireto, ParaOrcamento, RetornoGarantia

7. **OrdemServico** — Ordem de Serviço (número sequencial, dados cliente/bike, itens, financeiro)
   - Id, NumeroOS (sequencial automático), DataHoraEntrada, Tipo, Status, ClienteId, BikeId, PrevisaoEntrega (data + turno), RelatoCliente, Acessorios (texto), Desconto, ValorTotal, UsuarioId (responsável), DataHoraStatus

8. **ItemOS** — itens da OS (peças e serviços)
   - Id, OrdemServicoId, Tipo (Peca/Servico), Descricao, Quantidade, ValorUnitario, UsuarioId

9. **Pagamento** — registro de pagamentos recebidos
   - Id, OrdemServicoId, FormaPix/Dinheiro/CartaoDebito/CartaoCredito, ValorPago, DataHora, UsuarioId

10. **MovimentacaoEstoque** — movimentações de estoque (reserva, baixa, devolução, perda)
    - Id, PecaId, Tipo (Reserva/Baixa/Devolucao/Perda), Quantidade, Motivo, UsuarioId, DataHora

11. **AtribuicaoMecanico** — mecânico responsável pela OS
    - Id, OrdemServicoId, UsuarioId, DataAtribuicao

### Relacionamentos Principais

- **Usuario ↔ OrdemServico**: um usuário cria/atribui muitas Ordens de Serviço (Foreign Key)
- **Cliente ↔ OrdemServico**: um cliente tem muitas Ordens de Serviço
- **Bicicleta ↔ OrdemServico**: uma Bicicleta tem muitas Ordens de Serviço (retornos garantia)
- **OrdemServico ↔ ItemOS**: uma OS tem muitos itens (um-para-muitos)
- **Peca ↔ MovimentacaoEstoque**: uma Peca tem muitas movimentações
- **Peca ↔ ItemOS (reserva)**: Pecas reservadas em itens de OS do tipo ServicoDireto ou Orcamento Aprovado
- **OrdemServico ↔ Pagamento**: uma OS tem um ou mais Pagamentos

## 3. Plano de Implementação (6 Etapas Testáveis)

### Etapa 1 — Cadastro e Estoque (Fundação)

- [x] Criar projeto SOLUTION e projetos (Web API + xUnit)
- [x] Modelar entidades: Usuario, Peca, Cliente, Bicicleta, StatusOS, TipoOS
- [x] Configurar EF Core com SQLite (`veloce_bike.db`)
- [x] **Testes xUnit (escrever primeiro):** cadastro de Peca com estoque minimo; alteração de preço pelo Dono; verificação de alerta "Itens para Comprar" quando qty ≤ estoque_minimo
- [x] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [x] Implementar CRUD básico de Pecas (cadastro, entrada de mercadoria, alteração de preços)
- [x] Implementar cadastro de Clientes e Bicicletas
- [x] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 2 — Modelo de Ordem de Serviço

- [x] Modelar entidades: OrdemServico, TipoOS, StatusOS, ItemOS, AtribuicaoMecanico
- [x] **Testes xUnit (escrever primeiro):** criação de OS Serviço Direto com itens; criação de OS Para Orcamento sem valor; vinculação OS-RetornoGarantia a OS anterior; numeração sequencial; flow de status transition
- [x] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [x] Implementar criação de OS das 3 tipos: Serviço Direto, Para Orcamento, Retorno em Garantia
- [x] Implementar status da OS com fluxo: Aguardando Avaliacao → Aguardando Aprovação → (Pausada Imprevisto ou Em Execução) → Pronta para Retirada → Encerrada/Cancelada
- [x] Implementar numeração sequencial automática da OS
- [x] Implementar dados da OS: cliente, bicicleta, previsão de entrega (data + turno), relato do cliente
- [x] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 3 — Fila de Prioridade e Descontos

- [x] **Testes xUnit (escrever primeiro):** disputa pela ultima unidade em estoque (prioridade Serviço Direto → primeiro orçamento aprovado); trava de desconto: desconto só em Pix/Dinheiro para todos os perfis, Atendente ≤10%, acima de 10% exige Dono, qualquer desconto em Cartão → regra violada; ordenação da fila (só EmExecucao; SD com previsão ≤ hoje primeiro por hora de entrada; orçamentos aprovados por previsão; Garantia no fim)
- [x] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [x] Implementar regra de fila: só OS EmExecucao entram; Prioridade 1 = Serviço Direto com previsão hoje ou atrasada (por hora de entrada, SD futura não aparece); Prioridade 2 = Orcamentos Aprovados por previsão de entrega próxima; Retorno em Garantia no fim da fila (por previsão)
- [x] Implementar trava de desconto: desconto permitido somente em Pix/Dinheiro para todos os perfis; Atendente até 10%; acima de 10% exige Dono; Cartão (Débito/Crédito) sempre bloqueia desconto; percentual 0–100 editável até Encerrada/Cancelada
- [x] Implementar cálculo de valor total da OS com desconto
- [x] Implementar reserva de peças na criação de Serviço Direto e na aprovação de orçamento (sem preempção: quem reservou fica com a peça)
- [x] Implementar formas de pagamento no financeiro da OS (entidade Pagamento; só registrar — encerrar OS e baixa de estoque ficam na Etapa 4)
- [x] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 4 — Fechamento, Sinal e Estoque

- [x] **Testes xUnit (escrever primeiro):** sinal 50% abatido no fechamento; cancelamento OS devolve Pecas ao estoque; Peca defeituosa baixa separada e remove da OS sem cobrar; estorno automático ao cancelar; conflito ultima unidade (Serviço Direto bloqueia orçamento)
- [x] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [x] Implementar sinal de 50% em Orcamento Aprovado que exige peça fora de estoque
- [x] Implementar abort/estorno automático de Pecas reservadas ao cancelar OS
- [x] Implementar baixa definitiva de Pecas quando OS é encerrada e paga
- [x] Implementar baixa separada Perda/Defeito ao registrar Peca avariada (sem cobrar cliente)
- [x] Implementar devolução de Pecas ao cancelar OS
- [x] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 5 — Relatórios e Alertas

- [ ] **Testes xUnit (escrever primeiro):** faturamento período por forma de pagamento; descontos totais; contagem OS garantia; produtividade por mecânico; valor dinheiro parado; alerta bike parada >7dias
- [ ] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [ ] Implementar relatório Faturamento e Descontos (separado MaoObra vs Pecas, total por forma de pagamento, soma descontos período)
- [ ] Implementar relatório Prejuizos e Garantias (lista custo Pecas defeituosas, contagem OS RetornoGarantia)
- [ ] Implementar relatório Produtividade e Dinheiro Parado (OS encerradas por Mecânico, valor em orcamentos aguardando, valor em Bicicletas prontas > 7 dias)
- [ ] Implementar alerta "Bicicleta Parada": OS em ProntaParaRetirada há mais de 7 dias
- [ ] Implementar alerta Estoque Crítico (já criado na Etapa 1, agora integrado)
- [ ] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 6 — Front-end da Aplicação

> Esta é a **única** etapa do plano com menções a front-end. As demais etapas tratam exclusivamente de backend (regras de negócio, API e testes xUnit). O **sistema de login** é a única parte desta etapa desenvolvida em backend, seguindo TDD.

- [ ] **Testes xUnit (escrever primeiro):** autenticação com credenciais válidas (senha SHA-256 do seed); senha errada, usuário inexistente ou inativo → exceção; troca de senha só aceita a última senha utilizada; senha atual errada → exceção; nova senha com menos de 4 caracteres ou igual à atual → exceção
- [ ] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [ ] Implementar `AutenticacaoService`: valida nome + senha (hash SHA-256) contra a tabela `Usuario`, bloqueia inativos e implementa `TrocarSenhaAsync` (confere a senha atual, aplica as regras da nova senha e grava o novo hash)
- [ ] Implementar exceções do login: `ExcecaoCredenciaisInvalidas` (herda de `ExcecaoVeloceBike` → HTTP 401 no `MiddlewareTratamentoErros`) para falha de autenticação; senha atual errada na troca → `ExcecaoNaoAutorizado` (403 — assim o front exibe o erro sem deslogar o usuário); nova senha inválida → `ExcecaoRegraDeNegocio` (400)
- [ ] Implementar cookie de sessão (ASP.NET Core Cookie Authentication, sem provedor externo) com endpoints `POST /api/autenticacao/login`, `POST /api/autenticacao/logout`, `GET /api/autenticacao/usuario-atual` e `PUT /api/autenticacao/senha` (corpo `{ senhaAtual, novaSenha }`); sessão permanece válida após a troca de senha
- [ ] Proteger todas as rotas da API (política global `[Authorize]`, `[AllowAnonymous]` no login e na saúde; 401/403 em JSON, sem redirecionamento) e derivar `UsuarioId`/`Perfil` da sessão no servidor — remover `UsuarioPerfil`/`UsuarioId` do corpo das requisições (os services continuam recebendo os valores por parâmetro)
- [ ] Tela de login (nome + senha rápida, mensagens de erro em PT-BR), bloqueio da interface até autenticar, cabeçalho com usuário logado + perfil e botão "Sair"
- [ ] Modal "Alterar senha" (senha atual, nova e confirmação; mínimo 4 caracteres e diferente da atual; erros do servidor em PT-BR)
- [ ] Ocultar/exibir botões por perfil no front-end (apenas visual — quem valida as regras é o servidor)
- [ ] Compilar e executar os testes novamente até todos passarem (fase verde)
- [ ] Validação manual com curl/navegador do fluxo de acesso: login OK, 401 sem cookie, 403 sem perfil ou com senha atual errada, troca de senha e logout encerrando a sessão
- [ ] Criar estrutura base em `wwwroot` (index, CSS responsivo balcão/tablet, JS ES6+ modular com `fetch`)
- [ ] Tela inicial com alertas: "Itens para Comprar" e "Bicicleta Parada" (>7 dias)
- [ ] Cadastros: Peças (entrada de mercadoria, preços), Clientes, Bicicletas
- [ ] Abertura e gestão de OS (3 tipos, itens, fluxo de status)
- [ ] Fila de prioridade dos mecânicos (interface simplificada/tablet)
- [ ] Financeiro: desconto, sinal 50%, formas de pagamento, checklist de retirada
- [ ] Botões WhatsApp (`wa.me`) para aprovação de orçamento e "pronta para retirada"
- [ ] Relatórios (3 blocos do SPEC) e painel do Dono
- [ ] Consumo de todas as rotas da API — o frontend HTML/JS básico pode consumir a API (rotas GET/listagem funcionam)
- [ ] Validação manual no navegador (desktop + tablet) — os itens de interface não têm testes xUnit; o sistema de login (backend) seguiu TDD com os testes acima

## 4. Critérios de Conclusão de Cada Etapa

1. Todos os testes xUnit da etapa passam
2. `dotnet build` compilou sem erros ou warnings
3. API responde nas rotas esperadas (pode testar com curl ou navegador)
4. Nenhuma regra de negócio do SPEC.md foi violada na implementação
5. **Abordagem TDD:** os testes xUnit são escritos **primeiro**, antes de qualquer código de implementação. No primeiro momento o desenvolvimento é feito **com base na falha dos testes**: execute `dotnet test`, confirme que os novos testes falham (fase vermelha), e só então implemente o código mínimo para fazê-los passar (fase verde). Nenhum item de implementação de uma etapa deve ser marcado antes que os testes correspondentes estejam escritos e falhando.
6. **Exceções personalizadas:** toda violação de regra de negócio ou erro de aplicaçâo deve ser sinalizada com exceções próprias (namespace `VeloceBike.Api.Excecoes`), nunca com `InvalidOperationException` ou `Exception` genérica: `ExcecaoRegraDeNegocio` (dados inválidos/regra violada → HTTP 400), `ExcecaoNaoAutorizado` (perfil sem permissão → HTTP 403), `ExcecaoRegistroNaoEncontrado` (registro inexistente → HTTP 404), `ExcecaoCredenciaisInvalidas` (usuário ou senha inválidos no login → HTTP 401). Elas herdam de `ExcecaoVeloceBike` e são tratadas pelo middleware centralizado `MiddlewareTratamentoErros`, que responde `{ "erro": "<mensagem>" }` — os controllers não devem usar `try/catch` para elas.
7. **Front-end exclusivo da Etapa 6:** o critério "o frontend HTML/JS básico pode consumir a API (rotas GET/listagem funcionam)" aplica-se exclusivamente à Etapa 6 — nenhuma etapa anterior (1 a 5) deve conter itens de front-end.

## 5. Próximos Passos Após o PLAN

- Criar a estrutura: `dotnet new sln` + projetos
- Executar `dotnet build` para validar a estrutura inicial
- Dar início à Etapa 1 com implementação real de código

---
*Plano gerado baseado em SPEC.md e AGENTS.md. Stack gratuita, foco em SQLite local, testes automatizados xUnit do início.*
