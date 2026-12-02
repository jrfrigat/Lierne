using System.Net;
using System.Text.Json.Nodes;
using Flare.Abstractions;
using Flare.Components;
using Flare.Components.IDE;
using Flare.Extensions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Lierne.Components.Tests;

/// <summary>Tests the reusable settings import panel a host presents a prepared document to.</summary>
public sealed class LierneSettingsImportPanelTests
{
    [Fact]
    public async Task AppliesOnlyTheSelectedSectionsFromAHostDocument()
    {
        var state = State();
        await using var provider = BuildProvider(state);
        var applied = 0;
        await using var renderer = new PanelRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync(Parameters(Document, "dbForge export", onApplied: () => applied++));

            var checkboxes = renderer.FindAll<FlareCheckbox<bool>>();
            Assert.True(Assert.Single(checkboxes, box => box.Label == "Select all").Value);
            Assert.True(Assert.Single(checkboxes, box => box.Label == "First").Value);
            Assert.True(Assert.Single(checkboxes, box => box.Label == "Second").Value);

            var first = Assert.Single(checkboxes, box => box.Label == "First");
            await first.ValueChanged.InvokeAsync(false);
            Assert.False(Assert.Single(renderer.FindAll<FlareCheckbox<bool>>(), box => box.Label == "First").Value);

            var apply = Assert.Single(
                renderer.FindAll<FlareButton>(),
                button => button.AriaLabel == "Import selected sections");
            await apply.OnClick.InvokeAsync(new MouseEventArgs());

            Assert.Equal(1, applied);
            Assert.Equal("current-first", state["first"]);
            Assert.Equal("other", state["second"]);
        });
    }

    [Fact]
    public async Task CancelInvokesTheCallbackAndHidesThePanel()
    {
        await using var provider = BuildProvider(State());
        var cancelled = 0;
        await using var renderer = new PanelRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync(Parameters(Document, onCancelled: () => cancelled++));

            var cancel = Assert.Single(renderer.FindAll<FlareButton>(), button => button.AriaLabel == "Cancel");
            await cancel.OnClick.InvokeAsync(new MouseEventArgs());

            Assert.Equal(1, cancelled);
            Assert.DoesNotContain(renderer.FindAll<FlareButton>(), button => button.AriaLabel == "Import selected sections");
            Assert.DoesNotContain(renderer.FindAll<FlareCheckbox<bool>>(), box => box.Label == "First");
        });
    }

    [Fact]
    public async Task InvalidDocumentShowsTheErrorWithoutTheSectionList()
    {
        await using var provider = BuildProvider(State());

        var html = await RenderHtmlAsync(provider, Parameters("{", "broken.json"));

        Assert.Contains("broken.json", html, StringComparison.Ordinal);
        Assert.Contains("not valid JSON", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Import selected sections", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Select all", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidDocumentIsReportedToTheHostAndOnlyShownInlineWhenUnhandled(bool handled)
    {
        var handler = new RecordingSettingsErrorHandler(handled);
        await using var provider = BuildProvider(State(), handler);

        var html = await RenderHtmlAsync(provider, Parameters("{", "broken.json"));

        var error = Assert.Single(handler.Errors);
        Assert.Equal("settings.import", error.Source);
        Assert.Equal("lattice.settings.invalid_json", error.Code);
        Assert.Contains("not valid JSON", error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.Details);
        Assert.Equal(!handled, html.Contains(error.Message, StringComparison.Ordinal));
        Assert.DoesNotContain("Import selected sections", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DocumentWithoutSectionsShowsTheEmptyMessage()
    {
        await using var provider = BuildProvider(State());

        var html = await RenderHtmlAsync(
            provider,
            Parameters("""{"format":"lattice.settings","version":1,"sections":{}}"""));

        Assert.Contains("This file contains no settings sections.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Import selected sections", html, StringComparison.Ordinal);
    }

    private const string Document = """
        {"format":"lattice.settings","version":1,"sections":{"app.first":"saved","app.second":"other"}}
        """;

    private static Dictionary<string, string> State() => new(StringComparer.Ordinal)
    {
        ["first"] = "current-first",
        ["second"] = "current-second"
    };

    private static ParameterView Parameters(
        string document,
        string? sourceName = null,
        Action? onApplied = null,
        Action? onCancelled = null)
    {
        var values = new Dictionary<string, object?>
        {
            [nameof(LierneSettingsImportPanel.Document)] = document
        };
        if (sourceName is not null)
        {
            values[nameof(LierneSettingsImportPanel.SourceName)] = sourceName;
        }

        if (onApplied is not null)
        {
            values[nameof(LierneSettingsImportPanel.OnApplied)] = EventCallback.Factory.Create(new object(), onApplied);
        }

        if (onCancelled is not null)
        {
            values[nameof(LierneSettingsImportPanel.OnCancelled)] = EventCallback.Factory.Create(new object(), onCancelled);
        }

        return ParameterView.FromDictionary(values);
    }

    private static ServiceProvider BuildProvider(
        Dictionary<string, string> state,
        ILierneSettingsErrorHandler? handler = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (handler is not null)
        {
            services.AddSingleton(handler);
        }


        services.AddSingleton<IFlareLocalization>(new TestLocalization());
        services.AddSingleton<Microsoft.JSInterop.IJSRuntime>(new ModuleJsRuntime());
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        services.AddFlare();
        services.AddFlareIde();
        services.AddLierne(options => options.AddPlugin(new TransferPlugin(state)).AddPlugin<LierneHostPlugin>());
        services.AddLierneComponents();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<ILierneLocalizer>().SetCulture("en");
        return provider;
    }

    private static async Task<string> RenderHtmlAsync(IServiceProvider provider, ParameterView parameters)
    {
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<LierneSettingsImportPanel>(parameters)).ToHtmlString()));
    }

    private sealed class RecordingSettingsErrorHandler(bool handled) : ILierneSettingsErrorHandler
    {
        public List<LierneSettingsError> Errors { get; } = [];

        public bool TryHandle(LierneSettingsError error)
        {
            Errors.Add(error);
            return handled;
        }
    }

    private sealed class TransferPlugin(Dictionary<string, string> state) : ILiernePlugin
    {
        public PluginId Id { get; } = new("app.settings");
        public StringKey DisplayName => StringKey.Literal("Settings");
        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddSettingsTransfer(new SettingsTransferDescriptor(
                "app.first",
                StringKey.Literal("First"),
                _ => JsonValue.Create(state["first"]),
                (_, value) =>
                {
                    state["first"] = value?.GetValue<string>() ?? string.Empty;
                    return LierneResult.Ok;
                }));
            builder.AddSettingsTransfer(new SettingsTransferDescriptor(
                "app.second",
                StringKey.Literal("Second"),
                _ => JsonValue.Create(state["second"]),
                (_, value) =>
                {
                    state["second"] = value?.GetValue<string>() ?? string.Empty;
                    return LierneResult.Ok;
                }));
        }
    }

#pragma warning disable BL0006
    private sealed class PanelRenderer(IServiceProvider services)
        : Renderer(services, services.GetRequiredService<ILoggerFactory>())
    {
        private int _rootId;

        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task StartAsync(ParameterView parameters)
        {
            _rootId = AssignRootComponentId(InstantiateComponent(typeof(LierneSettingsImportPanel)));
            return RenderRootComponentAsync(_rootId, parameters);
        }

        public IReadOnlyList<T> FindAll<T>() where T : class, IComponent
        {
            var found = new List<T>();
            FindIn(_rootId, found);
            return found;
        }

        private void FindIn<T>(int componentId, List<T> found) where T : class, IComponent
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType != RenderTreeFrameType.Component)
                {
                    continue;
                }

                if (frame.Component is T match)
                {
                    found.Add(match);
                }

                if (frame.ComponentId != 0)
                {
                    FindIn(frame.ComponentId, found);
                }
            }
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;

        protected override void HandleException(Exception exception) =>
            throw new InvalidOperationException("The import panel failed to render.", exception);
    }
#pragma warning restore BL0006
}
