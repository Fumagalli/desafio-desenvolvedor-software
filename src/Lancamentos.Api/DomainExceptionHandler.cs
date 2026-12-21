using Lancamentos.Application;
using Lancamentos.Domain;
using Microsoft.AspNetCore.Diagnostics;

namespace Lancamentos.Api;

internal sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is ChaveIdempotenciaDivergenteException)
        {
            await Results.Problem(exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity).ExecuteAsync(httpContext);
            return true;
        }

        if (exception is LancamentoNaoEncontradoException)
        {
            await Results.Problem(exception.Message, statusCode: StatusCodes.Status404NotFound).ExecuteAsync(httpContext);
            return true;
        }

        if (exception is EstornoInvalidoException)
        {
            await Results.Problem(exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity).ExecuteAsync(httpContext);
            return true;
        }

        if (exception is not DomainException erro)
            return false;

        var erros = new Dictionary<string, string[]> { [erro.Campo] = [erro.Message] };
        await Results.ValidationProblem(erros).ExecuteAsync(httpContext);
        return true;
    }
}
