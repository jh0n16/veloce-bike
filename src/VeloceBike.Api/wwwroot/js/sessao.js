// Sessão do usuário logado (cookie de sessão no servidor).

import { get, post, put } from './api.js';

export const sessao = {
    usuario: null,

    /** Recupera o usuário da sessão atual (null se não autenticado). */
    async carregar() {
        try {
            this.usuario = await get('/api/autenticacao/usuario-atual');
        } catch (erro) {
            if (erro.status === 401) {
                this.usuario = null;
                return null;
            }
            throw erro;
        }
        return this.usuario;
    },

    /** Login com nome + senha; lança ErroApi com a mensagem em PT-BR. */
    async entrar(nome, senha) {
        this.usuario = await post('/api/autenticacao/login', { nome, senha });
        return this.usuario;
    },

    /** Encerra a sessão no servidor. */
    async sair() {
        await post('/api/autenticacao/logout');
        this.usuario = null;
    },

    /** Troca a senha exibindo a atual; a sessão permanece válida. */
    async trocarSenha(senhaAtual, novaSenha) {
        await put('/api/autenticacao/senha', { senhaAtual, novaSenha });
    },

    /** Indica se o usuário logado tem um dos perfis informados. */
    temPerfil(...perfis) {
        return Boolean(this.usuario) && perfis.includes(this.usuario.perfil);
    }
};
