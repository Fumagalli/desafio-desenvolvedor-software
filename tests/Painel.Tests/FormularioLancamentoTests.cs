#pragma warning disable BL0006
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Painel.Componentes;
using Painel.Servicos;

namespace Painel.Tests;

public class FormularioLancamentoTests
{
    [Fact]
    public async Task Campo_data_acompanha_a_virada_do_dia_sem_interacao()
    {
        var relogio = new Relogio(new DateTimeOffset(2026, 12, 21, 23, 59, 59, TimeSpan.Zero));
        await using var renderizador = Montar(relogio, out var pai);

        Assert.Contains("2026-12-21", renderizador.Valores);
        renderizador.Valores.Clear();

        relogio.Avancar(TimeSpan.FromSeconds(2));
        await renderizador.Dispatcher.InvokeAsync(pai.Renderizar);

        Assert.Contains("2026-12-22", renderizador.Valores);
    }

    private static Renderizador Montar(Relogio relogio, out Pai pai)
    {
        var servicos = new ServiceCollection()
            .AddSingleton<TimeProvider>(relogio)
            .AddSingleton(new HttpClient { BaseAddress = new Uri("http://painel/") })
            .AddSingleton<LancamentosApi>()
            .AddSingleton<EnvioDeLancamento>()
            .BuildServiceProvider();

        var renderizador = new Renderizador(servicos);
        pai = null!;
        Pai? criado = null;
        renderizador.Dispatcher.InvokeAsync(() =>
        {
            criado = new Pai();
            var id = renderizador.Atribuir(criado);
            return renderizador.Renderizar(id);
        }).GetAwaiter().GetResult();
        pai = criado!;
        return renderizador;
    }

    private sealed class Pai : ComponentBase
    {
        private FormularioLancamento? _formulario;

        public void Renderizar()
        {
            StateHasChanged();
            _formulario?.Redesenhar();
        }

        protected override void BuildRenderTree(RenderTreeBuilder construtor)
        {
            construtor.OpenComponent<FormularioLancamento>(0);
            construtor.AddAttribute(1, nameof(FormularioLancamento.Registrado), EventCallback.Factory.Create<DateOnly>(this, _ => { }));
            construtor.AddComponentReferenceCapture(2, referencia => _formulario = (FormularioLancamento)referencia);
            construtor.CloseComponent();
        }
    }

    private sealed class Renderizador(IServiceProvider servicos) : Renderer(servicos, NullLoggerFactory.Instance), IAsyncDisposable
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public List<string> Valores { get; } = [];

        public int Atribuir(IComponent componente) => AssignRootComponentId(componente);

        public Task Renderizar(int id) => RenderRootComponentAsync(id);

        protected override Task UpdateDisplayAsync(in RenderBatch lote)
        {
            var quadros = lote.ReferenceFrames;

            for (var i = 0; i < quadros.Count; i++)
            {
                if (quadros.Array[i].FrameType == RenderTreeFrameType.Attribute && quadros.Array[i].AttributeName == "value")
                    Valores.Add(quadros.Array[i].AttributeValue?.ToString() ?? string.Empty);
            }

            return Task.CompletedTask;
        }

        protected override void HandleException(Exception exception) => throw exception;

        public new ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Relogio(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset _agora = inicio;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan intervalo) => _agora += intervalo;
    }
}
