// Aplicação principal: login, cabeçalho, navegação por seções e
// modal de troca de senha (Etapa 6).

import { sessao } from './sessao.js';
import { TEXTO_PERFIL, esc, html } from './util.js';

import * as telaInicio from './telas/inicio.js';
import * as telaPecas from './telas/pecas.js';
import * as telaClientes from './telas/clientes.js';
import * as telaBicicletas from './telas/bicicletas.js';
import * as telaOrdens from './telas/ordens.js';
import * as telaFila from './telas/fila.js';
import * as telaRelatorios from './telas/relatorios.js';

// Seções do menu: quais perfis podem vê-las (apenas visual — quem
// valida as regras é o servidor).
const SECOES = [
    { id: 'inicio', rotulo: 'Início', telas: telaInicio, perfis: ['Dono', 'Atendente', 'Mecanico'] },
    { id: 'ordens', rotulo: 'Ordens de Serviço', telas: telaOrdens, perfis: ['Dono', 'Atendente', 'Mecanico'] },
    { id: 'fila', rotulo: 'Fila da Oficina', telas: telaFila, perfis: ['Dono', 'Mecanico'] },
    { id: 'pecas', rotulo: 'Peças', telas: telaPecas, perfis: ['Dono', 'Atendente', 'Mecanico'] },
    { id: 'clientes', rotulo: 'Clientes', telas: telaClientes, perfis: ['Dono', 'Atendente'] },
    { id: 'bicicletas', rotulo: 'Bicicletas', telas: telaBicicletas, perfis: ['Dono', 'Atendente'] },
    { id: 'relatorios', rotulo: 'Relatórios', telas: telaRelatorios, perfis: ['Dono'] }
];

const $ = (seletor) => document.querySelector(seletor);

let secaoAtual = 'inicio';

// ---------- Avisos flutuantes ----------

export function avisar(mensagem, tipo = 'ok') {
    const caixa = $('#avisos');
    const aviso = document.createElement('div');
    aviso.className = `aviso ${tipo}`;
    aviso.textContent = mensagem;
    caixa.appendChild(aviso);
    setTimeout(() => aviso.remove(), 4200);
}

// ---------- Tela de login / aplicação ----------

function mostrarLogin(mensagem = '') {
    $('#app').hidden = true;
    $('#tela-login').hidden = false;
    const erro = $('#login-erro');
    erro.hidden = !mensagem;
    erro.textContent = mensagem;
    $('#login-nome').focus();
}

function mostrarApp() {
    $('#tela-login').hidden = true;
    $('#app').hidden = false;
    $('#usuario-info').innerHTML =
        `<b>${esc(sessao.usuario.nome)}</b> · ${esc(TEXTO_PERFIL[sessao.usuario.perfil] || sessao.usuario.perfil)}`;
    renderizarMenu();
    navegarPara(location.hash.replace('#/', '') || 'inicio');
}

function renderizarMenu() {
    const visiveis = SECOES.filter((s) => s.perfis.includes(sessao.usuario.perfil));
    $('#menu').innerHTML = '';
    for (const secao of visiveis) {
        const botao = document.createElement('button');
        botao.type = 'button';
        botao.textContent = secao.rotulo;
        botao.dataset.secao = secao.id;
        botao.addEventListener('click', () => navegarPara(secao.id));
        $('#menu').appendChild(botao);
    }
}

// ---------- Navegação entre seções ----------

export async function navegarPara(id) {
    const secao = SECOES.find((s) => s.id === id) ||
        SECOES.find((s) => s.perfis.includes(sessao.usuario?.perfil));

    if (!secao) return;

    secaoAtual = secao.id;
    location.hash = `#/${secao.id}`;

    for (const botao of document.querySelectorAll('#menu button')) {
        botao.classList.toggle('ativo', botao.dataset.secao === secao.id);
    }

    const alvo = $('#conteudo');
    alvo.innerHTML = '<p class="vazio">Carregando…</p>';
    try {
        await secao.telas.renderizar(alvo, { avisar, navegarPara });
    } catch (erro) {
        alvo.innerHTML = '';
        const bloco = document.createElement('div');
        bloco.className = 'painel';
        bloco.innerHTML = `<p class="mensagem erro">${esc(erro.message)}</p>`;
        alvo.appendChild(bloco);
    }
}

// ---------- Modal de troca de senha ----------

function configurarTrocaDeSenha() {
    const modal = $('#modal-senha');
    const form = $('#form-senha');
    const erro = $('#senha-erro');
    const ok = $('#senha-ok');

    $('#btn-alterar-senha').addEventListener('click', () => {
        form.reset();
        erro.hidden = true;
        ok.hidden = true;
        modal.showModal();
    });

    $('#senha-cancelar').addEventListener('click', () => modal.close());

    form.addEventListener('submit', async (evento) => {
        evento.preventDefault();
        erro.hidden = true;
        ok.hidden = true;

        const senhaAtual = $('#senha-atual').value;
        const novaSenha = $('#senha-nova').value;
        const confirmacao = $('#senha-confirmacao').value;

        if (novaSenha !== confirmacao) {
            erro.textContent = 'A confirmação não confere com a nova senha.';
            erro.hidden = false;
            return;
        }

        try {
            await sessao.trocarSenha(senhaAtual, novaSenha);
            ok.textContent = 'Senha alterada com sucesso!';
            ok.hidden = false;
            form.reset();
            avisar('Senha alterada com sucesso.');
            setTimeout(() => modal.close(), 900);
        } catch (erroApi) {
            // 403 (senha atual errada) e 400 (nova inválida) chegam aqui
            // em PT-BR; o usuário NÃO é deslogado.
            erro.textContent = erroApi.message;
            erro.hidden = false;
        }
    });
}

// ---------- Inicialização ----------

async function iniciar() {
    configurarTrocaDeSenha();

    $('#form-login').addEventListener('submit', async (evento) => {
        evento.preventDefault();
        $('#login-erro').hidden = true;
        try {
            await sessao.entrar($('#login-nome').value.trim(), $('#login-senha').value);
            $('#form-login').reset();
            mostrarApp();
        } catch (erro) {
            $('#login-erro').textContent = erro.message;
            $('#login-erro').hidden = false;
        }
    });

    $('#btn-sair').addEventListener('click', async () => {
        try {
            await sessao.sair();
        } finally {
            mostrarLogin();
        }
    });

    // Sessão expirada (401 em qualquer requisição) volta ao login
    window.addEventListener('sessao-expirada', () => mostrarLogin('Sessão expirada. Faça login novamente.'));

    window.addEventListener('hashchange', () => {
        const id = location.hash.replace('#/', '');
        if (id && id !== secaoAtual && sessao.usuario) navegarPara(id);
    });

    try {
        const usuario = await sessao.carregar();
        if (usuario) {
            mostrarApp();
        } else {
            mostrarLogin();
        }
    } catch (erro) {
        mostrarLogin('Serviço indisponível: ' + erro.message);
    }
}

iniciar();
