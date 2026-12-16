// Consumo da API com fetch — cookie de sessão (credentials) e
// erros padronizados { "erro": "mensagem" } vindos do middleware.

export class ErroApi extends Error {
    constructor(mensagem, status) {
        super(mensagem);
        this.name = 'ErroApi';
        this.status = status;
    }
}

async function requisitar(caminho, opcoes = {}) {
    const { headers, ...resto } = opcoes;

    let resposta;
    try {
        resposta = await fetch(caminho, {
            credentials: 'same-origin',
            ...resto,
            headers: {
                'Content-Type': 'application/json',
                ...(headers || {})
            }
        });
    } catch {
        throw new ErroApi('Não foi possível conectar ao servidor.', 0);
    }

    // Sessão inválida: avisa a aplicação para voltar à tela de login
    if (resposta.status === 401) {
        window.dispatchEvent(new CustomEvent('sessao-expirada'));
        throw new ErroApi('Sessão expirada. Faça login novamente.', 401);
    }

    const texto = await resposta.text();
    let corpo = null;
    if (texto) {
        try {
            corpo = JSON.parse(texto);
        } catch {
            corpo = null;
        }
    }

    if (!resposta.ok) {
        throw new ErroApi(
            (corpo && corpo.erro) || 'Erro inesperado ao executar a operação.',
            resposta.status
        );
    }

    return corpo;
}

export const get = (caminho) => requisitar(caminho);

export const post = (caminho, corpo) =>
    requisitar(caminho, { method: 'POST', body: JSON.stringify(corpo ?? {}) });

export const put = (caminho, corpo) =>
    requisitar(caminho, { method: 'PUT', body: JSON.stringify(corpo ?? {}) });
