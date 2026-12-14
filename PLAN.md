# PLANO DE IMPLEMENTACAO — Oficina Veloce Bike (MVP)

## 1. Stack Tecnológica Recomendada

- **Backend:** ASP.NET Core Web API (.NET 10) com Minimal APIs
- **Banco de Dados:** SQLite (arquivo `veloce_bike.db`) via Entity Framework Core
- **Frontend:** HTML5, CSS3 e JavaScript puro (ES6+) servidos da pasta `wwwroot`
- **Autenticação:** Sistema simples de usuários em memória/config (sem provedor externo na V1)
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

## 3. Plano de Implementação (5 Etapas Testáveis)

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

- [ ] **Testes xUnit (escrever primeiro):** disputa pela ultima unidade em estoque (prioridade Serviço Direto → primeiro orçamento aprovado); trava de desconto 10% no Pix; desconto acima de 10% bloqueado sem autenticação do Dono; ordenação da fila por previsão de entrega
- [ ] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [ ] Implementar regra de fila: Prioridade 1 = Serviço Direto (mesmo dia); Prioridade 2 = Orcamentos Aprovados por previsão de entrega próxima
- [ ] Implementar trava de desconto: Atendente pode desconto até 10% apenas Pix/Dinheiro; acima de 10% ou outras formas exige Dono
- [ ] Implementar cálculo de valor total da OS com desconto
- [ ] Implementar formas de pagamento no financeiro da OS
- [ ] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 4 — Fechamento, Sinal e Estoque

- [ ] **Testes xUnit (escrever primeiro):** sinal 50% abatido no fechamento; cancelamento OS devolve Pecas ao estoque; Peca defeituosa baixa separada e remove da OS sem cobrar; estorno automático ao cancelar; conflito ultima unidade (Serviço Direto bloqueia orçamento)
- [ ] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [ ] Implementar sinal de 50% em Orcamento Aprovado que exige peça fora de estoque
- [ ] Implementar abort/estorno automático de Pecas reservadas ao cancelar OS
- [ ] Implementar baixa definitiva de Pecas quando OS é encerrada e paga
- [ ] Implementar baixa separada Perda/Defeito ao registrar Peca avariada (sem cobrar cliente)
- [ ] Implementar devolução de Pecas ao cancelar OS
- [ ] Compilar e executar os testes novamente até todos passarem (fase verde)

### Etapa 5 — Relatórios e Alertas

- [ ] **Testes xUnit (escrever primeiro):** faturamento período por forma de pagamento; descontos totais; contagem OS garantia; produtividade por mecânico; valor dinheiro parado; alerta bike parada >7dias
- [ ] Executar `dotnet test` e confirmar que os novos testes **falham** (fase vermelha do TDD)
- [ ] Implementar relatório Faturamento e Descontos (separado MaoObra vs Pecas, total por forma de pagamento, soma descontos período)
- [ ] Implementar relatório Prejuizos e Garantias (lista custo Pecas defeituosas, contagem OS RetornoGarantia)
- [ ] Implementar relatório Produtividade e Dinheiro Parado (OS encerradas por Mecânico, valor em orcamentos aguardando, valor em Bicicletas prontas > 7 dias)
- [ ] Implementar alerta "Bicicleta Parada": OS em ProntaParaRetirada há mais de 7 dias
- [ ] Implementar alerta Estoque Crítico (já criado na Etapa 1, agora integrado)
- [ ] Compilar e executar os testes novamente até todos passarem (fase verde)

## 4. Critérios de Conclusão de Cada Etapa

1. Todos os testes xUnit da etapa passam
2. `dotnet build` compilou sem erros ou warnings
3. API responde nas rotas esperadas (pode testar com curl ou navegador)
4. Nenhuma regra de negócio do SPEC.md foi violada na implementação
5. O frontend HTML/JS básico pode consumir a API (rotas GET/listagem funcionam)
6. **Abordagem TDD:** os testes xUnit são escritos **primeiro**, antes de qualquer código de implementação. No primeiro momento o desenvolvimento é feito **com base na falha dos testes**: execute `dotnet test`, confirme que os novos testes falham (fase vermelha), e só então implemente o código mínimo para fazê-los passar (fase verde). Nenhum item de implementação de uma etapa deve ser marcado antes que os testes correspondentes estejam escritos e falhando.
7. **Exceções personalizadas:** toda violação de regra de negócio ou erro de aplicaçâo deve ser sinalizada com exceções próprias (namespace `VeloceBike.Api.Excecoes`), nunca com `InvalidOperationException` ou `Exception` genérica: `ExcecaoRegraDeNegocio` (dados inválidos/regra violada → HTTP 400), `ExcecaoNaoAutorizado` (perfil sem permissão → HTTP 403), `ExcecaoRegistroNaoEncontrado` (registro inexistente → HTTP 404). Elas herdam de `ExcecaoVeloceBike` e são tratadas pelo middleware centralizado `MiddlewareTratamentoErros`, que responde `{ "erro": "<mensagem>" }` — os controllers não devem usar `try/catch` para elas.

## 5. Próximos Passos Após o PLAN

- Criar a estrutura: `dotnet new sln` + projetos
- Executar `dotnet build` para validar a estrutura inicial
- Dar início à Etapa 1 com implementação real de código

---
*Plano gerado baseado em SPEC.md e AGENTS.md. Stack gratuita, foco em SQLite local, testes automatizados xUnit do início.*
