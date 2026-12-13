using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/ordens-servico")]
public class OrdensServicoController : ControllerBase
{
    private readonly OrdemServicoService _servico;

    public OrdensServicoController(OrdemServicoService servico)
    {
        _servico = servico;
    }

    [HttpGet]
    public async Task<IActionResult> ObterTodas()
    {
        return Ok(await _servico.ObterTodasAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id)
    {
        var ordem = await _servico.ObterPorIdAsync(id);
        return ordem is null ? NotFound() : Ok(ordem);
    }

    [HttpPost]
    public async Task<IActionResult> Criar(CriacaoOSRequest request)
    {
        if (!Enum.TryParse<TipoOS>(request.Tipo, ignoreCase: true, out var tipo) ||
            !Enum.IsDefined(tipo))
        {
            throw new ExcecaoRegraDeNegocio("Tipo de OS inválido (ServicoDireto, ParaOrcamento ou RetornoGarantia).");
        }

        Turno? turno = null;
        if (!string.IsNullOrWhiteSpace(request.Turno))
        {
            if (!Enum.TryParse<Turno>(request.Turno, ignoreCase: true, out var turnoParse) ||
                !Enum.IsDefined(turnoParse))
            {
                throw new ExcecaoRegraDeNegocio("Turno inválido. Use Manha ou Tarde.");
            }

            turno = turnoParse;
        }

        var ordem = new OrdemServico
        {
            Tipo = tipo,
            ClienteId = request.ClienteId,
            BicicletaId = request.BicicletaId,
            UsuarioId = request.UsuarioId,
            PrevisaoEntrega = request.PrevisaoEntrega,
            Turno = turno,
            RelatoCliente = request.RelatoCliente ?? string.Empty,
            Acessorios = request.Acessorios ?? string.Empty,
            OrdemServicoOriginalId = request.OrdemServicoOriginalId
        };

        var itens = request.Itens?
            .Select(item => ConverterItem(item, request.UsuarioId))
            .ToList();

        var criada = await _servico.CriarAsync(ordem, itens);
        return CreatedAtAction(nameof(ObterPorId), new { id = criada.Id }, criada);
    }

    [HttpPut("{id:int}/status")]
    public async Task<IActionResult> AlterarStatus(int id, StatusRequest request)
    {
        if (!Enum.TryParse<StatusOS>(request.NovoStatus, ignoreCase: true, out var novoStatus) ||
            !Enum.IsDefined(novoStatus))
        {
            throw new ExcecaoRegraDeNegocio("Status inválido.");
        }

        var atualizada = await _servico.AlterarStatusAsync(id, novoStatus);
        return Ok(atualizada);
    }

    [HttpPost("{id:int}/itens")]
    public async Task<IActionResult> AdicionarItem(int id, ItemOSRequest request)
    {
        if (!request.UsuarioId.HasValue)
        {
            throw new ExcecaoRegraDeNegocio("O usuário responsável pelo item é obrigatório.");
        }

        var item = await _servico.AdicionarItemAsync(id, ConverterItem(request, null));
        return CreatedAtAction(nameof(ObterPorId), new { id }, item);
    }

    [HttpPost("{id:int}/atribuicao")]
    public async Task<IActionResult> AtribuirMecanico(int id, AtribuicaoRequest request)
    {
        var atribuicao = await _servico.AtribuirMecanicoAsync(id, request.UsuarioId);
        return Ok(atribuicao);
    }

    private static ItemOS ConverterItem(ItemOSRequest request, int? usuarioPadrao)
    {
        if (!Enum.TryParse<TipoItemOS>(request.Tipo, ignoreCase: true, out var tipo) ||
            !Enum.IsDefined(tipo))
        {
            throw new ExcecaoRegraDeNegocio("Tipo de item inválido (Peca ou Servico).");
        }

        return new ItemOS
        {
            Tipo = tipo,
            Descricao = request.Descricao ?? string.Empty,
            Quantidade = request.Quantidade,
            ValorUnitario = request.ValorUnitario,
            PecaId = request.PecaId,
            UsuarioId = request.UsuarioId ?? usuarioPadrao ?? 0
        };
    }
}

// Requisições das rotas de ordens de serviço
public record CriacaoOSRequest(
    string Tipo,
    int ClienteId,
    int BicicletaId,
    int UsuarioId,
    DateOnly? PrevisaoEntrega,
    string? Turno,
    string RelatoCliente,
    string? Acessorios,
    List<ItemOSRequest>? Itens,
    int? OrdemServicoOriginalId = null);

public record ItemOSRequest(
    string Tipo,
    string Descricao,
    int Quantidade,
    decimal ValorUnitario,
    int? PecaId = null,
    int? UsuarioId = null);

public record StatusRequest(string NovoStatus);

public record AtribuicaoRequest(int UsuarioId);
