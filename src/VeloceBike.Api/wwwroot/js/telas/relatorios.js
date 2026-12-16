// Relatórios gerenciais (SPEC, seção 5): 3 blocos com filtro de
// período — acesso exclusivo do perfil Dono (validado no servidor).

import { get } from '../api.js';
import { moeda, esc, data, TEXTO_STATUS } from '../util.js';

let ctxGlobal = null;

export async function renderizar(alvo, ctx) {
    ctxGlobal = ctx;

    const hoje = new Date();
    const primeiroDia = new Date(hoje.getFullYear(), hoje.getMonth(), 1);
    // Data local (não UTC) para não deslocar o dia no fuso do Brasil
    const iso = (d) =>
        `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

    alvo.innerHTML = `
        <section class="painel">
            <div class="cabecalho-painel">
                <h2>📊 Relatórios Gerenciais</h2>
                <span class="selo selo-azul">Painel do Dono</span>
            </div>

            <form class="form-linha" id="form-periodo" style="margin-bottom:1rem">
                <label class="campo"><span>De</span><input type="date" id="rp-de" value="${iso(primeiroDia)}"></label>
                <label class="campo"><span>Até</span><input type="date" id="rp-ate" value="${iso(hoje)}"></label>
                <button class="btn btn-primario" type="submit">Gerar</button>
            </form>

            <div id="relatorios">
                <p class="vazio">Escolha o período e clique em Gerar.</p>
            </div>
        </section>
    `;

    alvo.querySelector('#form-periodo').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        await gerar(alvo);
    });

    await gerar(alvo);
}

async function gerar(alvo) {
    const de = alvo.querySelector('#rp-de').value;
    const ate = alvo.querySelector('#rp-ate').value;
    const consulta = `?de=${de}&ate=${ate}`;
    const destino = alvo.querySelector('#relatorios');
    destino.innerHTML = '<p class="vazio">Carregando…</p>';

    try {
        const [faturamento, prejuizos, produtividade] = await Promise.all([
            get(`/api/relatorios/faturamento${consulta}`),
            get(`/api/relatorios/prejuizos-garantias${consulta}`),
            get(`/api/relatorios/produtividade${consulta}`)
        ]);

        destino.innerHTML = `
            <div class="grade grade-2">
                <!-- Bloco 1 -->
                <section class="painel">
                    <h3>1. Faturamento e Descontos</h3>
                    <div class="dados-grid">
                        <div><span>Mão de obra</span><b>${moeda(faturamento.maoObra)}</b></div>
                        <div><span>Peças</span><b>${moeda(faturamento.pecas)}</b></div>
                        <div><span>Descontos no período</span><b>${moeda(faturamento.totalDescontos)}</b></div>
                    </div>
                    <table class="tabela">
                        <thead><tr><th>Forma de pagamento</th><th class="num">Total</th></tr></thead>
                        <tbody>
                            ${(faturamento.porFormaPagamento || []).map((f) => `
                                <tr><td>${esc(f.forma)}</td><td class="num">${moeda(f.total)}</td></tr>`).join('')
                            || '<tr><td colspan="2" class="vazio">Sem movimento no período.</td></tr>'}
                        </tbody>
                    </table>
                </section>

                <!-- Bloco 2 -->
                <section class="painel">
                    <h3>2. Prejuízos e Garantias</h3>
                    <div class="dados-grid">
                        <div><span>Custo total de prejuízos</span><b>${moeda(prejuizos.custoTotalPrejuizos)}</b></div>
                        <div><span>OS em garantia</span><b>${prejuizos.quantidadeGarantias}</b></div>
                    </div>
                    <table class="tabela">
                        <thead><tr><th>Peça</th><th class="num">Qtd</th><th class="num">Custo</th><th>Motivo</th></tr></thead>
                        <tbody>
                            ${(prejuizos.prejuizos || []).map((p) => `
                                <tr>
                                    <td>${esc(p.peca)}${p.numeroOS ? `<br><small>OS nº ${p.numeroOS}</small>` : ''}</td>
                                    <td class="num">${p.quantidade}</td>
                                    <td class="num">${moeda(p.custoTotal)}</td>
                                    <td><small>${esc(p.motivo)}</small></td>
                                </tr>`).join('')
                            || '<tr><td colspan="4" class="vazio">Nenhuma perda no período.</td></tr>'}
                        </tbody>
                    </table>
                    ${(prejuizos.garantias || []).length ? `
                        <h3 style="margin-top:1rem">Garantias</h3>
                        <table class="tabela">
                            <thead><tr><th>OS</th><th>Cliente</th><th>Status</th></tr></thead>
                            <tbody>
                                ${prejuizos.garantias.map((g) => `
                                    <tr>
                                        <td>nº ${g.numeroOS}<br><small>${data(g.dataHoraEntrada)}</small></td>
                                        <td>${esc(g.cliente)}</td>
                                        <td>${TEXTO_STATUS[g.status] || g.status}</td>
                                    </tr>`).join('')}
                            </tbody>
                        </table>` : ''}
                </section>

                <!-- Bloco 3 -->
                <section class="painel">
                    <h3>3. Produtividade e Dinheiro Parado</h3>
                    <table class="tabela">
                        <thead><tr><th>Mecânico</th><th class="num">OS encerradas</th></tr></thead>
                        <tbody>
                            ${(produtividade.osEncerradasPorMecanico || []).map((m) => `
                                <tr><td>${esc(m.nome)}</td><td class="num">${m.osEncerradas}</td></tr>`).join('')
                            || '<tr><td colspan="2" class="vazio">Nenhuma OS encerrada no período.</td></tr>'}
                        </tbody>
                    </table>
                    <div class="dados-grid" style="margin-top:.8rem">
                        <div><span>Parado em orçamentos aguardando</span><b>${moeda(produtividade.valorOrcamentosAguardando)}</b></div>
                        <div><span>Parado em bikes prontas (7+ dias)</span><b>${moeda(produtividade.valorBikesProntasParadas)}</b></div>
                    </div>
                </section>
            </div>
        `;
    } catch (erro) {
        destino.innerHTML = `<p class="mensagem erro">${esc(erro.message)}</p>`;
        if (ctxGlobal) ctxGlobal.avisar(erro.message, 'erro');
    }
}
