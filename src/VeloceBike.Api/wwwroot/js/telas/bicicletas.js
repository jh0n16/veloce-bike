// Cadastro de bicicletas (marca, modelo, cor) — SPEC, seção 2.

import { get, post } from '../api.js';
import { esc, data } from '../util.js';

let ctxGlobal = null;

export async function renderizar(alvo, ctx) {
    ctxGlobal = ctx;
    await carregar(alvo);
}

async function carregar(alvo) {
    const bicicletas = await get('/api/bicicletas');

    alvo.innerHTML = `
        <section class="painel">
            <div class="cabecalho-painel">
                <h2>Bicicletas</h2>
                <button class="btn btn-primario" id="btn-nova" type="button">+ Nova bicicleta</button>
            </div>

            <form id="form-bike" class="form-linha" hidden style="margin-bottom:1rem">
                <label class="campo"><span>Marca</span><input id="b-marca" required></label>
                <label class="campo"><span>Modelo</span><input id="b-modelo" required></label>
                <label class="campo"><span>Cor</span><input id="b-cor" required></label>
                <button class="btn btn-primario" type="submit">Salvar</button>
            </form>
            <p id="form-erro" class="mensagem erro" hidden></p>

            <div style="overflow-x:auto">
                <table class="tabela">
                    <thead>
                        <tr><th>Marca</th><th>Modelo</th><th>Cor</th><th>Data de entrada</th></tr>
                    </thead>
                    <tbody id="corpo"></tbody>
                </table>
            </div>
        </section>
    `;

    const corpo = alvo.querySelector('#corpo');
    corpo.innerHTML = bicicletas.length
        ? ''
        : '<tr><td colspan="4" class="vazio">Nenhuma bicicleta cadastrada.</td></tr>';

    for (const bike of bicicletas) {
        const linha = document.createElement('tr');
        linha.innerHTML = `
            <td>${esc(bike.marca)}</td>
            <td>${esc(bike.modelo)}</td>
            <td>${esc(bike.cor)}</td>
            <td>${data(bike.dataEntrada)}</td>
        `;
        corpo.appendChild(linha);
    }

    alvo.querySelector('#btn-nova').addEventListener('click', () => {
        const form = alvo.querySelector('#form-bike');
        form.hidden = !form.hidden;
    });

    alvo.querySelector('#form-bike').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        const erroEl = alvo.querySelector('#form-erro');
        erroEl.hidden = true;
        try {
            await post('/api/bicicletas', {
                marca: alvo.querySelector('#b-marca').value.trim(),
                modelo: alvo.querySelector('#b-modelo').value.trim(),
                cor: alvo.querySelector('#b-cor').value.trim()
            });
            ctxGlobal.avisar('Bicicleta cadastrada com sucesso.');
            await carregar(alvo);
        } catch (erro) {
            erroEl.textContent = erro.message;
            erroEl.hidden = false;
        }
    });
}
