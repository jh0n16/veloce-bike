namespace VeloceBike.Api.Helpers;

/// <summary>
/// Converte um período (<see cref="DateOnly"/>) nos limites de data/hora
/// inclusivos usados nas consultas dos relatórios.
/// </summary>
public static class ConversorPeriodo
{
    public static (DateTime Inicio, DateTime Fim) ConverterParaDatas(DateOnly inicio, DateOnly fim)
        => (inicio.ToDateTime(TimeOnly.MinValue), fim.ToDateTime(TimeOnly.MaxValue));
}
