using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Data;

public static class BancoSeed
{
    /// <summary>
    /// Senha rápida padrão dos usuários iniciais (hash SHA-256).
    /// </summary>
    public const string SenhaPadrao = "1234";

    public static string GerarHashSenha(string senha)
    {
        var bytes = Encoding.UTF8.GetBytes(senha);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }

    public static void SemearUsuarios(AppDbContext contexto)
    {
        var usuariosIniciais = new (string Nome, Perfil Perfil)[]
        {
            ("Dono", Perfil.Dono),
            ("Atendente", Perfil.Atendente),
            ("Mecanico 1", Perfil.Mecanico),
            ("Mecanico 2", Perfil.Mecanico),
            ("Mecanico 3", Perfil.Mecanico)
        };

        foreach (var (nome, perfil) in usuariosIniciais)
        {
            if (contexto.Usuarios.Any(u => u.Nome == nome))
            {
                continue;
            }

            contexto.Usuarios.Add(new Usuario
            {
                Nome = nome,
                Senha = GerarHashSenha(SenhaPadrao),
                Perfil = perfil,
                Ativo = true
            });
        }

        contexto.SaveChanges();
    }
}
