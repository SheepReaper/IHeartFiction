using System.Diagnostics.CodeAnalysis;

using FluentAssertions;

using IHFiction.WebClient.Infrastructure;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IHFiction.UnitTests.WebClient;

public sealed class VisitorPersistenceTests
{
    [Fact]
    public async Task RegisteredVisitor_IsRestoredIntoCircuitScope_WithoutAComponentResolvingIt()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        int instancesCreated = 0;
        builder.Services.AddScoped(_ => { instancesCreated++; return new VisitorContext(); });
        builder.Services.AddRazorComponents().RegisterPersistentService<VisitorContext>(RenderMode.InteractiveServer);
        await using WebApplication app = builder.Build();
        StateStore store = new();
        await using AsyncServiceScope request = app.Services.CreateAsyncScope();
        VisitorContext captured = request.ServiceProvider.GetRequiredService<VisitorContext>();
        captured.ClientIp = "203.0.113.7";
        ComponentStatePersistenceManager prerender = new(NullLogger<ComponentStatePersistenceManager>.Instance, request.ServiceProvider);
        await prerender.RestoreStateAsync(store);
        await using (PersistenceRenderer renderer = new(request.ServiceProvider))
        {
            await prerender.PersistStateAsync(store, renderer);
        }


        await using AsyncServiceScope circuit = app.Services.CreateAsyncScope();
        ComponentStatePersistenceManager interactive = new(NullLogger<ComponentStatePersistenceManager>.Instance, circuit.ServiceProvider);
        await interactive.RestoreStateAsync(store);
        // No component or caller has requested the new scoped instance yet.
        instancesCreated.Should().Be(2);
        VisitorContext restored = circuit.ServiceProvider.GetRequiredService<VisitorContext>();
        restored.Should().NotBeSameAs(captured);
        restored.ClientIp.Should().Be("203.0.113.7");

        await using AsyncServiceScope otherCircuit = app.Services.CreateAsyncScope();
        ComponentStatePersistenceManager other = new(NullLogger<ComponentStatePersistenceManager>.Instance, otherCircuit.ServiceProvider);
        await other.RestoreStateAsync(new StateStore());
        otherCircuit.ServiceProvider.GetRequiredService<VisitorContext>().ClientIp.Should().BeNull();
    }

    private sealed class StateStore : IPersistentComponentStateStore
    {
        private Dictionary<string, byte[]> state = [];
        public Task<IDictionary<string, byte[]>> GetPersistedStateAsync()
        {
            return Task.FromResult<IDictionary<string, byte[]>>(new Dictionary<string, byte[]>(state));
        }


        public Task PersistStateAsync(IReadOnlyDictionary<string, byte[]> data)
        {
            state = [with(data)];
            return Task.CompletedTask;
        }
        public bool SupportsRenderMode(IComponentRenderMode mode)
        {
            return mode is InteractiveServerRenderMode;
        }

    }

    [SuppressMessage("Usage", "BL0006:Do not use RenderTree types", Justification = "The framework persistence API requires a renderer. This fixture only supplies its dispatcher; no components or render-tree internals are exercised.")]
    private sealed class PersistenceRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();
        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
        {
            return Task.CompletedTask;
        }


        protected override void HandleException(Exception exception)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
        }

    }
}
