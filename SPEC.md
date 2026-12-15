# Especificação do Sistema — Oficina Veloce Bike (MVP - Versão 1)

## 1. Visão Geral e Ambiente de Uso

Sistema web para gerenciar o fluxo completo de serviços e estoque de uma loja e oficina de bicicletas, substituindo fichas de papel e planilhas manuais.

* **Dispositivos:**
  * **Balcão:** 1 computador desktop (usado pelo dono e pelo atendente).
  * **Oficina:** 1 tablet na bancada ou celulares dos mecânicos via Wi-Fi local, com interface simplificada e botões grandes para consulta da fila, apontamento de peças e conclusão do serviço.
* **Perfis de Acesso (Login individual com nome e senha rápida):**
  * **Dono (1 usuário):** Acesso total; único autorizado a alterar preços base de peças/serviços e liberar descontos acima de 10%.
  * **Atendente (1 usuário):** Cadastra clientes/bikes, abre OS, envia orçamentos, realiza vendas avulsas, recebe pagamentos e dá descontos de até 10% (apenas no Pix ou Dinheiro).
  * **Mecânicos (3 usuários):** Visualizam a fila de prioridades, diagnosticam orçamentos, registram peças utilizadas/defeituosas, pausam OS por imprevistos e marcam bikes como prontas. Todas as ações devem registrar qual usuário executou.

---

## 2. Cadastros e Ordem de Serviço (OS)

### Campos da Ordem de Serviço

* **Número da OS** (sequencial automático) e **Data/hora de entrada**.
* **Tipo de OS:**
  * `Serviço Direto`: serviços simples com preço tabelado fechado no balcão.
  * `Para Orçamento`: casos complexos que exigem avaliação prévia do mecânico (entra sem valor fechado).
  * `Retorno em Garantia`: vinculada a uma OS encerrada há menos de 90 dias (valor zerado, contabilizado no relatório de garantias).
* **Status da OS:** `Aguardando Avaliação`, `Aguardando Aprovação do Cliente`, `Pausada (Imprevisto)`, `Em Execução`, `Pronta para Retirada`, `Encerrada` ou `Cancelada`.
* **Dados do Cliente:** Nome completo e telefone com WhatsApp.
* **Dados da Bicicleta:** Marca, modelo e cor.
* **Acessorios:** Campo de texto para **acessórios entregues** (ex.: suporte de garrafa, lanterna, ciclocomputador).
* **Previsão de Entrega:** Data e turno (`Manhã` ou `Tarde`).
* **Relato do Cliente:** Descrição do problema ou serviço solicitado.
* **Itens da OS:** Lista de peças (quantidade, descrição, valor unitário) e serviços/mão de obra (descrição, valor).
* **Financeiro da OS:** Valor de sinal pago (quando aplicável), desconto aplicado, valor total e mecânico responsável.

### Regras de Negócio da Oficina

1. **Fila de Prioridade dos Mecânicos:**
   * **Prioridade 1:** `Serviço Direto` (entrega prevista para o mesmo dia).
   * **Prioridade 2:** OS `Para Orçamento` já aprovadas pelo cliente, ordenadas pela **previsão de entrega mais próxima**.
   * *Nota:* Orçamentos aguardando aprovação não entram na fila de execução até o cliente aprovar.
2. **Descoberta de Problema Extra (Trava de Segurança):**
   * Se o mecânico encontrar um defeito não previsto durante o serviço, ele deve **pausar a OS** (`Pausada (Imprevisto)`), registrar as peças/mão de obra extras e notificar o balcão.
   * O atendente envia o novo orçamento ao cliente. Se aprovado, o serviço continua com o novo valor. Se recusado, executa-se apenas o combinado inicialmente — **exceto** se o problema comprometer a segurança da bicicleta, caso em que a OS é cancelada e a bike devolvida sem mexer.
3. **Descontos:**
   * Descontos só são válidos para pagamentos em **`Pix` ou `Dinheiro`**. Em `Cartão de Débito` ou `Cartão de Crédito` **nenhum desconto é permitido** (nem mesmo pelo Dono).
   * O atendente pode aplicar até **10% de desconto** (apenas Pix ou Dinheiro).
   * Descontos **acima de 10%** exigem aprovação do perfil **Dono** (também apenas Pix ou Dinheiro).

---

## 3. Controle de Estoque

* **Cadastro de Peças:** Nome, marca, preço de custo, preço de venda, quantidade física total, quantidade reservada e **estoque mínimo**.
* **Entrada de Mercadoria:** Feita pelo dono via nota fiscal, somando a quantidade ao estoque e permitindo atualizar preços de custo e venda.
* **Reserva e Baixa Automática:**
  * **Venda avulsa no balcão:** Baixa imediatamente do estoque disponível.
  * **OS (`Serviço Direto` ou `Orçamento Aprovado`):** Reserva as peças automaticamente (subtraindo do saldo disponível para novos serviços) e efetiva a baixa definitiva somente quando a OS é `Encerrada` e paga.
  * **Cancelamento de OS:** Devolve imediatamente as peças reservadas ao saldo disponível.
* **Conflito pela Última Unidade:**
  * A prioridade de reserva é por ordem de compromisso: `Serviço Direto` ou o **primeiro orçamento aprovado pelo cliente** garante a peça.
  * Se dois orçamentos pendentes incluírem a última unidade, o primeiro que for aprovado bloqueia a peça; o segundo orçamento deve exibir imediatamente um alerta no balcão informando que a peça esgotou e precisa ser encomendada antes de confirmar prazo.
* **Perdas e Defeitos:**
  * Se uma peça vier com defeito de fábrica ou quebrar na instalação, o mecânico registra uma **Baixa por Perda/Defeito** com motivo obrigatório. O sistema desconta a peça avariada como prejuízo e reserva outra unidade boa para a OS sem cobrar do cliente.
* **Alerta na Tela Inicial:**
  * Exibir uma lista vermelha de **"Itens para Comprar"** sempre que o saldo disponível de uma peça for igual ou menor que seu estoque mínimo, ou quando houver OS aprovada aguardando peça zerada.

---

## 4. Comunicação, Pagamento e Retirada

* **Integração Leve com WhatsApp Web:**
  * Sempre que uma OS precisar de aprovação de orçamento ou mudar para `Pronta para Retirada`, exibir um botão **"Enviar WhatsApp"** que gera uma mensagem padronizada (nome do cliente, nº da OS, modelo da bike e valor) e abre a conversa diretamente no WhatsApp Web (`wa.me`).
* **Sinal de Encomenda (50%):**
  * Caso um orçamento aprovado exija encomendar peça cara fora de estoque, permitir registrar o recebimento de um **sinal de 50%**, que será abatido automaticamente no fechamento final.
* **Conferência e Encerramento:**
  * Na retirada, exibir checklist dos acessórios anotados na entrada para conferência.
  * Formas de pagamento: `Pix`, `Dinheiro`, `Cartão de Débito` e `Cartão de Crédito` (até 3x sem juros).
  * Ao confirmar o pagamento: encerra a OS, baixa definitivamente as peças reservadas e gera um comprovante digital/impresso com termo de **garantia de 90 dias**.
* **Alerta de Bicicleta Parada:**
  * Destacar visualmente na tela do balcão toda OS no status `Pronta para Retirada` há **mais de 7 dias**, permitindo disparar lembrete no WhatsApp Web.

---

## 5. Relatórios Gerenciais (Simples e Diretos)

Filtro por período (ex.: dia atual, semana, mês) exibindo 3 blocos:

1. **Faturamento e Descontos:** Total faturado separado entre *Mão de Obra* e *Peças* (somando OS encerradas e vendas avulsas), total por forma de pagamento e soma total dos descontos concedidos no período.
2. **Prejuízos e Garantias:** Lista e custo total das peças baixadas por defeito/quebra na montagem, além da contagem de OS abertas como `Retorno em Garantia`.
3. **Produtividade e Dinheiro Parado:** Quantidade de OS encerradas por cada mecânico no período, valor total preso em orçamentos aguardando aprovação e valor preso em bikes prontas há mais de 7 dias.

---

## 6. Fora do Escopo da V1 (Deixar para a V2)

* Link público para o cliente acompanhar o status da OS pelo navegador sem falar com o balcão.
* Cálculo e cobrança automática de diária de estadia (R$ 10/dia) após 30 dias de atraso na retirada.
* Relatórios avançados de cálculo de comissão individual por mecânico.

---

## Instrução para o Agente de IA (Modo Plan)

Analise esta especificação sem escrever código ainda. Proponha:

1. A stack tecnológica mais simples e gratuita para rodar localmente na rede da loja (acessível pelo PC do balcão e pelo tablet da oficina via navegador).
2. A modelagem das entidades e relacionamentos.
3. Um plano de implementação dividido em etapas pequenas e testáveis (começando pelo cadastro/estoque, depois fluxo de OS, depois fechamento/relatórios).
