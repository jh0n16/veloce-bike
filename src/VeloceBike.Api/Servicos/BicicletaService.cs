using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

public class BicicletaService
{
    private readonly AppDbContext _contexto;

    public BicicletaService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    public async Task<Bicicleta> CadastrarAsync(Bicicleta bicicleta)
    {
        if (string.IsNullOrWhiteSpace(bicicleta.Marca))
        {
            throw new ExcecaoRegraDeNegocio("A marca da bicicleta é obrigatória.");
        }

        if (string.IsNullOrWhiteSpace(bicicleta.Modelo))
        {
            throw new ExcecaoRegraDeNegocio("O modelo da bicicleta é obrigatório.");
        }

        if (bicicleta.DataEntrada == default)
        {
            bicicleta.DataEntrada = DateTime.Now;
        }

        _contexto.Bicicletas.Add(bicicleta);
        await _contexto.SaveChangesAsync();
        return bicicleta;
    }

    public async Task<List<Bicicleta>> ObterTodasAsync()
    {
        return await _contexto.Bicicletas
            .OrderBy(b => b.Marca)
            .ThenBy(b => b.Modelo)
            .ToListAsync();
    }

    public async Task<Bicicleta?> ObterPorIdAsync(int bicicletaId)
    {
        return await _contexto.Bicicletas.FindAsync(bicicletaId);
    }
}
