// Cadastro de clientes (nome + telefone WhatsApp) — SPEC, seção 2.

import { get, post } from '../api.js';
import { esc } from '../util.js';

let ctxGlobal = null;

export async function renderizar(alvo, ctx) {
    ctxGlobal = ctx;
    await carregar(alvo);
}

async function carregar(alvo) {
    const clientes = await get('/api/clientes');

    alvo.innerHTML = `
        <section class="painel">
            <div class="cabecalho-painel">
                <h2>Clientes</h2>
                <button class="btn btn-primario" id="btn-novo" type="button">+ Novo cliente</button>
            </div>

            <form id="form-cliente" class="form-linha" hidden style="margin-bottom:1rem">
                <label class="campo"><span>Nome completo</span><input id="c-nome" required></label>
                <label class="campo"><span>Telefone WhatsApp (com DDD)</span>
                    <input id="c-tel" placeholder="Ex.: 11 99999-0000" required></label>
                <button class="btn btn-primario" type="submit">Salvar</button>
            </form>
            <p id="form-erro" class="mensagem erro" hidden></p>

            <div style="overflow-x:auto">
                <table class="tabela">
                    <thead>
                        <tr><th>Nome</th><th>WhatsApp</th><th>Ações</th></tr>
                    </thead>
                    <tbody id="corpo"></tbody>
                </table>
            </div>
        </section>
    `;

    const corpo = alvo.querySelector('#corpo');
    corpo.innerHTML = clientes.length
        ? ''
        : '<tr><td colspan="3" class="vazio">Nenhum cliente cadastrado.</td></tr>';

    for (const cliente of clientes) {
        const linha = document.createElement('tr');
        linha.innerHTML = `
            <td>${esc(cliente.nomeCompleto)}</td>
            <td>${esc(cliente.telefoneWhatsApp)}</td>
            <td><a class="btn btn-zap btn-mini" target="_blank" rel="noopener"
                   href="https://wa.me/${String(cliente.telefoneWhatsApp).replace(/\D/g, '')}">
                   📲 WhatsApp</a></td>
        `;
        corpo.appendChild(linha);
    }

    alvo.querySelector('#btn-novo').addEventListener('click', () => {
        const form = alvo.querySelector('#form-cliente');
        form.hidden = !form.hidden;
    });

    alvo.querySelector('#form-cliente').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        const erroEl = alvo.querySelector('#form-erro');
        erroEl.hidden = true;
        try {
            await post('/api/clientes', {
                nomeCompleto: alvo.querySelector('#c-nome').value.trim(),
                telefoneWhatsApp: alvo.querySelector('#c-tel').value.trim()
            });
            ctxGlobal.avisar('Cliente cadastrado com sucesso.');
            await carregar(alvo);
        } catch (erro) {
            erroEl.textContent = erro.message;
            erroEl.hidden = false;
        }
    });
}
