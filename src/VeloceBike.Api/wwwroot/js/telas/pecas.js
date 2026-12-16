// Cadastro e estoque de peças: lista, nova peça, entrada de
// mercadoria e alteração de preços (SPEC, seção 3).

import { get, post, put } from '../api.js';
import { sessao } from '../sessao.js';
import { moeda, esc } from '../util.js';

let ctxGlobal = null;

export async function renderizar(alvo, ctx) {
    ctxGlobal = ctx;
    await carregar(alvo);
}

async function carregar(alvo) {
    const pecas = await get('/api/pecas');
    const soDono = sessao.temPerfil('Dono');

    alvo.innerHTML = `
        <section class="painel">
            <div class="cabecalho-painel">
                <h2>Peças e Estoque</h2>
                <button class="btn btn-primario" id="btn-nova-peca" type="button">+ Nova peça</button>
            </div>

            <div id="form-nova" hidden>
                <form id="form-peca" class="form-linha" style="margin-bottom:1rem">
                    <label class="campo"><span>Nome</span><input id="p-nome" required></label>
                    <label class="campo"><span>Marca</span><input id="p-marca" required></label>
                    <label class="campo"><span>Preço de custo (R$)</span><input id="p-custo" type="number" step="0.01" min="0" required></label>
                    <label class="campo"><span>Preço de venda (R$)</span><input id="p-venda" type="number" step="0.01" min="0" required></label>
                    <label class="campo"><span>Quantidade</span><input id="p-qty" type="number" min="0" value="0" required></label>
                    <label class="campo"><span>Estoque mínimo</span><input id="p-min" type="number" min="0" value="0" required></label>
                    <button class="btn btn-primario" type="submit">Salvar</button>
                </form>
                <p id="form-erro" class="mensagem erro" hidden></p>
            </div>

            <div style="overflow-x:auto">
                <table class="tabela">
                    <thead>
                        <tr>
                            <th>Peça</th>
                            <th class="num">Custo</th>
                            <th class="num">Venda</th>
                            <th class="num">Total</th>
                            <th class="num">Reservado</th>
                            <th class="num">Disponível</th>
                            <th class="num">Mínimo</th>
                            <th>Ações</th>
                        </tr>
                    </thead>
                    <tbody id="corpo-pecas"></tbody>
                </table>
            </div>
        </section>
    `;

    const corpo = alvo.querySelector('#corpo-pecas');
    corpo.innerHTML = pecas.length ? '' : '<tr><td colspan="8" class="vazio">Nenhuma peça cadastrada.</td></tr>';

    for (const peca of pecas) {
        const linha = document.createElement('tr');
        const critico = peca.saldoDisponivel <= peca.estoqueMinimo;
        linha.innerHTML = `
            <td><b>${esc(peca.nome)}</b><br><small>${esc(peca.marca)}</small></td>
            <td class="num">${moeda(peca.precoCusto)}</td>
            <td class="num">${moeda(peca.precoVenda)}</td>
            <td class="num">${peca.quantidadeTotal}</td>
            <td class="num">${peca.quantidadeReservada}</td>
            <td class="num"><span class="selo ${critico ? 'selo-vermelho' : 'selo-verde'}">${peca.saldoDisponivel}</span></td>
            <td class="num">${peca.estoqueMinimo}</td>
            <td>
                <div class="acoes-os">
                    <button class="btn btn-mini" data-acao="entrada" data-id="${peca.id}"
                        ${soDono ? '' : 'disabled title="Apenas o Dono registra entrada"'}>Entrada</button>
                    <button class="btn btn-mini" data-acao="precos" data-id="${peca.id}"
                        ${soDono ? '' : 'disabled title="Apenas o Dono altera preços"'}>Preços</button>
                </div>
            </td>
        `;
        linha.querySelector('[data-acao="entrada"]').addEventListener('click', () => dialogarEntrada(peca));
        linha.querySelector('[data-acao="precos"]').addEventListener('click', () => dialogarPrecos(peca));
        corpo.appendChild(linha);
    }

    // Novo cadastro
    alvo.querySelector('#btn-nova-peca').addEventListener('click', () => {
        const form = alvo.querySelector('#form-nova');
        form.hidden = !form.hidden;
    });

    alvo.querySelector('#form-peca').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        const erroEl = alvo.querySelector('#form-erro');
        erroEl.hidden = true;
        try {
            await post('/api/pecas', {
                nome: alvo.querySelector('#p-nome').value.trim(),
                marca: alvo.querySelector('#p-marca').value.trim(),
                precoCusto: Number(alvo.querySelector('#p-custo').value),
                precoVenda: Number(alvo.querySelector('#p-venda').value),
                quantidadeTotal: Number(alvo.querySelector('#p-qty').value),
                quantidadeReservada: 0,
                estoqueMinimo: Number(alvo.querySelector('#p-min').value)
            });
            ctxGlobal.avisar('Peça cadastrada com sucesso.');
            await carregar(alvo);
        } catch (erro) {
            erroEl.textContent = erro.message;
            erroEl.hidden = false;
        }
    });
}

// ---------- Entrada de mercadoria (Dono) ----------

function dialogarEntrada(peca) {
    const quantidade = prompt(`Entrada de mercadoria — ${peca.nome}\n\nQuantidade recebida:`);
    if (!quantidade) return;

    const qty = Number(quantidade);
    if (!Number.isInteger(qty) || qty <= 0) {
        ctxGlobal.avisar('Quantidade inválida.', 'erro');
        return;
    }

    const preco = prompt(
        `Novo preço de custo (atual: ${moeda(peca.precoCusto)}) — deixe em branco para manter:`);
    if (preco === null) return;

    const precoVenda = prompt(
        `Novo preço de venda (atual: ${moeda(peca.precoVenda)}) — deixe em branco para manter:`);
    if (precoVenda === null) return;

    registrarEntrada(peca, qty, preco, precoVenda);
}

async function registrarEntrada(peca, quantidade, precoCusto, precoVenda) {
    try {
        const corpo = { quantidade };
        if (precoCusto !== '' && precoCusto != null) corpo.novoPrecoCusto = Number(precoCusto);
        if (precoVenda !== '' && precoVenda != null) corpo.novoPrecoVenda = Number(precoVenda);

        await post(`/api/pecas/${peca.id}/entrada`, corpo);
        ctxGlobal.avisar(`Entrada de ${quantidade} un. registrada.`);
        await recarregar();
    } catch (erro) {
        ctxGlobal.avisar(erro.message, 'erro');
    }
}

// ---------- Alteração de preços (Dono) ----------

function dialogarPrecos(peca) {
    const custo = prompt(`Novo preço de custo de "${peca.nome}" (atual: ${moeda(peca.precoCusto)}):`);
    if (custo === null || custo === '') return;

    const venda = prompt(`Novo preço de venda de "${peca.nome}" (atual: ${moeda(peca.precoVenda)}):`);
    if (venda === null || venda === '') return;

    alterarPrecos(peca, Number(custo), Number(venda));
}

async function alterarPrecos(peca, custo, venda) {
    try {
        await put(`/api/pecas/${peca.id}/precos`, { precoCusto: custo, precoVenda: venda });
        ctxGlobal.avisar('Preços atualizados.');
        await recarregar();
    } catch (erro) {
        ctxGlobal.avisar(erro.message, 'erro');
    }
}

async function recarregar() {
    const alvo = document.querySelector('#conteudo');
    await carregar(alvo);
}
