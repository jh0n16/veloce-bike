using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

public class ClienteService
{
    private readonly AppDbContext _contexto;

    public ClienteService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    public async Task<Cliente> CadastrarAsync(Cliente cliente)
    {
        if (string.IsNullOrWhiteSpace(cliente.NomeCompleto))
        {
            throw new ExcecaoRegraDeNegocio("O nome completo do cliente é obrigatório.");
        }

        if (string.IsNullOrWhiteSpace(cliente.TelefoneWhatsApp))
        {
            throw new ExcecaoRegraDeNegocio("O telefone com WhatsApp do cliente é obrigatório.");
        }

        _contexto.Clientes.Add(cliente);
        await _contexto.SaveChangesAsync();
        return cliente;
    }

    public async Task<List<Cliente>> ObterTodosAsync()
    {
        return await _contexto.Clientes
            .OrderBy(c => c.NomeCompleto)
            .ToListAsync();
    }

    public async Task<Cliente?> ObterPorIdAsync(int clienteId)
    {
        return await _contexto.Clientes.FindAsync(clienteId);
    }
}
