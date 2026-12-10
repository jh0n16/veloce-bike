# Visão geral

Sistema para gerenciar entrada e saídas de bicicletas na oficina.

O cliente possui 3 dores principais, o gerenciamento de estoque, o acompanhamento do serviço e a geração de uma ordem de serviço (orçamento, entrada e possíveis exceções).

Existem dois tipos de serviços, direto (com preços tabelados) que dá para cravar o preço no balcão mesmo ou orçamentos mais complexos que precisam da ida para a oficina e a revisão de um mecânico.

Segundo o dono o principal calcanhar de Aquiles do negócio é a forma como o estoque é gerenciado.

O dono não deseja relatórios complexos e difíceis de entender.

O dono destacou que numa primeira versão o essencial seria:

* Cadastro de cliente, bicicleta, abrindo OS (Serviço direto ou Para orçamento) com a fila de prioridade para os mecânicos e a trava de pausar o serviço se aparecer problemas extras;
* Controle de estoque de peças com reserva automática nos serviços aprovados/diretos, alerta de conflito de última peça, baixa por perda/defeito, venda avulsa no balcão e a lista vermelha de 'Itens para Comprar' na tela inicial;
* Fechamento financeiro (incluindo o controle de sinal de 50% para peças encomendadas e comprovante de 90 dias de garantia), o botão que monta a mensagem pronta para abrir no WhatsApp Web, o alerta da bicicleta pronta a mais de 7 dias os acessos por perfil e um resumo simples de faturamento e perdas

Para uma segunda etapa podemos deixar o link público para o cliente verificar o status sozinho pelo celular, a cobrança automática da diária de R$ 10 após 30 dias e relatórios mais detalhados da comissão por mecânicos.

## Ordens de Serviço

As fichas são conhecidas como ordens de serviço e possuem os seguintes campos:

* Campo para definir se o serviço é 'Serviço Direto' (serviço simples) ou 'Para orçamento' (Necessita da revisão do mecânico)
* Número da OS
* Data e hora de entrada
* Dados da bicicleta (marca, modelo, cor e um espaço para anotar quais acessórios vieram nela)
* Previsão de entrega
* Relato do cliente (o que ele disse estar acontecendo ou o que ele pediu para ser feito)
* Tabela de peças e serviços (linhas para anotar, quantidade, descrição da peça, valor unitário, descrição da mão de obra e valor)
* Fechamento (campo de desconto, valor total e o nome do mecânico responsável pelo serviço)

## Serviço Direto

Esse serviço possui preços tabelados é pode ser dito ao cliente no próprio balcão. O cliente aprovando o atendente anota na ficha de papel e manda a bicicleta para os mecânicos

Os preços são definidos pelo próprio dono de tempos em tempos **e somente por ele**

Em caso de descontos, quando o pagamento for feito em dinheiro ou pix o atendente tem autonomia para dar até 10% de desconto. Para descontos maiores é necessária uma aprovação do dono

Caso algo seja encontrado no momento em que o mecânico for mexer na bicicleta o mecânico para o serviço e não faz nada além do combinado com o cliente sem a autorização dele. o mecânico deixa bicicleta de lado e avisa ao balcão quais peças e qual a mão de obra extra vai precisar. O atendente deve mandar o novo orçamento para o cliente e caso ele aprove o mecânico realiza o novo serviço, caso não, o mecânico realiza o serviço inicialmente combinado. Se a falha encontrada for algo que comprometa a segurança da bicicleta e o cliente não concorde com o novo serviço, a bicicleta é devolvida sem mexer em nada

## Orçamento Complexo

Nesse caso o mecânico deve fazer a avaliação completa da bicicleta e definir quais peças vão ser usadas e qual a mão de obra necessária.

Quando o orçamento aprovado precisa de uma peça muito cara, a empresa pede um adiantamento de 50% no valor antes de pedir a peça para o fornecedor.

## Estoque

O controle do estoque é feito pelo dono em uma planilha, segundo ele, geralmente só é atualizado quando ele compra novas peças pois na correria do dia a dia acaba esquecendo de atualiza-lo. Outro fator que contribui para isso é a venda de peças avulsas no balcão em que os funcionários por muitas vezes esquecem de comunicar ao dono para poder atualizar a planilha do estoque

A planilha contem:

* Nome da peça
* Marca da peça
* Preço de compra
* Preço de venda
* Quantidade em estoque

Caso dois mecânicos precisem da mesma peça que só tem uma quantidade no estoque, o dono diz que a nova regra deve ser por ordem de compromisso. Um serviço direto fechado no balcão ou orçamento previamente aprovado pelo cliente tem prioridade total frente um orçamento que ainda está esperando aprovação no WhatsApp por exemplo.
Se dois mecânicos colocarem a mesma peça em dois orçamentos distintos, leva quem fechou o orçamento primeiro e na mesma hora o outro orçamento deve mostrar um aviso no balcão que a peça esgotou do estoque e que precisa ser encomendada com um fornecedor antes de fechar um prazo com o cliente.

A entrada de peças no estoque funciona da seguinte maneira: Quando chega uma caixa do distribuidor com a nota fiscal o próprio dono verifica tudo e dá entrada na quantidade e é nessa hora que o preço de venda e o preço de custo são ajustados.

Já a saída ocorre de dois jeitos diferentes:

1. Quando é vendida diretamente no balcão
2. Quando é utilizada em uma ordem de serviço. Na oficina, idealmente é que a peça fique reservada quando o orçamento for aprovado e seja descontada de vez do estoque quando o serviço for finalizado pois caso o cliente desista do serviço a peça deve voltar para a prateleira

Quando um cliente desistir de um serviço feito a OS deve ser cancelada no mesmo instante. Assim que ela for cancelada o sistema, as peças reservadas para o serviço voltam automaticamente para a contagem de peças disponíveis na prateleira

Se uma peça veio com defeito de fábrica ou quebrou na hora de instalar, o mecânico precisa registrar aquela peça como Perda ou Defeito escrevendo um pequeno texto com o motivo. Ela deve sair do estoque como prejuízo ou garantia e o sistema deve separa uma nova peça para o cliente sem cobrar nada extra por isso.

O dono deseja que seja possível definir uma quantidade mínima para cada peça no estoque e quando a quantidade de peças for igual ou menor que essa quantidade definida ou um cliente precisar de uma peça que acabou, um alerta deve aparecer na tela principal para o dono como uma lista vermelha de peças para comprar, para que dessa forma quando um vendedor de um distribuidor ligar ele possa fechar o negócio na mesma hora.

## Finalização de Serviço

Para avisar o cliente sobre o status de um serviço o dono não deseja gastar com bots caros que mandam mensagem, para ele se o sistema gerar uma mensagem de texto contendo o nome do cliente, número da OS, modelo da bicicleta e valor para clicar em um botão e abrir a conversa com o cliente no Whatsapp Web para um funcionário mandar manualmente já é o suficiente. Ele só deseja que o sistema também gere um link para o próprio cliente possa acompanhar sem que precise ligar para a loja para saber o status do serviço.

Quando o mecânico termina um serviço a bicicleta vai para uma lista de 'Prontas para Retirada' no computador do balcão. Quando o cliente chega um funcionário faz a conferência dos acessórios que estavam anotados para aquela bicicleta no momento da criação da OS. O cliente pode realizar o pagamento via PIX, dinheiro e cartão de débito ou crédito em até 3x sem juros. Se foi necessário o adiantamento de 50% no valor de uma peça encomendada, esse valor deve ser abatido na finalização do serviço e o sistema deve cobrar só o restante. Assim que o pagamento é confirmado a OS deve ser encerrada as peças saem do estoque de vez e um comprovante com uma garantia de 90 dias devem ser enviadas par um cliente via WhatsApp.

Se um cliente esquecer ou demorar muito para buscar a sua bicicleta um alerta deve ser emitido para um funcionário lembrar de mandar uma mensagem para o cliente cobrando a retirada. Caso a bicicleta fique pronta e o cliente demore mais de 30 dias para ir buscar, deve ser cobrada uma taxa adicional de R$ 10 por dia que passar.

## Acesso da Equipe

No balcão existe um computador desktop onde fica o atendente e o dono. Na oficina a ideia é deixar um tablet preso na bancada ou acessarem o sistema via Wi-Fi da loja com uma tela simples só para verem a fila de prioridades, apontarem as peças que usaram no orçamento e marcarem a bicicleta como pronta.
Cada um dos 5 funcionários entrar com o seu nome e senha rápida para o sistema registrar quem fez cada coisa e manter a trava para o dono liberar o desconto maior ou manter o de 10%.

## Relatórios

Serão necessários 3 coisas para o cliente saber se está ou não perdendo dinheiro

1. Resumo de faturamento e descontos: Quanto entrou no total separados em mão de obra e peças vendidas (tanto nas OS ou vendas avulsas). Quanto entrou em cada forma de pagamento (Pix, dinheiro, débito e crédito) e quanto foi dado de desconto no período selecionado.
2. Prejuízos com peças e garantias: Uma lista simples mostrando todas as peças que foram baixadas com defeito de fábrica ou quebra na montagem com o custo somado. Quantas bicicletas voltaram para refazer o serviço dentro da garantia de 90 dias.
3. Dinheiro parada e produtividade: Quantas OS cada mecânico finalizou no mês e quanto dinheiro está preso em orçamentos esperando aprovação ou em bicicletas prontas há mais de 7 dias.
