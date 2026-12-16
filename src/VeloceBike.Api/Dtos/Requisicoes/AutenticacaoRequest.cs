namespace VeloceBike.Api.Dtos;

// Requisição de login (Etapa 6): nome + senha rápida do usuário
public record LoginRequest(string Nome, string Senha);

// Requisição de troca de senha (Etapa 6): exige a senha atual
// (a última utilizada) antes de gravar a nova
public record TrocarSenhaRequest(string SenhaAtual, string NovaSenha);
