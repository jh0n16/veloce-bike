// Tela inicial com alertas: "Itens para Comprar" e "Bicicleta Parada"
// (SPEC, seção 3 e 4 — integração com as Etapas 1 e 5).

import { get } from '../api.js';
import { moeda, esc, linkZap } from '../util.js';

export async function renderizar(alvo) {
    const alertas = await get('/api/alertas');

    alvo.innerHTML = `
        <div class="grade grade-2">
            <section class="painel alerta-vermelho">
                <div class="cabecalho-painel">
                    <h2>⚠️ Itens para Comprar</h2>
                </div>
                <div id="lista-comprar"></div>
            </section>

            <section class="painel alerta-laranja">
                <div class="cabecalho-painel">
                    <h2>🚲 Bicicletas Paradas (7+ dias)</h2>
                </div>
                <div id="lista-paradas"></div>
            </section>
        </div>

        <section class="painel" style="margin-top:1rem">
            <h2>Resumo do dia</h2>
            <div class="dados-grid" id="resumo"></div>
        </section>
    `;

    // Itens para Comprar: saldo disponível ≤ estoque mínimo
    const comprar = alertas.itensParaComprar ?? [];
    alvo.querySelector('#lista-comprar').innerHTML = comprar.length
        ? comprar.map((peca) => `
            <div class="linha-alerta">
                <div>
                    <b>${esc(peca.nome)}</b> — ${esc(peca.marca)}<br>
                    <small>Saldo: <b>${peca.saldoDisponivel}</b> · Mínimo: ${peca.estoqueMinimo} · Reservado: ${peca.quantidadeReservada}</small>
                </div>
                <span class="selo ${peca.saldoDisponivel <= 0 ? 'selo-vermelho' : 'selo-amarelo'}">
                    ${peca.saldoDisponivel <= 0 ? 'Esgotada' : 'Crítico'}
                </span>
            </div>`).join('')
        : '<p class="vazio">Nenhum item crítico no estoque. ✔️</p>';

    // Bicicletas paradas: Pronta para Retirada há mais de 7 dias
    const paradas = alertas.bicicletasParadas ?? [];
    alvo.querySelector('#lista-paradas').innerHTML = paradas.length
        ? paradas.map((bike) => `
            <div class="linha-alerta">
                <div>
                    <b>OS nº ${bike.numeroOS}</b> — ${esc(bike.cliente)}<br>
                    <small>${esc(bike.bicicleta)} · ${bike.diasParada} dias parada · ${moeda(bike.valorTotal)}</small>
                </div>
                <a class="btn btn-zap btn-mini" target="_blank" rel="noopener"
                   href="${linkZap(bike.telefoneWhatsApp,
                       `Olá, ${bike.cliente}! Lembrete: sua bicicleta (OS nº ${bike.numeroOS}) está pronta para retirada há ${bike.diasParada} dias. Estamos aguardando!`)}">
                    📲 WhatsApp
                </a>
            </div>`).join('')
        : '<p class="vazio">Nenhuma bicicleta parada. ✔️</p>';

    alvo.querySelector('#resumo').innerHTML = `
        <div><span>Itens para comprar</span><b>${comprar.length}</b></div>
        <div><span>Bicicletas paradas</span><b>${paradas.length}</b></div>
        <div><span>Alertas ativos</span><b>${comprar.length + paradas.length}</b></div>
    `;
}
