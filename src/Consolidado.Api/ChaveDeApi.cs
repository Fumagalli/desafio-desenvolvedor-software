using System.Security.Cryptography;
using System.Text;
using Microsoft.OpenApi;

namespace Consolidado.Api;

internal sealed class ChaveDeApi(IConfiguration configuration) : IEndpointFilter
{
    public const string Cabecalho = "X-Api-Key";
    public const string Esquema = "ApiKey";

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var esperada = configuration["Admin:ApiKey"];
        var enviada = context.HttpContext.Request.Headers[Cabecalho].ToString();

        return !string.IsNullOrWhiteSpace(esperada) && CryptographicOperations.FixedTimeEquals(Resumir(esperada), Resumir(enviada))
            ? next(context)
            : ValueTask.FromResult<object?>(Results.Problem(statusCode: StatusCodes.Status401Unauthorized));
    }

    private static byte[] Resumir(string valor) => SHA256.HashData(Encoding.UTF8.GetBytes(valor));
}

internal static class ChaveDeApiExtensions
{
    public static RouteHandlerBuilder ExigirChaveDeApi(this RouteHandlerBuilder rota) => rota
        .AddEndpointFilter<ChaveDeApi>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .AddOpenApiOperationTransformer((operation, context, _) =>
        {
            operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(ChaveDeApi.Esquema, context.Document)] = [] }];
            return Task.CompletedTask;
        });
}
