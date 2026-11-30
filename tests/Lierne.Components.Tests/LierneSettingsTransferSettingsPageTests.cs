using System.Text;
using System.Text.Json.Nodes;
using Flare.Abstractions;
using Flare.Components;
using Flare.Components.IDE;
using Flare.Extensions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Lierne.Components.Tests;

/// <summary>Tests the standard Import/Export page through its real upload and apply path.</summary>
public sealed class LierneSettingsTransferSettingsPageTests
{
    [Fact]
    public async Task ThePagePassesTheReadDocumentToThePanelAndAppliesIt()
    {
        var state = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["first"] = "current-first",
            ["second"] = "current-second"
        };
        await using var provider = BuildProvider(state);
        await using var renderer = new PageRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var upload = Assert.Single(renderer.FindAll<FlareFileUploadButton>());
            await upload.OnFilesChanged.InvokeAsync(new IBrowserFile[] { new JsonFile("settings.json", Document) });

            Assert.Contains("settings.json", renderer.Text(), StringComparison.Ordinal);
            var panel = Assert.Single(renderer.FindAll<LierneSettingsImportPanel>());
            var checkboxes = renderer.FindAllIn<FlareCheckbox<bool>>(panel);
            Assert.Contains(checkboxes, box => box.Label == "Select all");
            Assert.Contains(checkboxes, box => box.Label == "First");
            Assert.Contains(checkboxes, box => box.Label == "Second");

            var first = Assert.Single(checkboxes, box => box.Label == "First");
            await first.ValueChanged.InvokeAsync(false);

            var apply = Assert.Single(
                renderer.FindAll<FlareButton>(),
                button => button.AriaLabel == "Import selected sections");
            await apply.OnClick.InvokeAsync(new MouseEventArgs());

            Assert.Equal("current-first", state["first"]);
            Assert.Equal("other", state["second"]);
            Assert.Contains("Settings imported.", renderer.Text(), StringComparison.Ordinal);
        });
    }

    private const string Document = """
        {"format":"lattice.settings","version":1,"sections":{"app.first":"saved","app.second":"other"}}
        """;

    private static ServiceProvider BuildProvider(Dictionary<string, string> state)
    {
        var services = new ServiceCollection();
        services.AddLogging();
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

    private sealed class JsonFile(string name, string json) : IBrowserFile
    {
        public string Name { get; } = name;
        public DateTimeOffset LastModified { get; } = DateTimeOffset.UnixEpoch;
        public long Size { get; } = Encoding.UTF8.GetByteCount(json);
        public string ContentType => "application/json";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            new MemoryStream(Encoding.UTF8.GetBytes(json), writable: false);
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
    private sealed class PageRenderer(IServiceProvider services)
        : Renderer(services, services.GetRequiredService<ILoggerFactory>())
    {
        private int _rootId;

        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task StartAsync()
        {
            _rootId = AssignRootComponentId(InstantiateComponent(typeof(LierneSettingsTransferSettingsPage)));
            return RenderRootComponentAsync(_rootId, ParameterView.Empty);
        }

        public IReadOnlyList<T> FindAll<T>() where T : class, IComponent
        {
            var found = new List<T>();
            FindIn(_rootId, found);
            return found;
        }

        public IReadOnlyList<T> FindAllIn<T>(IComponent root) where T : class, IComponent
        {
            var found = new List<T>();
            var rootId = FindComponentId(_rootId, root);
            if (rootId != 0)
            {
                FindIn(rootId, found);
            }

            return found;
        }

        private int FindComponentId(int componentId, IComponent target)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType != RenderTreeFrameType.Component)
                {
                    continue;
                }

                if (ReferenceEquals(frame.Component, target))
                {
                    return frame.ComponentId;
                }

                if (frame.ComponentId != 0)
                {
                    var nested = FindComponentId(frame.ComponentId, target);
                    if (nested != 0)
                    {
                        return nested;
                    }
                }
            }

            return 0;
        }

        public string Text()
        {
            var builder = new StringBuilder();
            Collect(_rootId, builder);
            return builder.ToString();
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

        private void Collect(int componentId, StringBuilder builder)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                switch (frame.FrameType)
                {
                    case RenderTreeFrameType.Text:
                        builder.Append(frame.TextContent);
                        break;
                    case RenderTreeFrameType.Markup:
                        builder.Append(frame.MarkupContent);
                        break;
                    case RenderTreeFrameType.Component when frame.ComponentId != 0:
                        Collect(frame.ComponentId, builder);
                        break;
                }
            }
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;

        protected override void HandleException(Exception exception) =>
            throw new InvalidOperationException("The Import/Export page failed to render.", exception);
    }
#pragma warning restore BL0006
}
