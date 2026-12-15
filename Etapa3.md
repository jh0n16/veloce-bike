# ETAPA 3 — Fila de Prioridade, Descontos e Pagamentos

> Arquivo de continuidade do planejamento (salvo em modo plano).
> Conforme for implementando, marcar os itens como `[x]`.
> Regra TDD: testes escritos primeiro → `dotnet test` falha (vermelho) → implementar → `dotnet test` passa (verde).

**STATUS: ETAPA 3 CONCLUÍDA** (2026-12-15) — 86 testes aprovados, build 0 erros/0 avisos, rotas validadas via curl.

---

## 0. LISTA DAS MUDANÇAS DESTA RODADA

- [x] **SPEC.md** — regra 3 (Descontos) reescrita:
  - Descontos só valem para **Pix ou Dinheiro** (remover a frase "outras formas exigem Dono").
  - **Ninguém** (nem o Dono) dá desconto em Cartão de Débito/Crédito → regra violada = HTTP 400.
  - Atendente: até 10% (só Pix/Dinheiro). Acima de 10%: exige Dono (também só Pix/Dinheiro).
- [x] **PLAN.md** — reorganização das etapas:
  - Título da seção 3: "(5 Etapas Testáveis)" → **"(6 Etapas Testáveis)"**.
  - Etapa 5 continua sendo "Relatórios e Alertas".
  - **Nova Etapa 6 — Front-end da Aplicação** (única etapa com menções a front-end).
  - Remover o **critério nº 5** ("O frontend HTML/JS básico pode consumir a API...") dos critérios gerais da seção 4; aplicá-lo exclusivamente à Etapa 6; renumerar (6→5, 7→6).
  - Manter a linha "Frontend: HTML5, CSS3 e JavaScript puro" na seção 1 (Stack).
  - Verificado: Etapas 1–4 **não** citam front-end explicitamente (itens de "alerta" são backend).
- [x] **PLAN.md** — textos da Etapa 3 atualizados com a nova trava de desconto:
  - Testes: "trava de desconto: desconto só em Pix/Dinheiro; Atendente ≤10%; acima de 10% exige Dono; qualquer desconto em Cartão → regra violada".
  - Implementação: "desconto permitido somente em Pix/Dinheiro para todos os perfis; Atendente ≤10%; >10% exige Dono; Cartão sempre bloqueia desconto".
- [x] **PLAN.md** — itens da Etapa 3 detalhados conforme as decisões da seção 2 abaixo.
- [x] Etapa 6 (front-end) escrita no PLAN.md (conteúdo na seção 5 abaixo).

---

## 1. DECISÕES COLETADAS COM O USUÁRIO (não assumir o contrário)

| Tema | Decisão |
|---|---|
| Numeração das etapas | Relatórios permanece **Etapa 5**; front-end vira **Etapa 6** |
| Menções a front | Critério nº 5 sai dos critérios gerais → só na Etapa 6; linha de Stack mantida |
| Quem entra na fila | Apenas status **EmExecucao** |
| Prioridade 1 | Serviço Direto com `PrevisaoEntrega <= hoje` (hoje **e atrasadas**), ordenado por **hora de entrada**; SD com previsão futura **não aparece** até o dia |
| Prioridade 2 | Orçamentos aprovados (EmExecucao), ordenados por **PrevisaoEntrega** crescente |
| Fim da fila | Retorno em Garantia, também por previsão |
| Última unidade | Reserva **sem preempção**: quem reservou fica; SD posterior falha com aviso "peça reservada". Estorno/baixa = Etapa 4 |
| Dono no desconto | Padrão atual: **perfil enviado no corpo da requisição** (como `PecasController`) — sem login/token |
| Desconto | **Percentual (0–100)** na OS, aplicado ao `ValorTotal`, editável até Encerrada/Cancelada |
| Desconto × forma | **Só Pix/Dinheiro**; Cartão sempre bloqueia desconto (400), até para o Dono |
| Pagamentos | **Criar entidade Pagamento + endpoint na Etapa 3** (só registrar; encerrar OS/baixa de estoque = Etapa 4) |

---

## 2. TDD — TESTES (escrever PRIMEIRO)

### 2.1 Fila de prioridade (`ObterFilaAsync` / `GET /api/ordens-servico/fila`)
- [x] **Testes escritos** em `tests/VeloceBike.Tests/Etapa3Tests.cs` (5 testes)
- [x] Confirmar falha (`dotnet test` → vermelho)
- [x] Só retorna OS EmExecucao (exclui AguardandoAvaliacao/Aprovacao, ProntaParaRetirada, Cancelada)
- [x] SD com previsão hoje/atrasada aparece **antes** dos orçamentos, ordenada por `DataHoraEntrada`
- [x] SD com previsão futura **não** aparece
- [x] Orçamento aprovado aparece em P2, ordenado por `PrevisaoEntrega` mais próxima
- [x] Retorno em Garantia aparece **depois** de todos, por previsão

### 2.2 Trava de desconto (`FinanceiroService` / `PUT /api/ordens-servico/{id}/desconto`)

| # | Perfil | % | Forma | Resultado esperado | Teste |
|---|---|---|---|---|---|
| 1 | Atendente | 10% | Pix | ✅ OK, `ValorTotal` recalculado | `Desconto_ate_10_por_cento_em_pix_para_atendente_e_permitido` |
| 2 | Atendente | 10% | Dinheiro | ✅ OK | `Desconto_ate_10_por_cento_em_dinheiro_para_atendente_e_permitido` |
| 3 | Atendente | 10% | Cartão Débito | ❌ 400 `ExcecaoRegraDeNegocio` | `Desconto_em_cartao_de_debito_e_bloqueado_para_atendente` |
| 4 | Atendente | 10% | Cartão Crédito | ❌ 400 | `Desconto_em_cartao_de_credito_e_bloqueado_para_atendente` |
| 5 | Atendente | 11% | Pix | ❌ 403 `ExcecaoNaoAutorizado` (exige Dono) | `Desconto_acima_de_10_por_cento_para_atendente_exige_dono` |
| 6 | Dono | 30% | Pix | ✅ OK | `Desconto_acima_de_10_por_cento_do_dono_em_pix_e_permitido` |
| 7 | Dono | 30% | Cartão Crédito | ❌ 400 — nem o Dono desconta em cartão | `Desconto_do_dono_em_cartao_de_credito_tambem_e_bloqueado` |
| 8 | Dono | 5% | Dinheiro | ✅ OK | `Desconto_do_dono_em_dinheiro_abaixo_de_10_e_permitido` |
| 9 | — | — | — | Editável até Encerrada; após Encerrada/Cancelada → 400 | `Desconto_e_editavel_recalculando_sempre_a_partir_dos_itens` + `Desconto_e_bloqueado_apos_encerrar_ou_cancelar_a_os` |
| 10 | — | — | — | `ValorTotal` = soma itens × (1 − %); % fora de 0–100 → 400 | `Desconto_fora_da_faixa_zero_a_cem_e_rejeitado` |

- [x] **Testes escritos** (10 testes)
- [x] Confirmar falha (`dotnet test` → vermelho)

### 2.3 Disputa pela última unidade (reserva de peças)
- [x] **Testes escritos** (5 testes)
- [x] Confirmar falha (`dotnet test` → vermelho)
- [x] Criação de SD com peça da última unidade → reserva (`QuantidadeReservada +N`)
- [x] Aprovação de orçamento (transição → EmExecucao) reserva as peças dos itens
- [x] Dois orçamentos disputando: **primeiro aprovado** fica; segundo → 400 ("peça esgotou, precisa ser encomendada")
- [x] SD criada **depois** de orçamento já reservado → falha (sem preempção)
- [x] Saldo considerado = `QuantidadeTotal − QuantidadeReservada`

### 2.4 Pagamento (`FinanceiroService` / `POST /api/ordens-servico/{id}/pagamentos`)
- [x] **Testes escritos** (3 testes)
- [x] Confirmar falha (`dotnet test` → vermelho)
- [x] Pagamento válido (Pix/Dinheiro/Débito/Crédito, valor > 0) → gravado com usuário responsável
- [x] Forma inválida ou valor ≤ 0 → 400; OS inexistente → 404

---

## 3. IMPLEMENTAÇÃO (código mínimo para o verde)

- [x] **Campo novo:** `OrdemServico.Desconto` (decimal) + migration `Etapa3FilaDescontos`
- [x] **Entidade nova:** `Pagamento` (enum `FormaPagamento`: Pix/Dinheiro/CartaoDebito/CartaoCredito) + config no `AppDbContext` + migration
- [x] **Serviço novo `EstoqueService`** — `ReservarAsync(pecaId, qtd)` com validação de saldo disponível (reutilizado por SD e aprovação de orçamento)
- [x] **Serviço novo `FinanceiroService`** — desconto (trava de perfil/forma) e registro de pagamento
- [x] **`OrdemServicoService.ObterFilaAsync`** — ordenação: SD (previsão ≤ hoje, por hora de entrada) → Orçamentos aprovados (por previsão) → Garantia (por previsão)
- [x] **Endpoints novos:**
  - [x] `GET /api/ordens-servico/fila`
  - [x] `PUT /api/ordens-servico/{id}/desconto` (corpo: `Percentual`, `FormaPagamento`, `UsuarioPerfil`)
  - [x] `POST /api/ordens-servico/{id}/pagamentos`
- [x] Reserva de peças: na criação de SD com itens e na transição de orçamento para EmExecucao
- [x] Exceções: `ExcecaoNaoAutorizado` (403) só para perfil insuficiente; `ExcecaoRegraDeNegocio` (400) para regra violada (inclui desconto em cartão); `ExcecaoRegistroNaoEncontrado` (404) — sem try/catch nos controllers
- [x] **`dotnet test` → todos passam (verde)** — 25 novos + 61 existentes = **86 aprovados**
- [x] **`dotnet build` sem erros/warnings** (0 avisos, 0 erros)

---

## 4. DOCUMENTOS (SPEC.md / PLAN.md)

- [x] Aplicar nova regra de desconto no **SPEC.md** (seção 2, regra 3)
- [x] Aplicar reorganização das etapas no **PLAN.md** (seção 3 título, Etapa 6 front-end, critério nº 5 movido/renumerado)
- [x] Atualizar textos de teste/implementação da Etapa 3 no **PLAN.md**
- [x] Escrever o checklist da **Etapa 6 — Front-end** no PLAN.md (seção 5 abaixo)
- [x] Marcar itens concluídos da Etapa 3 no PLAN.md ao final

---

## 5. CONTEÚDO DA ETAPA 6 — FRONT-END (para escrever no PLAN.md)

> Escrito no PLAN.md. Itens abaixo são o **trabalho futuro da Etapa 6** (ficam desmarcados).

- [ ] Criar estrutura base em `wwwroot` (index, CSS responsivo balcão/tablet, JS ES6+ modular com `fetch`)
- [ ] Tela inicial com alertas: "Itens para Comprar" e "Bicicleta Parada" (>7 dias)
- [ ] Cadastros: Peças (entrada de mercadoria, preços), Clientes, Bicicletas
- [ ] Abertura e gestão de OS (3 tipos, itens, fluxo de status)
- [ ] Fila de prioridade dos mecânicos (interface simplificada/tablet)
- [ ] Financeiro: desconto, sinal 50%, formas de pagamento, checklist de retirada
- [ ] Botões WhatsApp (`wa.me`) para orçamento e "pronta para retirada"
- [ ] Relatórios (3 blocos do SPEC) e painel do Dono
- [ ] Consumo de todas as rotas da API (critério nº 5 movido para cá)
- [ ] Validação manual no navegador (desktop + tablet) — sem testes xUnit nesta etapa (TDD vale só para etapas de backend 1–5)

---

## 6. VALIDAÇÃO FINAL DA ETAPA 3

- [x] `dotnet test` — todos os testes passam (86/86)
- [x] `dotnet build` — sem erros ou warnings (0/0)
- [x] API responde nas rotas novas (curl): fila (200 `[]`), desconto (400 cartão, 403 Atendente >10%, 200 Dono 15% → total 153), pagamento (201 válido, 400 valor ≤ 0)
- [x] Nenhuma regra do SPEC.md violada
- [x] Itens da Etapa 3 marcados como `[x]` no PLAN.md

---

*ETAPA 3 CONCLUÍDA. Próxima etapa conforme PLAN.md: **Etapa 4** (encerramento de OS, sinal de 50%, baixa/estorno de estoque, relatórios de alerta).*
