// Abertura e gestão de OS: lista, criação (3 tipos), detalhe com
// fluxo de status, itens, financeiro (desconto, sinal, pagamentos),
// checklist de retirada, WhatsApp e peças defeituosas.

import { get, post, put } from '../api.js';
import {
    moeda, data, dataHora, esc, html, TEXTO_TIPO, TEXTO_TURNO, TEXTO_FORMA,
    TEXTO_TIPO_ITEM, TEXTO_STATUS, TRANSICOES, seloStatus, seloTipo,
    linkZap, mensagemAprovacao, mensagemProntaRetirada
} from '../util.js';

let ctxGlobal = null;

const ROTULO_TRANSICAO = {
    AguardandoAvaliacao: { EmExecucao: 'Iniciar execução', AguardandoAprovacao: 'Enviar orçamento ao cliente', Cancelada: 'Cancelar OS' },
    AguardandoAprovacao: { EmExecucao: 'Cliente aprovou — iniciar', Cancelada: 'Cancelar OS' },
    EmExecucao: { ProntaParaRetirada: 'Marcar pronta para retirada', PausadaImprevisto: 'Pausar (imprevisto)', Cancelada: 'Cancelar OS' },
    PausadaImprevisto: { EmExecucao: 'Retomar execução', Cancelada: 'Cancelar OS' },
    ProntaParaRetirada: { Encerrada: 'Encerrar OS (checklist + pagamento)' }
};

export async function renderizar(alvo, ctx) {
    ctxGlobal = ctx;
    await listar(alvo);
}

/** Abre o detalhe de uma OS a partir de outra tela (ex.: fila). */
export async function abrirDetalhe(id) {
    const alvo = document.querySelector('#conteudo');
    await detalhe(alvo, id);
}

// ============================================================
// Lista de OS
// ============================================================

async function listar(alvo) {
    const ordens = await get('/api/ordens-servico');

    alvo.innerHTML = `
        <section class="painel">
            <div class="cabecalho-painel">
                <h2>Ordens de Serviço</h2>
                <button class="btn btn-primario" id="btn-nova-os" type="button">+ Nova OS</button>
            </div>

            <div class="form-linha" style="margin-bottom:1rem">
                <label class="campo"><span>Filtrar por status</span>
                    <select id="filtro-status">
                        <option value="">Todos</option>
                        ${Object.entries(TEXTO_STATUS).map(([valor, rotulo]) =>
                            `<option value="${valor}">${rotulo}</option>`).join('')}
                    </select>
                </label>
                <label class="campo"><span>Buscar (cliente, nº ou bike)</span>
                    <input id="filtro-texto" placeholder="Ex.: 12, Maria, Caloi"></label>
            </div>

            <div id="form-nova" hidden></div>
            <div id="lista-os"></div>
        </section>
    `;

    const desenhar = () => {
        const status = alvo.querySelector('#filtro-status').value;
        const texto = alvo.querySelector('#filtro-texto').value.trim().toLowerCase();
        const filtradas = ordens.filter((os) => {
            if (status && os.status !== status) return false;
            if (!texto) return true;
            const busca = [
                os.numeroOS, os.cliente?.nomeCompleto, os.bicicleta?.marca,
                os.bicicleta?.modelo, os.bicicleta?.cor
            ].join(' ').toLowerCase();
            return busca.includes(texto);
        });
        desenharLista(alvo.querySelector('#lista-os'), filtradas);
    };

    alvo.querySelector('#filtro-status').addEventListener('change', desenhar);
    alvo.querySelector('#filtro-texto').addEventListener('input', desenhar);
    desenhar();

    alvo.querySelector('#btn-nova-os').addEventListener('click', async () => {
        const form = alvo.querySelector('#form-nova');
        if (!form.hidden) {
            form.hidden = true;
            return;
        }
        form.innerHTML = '<p class="vazio">Carregando formulário…</p>';
        form.hidden = false;
        try {
            await montarFormularioNovaOS(form);
        } catch (erro) {
            form.innerHTML = `<p class="mensagem erro">${esc(erro.message)}</p>`;
        }
    });
}

function desenharLista(contenedor, ordens) {
    if (!ordens.length) {
        contenedor.innerHTML = '<p class="vazio">Nenhuma OS encontrada.</p>';
        return;
    }

    contenedor.innerHTML = '';
    for (const os of ordens) {
        const cartao = document.createElement('article');
        cartao.className = 'cartao-os';
        cartao.innerHTML = `
            <div class="titulo-os">
                <b>OS nº ${os.numeroOS}</b>
                ${seloTipo(os.tipo)}
                ${seloStatus(os.status)}
            </div>
            <div class="dados-os">
                ${esc(os.cliente?.nomeCompleto || '—')} ·
                ${esc(`${os.bicicleta?.marca ?? ''} ${os.bicicleta?.modelo ?? ''}`.trim() || '—')}<br>
                Entrada: ${dataHora(os.dataHoraEntrada)} ·
                Previsão: ${os.previsaoEntrega ? `${data(os.previsaoEntrega)} (${TEXTO_TURNO[os.turno] || '—'})` : '—'} ·
                Total: <b>${moeda(os.valorTotal)}</b>
            </div>
            <div class="acoes-os">
                <button class="btn btn-mini" type="button">Abrir OS</button>
            </div>
        `;
        cartao.querySelector('button').addEventListener('click', () => detalhe(contenedor, os.id));
        contenedor.appendChild(cartao);
    }
}

// ============================================================
// Formulário de nova OS
// ============================================================

async function montarFormularioNovaOS(form) {
    const [clientes, bicicletas, ordens, pecas] = await Promise.all([
        get('/api/clientes'), get('/api/bicicletas'),
        get('/api/ordens-servico'), get('/api/pecas')
    ]);

    const encerradas = ordens.filter((os) => os.status === 'Encerrada');

    form.innerHTML = `
        <section class="painel" style="border-color: var(--destaque); margin-bottom:1rem">
            <h3>Nova Ordem de Serviço</h3>
            <p id="nova-erro" class="mensagem erro" hidden></p>

            <form id="form-os" class="form-linha">
                <label class="campo"><span>Tipo de OS</span>
                    <select id="n-tipo" required>
                        <option value="ServicoDireto">Serviço Direto</option>
                        <option value="ParaOrcamento">Para Orçamento</option>
                        <option value="RetornoGarantia">Retorno em Garantia</option>
                    </select>
                </label>

                <label class="campo"><span>Cliente</span>
                    <select id="n-cliente" required>
                        <option value="">Selecione…</option>
                        ${clientes.map((c) => `<option value="${c.id}">${esc(c.nomeCompleto)}</option>`).join('')}
                    </select>
                </label>

                <label class="campo"><span>Bicicleta</span>
                    <select id="n-bike" required>
                        <option value="">Selecione…</option>
                        ${bicicletas.map((b) =>
                            `<option value="${b.id}">${esc(`${b.marca} ${b.modelo} — ${b.cor}`)}</option>`).join('')}
                    </select>
                </label>

                <label class="campo"><span>Previsão de entrega</span>
                    <input id="n-previsao" type="date" required></label>

                <label class="campo"><span>Turno</span>
                    <select id="n-turno" required>
                        <option value="Manha">Manhã</option>
                        <option value="Tarde">Tarde</option>
                    </select>
                </label>

                <label class="campo" id="campo-original" hidden><span>OS original (encerrada há menos de 90 dias)</span>
                    <select id="n-original">
                        <option value="">Selecione…</option>
                        ${encerradas.map((os) =>
                            `<option value="${os.id}">OS nº ${os.numeroOS} — ${esc(os.cliente?.nomeCompleto || '')}</option>`).join('')}
                    </select>
                </label>
            </form>

            <label class="campo"><span>Relato do cliente *</span>
                <textarea id="n-relato" placeholder="Ex.: freio traseiro rangeando"></textarea></label>

            <label class="campo"><span>Acessórios entregues</span>
                <textarea id="n-acessorios" placeholder="Ex.: suporte de garrafa, lanterna"></textarea></label>

            <h3>Itens da OS (peças e serviços)</h3>
            <div id="n-itens"></div>
            <button class="btn btn-suave" id="n-add-item" type="button">+ Adicionar item</button>

            <div class="modal-acoes">
                <button class="btn btn-suave" id="n-cancelar" type="button">Cancelar</button>
                <button class="btn btn-primario" id="n-salvar" type="button">Criar OS</button>
            </div>
        </section>
    `;

    if (!clientes.length || !bicicletas.length) {
        form.querySelector('#nova-erro').textContent =
            'Cadastre ao menos um cliente e uma bicicleta antes de abrir uma OS.';
        form.querySelector('#nova-erro').hidden = false;
    }

    const selecionarTipo = () => {
        const tipo = form.querySelector('#n-tipo').value;
        form.querySelector('#campo-original').hidden = tipo !== 'RetornoGarantia';
        form.querySelector('#n-itens').dataset.obrigatorio = tipo === 'ServicoDireto' ? '1' : '';
        if (tipo === 'RetornoGarantia') form.querySelector('#n-itens').innerHTML = '';
    };

    form.querySelector('#n-tipo').addEventListener('change', selecionarTipo);

    let contadorItem = 0;
    const adicionarItem = () => {
        const linha = html(`
            <div class="form-linha" style="margin-bottom:.5rem" data-item>
                <label class="campo"><span>Tipo</span>
                    <select data-i-tipo>
                        <option value="Peca">Peça</option>
                        <option value="Servico">Serviço</option>
                    </select></label>
                <label class="campo"><span>Descrição</span><input data-i-descricao required></label>
                <label class="campo"><span>Qtd</span><input data-i-qtd type="number" min="1" value="1" required></label>
                <label class="campo"><span>Valor unit. (R$)</span><input data-i-valor type="number" step="0.01" min="0" value="0" required></label>
                <label class="campo" data-i-campo-peca hidden><span>Peça (estoque)</span>
                    <select data-i-peca>
                        <option value="">Sem vínculo</option>
                        ${pecas.map((p) =>
                            `<option value="${p.id}">${esc(p.nome)} — disp. ${p.saldoDisponivel}</option>`).join('')}
                    </select></label>
                <button class="btn btn-mini btn-perigo" data-i-remover type="button">✕</button>
            </div>
        `);

        const no = linha.firstElementChild;
        const campoPeca = no.querySelector('[data-i-campo-peca]');
        no.querySelector('[data-i-tipo]').addEventListener('change', (evento) => {
            campoPeca.hidden = evento.target.value !== 'Peca';
        });
        no.querySelector('[data-i-remover]').addEventListener('click', () => no.remove());
        form.querySelector('#n-itens').appendChild(no);
        contadorItem++;
    };

    form.querySelector('#n-add-item').addEventListener('click', adicionarItem);
    adicionarItem();
    selecionarTipo();

    form.querySelector('#n-cancelar').addEventListener('click', () => { form.hidden = true; });

    form.querySelector('#n-salvar').addEventListener('click', async () => {
        const erroEl = form.querySelector('#nova-erro');
        erroEl.hidden = true;

        const tipo = form.querySelector('#n-tipo').value;
        const clienteId = Number(form.querySelector('#n-cliente').value);
        const bicicletaId = Number(form.querySelector('#n-bike').value);
        const previsaoEntrega = form.querySelector('#n-previsao').value;
        const turno = form.querySelector('#n-turno').value;
        const relatoCliente = form.querySelector('#n-relato').value.trim();
        const acessorios = form.querySelector('#n-acessorios').value.trim();
        const originalId = form.querySelector('#n-original').value;

        const itens = [...form.querySelectorAll('[data-item]')].map((no) => {
            const pecaId = no.querySelector('[data-i-peca]').value;
            return {
                tipo: no.querySelector('[data-i-tipo]').value,
                descricao: no.querySelector('[data-i-descricao]').value.trim(),
                quantidade: Number(no.querySelector('[data-i-qtd]').value),
                valorUnitario: Number(no.querySelector('[data-i-valor]').value),
                ...(no.querySelector('[data-i-tipo]').value === 'Peca' && pecaId
                    ? { pecaId: Number(pecaId) } : {})
            };
        }).filter((item) => item.descricao);

        if (!clienteId || !bicicletaId || !previsaoEntrega || !relatoCliente) {
            erroEl.textContent = 'Preencha cliente, bicicleta, previsão de entrega e relato do cliente.';
            erroEl.hidden = false;
            return;
        }
        if (tipo === 'ServicoDireto' && itens.length === 0) {
            erroEl.textContent = 'Serviço Direto exige ao menos um item com preço fechado.';
            erroEl.hidden = false;
            return;
        }
        if (tipo === 'RetornoGarantia' && !originalId) {
            erroEl.textContent = 'Retorno em Garantia exige a OS original encerrada há menos de 90 dias.';
            erroEl.hidden = false;
            return;
        }

        try {
            const criada = await post('/api/ordens-servico', {
                tipo, clienteId, bicicletaId, previsaoEntrega, turno,
                relatoCliente, acessorios, itens,
                ...(originalId ? { ordemServicoOriginalId: Number(originalId) } : {})
            });
            ctxGlobal.avisar(`OS nº ${criada.numeroOS} criada com sucesso.`);
            await listar(document.querySelector('#conteudo'));
        } catch (erro) {
            erroEl.textContent = erro.message;
            erroEl.hidden = false;
        }
    });
}

// ============================================================
// Detalhe da OS
// ============================================================

async function detalhe(contenedor, id) {
    const os = await get(`/api/ordens-servico/${id}`);
    contenedor.innerHTML = '';

    const pagamentos = os.pagamentos || [];
    const totalPago = pagamentos.reduce((soma, p) => soma + p.valorPago, 0);
    const saldo = Math.max(0, os.valorTotal - totalPago);
    const atribuicao = (os.atribuicoes || []).slice(-1)[0];

    const raiz = html(`
        <div>
            <div class="cabecalho-painel">
                <h2>OS nº ${os.numeroOS} ${seloTipo(os.tipo)} ${seloStatus(os.status)}</h2>
                <button class="btn btn-suave" id="d-voltar" type="button">← Voltar à lista</button>
            </div>

            <p id="d-erro" class="mensagem erro" hidden></p>

            <section class="painel">
                <div class="dados-grid">
                    <div><span>Cliente</span>${esc(os.cliente?.nomeCompleto || '—')}</div>
                    <div><span>WhatsApp</span>${esc(os.cliente?.telefoneWhatsApp || '—')}</div>
                    <div><span>Bicicleta</span>${esc(`${os.bicicleta?.marca ?? ''} ${os.bicicleta?.modelo ?? ''} — ${os.bicicleta?.cor ?? ''}`.trim())}</div>
                    <div><span>Entrada</span>${dataHora(os.dataHoraEntrada)}</div>
                    <div><span>Previsão</span>${os.previsaoEntrega ? `${data(os.previsaoEntrega)} (${TEXTO_TURNO[os.turno] || '—'})` : '—'}</div>
                    <div><span>Responsável</span>${esc(os.usuario?.nome || '—')}</div>
                    <div><span>Mecânico atribuído</span>${esc(atribuicao?.usuario?.nome || 'Não atribuído')}</div>
                    <div><span>Valor total</span><b>${moeda(os.valorTotal)}</b> ${os.desconto > 0 ? `<small>(desconto ${os.desconto}%)</small>` : ''}</div>
                    <div><span>Pago</span>${moeda(totalPago)}</div>
                    <div><span>Saldo em aberto</span><b>${moeda(saldo)}</b></div>
                </div>

                <p><b>Relato:</b> ${esc(os.relatoCliente || '—')}</p>
                <p><b>Acessórios:</b> ${esc(os.acessorios || '—')}</p>

                <div class="acoes-os" id="d-zap"></div>
            </section>

            <div class="grade grade-2" style="margin-top:1rem">
                <section class="painel">
                    <h3>Itens da OS</h3>
                    <div id="d-itens"></div>
                    <div id="d-form-item" hidden>
                        <form class="form-linha" id="form-item">
                            <label class="campo"><span>Tipo</span>
                                <select id="i-tipo">
                                    <option value="Peca">Peça</option>
                                    <option value="Servico">Serviço</option>
                                </select></label>
                            <label class="campo"><span>Descrição</span><input id="i-descricao" required></label>
                            <label class="campo"><span>Qtd</span><input id="i-qtd" type="number" min="1" value="1" required></label>
                            <label class="campo"><span>Valor unit. (R$)</span><input id="i-valor" type="number" step="0.01" min="0" value="0" required></label>
                            <label class="campo" id="i-campo-peca" hidden><span>Peça</span>
                                <select id="i-peca"><option value="">Sem vínculo</option></select></label>
                            <button class="btn btn-primario" type="submit">Adicionar</button>
                        </form>
                    </div>
                    <button class="btn btn-suave btn-mini" id="d-add-item" type="button">+ Adicionar item</button>
                </section>

                <section class="painel">
                    <h3>Status da OS</h3>
                    <div class="acoes-os" id="d-status"></div>
                    <h3 style="margin-top:1rem">Mecânico responsável</h3>
                    <form class="form-linha" id="form-atribuicao">
                        <label class="campo"><span>Mecânico</span>
                            <select id="d-mecanico"><option value="">Selecione…</option></select></label>
                        <button class="btn btn-suave" type="submit">Atribuir</button>
                    </form>
                </section>
            </div>

            <section class="painel" style="margin-top:1rem">
                <h3>Financeiro</h3>
                <div class="grade grade-2">
                    <div>
                        <h3 style="font-size:.95rem">Pagamentos recebidos</h3>
                        <div id="d-pagamentos"></div>
                        <form class="form-linha" id="form-pagamento">
                            <label class="campo"><span>Forma</span>
                                <select id="pg-forma">
                                    ${Object.entries(TEXTO_FORMA).map(([v, r]) => `<option value="${v}">${r}</option>`).join('')}
                                </select></label>
                            <label class="campo"><span>Valor (R$)</span>
                                <input id="pg-valor" type="number" step="0.01" min="0.01" value="${saldo.toFixed(2)}" required></label>
                            <button class="btn btn-primario" type="submit">Registrar pagamento</button>
                        </form>
                    </div>

                    <div>
                        <h3 style="font-size:.95rem">Desconto (só Pix/Dinheiro)</h3>
                        <form class="form-linha" id="form-desconto">
                            <label class="campo"><span>%</span>
                                <input id="ds-percentual" type="number" step="0.1" min="0" max="100" value="${os.desconto || 0}"></label>
                            <label class="campo"><span>Forma</span>
                                <select id="ds-forma">
                                    <option value="Pix">Pix</option>
                                    <option value="Dinheiro">Dinheiro</option>
                                </select></label>
                            <button class="btn btn-suave" type="submit">Aplicar</button>
                        </form>
                        <small>Atendente até 10%; acima disso só o Dono. Cartão não aceita desconto.</small>

                        <h3 style="font-size:.95rem; margin-top:1rem">Sinal de encomenda 50%</h3>
                        <div id="d-sinal"></div>
                    </div>
                </div>
            </section>

            <section class="painel" style="margin-top:1rem">
                <h3>Peça defeituosa / perda (sem cobrar do cliente)</h3>
                <form class="form-linha" id="form-defeito">
                    <label class="campo"><span>Peça</span>
                        <select id="df-peca"><option value="">Selecione…</option></select></label>
                    <label class="campo"><span>Quantidade</span>
                        <input id="df-qtd" type="number" min="1" value="1"></label>
                    <label class="campo"><span>Motivo (obrigatório)</span>
                        <input id="df-motivo" placeholder="Ex.: defecto de fábrica" required></label>
                    <button class="btn btn-perigo" type="submit">Registrar baixa por defeito</button>
                </form>
            </section>
        </div>
    `);

    contenedor.appendChild(raiz);
    // O fragmento esvazia após o append — referencia o elemento inserido
    const raizEl = contenedor.firstElementChild;
    const $d = (seletor) => raizEl.querySelector(seletor);

    $d('#d-voltar').addEventListener('click', () => listar(contenedor));

    // ---- Botões de WhatsApp (SPEC, seção 4) ----
    const acoesZap = $d('#d-zap');
    if (os.status === 'AguardandoAprovacao') {
        acoesZap.innerHTML = `<a class="btn btn-zap" target="_blank" rel="noopener"
            href="${linkZap(os.cliente?.telefoneWhatsApp, mensagemAprovacao(os))}">📲 Enviar orçamento no WhatsApp</a>`;
    } else if (os.status === 'ProntaParaRetirada') {
        acoesZap.innerHTML = `<a class="btn btn-zap" target="_blank" rel="noopener"
            href="${linkZap(os.cliente?.telefoneWhatsApp, mensagemProntaRetirada(os))}">📲 Avisar "pronta para retirada"</a>`;
    }

    // ---- Itens ----
    desenharItens();

    function desenharItens() {
        const alvoItens = $d('#d-itens');
        if (!os.itens.length) {
            alvoItens.innerHTML = '<p class="vazio">Nenhum item registrado.</p>';
        } else {
            alvoItens.innerHTML = `
                <table class="tabela">
                    <thead><tr><th>Tipo</th><th>Descrição</th><th class="num">Qtd</th><th class="num">Unitário</th><th class="num">Total</th></tr></thead>
                    <tbody>
                        ${os.itens.map((item) => `
                            <tr>
                                <td>${TEXTO_TIPO_ITEM[item.tipo] || item.tipo} ${item.reservada ? '<span class="selo selo-verde">reservada</span>' : ''}</td>
                                <td>${esc(item.descricao)}</td>
                                <td class="num">${item.quantidade}</td>
                                <td class="num">${moeda(item.valorUnitario)}</td>
                                <td class="num">${moeda(item.quantidade * item.valorUnitario)}</td>
                            </tr>`).join('')}
                    </tbody>
                </table>`;
        }
    }

    $d('#d-add-item').addEventListener('click', async () => {
        const formItem = $d('#d-form-item');
        if (formItem.hidden) {
            const pecas = await get('/api/pecas');
            $d('#i-peca').innerHTML = '<option value="">Sem vínculo</option>' +
                pecas.map((p) => `<option value="${p.id}">${esc(p.nome)} — disp. ${p.saldoDisponivel}</option>`).join('');
            formItem.hidden = false;
        } else {
            formItem.hidden = true;
        }
    });

    $d('#i-tipo').addEventListener('change', (evento) => {
        $d('#i-campo-peca').hidden = evento.target.value !== 'Peca';
    });

    $d('#form-item').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        const pecaId = $d('#i-peca').value;
        try {
            const item = await post(`/api/ordens-servico/${os.id}/itens`, {
                tipo: $d('#i-tipo').value,
                descricao: $d('#i-descricao').value.trim(),
                quantidade: Number($d('#i-qtd').value),
                valorUnitario: Number($d('#i-valor').value),
                ...(pecaId ? { pecaId: Number(pecaId) } : {})
            });
            os.itens.push(item);
            ctxGlobal.avisar('Item adicionado.');
            await recarregarDetalhe();
        } catch (erro) {
            mostrarErro(erro.message);
        }
    });

    // ---- Transições de status ----
    const acoesStatus = $d('#d-status');
    const transicoes = TRANSICOES[os.status] || [];
    if (!transicoes.length) {
        acoesStatus.innerHTML = '<span class="vazio">Estado final — nenhuma ação disponível.</span>';
    }
    for (const destino of transicoes) {
        const botao = document.createElement('button');
        botao.type = 'button';
        botao.className = 'btn ' +
            (destino === 'Cancelada' ? 'btn-perigo' :
                destino === 'Encerrada' ? 'btn-primario' : '');
        botao.textContent = (ROTULO_TRANSICAO[os.status] || {})[destino] ||
            `Mover para: ${TEXTO_STATUS[destino]}`;
        botao.addEventListener('click', () => transicionar(destino));
        acoesStatus.appendChild(botao);
    }

    async function transicionar(destino) {
        if (destino === 'Encerrada') {
            await encerrarComChecklist();
            return;
        }
        if (destino === 'Cancelada' &&
            !confirm('Cancelar esta OS? As peças reservadas serão devolvidas ao estoque.')) {
            return;
        }
        try {
            await put(`/api/ordens-servico/${os.id}/status`, { novoStatus: destino });
            ctxGlobal.avisar(`Status alterado para: ${TEXTO_STATUS[destino]}.`);
            await recarregarDetalhe();
        } catch (erro) {
            mostrarErro(erro.message);
        }
    }

    // Checklist de retirada antes de encerrar (SPEC, seção 4)
    async function encerrarComChecklist() {
        const acessorios = (os.acessorios || '').split(/[;\n]/).map((a) => a.trim()).filter(Boolean);
        const lista = acessorios.length
            ? acessorios.map((a) => `<li>☑️ ${esc(a)}</li>`).join('')
            : '<li class="vazio">Nenhum acessório anotado na entrada.</li>';

        const dialogo = html(`
            <dialog class="modal modal-largo">
                <form method="dialog" class="modal-conteudo">
                    <h2>Checklist de retirada — OS nº ${os.numeroOS}</h2>
                    <p>Confira os acessórios entregues na entrada:</p>
                    <ul class="checklist">${lista}</ul>
                    <p><b>Total:</b> ${moeda(os.valorTotal)} · <b>Pago:</b> ${moeda(totalPago)}</p>
                    <p class="mensagem ok">O encerramento é liberado somente com o pagamento total confirmado.</p>
                    <div class="modal-acoes">
                        <button class="btn btn-suave" value="cancelar" type="submit">Voltar</button>
                        <button class="btn btn-primario" value="confirmar" type="submit">Confirmar pagamento e encerrar</button>
                    </div>
                </form>
            </dialog>
        `);

        const no = dialogo.firstElementChild;
        document.body.appendChild(no);
        no.showModal();
        no.addEventListener('close', async () => {
            const acao = no.returnValue;
            no.remove();
            if (acao !== 'confirmar') return;
            try {
                await put(`/api/ordens-servico/${os.id}/status`, { novoStatus: 'Encerrada' });
                ctxGlobal.avisar('OS encerrada e baixa de estoque aplicada.');
                await recarregarDetalhe();
            } catch (erro) {
                mostrarErro(erro.message);
            }
        });
    }

    // ---- Atribuição de mecânico ----
    const usuarios = await get('/api/usuarios');
    const mecanicos = usuarios.filter((u) => u.perfil === 'Mecanico' && u.ativo);
    $d('#d-mecanico').innerHTML = '<option value="">Selecione…</option>' +
        mecanicos.map((u) => `<option value="${u.id}">${esc(u.nome)}</option>`).join('');

    $d('#form-atribuicao').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        const usuarioId = Number($d('#d-mecanico').value);
        if (!usuarioId) return;
        try {
            await post(`/api/ordens-servico/${os.id}/atribuicao`, { usuarioId });
            ctxGlobal.avisar('Mecânico atribuído à OS.');
            await recarregarDetalhe();
        } catch (erro) {
            mostrarErro(erro.message);
        }
    });

    // ---- Financeiro: pagamentos, desconto e sinal ----
    function desenharPagamentos() {
        const alvoPag = $d('#d-pagamentos');
        if (!pagamentos.length) {
            alvoPag.innerHTML = '<p class="vazio">Nenhum pagamento registrado.</p>';
            return;
        }
        alvoPag.innerHTML = `
            <table class="tabela">
                <thead><tr><th>Data</th><th>Forma</th><th class="num">Valor</th></tr></thead>
                <tbody>
                    ${pagamentos.map((p) => `
                        <tr>
                            <td>${dataHora(p.dataHora)}${p.ehSinal ? ' <span class="selo selo-azul">sinal 50%</span>' : ''}</td>
                            <td>${TEXTO_FORMA[p.forma] || p.forma}</td>
                            <td class="num">${moeda(p.valorPago)}</td>
                        </tr>`).join('')}
                </tbody>
            </table>`;
    }
    desenharPagamentos();

    $d('#form-pagamento').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        try {
            const pagamento = await post(`/api/ordens-servico/${os.id}/pagamentos`, {
                forma: $d('#pg-forma').value,
                valorPago: Number($d('#pg-valor').value)
            });
            pagamentos.push(pagamento);
            ctxGlobal.avisar('Pagamento registrado.');
            await recarregarDetalhe();
        } catch (erro) {
            mostrarErro(erro.message);
        }
    });

    $d('#form-desconto').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        try {
            await put(`/api/ordens-servico/${os.id}/desconto`, {
                percentual: Number($d('#ds-percentual').value),
                formaPagamento: $d('#ds-forma').value
            });
            ctxGlobal.avisar('Desconto aplicado ao valor total.');
            await recarregarDetalhe();
        } catch (erro) {
            mostrarErro(erro.message);
        }
    });

    // Sinal de 50%: só OS Para Orçamento com peça sem saldo
    const alvoSinal = $d('#d-sinal');
    if (os.tipo === 'ParaOrcamento') {
        const itensPeca = os.itens.filter((i) => i.pecaId);
        if (itensPeca.length) {
            alvoSinal.innerHTML = `
                <form class="form-linha" id="form-sinal">
                    <label class="campo"><span>Peça encomendada</span>
                        <select id="sn-peca">
                            ${itensPeca.map((i) => `<option value="${i.pecaId}">${esc(i.descricao)}</option>`).join('')}
                        </select></label>
                    <label class="campo"><span>Forma</span>
                        <select id="sn-forma">
                            <option value="Pix">Pix</option>
                            <option value="Dinheiro">Dinheiro</option>
                        </select></label>
                    <button class="btn btn-suave" type="submit">Receber sinal 50%</button>
                </form>`;
            $d('#form-sinal').addEventListener('submit', async (evento) => {
                evento.preventDefault();
                try {
                    await post(`/api/ordens-servico/${os.id}/sinal`, {
                        pecaId: Number($d('#sn-peca').value),
                        formaPagamento: $d('#sn-forma').value
                    });
                    ctxGlobal.avisar('Sinal de 50% registrado.');
                    await recarregarDetalhe();
                } catch (erro) {
                    mostrarErro(erro.message);
                }
            });
        } else {
            alvoSinal.innerHTML = '<p class="vazio">Só para OS Para Orçamento com peça encomendada.</p>';
        }
    } else {
        alvoSinal.innerHTML = '<p class="vazio">Só para OS Para Orçamento com peça fora de estoque.</p>';
    }

    // ---- Peça defeituosa ----
    const selectDefeito = $d('#df-peca');
    const itensPecaDefeito = os.itens.filter((i) => i.pecaId);
    selectDefeito.innerHTML = '<option value="">Selecione…</option>' +
        itensPecaDefeito.map((i) => `<option value="${i.pecaId}">${esc(i.descricao)}</option>`).join('');

    $d('#form-defeito').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        const pecaId = Number($d('#df-peca').value);
        const motivo = $d('#df-motivo').value.trim();
        if (!pecaId) { mostrarErro('Selecione a peça avariada.'); return; }
        if (!motivo) { mostrarErro('O motivo é obrigatório.'); return; }
        try {
            await post(`/api/ordens-servico/${os.id}/pecas-defeituosas`, {
                pecaId,
                quantidade: Number($d('#df-qtd').value),
                motivo
            });
            ctxGlobal.avisar('Baixa por perda/defeito registrada e peça boa reservada.');
            await recarregarDetalhe();
        } catch (erro) {
            mostrarErro(erro.message);
        }
    });

    // ---- Auxiliares ----
    function mostrarErro(mensagem) {
        const erroEl = $d('#d-erro');
        erroEl.textContent = mensagem;
        erroEl.hidden = false;
        window.scrollTo({ top: 0, behavior: 'smooth' });
    }

    async function recarregarDetalhe() {
        await detalhe(contenedor, os.id);
    }
}
