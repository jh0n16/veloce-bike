namespace VeloceBike.Api.Dtos;

// Requisição da trava de desconto (Etapa 3): perfil e forma no corpo,
// no mesmo padrão dos demais controllers (sem login/token na V1)
public record DescontoRequest(decimal Percentual, string FormaPagamento, string UsuarioPerfil);
