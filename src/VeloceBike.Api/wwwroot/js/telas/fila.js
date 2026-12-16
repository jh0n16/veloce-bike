// Fila de prioridade dos mecânicos — interface simplificada para
// tablet/celular na bancada (SPEC, seção 1 e fila da Etapa 3).

import { get, put } from '../api.js';
import { abrirDetalhe } from './ordens.js';
import {
    moeda, data, esc, TEXTO_TURNO, TEXTO_STATUS,
    TRANSICOES, seloStatus, seloTipo, html, linkZap, mensagemProntaRetirada
} from '../util.js';

let ctxGlobal = null;

const ACAO_RAPIDA = {
    ProntaParaRetirada: 'Concluir serviço',
    PausadaImprevisto: 'Pausar (imprevisto)',
    EmExecucao: 'Iniciar execução',
    Cancelada: 'Cancelar OS'
};

export async function renderizar(alvo, ctx) {
    ctxGlobal = ctx;
    await carregar(alvo);
}

async function carregar(alvo) {
    const fila = await get('/api/ordens-servico/fila');

    alvo.innerHTML = `
        <section class="painel">
            <div class="cabecalho-painel">
                <h2>🔧 Fila da Oficina</h2>
                <span class="selo selo-rosa">${fila.length} OS em execução</span>
            </div>
            <p class="vazio" style="margin-top:0">
                Prioridade 1: Serviço Direto do dia · Prioridade 2: Orçamentos aprovados por previsão · Garantia no fim.
            </p>
            <div id="lista-fila"></div>
        </section>
    `;

    const lista = alvo.querySelector('#lista-fila');

    if (!fila.length) {
        lista.innerHTML = '<p class="vazio">Fila vazia — nenhuma OS em execução no momento. ✔️</p>';
        return;
    }

    fila.forEach((os, indice) => {
        const prioridade = os.tipo === 'ServicoDireto' ? 1
            : os.tipo === 'ParaOrcamento' ? 2 : 3;

        const cartao = html(`
            <article class="cartao-os priority-${prioridade}">
                <div class="titulo-os">
                    <span class="selo ${prioridade === 1 ? 'selo-vermelho' : prioridade === 2 ? 'selo-amarelo' : 'selo-cinza'}">
                        #${indice + 1}
                    </span>
                    <b>OS nº ${os.numeroOS}</b>
                    ${seloTipo(os.tipo)}
                    ${seloStatus(os.status)}
                </div>
                <div class="dados-os">
                    <b>${esc(os.cliente?.nomeCompleto || '—')}</b> ·
                    ${esc(`${os.bicicleta?.marca ?? ''} ${os.bicicleta?.modelo ?? ''}`.trim() || '—')}<br>
                    Previsão: ${os.previsaoEntrega ? `${data(os.previsaoEntrega)} (${TEXTO_TURNO[os.turno] || '—'})` : '—'} ·
                    Valor: <b>${moeda(os.valorTotal)}</b><br>
                    Relato: ${esc(os.relatoCliente || '—')}
                </div>
                <div class="acoes-os" data-acoes></div>
            </article>
        `);

        const no = cartao.firstElementChild;
        const acoes = no.querySelector('[data-acoes]');

        // Ações rápidas da bancada: próximo passo do fluxo + pausar
        const proximos = (TRANSICOES[os.status] || [])
            .filter((destino) => destino !== 'Cancelada');

        for (const destino of proximos) {
            const botao = document.createElement('button');
            botao.type = 'button';
            botao.className = 'btn ' + (destino === 'ProntaParaRetirada' ? 'btn-primario' : '');
            botao.textContent = ACAO_RAPIDA[destino] || TEXTO_STATUS[destino];
            botao.addEventListener('click', () => transicionar(os, destino));
            acoes.appendChild(botao);
        }

        const botaoDetalhe = document.createElement('button');
        botaoDetalhe.type = 'button';
        botaoDetalhe.className = 'btn btn-suave';
        botaoDetalhe.textContent = 'Ver OS';
        botaoDetalhe.addEventListener('click', async () => {
            await ctxGlobal.navegarPara('ordens');
            await abrirDetalhe(os.id);
        });
        acoes.appendChild(botaoDetalhe);

        if (os.status === 'ProntaParaRetirada') {
            const zap = document.createElement('a');
            zap.className = 'btn btn-zap';
            zap.target = '_blank';
            zap.rel = 'noopener';
            zap.textContent = '📲 Avisar cliente';
            zap.href = linkZap(os.cliente?.telefoneWhatsApp, mensagemProntaRetirada(os));
            acoes.appendChild(zap);
        }

        lista.appendChild(no);
    });
}

async function transicionar(os, destino) {
    if (destino === 'Cancelada' &&
        !confirm('Cancelar esta OS? As peças reservadas serão devolvidas ao estoque.')) {
        return;
    }

    try {
        await put(`/api/ordens-servico/${os.id}/status`, { novoStatus: destino });
        ctxGlobal.avisar(`OS nº ${os.numeroOS}: ${TEXTO_STATUS[destino]}.`);
        await carregar(document.querySelector('#conteudo'));
    } catch (erro) {
        ctxGlobal.avisar(erro.message, 'erro');
    }
}
