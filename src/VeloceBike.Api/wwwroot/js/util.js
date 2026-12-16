// Utilitários de formatação e textos (PT-BR) usados nas telas.

export const moeda = (valor) =>
    Number(valor ?? 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

export const data = (iso) =>
    iso ? new Date(iso).toLocaleDateString('pt-BR') : '—';

export const dataHora = (iso) =>
    iso ? new Date(iso).toLocaleString('pt-BR') : '—';

export const dataISO = (iso) => {
    if (!iso) return '';
    // DateOnly do C# vem como "AAAA-MM-DD"
    return String(iso).substring(0, 10);
};

/** Escapa HTML digitado pelo usuário (evita injeção nas telas). */
export const esc = (valor) =>
    String(valor ?? '').replace(/[&<>"']/g, (c) => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));

export const TEXTO_STATUS = {
    AguardandoAvaliacao: 'Aguardando Avaliação',
    AguardandoAprovacao: 'Aguardando Aprovação do Cliente',
    PausadaImprevisto: 'Pausada (Imprevisto)',
    EmExecucao: 'Em Execução',
    ProntaParaRetirada: 'Pronta para Retirada',
    Encerrada: 'Encerrada',
    Cancelada: 'Cancelada'
};

export const TEXTO_TIPO = {
    ServicoDireto: 'Serviço Direto',
    ParaOrcamento: 'Para Orçamento',
    RetornoGarantia: 'Retorno em Garantia'
};

export const TEXTO_TURNO = { Manha: 'Manhã', Tarde: 'Tarde' };

export const TEXTO_FORMA = {
    Pix: 'Pix',
    Dinheiro: 'Dinheiro',
    CartaoDebito: 'Cartão de Débito',
    CartaoCredito: 'Cartão de Crédito'
};

export const TEXTO_TIPO_ITEM = { Peca: 'Peça', Servico: 'Serviço' };

export const TEXTO_PERFIL = { Dono: 'Dono', Atendente: 'Atendente', Mecanico: 'Mecânico' };

/** Classes de selo por status (cor no cabeçalho das OS). */
export const CLASSE_STATUS = {
    AguardandoAvaliacao: 'selo-amarelo',
    AguardandoAprovacao: 'selo-azul',
    PausadaImprevisto: 'selo-vermelho',
    EmExecucao: 'selo-rosa',
    ProntaParaRetirada: 'selo-verde',
    Encerrada: 'selo-cinza',
    Cancelada: 'selo-vermelho'
};

export const seloStatus = (status) =>
    `<span class="selo ${CLASSE_STATUS[status] || 'selo-cinza'}">${esc(TEXTO_STATUS[status] || status)}</span>`;

export const seloTipo = (tipo) =>
    `<span class="selo ${tipo === 'ServicoDireto' ? 'selo-rosa' : tipo === 'ParaOrcamento' ? 'selo-azul' : 'selo-cinza'}">${esc(TEXTO_TIPO[tipo] || tipo)}</span>`;

/** Transições de status permitidas (espelho do servidor — o servidor valida). */
export const TRANSICOES = {
    AguardandoAvaliacao: ['EmExecucao', 'AguardandoAprovacao', 'Cancelada'],
    AguardandoAprovacao: ['EmExecucao', 'Cancelada'],
    EmExecucao: ['ProntaParaRetirada', 'PausadaImprevisto', 'Cancelada'],
    PausadaImprevisto: ['EmExecucao', 'Cancelada'],
    ProntaParaRetirada: ['Encerrada'],
    Encerrada: [],
    Cancelada: []
};

/** Link wa.me com mensagem padronizada (SPEC, seção 4). */
export const linkZap = (telefone, mensagem) => {
    const digitos = String(telefone || '').replace(/\D/g, '');
    return `https://wa.me/${digitos}?text=${encodeURIComponent(mensagem)}`;
};

/** Mensagem padrão de aprovação de orçamento. */
export const mensagemAprovacao = (os) =>
    `Olá, ${os.cliente?.nomeCompleto}! Somos a Oficina Veloce Bike. ` +
    `Sua bicicleta ${os.bicicleta?.marca} ${os.bicicleta?.modelo} (OS nº ${os.numeroOS}) ` +
    `está com o orçamento de ${moeda(os.valorTotal)} aguardando aprovação. ` +
    `Podemos seguir com o serviço?`;

/** Mensagem padrão de "pronta para retirada". */
export const mensagemProntaRetirada = (os) =>
    `Olá, ${os.cliente?.nomeCompleto}! Sua bicicleta ${os.bicicleta?.marca} ` +
    `${os.bicicleta?.modelo} (OS nº ${os.numeroOS}) está pronta para retirada! ` +
    `Valor total: ${moeda(os.valorTotal)}. Estamos aguardando você!`;

/** Monta um elemento HTML a partir de string (para templates). */
export const html = (texto) => {
    const plantilha = document.createElement('template');
    plantilha.innerHTML = texto.trim();
    return plantilha.content;
};
