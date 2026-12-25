using System.Net;
using System.Text.Json;
using Flare.Abstractions;
using Flare.Components;
using Flare.Components.IDE;
using Flare.Extensions;
using Flare.Icons;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Lierne.Components.Tests;

/// <summary>Tests that the Lierne shell renders the catalog through Flare.</summary>
public sealed class LierneShellRenderTests
{
    [Fact]
    public async Task RendersTheRibbonDocumentAndToolWindow()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var opened = documents.Open(new DocumentTypeId("app.document"));
        Assert.True(opened.Success);

        var html = await RenderAsync(provider);

        Assert.Contains("Connection", html, StringComparison.Ordinal);
        Assert.Contains("Run", html, StringComparison.Ordinal);
        Assert.Contains("Document", html, StringComparison.Ordinal);
        Assert.Contains("test-document", html, StringComparison.Ordinal);
        Assert.Contains("app.document", html, StringComparison.Ordinal);
        Assert.Contains("Explorer", html, StringComparison.Ordinal);
        Assert.Contains("test-tool", html, StringComparison.Ordinal);
        Assert.Contains("Ready", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersTheStartContentWhenNoDocumentIsOpen()
    {
        await using var provider = BuildProvider();

        var html = await RenderAsync(provider);

        Assert.Contains("Start content", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpensTheOptionsDocumentAndRendersItsSettings()
    {
        await using var provider = BuildProvider();
        var commands = provider.GetRequiredService<ILierneCommandService>();

        var opened = await commands.ExecuteAsync(
            LierneHostPlugin.OpenOptionsCommand,
            cancellationToken: TestContext.Current.CancellationToken);
        var reopened = await commands.ExecuteAsync(
            LierneHostPlugin.OpenOptionsCommand,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(opened.Success);
        Assert.True(reopened.Success);
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        Assert.Single(
            documents.Documents,
            document => document.TypeId == LierneHostPlugin.OptionsDocumentType);

        var html = await RenderAsync(provider);

        Assert.Contains("Tools", html, StringComparison.Ordinal);
        Assert.Contains("Options", html, StringComparison.Ordinal);
        Assert.Contains("flare-settings__category-list", html, StringComparison.Ordinal);
        Assert.Contains("General", html, StringComparison.Ordinal);
        Assert.Contains("Commands", html, StringComparison.Ordinal);
        Assert.Contains("Themes", html, StringComparison.Ordinal);
        Assert.Contains("Settings", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersAContributedStartPageInsteadOfTheHostFallback()
    {
        await using var provider = BuildProvider(new ShellPlugin());

        var html = await RenderAsync(provider);

        Assert.Contains("contributed-start", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Start content", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersAContributedToolbarInsteadOfTheRibbon()
    {
        await using var provider = BuildProvider(new ToolbarPlugin());

        var html = await RenderAsync(provider);

        Assert.Contains("test-toolbar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("flare-ribbon", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task KeepsTheCenterDocumentWhenOpeningASideDocumentAndSelectsTheMovedTab()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var type = new DocumentTypeId("app.document");
        documents.Open(type, payload: "center-body");
        await using var renderer = CreateRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<LierneShell>(ShellParameters);
            var side = documents.Open(type, payload: "side-body", location: LierneDockLocation.Left).Data!;
            var both = root.ToHtmlString();
            Assert.Contains("center-body", both, StringComparison.Ordinal);
            Assert.Contains("side-body", both, StringComparison.Ordinal);

            Assert.True(documents.Move(side.Id, LierneDockLocation.Main).Success);
            var moved = root.ToHtmlString();
            Assert.Contains("side-body", moved, StringComparison.Ordinal);
            Assert.Contains("center-body", moved, StringComparison.Ordinal);
            Assert.Equal(side.Id, documents.Active!.Id);
        });
    }

    [Fact]
    public async Task DockInputsStayStableWhenOnlyPanelMetadataChanges()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        documents.Open(new DocumentTypeId("app.document"));
        var panels = provider.GetRequiredService<IPanelService>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartWorkspaceAsync(new Dictionary<string, object?>
            {
                [nameof(LierneWorkspace.EnableSidePanels)] = true,
                [nameof(LierneWorkspace.EnableBottomPanel)] = true
            });
            var workspace = renderer.GetRootWorkspace();
            var dock = renderer.GetDockWorkspace();
            var items = dock.Items;
            var layout = dock.Layout;
            var start = dock.StartPanel;
            var end = dock.EndPanel;
            var bottom = dock.BottomPanel;
            var builds = workspace.ModelBuilds;

            Assert.True(panels.SetPinned(new ToolWindowId("app.explorer"), false).Success);

            Assert.True(workspace.ModelBuilds > builds);
            Assert.Same(items, dock.Items);
            Assert.Same(layout, dock.Layout);
            Assert.Same(start, dock.StartPanel);
            Assert.Same(end, dock.EndPanel);
            Assert.Same(bottom, dock.BottomPanel);
        });
    }

    [Fact]
    public async Task DockInputsChangeWhenTheSidePanelStateChanges()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        documents.Open(new DocumentTypeId("app.document"));
        var sidePanels = provider.GetRequiredService<LierneSidePanelService>();
        var tools = provider.GetRequiredService<ILierneToolWindowService>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartWorkspaceAsync(new Dictionary<string, object?>
            {
                [nameof(LierneWorkspace.EnableSidePanels)] = true,
                [nameof(LierneWorkspace.EnableBottomPanel)] = true
            });
            var dock = renderer.GetDockWorkspace();
            var items = dock.Items;
            var start = dock.StartPanel;
            Assert.NotNull(start);

            sidePanels.Set(LierneToolRegion.Left, pinned: true, collapsed: true);
            Assert.NotSame(start, dock.StartPanel);
            Assert.Equal(DockSidePanelMode.Collapsed, dock.StartPanel!.Mode);
            Assert.Same(items, dock.Items);

            Assert.True(tools.Hide(new ToolWindowId("app.explorer")).Success);
            Assert.NotSame(items, dock.Items);
        });
    }

    [Fact]
    public async Task RendersACollapsedSidePanelWithItsToolInTheCustomRail()
    {
        await using var provider = BuildProvider();
        Func<LierneToolRegion, LiernePanelState?> initialState = region =>
            region == LierneToolRegion.Left ? new LiernePanelState(280, Pinned: false, Collapsed: true) : null;
        RenderFragment<LierneSidePanelContext> rail = context => builder =>
            builder.AddContent(0, $"Side rail: {string.Join(", ", context.Items.Select(item => item.Title))}");

        var html = await RenderWorkspaceAsync(provider, new Dictionary<string, object?>
        {
            [nameof(LierneWorkspace.EnableSidePanels)] = true,
            [nameof(LierneWorkspace.InitialSidePanelState)] = initialState,
            [nameof(LierneWorkspace.SidePanelRail)] = rail
        });

        Assert.Contains("Side rail: Explorer", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersTheSameDocumentHeaderTemplateInEveryDockRegion()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var type = new DocumentTypeId("app.document");
        var document = documents.Open(type, payload: "first").Data!;
        await using var renderer = CreateRenderer(provider);
        RenderFragment<LierneDocumentHeaderContext> header = context => builder =>
        {
            builder.OpenElement(0, "strong");
            builder.AddContent(1, $"{context.Title} | {context.Document.Payload}");
            builder.CloseElement();
        };
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(LierneShell.DocumentHeaderContent)] = header
        });

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<LierneShell>(parameters);
            Assert.Contains("<strong>Document | first</strong>", root.ToHtmlString(), StringComparison.Ordinal);
            Assert.True(documents.SetPayload(document.Id, "updated").Success);
            Assert.Contains("<strong>Document | updated</strong>", root.ToHtmlString(), StringComparison.Ordinal);

            Assert.True(documents.Move(document.Id, LierneDockLocation.Left).Success);
            Assert.Contains("<strong>Document | updated</strong>", root.ToHtmlString(), StringComparison.Ordinal);
            Assert.True(documents.SetPayload(document.Id, "side update").Success);
            Assert.Contains("<strong>Document | side update</strong>", root.ToHtmlString(), StringComparison.Ordinal);

            Assert.True(documents.Move(document.Id, LierneDockLocation.Right).Success);
            Assert.Contains("<strong>Document | side update</strong>", root.ToHtmlString(), StringComparison.Ordinal);
            Assert.Contains("aria-label=\"Document\"", root.ToHtmlString(), StringComparison.Ordinal);
        });
    }

    [Fact]
    public void DefaultMainDocumentTabsKeepFlareDefaults()
    {
        var options = LierneDockOptions.Default.ForDocuments();

        Assert.Equal(TabsPlacement.Top, options.Placement);
        Assert.Equal(TabsVariant.Default, options.Variant);
        Assert.Equal(TabLabelRotation.None, options.Rotation);
        Assert.Null(options.IconSize);
    }

    [Fact]
    public async Task MainDocumentGroupsUseConfiguredTabsAndIconSize()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new DocumentTypeId("app.document")).Data!;
        var documentTabs = new LierneDocumentTabsOptions(
            TabsPlacement.Left, TabsVariant.Outlined, TabLabelRotation.Rotate90)
        {
            IconSize = "0.875rem"
        };
        var leftTabs = new LiernePanelTabsOptions(
            TabsPlacement.Right, TabsVariant.Underline, TabsVariant.Text, TabLabelRotation.Rotate270)
        {
            IconSize = "1rem"
        };
        var bottomTabs = new LiernePanelTabsOptions(
            TabsPlacement.Top, TabsVariant.Filled, TabsVariant.Text, TabLabelRotation.Rotate180)
        {
            IconSize = "0.75rem"
        };
        var options = new LierneDockOptions(Left: leftTabs, Bottom: bottomTabs)
        {
            Documents = documentTabs
        };
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartWorkspaceAsync(new Dictionary<string, object?>
            {
                [nameof(LierneWorkspace.EnableSidePanels)] = true,
                [nameof(LierneWorkspace.EnableBottomPanel)] = true,
                [nameof(LierneWorkspace.DockOptions)] = options,
                [nameof(LierneWorkspace.BottomPanel)] =
                    (RenderFragment)(builder => builder.AddContent(0, "bottom"))
            });
            var workspace = renderer.GetRootWorkspace();
            var dock = renderer.GetDockWorkspace();
            Assert.NotNull(dock.GroupTabs);

            var mainGroup = FindGroup(workspace.Layout, LierneDockLayoutAdapter.DocumentKey(document.Id));
            var mainTabs = dock.GroupTabs!(mainGroup);
            Assert.Equal(TabsPlacement.Left, mainTabs.Placement);
            Assert.Equal(TabsVariant.Outlined, mainTabs.Variant);
            Assert.Equal(TabLabelRotation.Rotate90, mainTabs.Rotation);
            Assert.Equal("0.875rem", mainTabs.IconSize);

            var toolKey = LierneDockLayoutAdapter.PanelKey(new ToolWindowId("app.explorer"));
            var toolGroup = FindGroup(workspace.Layout, toolKey);
            var configuredToolTabs = dock.GroupTabs(toolGroup);
            Assert.Equal(TabsPlacement.Right, configuredToolTabs.Placement);
            Assert.Equal(TabsVariant.Underline, configuredToolTabs.Variant);
            Assert.Equal(TabLabelRotation.Rotate270, configuredToolTabs.Rotation);
            Assert.Equal("1rem", configuredToolTabs.IconSize);

            var bottomGroup = FindGroup(workspace.Layout, LierneDockLayoutAdapter.BottomKey);
            var configuredBottomTabs = dock.GroupTabs(bottomGroup);
            Assert.Equal(TabsPlacement.Top, configuredBottomTabs.Placement);
            Assert.Equal(TabsVariant.Filled, configuredBottomTabs.Variant);
            Assert.Equal(TabLabelRotation.Rotate180, configuredBottomTabs.Rotation);
            Assert.Equal("0.75rem", configuredBottomTabs.IconSize);
            Assert.Same(LiernePanelTabsOptions.Default, options.ForRegion(LierneToolRegion.Right));
            Assert.Same(documentTabs, options.ForDocuments());
        });
    }

    [Fact]
    public async Task HidesTheBottomDockBehindItsRailWhenItStartsCollapsed()
    {
        var tool = new ToolWindowId("app.bottom");
        await using var provider = BuildProvider(new TestContribution("app.bottom", builder =>
            builder.AddToolWindow(new ToolWindowDescriptor(
                tool, StringKey.Literal("Bottom tool"), null, typeof(BottomToolComponent),
                LierneToolRegion.Bottom, DefaultVisible: true))));
        Func<LierneToolRegion, LiernePanelState?> initialState = region =>
            region == LierneToolRegion.Bottom ? new LiernePanelState(150, Pinned: true, Collapsed: true) : null;
        RenderFragment<LierneSidePanelContext> rail = context => builder =>
            builder.AddContent(0, $"Bottom rail: {string.Join(", ", context.Items.Select(item => item.Title))}");

        var html = await RenderWorkspaceAsync(provider, new Dictionary<string, object?>
        {
            [nameof(LierneWorkspace.EnableBottomPanel)] = true,
            [nameof(LierneWorkspace.InitialSidePanelState)] = initialState,
            [nameof(LierneWorkspace.BottomPanelRail)] = rail
        });

        Assert.Contains("Bottom rail: Bottom tool", html, StringComparison.Ordinal);
        // The dock keeps the pane in the layout so Flare can overlay it later; collapsed means the
        // pane is hidden rather than absent.
        var bodyIndex = html.IndexOf("bottom-dock-body", StringComparison.Ordinal);
        Assert.True(bodyIndex >= 0);
        var sectionStart = html.LastIndexOf("<section", bodyIndex, StringComparison.Ordinal);
        Assert.True(sectionStart >= 0);
        var sectionEnd = html.IndexOf('>', sectionStart);
        Assert.Contains("hidden", html[sectionStart..sectionEnd], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RestoresTheBottomDockWhenItsRailExpands()
    {
        var tool = new ToolWindowId("app.bottom");
        await using var provider = BuildProvider(new TestContribution("app.bottom", builder =>
            builder.AddToolWindow(new ToolWindowDescriptor(
                tool, StringKey.Literal("Bottom tool"), null, typeof(BottomToolComponent),
                LierneToolRegion.Bottom, DefaultVisible: true))));
        var sidePanels = provider.GetRequiredService<LierneSidePanelService>();
        Func<LierneToolRegion, LiernePanelState?> initialState = region =>
            region == LierneToolRegion.Bottom ? new LiernePanelState(150, Pinned: true, Collapsed: true) : null;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartWorkspaceAsync(new Dictionary<string, object?>
            {
                [nameof(LierneWorkspace.EnableBottomPanel)] = true,
                [nameof(LierneWorkspace.InitialSidePanelState)] = initialState
            });
            var workspace = renderer.GetRootWorkspace();
            Assert.Contains("split:bottom", SplitKeys(workspace.Layout), StringComparison.Ordinal);
            Assert.Equal(DockSidePanelMode.Collapsed, renderer.GetDockWorkspace().BottomPanel?.Mode);
        });

        sidePanels.Set(LierneToolRegion.Bottom, pinned: true, collapsed: false);

        await renderer.Dispatcher.InvokeAsync(() =>
        {
            Assert.Contains("split:bottom", SplitKeys(renderer.GetRootWorkspace().Layout), StringComparison.Ordinal);
            Assert.Equal(DockSidePanelMode.Docked, renderer.GetDockWorkspace().BottomPanel?.Mode);
            Assert.False(sidePanels.Get(LierneToolRegion.Bottom).Collapsed);
        });
    }

    [Fact]
    public async Task BottomRailReopensItsSelectedTabAndOpensAnotherWithTheKeyboard()
    {
        var first = new ToolWindowId("app.bottom.first");
        var second = new ToolWindowId("app.bottom.second");
        await using var provider = BuildProvider(new TestContribution("app.bottom", builder =>
        {
            builder.AddToolWindow(new ToolWindowDescriptor(first, StringKey.Literal("First tool"),
                null, typeof(BottomToolComponent), LierneToolRegion.Bottom, DefaultVisible: true));
            builder.AddToolWindow(new ToolWindowDescriptor(second, StringKey.Literal("Second tool"),
                null, typeof(BottomToolComponent), LierneToolRegion.Bottom, DefaultVisible: true));
        }));
        var sidePanels = provider.GetRequiredService<LierneSidePanelService>();
        Func<LierneToolRegion, LiernePanelState?> initialState = region =>
            region == LierneToolRegion.Bottom ? new LiernePanelState(150, Pinned: false, Collapsed: true) : null;
        var options = new LierneDockOptions(Bottom: new LiernePanelTabsOptions(
            CollapsedVariant: TabsVariant.Outlined, Rotation: TabLabelRotation.Rotate180));
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartWorkspaceAsync(new Dictionary<string, object?>
            {
                [nameof(LierneWorkspace.EnableBottomPanel)] = true,
                [nameof(LierneWorkspace.ShowUnpinnedSideTabs)] = false,
                [nameof(LierneWorkspace.InitialSidePanelState)] = initialState,
                [nameof(LierneWorkspace.DockOptions)] = options
            });

            var rail = renderer.GetBottomRail();
            Assert.Equal(TabsPlacement.Bottom, rail.Placement);
            Assert.Equal(TabsVariant.Outlined, rail.Variant);
            Assert.Equal(TabLabelRotation.Rotate180, rail.LabelRotation);
            Assert.Equal(LierneDockLayoutAdapter.PanelKey(first), rail.ActiveKey);
            Assert.Equal(DockSidePanelMode.Collapsed, renderer.GetDockWorkspace().BottomPanel?.Mode);

            await renderer.GetBottomRailTab(rail.ActiveKey!).OnClick.InvokeAsync();
            Assert.Equal(DockSidePanelMode.Overlay, renderer.GetDockWorkspace().BottomPanel?.Mode);

            await renderer.GetDockWorkspace().OverlayDismissed.InvokeAsync(DockPanelSide.Bottom);
            Assert.Equal(DockSidePanelMode.Collapsed, renderer.GetDockWorkspace().BottomPanel?.Mode);

            await renderer.GetBottomRail().OnTabNavigation("ArrowRight", rtl: false);
            Assert.Equal(DockSidePanelMode.Overlay, renderer.GetDockWorkspace().BottomPanel?.Mode);
            Assert.Equal(second.Value, sidePanels.Get(LierneToolRegion.Bottom).ToolKey);
            Assert.Equal(LierneDockLayoutAdapter.PanelKey(second), renderer.GetBottomRail().ActiveKey);
        });
    }

    [Fact]
    public async Task ShowsAndHidesABottomToolAlongsideTheHostContent()
    {
        var tool = new ToolWindowId("app.bottom");
        await using var provider = BuildProvider(new TestContribution("app.bottom", builder =>
            builder.AddToolWindow(new ToolWindowDescriptor(
                tool, StringKey.Literal("Bottom tool"), null, typeof(TestToolWindowComponent),
                LierneToolRegion.Bottom, DefaultVisible: false))));
        var tools = provider.GetRequiredService<ILierneToolWindowService>();
        await using var renderer = CreateRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<LierneShell>(ShellParameters);
            Assert.DoesNotContain("Bottom tool", root.ToHtmlString(), StringComparison.Ordinal);

            Assert.True(tools.Show(tool).Success);
            var visible = root.ToHtmlString();
            Assert.Contains("Bottom tool", visible, StringComparison.Ordinal);
            Assert.Contains("host-bottom-content", visible, StringComparison.Ordinal);

            Assert.True(tools.Hide(tool).Success);
            var hidden = root.ToHtmlString();
            Assert.DoesNotContain("Bottom tool", hidden, StringComparison.Ordinal);
            Assert.Contains("host-bottom-content", hidden, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task UpdatesShortcutsForPluginsWithTheSameDisplayName()
    {
        var first = new CommandId("app.first.run");
        var second = new CommandId("app.second.run");
        await using var provider = BuildProvider(
            new TestContribution("app.first", builder => RegisterCommand(builder, first)),
            new TestContribution("app.second", builder => RegisterCommand(builder, second)));
        var shortcuts = provider.GetRequiredService<ILierneShortcutService>();
        await using var renderer = CreateRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var page = await renderer.RenderComponentAsync<LierneCommandsSettingsPage>();
            Assert.True(shortcuts.ApplyOverrides(new Dictionary<string, string> { [second.Value] = "Ctrl+K" }).Success);
            Assert.Contains("Ctrl+K", WebUtility.HtmlDecode(page.ToHtmlString()), StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlushSavesTheLatestWorkspaceAfterAnInFlightWrite(bool firstWriteFails)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage(blockFirstWrite: true);
        await using var provider = BuildProvider(storage);
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var documents = services.GetRequiredService<ILierneDocumentService>();
        var persistence = services.GetRequiredService<LierneStatePersistence>();
        await using var renderer = new InteractiveRenderer(services);

        string documentId = string.Empty;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var payload = new List<string> { "first" };
            documentId = documents.Open(new("app.document"), payload: payload).Data!.Id;
            try
            {
                await storage.FirstWriteStarted.Task.WaitAsync(cancellationToken);
                var before = renderer.Batches;
                for (var i = 0; i < 20; i++)
                {
                    payload[0] = $"edited {i}";
                    Assert.True(documents.SetPayload(documentId, payload).Success);
                }
                Assert.True(renderer.Batches > before);
                Assert.True(documents.SetTitle(documentId, StringKey.Literal("Final title")).Success);

                var flush = persistence.FlushAsync(cancellationToken);
                Assert.False(flush.IsCompleted);
                Assert.Equal(1, storage.WorkspaceWrites);
                if (firstWriteFails)
                {
                    storage.FirstWriteCompletion.SetException(new IOException("Temporary storage failure"));
                }
                else
                {
                    storage.FirstWriteCompletion.SetResult();
                }
                await flush;
            }
            finally
            {
                storage.FirstWriteCompletion.TrySetResult();
            }
        });

        Assert.Equal(2, storage.WorkspaceWrites);
        await using var restored = provider.CreateAsyncScope();
        await restored.ServiceProvider.GetRequiredService<LierneStatePersistence>().RestoreWorkspaceAsync(cancellationToken);
        var savedDocument = Assert.Single(restored.ServiceProvider.GetRequiredService<ILierneDocumentService>().Documents);
        Assert.Equal(documentId, savedDocument.Id);
        Assert.Equal(StringKey.Literal("Final title"), savedDocument.Title);
        Assert.Equal("edited 19", Assert.Single(Assert.IsType<List<string>>(savedDocument.Payload)));
    }

    [Fact]
    public async Task ATransientDocumentChangeRendersWithoutSavingTheWorkspace()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage();
        await using var provider = BuildProvider(storage);
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var persistence = provider.GetRequiredService<LierneStatePersistence>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var document = documents.Open(new("app.document")).Data!;
            await persistence.FlushAsync(cancellationToken);
            var before = renderer.Batches;
            Assert.True(documents.SetStatusIcon(document.Id, "connected", "#abcdef").Success);
            await persistence.FlushAsync(cancellationToken);

            Assert.True(renderer.Batches > before);
            Assert.Equal(1, storage.WorkspaceWrites);
        });
    }

    [Fact]
    public async Task ContentUpdatesRenderTheDocumentWithoutRebuildingTheWorkspaceItems()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new("app.document"), payload: "first").Data!;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var items = workspace.Items;
            var layout = workspace.Layout;
            Assert.Equal("first", renderer.FindComponent<TestDocumentComponent>()!.Context.Document.Payload);

            Assert.True(documents.SetPayload(document.Id, "second").Success);

            Assert.Equal("second", renderer.FindComponent<TestDocumentComponent>()!.Context.Document.Payload);
            Assert.Same(items, workspace.Items);
            Assert.Same(layout, workspace.Layout);
        });
    }

    [Fact]
    public async Task RapidContentUpdatesAreWrittenOnceAfterAQuietWindow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage();
        await using var provider = BuildProvider(storage);
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var persistence = provider.GetRequiredService<LierneStatePersistence>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var document = documents.Open(new("app.document"), payload: "start").Data!;
            await persistence.FlushAsync(cancellationToken);
            var baseline = storage.WorkspaceWrites;

            for (var index = 0; index < 6; index++)
            {
                Assert.True(documents.SetPayload(document.Id, $"edit {index}").Success);
                await Task.Delay(20, cancellationToken);
            }

            Assert.Equal(baseline, storage.WorkspaceWrites);

            await persistence.FlushAsync(cancellationToken);
            Assert.Equal(baseline + 1, storage.WorkspaceWrites);
        });
    }

    [Fact]
    public async Task RapidSettingChangesAreWrittenOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage();
        await using var provider = BuildProvider(storage);
        var settings = provider.GetRequiredService<ISettingsStore>();
        var persistence = provider.GetRequiredService<LierneStatePersistence>();
        var timeout = new SettingsKey("app.timeout");
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            await persistence.FlushAsync(cancellationToken);
            var baseline = storage.PreferencesWrites;

            for (var index = 0; index < 6; index++)
            {
                Assert.True(settings.Set(timeout, 10 + index).Success);
                await Task.Delay(20, cancellationToken);
            }

            Assert.Equal(baseline, storage.PreferencesWrites);
            await persistence.FlushAsync(cancellationToken);
            Assert.Equal(baseline + 1, storage.PreferencesWrites);
        });
    }

    [Fact]
    public async Task AnImportSaveAndTheQueuedPreferenceSaveWriteOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage();
        await using var provider = BuildProvider(storage);
        var shortcuts = provider.GetRequiredService<ILierneShortcutService>();
        var persistence = provider.GetRequiredService<LierneStatePersistence>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            await persistence.FlushAsync(cancellationToken);
            var baseline = storage.PreferencesWrites;

            Assert.True(shortcuts.ApplyOverrides(
                new Dictionary<string, string> { ["app.run"] = "Ctrl+U" }).Success);
            await persistence.SavePreferencesAsync(cancellationToken);
            await persistence.FlushAsync(cancellationToken);

            Assert.Equal(baseline + 1, storage.PreferencesWrites);
        });
    }

    [Fact]
    public async Task MarkSavedDoesNotRenderTheDefaultTabStrip()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new("app.document"), payload: "start").Data!;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            Assert.True(documents.SetPayload(document.Id, "edited").Success);
            await Task.Yield();
            var batches = renderer.Batches;
            var version = documents.Documents.Single().Version;

            Assert.True(documents.MarkSaved(document.Id, version).Success);
            await Task.Yield();

            Assert.False(documents.Documents.Single().Dirty);
            Assert.Equal(batches, renderer.Batches);
        });
    }

    [Fact]
    public async Task AHostHeaderSeesTheDocumentSavedState()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new("app.document"), payload: "start").Data!;
        RenderFragment<LierneDocumentHeaderContext> header = context => builder =>
        {
            builder.OpenComponent<DirtyHeaderProbe>(0);
            builder.AddAttribute(1, nameof(DirtyHeaderProbe.Context), context);
            builder.CloseComponent();
        };
        var parameters = new Dictionary<string, object?>
        {
            [nameof(LierneShell.DocumentHeaderContent)] = header
        };
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartShellAsync(parameters);
            var probe = renderer.FindComponent<DirtyHeaderProbe>();
            Assert.NotNull(probe);
            Assert.False(probe!.Context.Document.Dirty);

            Assert.True(documents.SetPayload(document.Id, "edited").Success);
            probe = renderer.FindComponent<DirtyHeaderProbe>();
            Assert.True(probe!.Context.Document.Dirty);

            var version = documents.Documents.Single().Version;
            Assert.True(documents.MarkSaved(document.Id, version).Success);
            probe = renderer.FindComponent<DirtyHeaderProbe>();
            Assert.False(probe!.Context.Document.Dirty);
        });
    }

    [Fact]
    public async Task AHostHeaderSeesDocumentActivationAndPinState()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var type = new DocumentTypeId("app.document");
        var first = documents.Open(type).Data!;
        var second = documents.Open(type).Data!;
        RenderFragment<LierneDocumentHeaderContext> header = context => builder =>
        {
            builder.OpenComponent<HeaderStateProbe>(0);
            builder.AddAttribute(1, nameof(HeaderStateProbe.Context), context);
            builder.CloseComponent();
        };
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartShellAsync(new Dictionary<string, object?>
            {
                [nameof(LierneShell.DocumentHeaderContent)] = header
            });
            var contexts = renderer.FindComponents<HeaderStateProbe>()
                .ToDictionary(probe => probe.Context.Document.Id, probe => probe.Context);
            Assert.Equal(2, contexts.Count);
            Assert.False(contexts[first.Id].IsActive);
            Assert.True(contexts[second.Id].IsActive);
            Assert.All(contexts.Values, context => Assert.False(context.IsPinned));

            Assert.True(documents.Activate(first.Id).Success);
            await Task.Yield();
            contexts = renderer.FindComponents<HeaderStateProbe>()
                .ToDictionary(probe => probe.Context.Document.Id, probe => probe.Context);
            Assert.True(contexts[first.Id].IsActive);
            Assert.False(contexts[second.Id].IsActive);

            var workspace = renderer.GetWorkspace();
            var secondKey = LierneDockLayoutAdapter.DocumentKey(second.Id);
            var group = FindGroup(workspace.Layout, secondKey);
            var proposed = LierneDockLayoutAdapter.SelectItem(workspace.Layout, secondKey);
            Assert.NotNull(proposed);
            var activation = EventCallback.Factory.Create(
                workspace,
                () => workspace.ApplyChangeAsync(new(
                    DockAction.Activate, secondKey, group.Key, workspace.Layout, proposed!)));
            await activation.InvokeAsync();
            await Task.Yield();
            contexts = renderer.FindComponents<HeaderStateProbe>()
                .ToDictionary(probe => probe.Context.Document.Id, probe => probe.Context);
            Assert.False(contexts[first.Id].IsActive);
            Assert.True(contexts[second.Id].IsActive);

            Assert.True(documents.SetPinned(first.Id, true).Success);
            await Task.Yield();
            contexts = renderer.FindComponents<HeaderStateProbe>()
                .ToDictionary(probe => probe.Context.Document.Id, probe => probe.Context);
            Assert.False(contexts[first.Id].IsActive);
            Assert.True(contexts[second.Id].IsActive);
            Assert.True(contexts[first.Id].IsPinned);
            Assert.False(contexts[second.Id].IsPinned);

            Assert.True(documents.SetPinned(first.Id, false).Success);
            await Task.Yield();
            contexts = renderer.FindComponents<HeaderStateProbe>()
                .ToDictionary(probe => probe.Context.Document.Id, probe => probe.Context);
            Assert.False(contexts[first.Id].IsActive);
            Assert.True(contexts[second.Id].IsActive);
            Assert.False(contexts[first.Id].IsPinned);
        });
    }

    [Fact]
    public async Task DockModelRebuildReusesUnchangedItemsAndEntries()
    {
        await using var provider = BuildProvider();
        var panels = provider.GetRequiredService<IPanelService>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var items = workspace.Items.ToArray();
            var entries = new Dictionary<string, LierneDockEntry>(workspace.Entries);
            Assert.NotEmpty(items);

            Assert.True(panels.SetPinned(new ToolWindowId("app.explorer"), false).Success);

            Assert.Equal(items.Length, workspace.Items.Count);
            for (var index = 0; index < items.Length; index++)
            {
                Assert.Same(items[index], workspace.Items[index]);
                Assert.Same(entries[items[index].Key], workspace.Entries[items[index].Key]);
            }
        });
    }

    [Fact]
    public async Task SideDockAttributesAreCachedUntilTheLayoutChanges()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var panels = provider.GetRequiredService<IPanelService>();
        var document = documents.Open(new("app.document")).Data!;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var attributes = workspace.SideDockAttributes;

            Assert.True(documents.SetStatusIcon(document.Id, "connected", "#abcdef").Success);
            Assert.Same(attributes, workspace.SideDockAttributes);

            Assert.True(panels.SetPinned(new ToolWindowId("app.explorer"), false).Success);
            Assert.NotSame(attributes, workspace.SideDockAttributes);
        });
    }

    [Fact]
    public async Task ToolWindowContextIsReusedUntilTheToolInstanceChanges()
    {
        await using var provider = BuildProvider();
        var tools = provider.GetRequiredService<ILierneToolWindowService>();
        var panels = provider.GetRequiredService<IPanelService>();
        var tool = new ToolWindowId("app.explorer");
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var first = renderer.FindComponent<TestToolWindowComponent>()!.Context;

            Assert.True(panels.SetPinned(tool, false).Success);
            Assert.Same(first, renderer.FindComponent<TestToolWindowComponent>()!.Context);

            Assert.True(tools.Hide(tool).Success);
            Assert.True(tools.Show(tool).Success);
            Assert.NotSame(first, renderer.FindComponent<TestToolWindowComponent>()!.Context);
        });
    }

    [Fact]
    public async Task SplitViewContextsAreCachedUntilTheDocumentChanges()
    {
        await using var provider = BuildProvider(new SplitViewPlugin());
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var service = Assert.IsType<LierneDocumentService>(documents);
        var document = documents.Open(SplitViewPlugin.Type).Data!;
        var layout = service.GetViewLayout(SplitViewPlugin.Type);
        var parameters = new Dictionary<string, object?>
        {
            [nameof(LierneDocumentViewLayoutHost.Document)] = document,
            [nameof(LierneDocumentViewLayoutHost.Layout)] = layout,
            [nameof(LierneDocumentViewLayoutHost.Node)] = layout.Root
        };
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartComponentAsync(typeof(LierneDocumentViewLayoutHost), parameters);
            var first = renderer.FindInRoot<SummaryViewComponent>()!.Context;

            await renderer.UpdateComponentAsync(parameters);
            Assert.Same(first, renderer.FindInRoot<SummaryViewComponent>()!.Context);

            var changed = document with { Payload = "updated", Version = document.Version + 1 };
            var changedParameters = new Dictionary<string, object?>(parameters)
            {
                [nameof(LierneDocumentViewLayoutHost.Document)] = changed
            };
            await renderer.UpdateComponentAsync(changedParameters);
            Assert.NotSame(first, renderer.FindInRoot<SummaryViewComponent>()!.Context);
        });
    }

    [Fact]
    public async Task SelectingATabSavesOnceAndReselectingItDoesNotSave()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage();
        await using var provider = BuildProvider(storage);
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var persistence = provider.GetRequiredService<LierneStatePersistence>();
        await using var renderer = new InteractiveRenderer(provider);
        var first = documents.Open(new("app.document")).Data!;
        documents.Open(new("app.document"));

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var key = LierneDockLayoutAdapter.DocumentKey(first.Id);
            Assert.True(
                workspace.Items.Any(item => item.Key == key),
                $"Workspace items: {string.Join(", ", workspace.Items.Select(item => item.Key))}");
            var group = FindGroup(workspace.Layout, key);
            var proposed = ReplaceGroup(workspace.Layout, group with { ActiveKey = key });
            var change = new DockLayoutChange(
                DockAction.Activate, key, group.Key, workspace.Layout, proposed);

            await workspace.ApplyChangeAsync(change);
            await persistence.FlushAsync(cancellationToken);
            Assert.Equal(first.Id, documents.Active!.Id);
            Assert.Equal(1, storage.WorkspaceWrites);

            var repeat = new DockLayoutChange(
                DockAction.Activate, key, group.Key, proposed, proposed);
            await workspace.ApplyChangeAsync(repeat);
            await persistence.FlushAsync(cancellationToken);
            Assert.Equal(1, storage.WorkspaceWrites);
        });
    }

    private static DockGroup FindGroup(DockNode node, string key) =>
        FindGroupOrNull(node, key) ??
        throw new InvalidOperationException($"The dock layout has no group containing '{key}'.");

    private static DockGroup? FindGroupOrNull(DockNode node, string key) => node switch
    {
        DockGroup group when group.Items.Contains(key) => group,
        DockSplit split => FindGroupOrNull(split.First, key) ?? FindGroupOrNull(split.Second, key),
        _ => null
    };

    private static DockNode ReplaceGroup(DockNode node, DockGroup replacement) => node switch
    {
        DockGroup group when group.Key == replacement.Key => replacement,
        DockSplit split => split with
        {
            First = ReplaceGroup(split.First, replacement),
            Second = ReplaceGroup(split.Second, replacement)
        },
        _ => node
    };

    [Fact]
    public async Task ClosingTheLastDocumentRestoresTheStartPageAndIgnoresStaleDockRequests()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new("app.document")).Data!;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var key = LierneDockLayoutAdapter.DocumentKey(document.Id);
            var previous = workspace.Layout;
            var group = FindGroup(previous, key);
            var proposed = ReplaceGroup(previous, group with { Items = [], ActiveKey = null });
            var close = new DockLayoutChange(DockAction.Close, key, group.Key, previous, proposed);

            await workspace.ApplyChangeAsync(close);

            Assert.Empty(documents.Documents);
            Assert.Equal(LierneDockLayoutAdapter.StartKey,
                FindGroup(workspace.Layout, LierneDockLayoutAdapter.StartKey).ActiveKey);
            var restored = workspace.Layout;
            await workspace.ApplyChangeAsync(close);
            Assert.Same(restored, workspace.Layout);
        });
    }

    [Fact]
    public async Task WorkspaceAppliesUpdatedShellVisibility()
    {
        await using var provider = BuildProvider();
        await using var renderer = new InteractiveRenderer(provider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            Assert.Contains(workspace.Items, item => item.Key == LierneDockLayoutAdapter.StartKey);
            Assert.Contains(workspace.Items, item => item.Key == LierneDockLayoutAdapter.BottomKey);

            await renderer.SetShellOptionsAsync(new() { ShowStartPage = false, ShowBottomPanel = false });

            Assert.DoesNotContain(workspace.Items, item => item.Key == LierneDockLayoutAdapter.StartKey);
            Assert.DoesNotContain(workspace.Items, item => item.Key == LierneDockLayoutAdapter.BottomKey);
        });
    }

    [Fact]
    public async Task UpdatingDocumentMetadataKeepsTheLayoutAndOtherDockItems()
    {
        var plugin = new TestContribution("app.icons",
            builder => builder.Services.AddSingleton<ILierneIconResolver, TestIconResolver>());
        await using var provider = BuildProvider(plugin);
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var type = new DocumentTypeId("app.document");
        var document = documents.Open(type).Data!;
        var second = documents.Open(type).Data!;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var layout = workspace.Layout;
            var items = workspace.Items;
            var key = LierneDockLayoutAdapter.DocumentKey(document.Id);
            var original = Assert.Single(items, item => item.Key == key);

            Assert.True(documents.SetStatusIcon(document.Id, "connected", "#abcdef").Success);
            Assert.Same(layout, workspace.Layout);
            Assert.Equal(items.Select(item => item.Key), workspace.Items.Select(item => item.Key));
            var accented = Assert.Single(workspace.Items, item => item.Key == key);
            Assert.NotSame(original, accented);
            Assert.Equal(FlareColor.Custom("#abcdef"), accented.AccentColor);
            for (var index = 0; index < items.Count; index++)
            {
                if (items[index].Key != key)
                {
                    Assert.Same(items[index], workspace.Items[index]);
                }
            }

            var accentedItems = workspace.Items;
            Assert.True(documents.SetPinned(second.Id, true).Success);
            Assert.Same(accentedItems, workspace.Items);
            Assert.Same(layout, workspace.Layout);

            Assert.True(documents.SetTitle(document.Id, StringKey.Literal("Updated tab")).Success);
            Assert.True(documents.SetIcon(document.Id, "connected", "#abcdef").Success);
            Assert.Same(layout, workspace.Layout);
            Assert.Equal(items.Select(item => item.Key), workspace.Items.Select(item => item.Key));
            var updated = Assert.Single(workspace.Items, item => item.Key == key);
            Assert.Equal("Updated tab", updated.Title);
            Assert.NotNull(updated.Icon);
            Assert.Equal(FlareColor.Custom("#abcdef"), updated.AccentColor);
            Assert.NotEqual(updated.Title, original.Title);
            for (var index = 0; index < accentedItems.Count; index++)
            {
                if (accentedItems[index].Key != key)
                {
                    Assert.Same(accentedItems[index], workspace.Items[index]);
                }
            }
        });
    }

    [Fact]
    public async Task ProgrammaticSelectionKeepsTheDockOrderAndOtherSplitBranches()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var type = new DocumentTypeId("app.document");
        var first = documents.Open(type).Data!;
        var second = documents.Open(type).Data!;
        var side = documents.Open(type, location: LierneDockLocation.Left).Data!;
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();
            var firstKey = LierneDockLayoutAdapter.DocumentKey(first.Id);
            var secondKey = LierneDockLayoutAdapter.DocumentKey(second.Id);
            var group = FindGroup(workspace.Layout, firstKey);
            var reordered = ReplaceGroup(workspace.Layout, group with { Items = [secondKey, firstKey] });
            await workspace.ApplyChangeAsync(new(DockAction.Move, secondKey, group.Key, workspace.Layout, reordered));
            var layout = Assert.IsType<DockSplit>(workspace.Layout);
            Assert.Same(reordered, layout);
            var items = workspace.Items;

            Assert.True(documents.Activate(first.Id).Success);
            var selected = Assert.IsType<DockSplit>(workspace.Layout);
            Assert.Same(items, workspace.Items);
            var sideKey = LierneDockLayoutAdapter.DocumentKey(side.Id);
            Assert.Same(FindGroup(layout, sideKey), FindGroup(selected, sideKey));
            // The bottom dock is the root's second branch again, so a main/side selection leaves
            // that branch shared.
            Assert.Same(layout.Second, selected.Second);
            Assert.Equal(layout.Fraction, selected.Fraction);
            var updatedGroup = FindGroup(selected, firstKey);
            Assert.Equal([secondKey, firstKey], updatedGroup.Items);
            Assert.Equal(firstKey, updatedGroup.ActiveKey);

            var batches = renderer.Batches;
            Assert.True(documents.Activate(first.Id).Success);
            Assert.Same(selected, workspace.Layout);
            Assert.Equal(batches, renderer.Batches);
        });
    }

    [Theory]
    [InlineData(true, typeof(string), "lattice.component.invalid_type")]
    [InlineData(false, typeof(TestStartComponent), "lattice.component.invalid_context")]
    public void RejectsInvalidDocumentComponentsDuringRegistration(bool componentsFirst, Type component, string code)
    {
        var services = new ServiceCollection();
        var plugin = new TestContribution("app.document", builder => builder.AddDocument(
            new DocumentDescriptor(new("app.document"), StringKey.Literal("Document"), null, component)));

        var exception = Assert.Throws<LierneCompositionException>(() =>
        {
            if (componentsFirst)
            {
                services.AddLierneComponents();
            }

            services.AddLierne(options => options.AddPlugin(plugin));
            services.AddLierneComponents();
        });

        Assert.Contains(exception.Diagnostics, diagnostic => diagnostic.Code == code);
    }

    [Fact]
    public void ResolvesDocumentRegionsThroughNestedSplits()
    {
        var main = new DockGroup("group:main", ["doc:a"], "doc:a");
        var left = new DockGroup("group:left.docs", ["doc:b"], "doc:b");
        var root = new DockSplit("split:left", DockAxis.Horizontal, left, main, 0.3);
        var split = new DockSplit(
            "generated",
            DockAxis.Horizontal,
            new DockGroup("generated-group", ["doc:c"], "doc:c"),
            main,
            0.5);

        Assert.Equal(LierneDockLocation.Left, LierneDockLayoutAdapter.DocumentRegionOf(root, left.Key));
        Assert.Equal(LierneDockLocation.Main, LierneDockLayoutAdapter.DocumentRegionOf(root, main.Key));
        Assert.Equal(LierneDockLocation.Main, LierneDockLayoutAdapter.DocumentRegionOf(split, "generated-group"));
    }

    [Fact]
    public async Task HostCommandsOpenThePaletteAndPinTheActiveDocument()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var commands = provider.GetRequiredService<ILierneCommandService>();
        var palette = provider.GetRequiredService<LiernePaletteService>();
        var document = documents.Open(new DocumentTypeId("app.document"), preview: true).Data!;

        var opened = await commands.ExecuteAsync(
            LierneHostPlugin.OpenPaletteCommand,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(opened.Success);
        Assert.True(palette.IsOpen);

        var pinned = await commands.ExecuteAsync(
            LierneHostPlugin.PinDocumentCommand,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(pinned.Success);
        var updated = Assert.Single(documents.Documents, item => item.Id == document.Id);
        Assert.True(updated.Pinned);
        Assert.False(updated.Preview);
    }

    [Fact]
    public async Task LimitsDockDropZonesWhenConfigured()
    {
        await using var provider = BuildProvider();
        provider.GetRequiredService<ILierneLocalizer>().SetCulture("en");
        await using var renderer = CreateRenderer(provider);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(LierneWorkspace.DropZones)] = DockDropZones.Into
        });

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<LierneWorkspace>(parameters)).ToHtmlString());

        Assert.Contains("data-flare-dock-zone=\"into\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-flare-dock-zone=\"start\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-flare-dock-zone=\"top\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersTheSelectedDocumentViewAndSwitchesIt()
    {
        await using var provider = BuildProvider(new ViewPlugin());
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(ViewPlugin.Type).Data!;

        var summary = await RenderAsync(provider);

        Assert.Contains("Summary", summary, StringComparison.Ordinal);
        Assert.Contains("Details", summary, StringComparison.Ordinal);
        Assert.Contains("summary-body", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("details-body", summary, StringComparison.Ordinal);

        Assert.True(documents.SetSelectedView(document.Id, ViewPlugin.Details).Success);
        var details = await RenderAsync(provider);

        Assert.Contains("details-body", details, StringComparison.Ordinal);
        Assert.DoesNotContain("summary-body", details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DocumentCanOwnItsContributedViews()
    {
        await using var provider = BuildProvider(new OwnsViewsPlugin());
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        documents.Open(OwnsViewsPlugin.Type);

        var html = await RenderAsync(provider);

        Assert.Contains("test-document", html, StringComparison.Ordinal);
        Assert.DoesNotContain("summary-body", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppliesDocumentViewTabPlacementAndVariant()
    {
        await using var provider = BuildProvider(new StyledViewPlugin());
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        documents.Open(StyledViewPlugin.Type);

        var html = await RenderAsync(provider);

        Assert.Contains("flare-tabs--vertical", html, StringComparison.Ordinal);
        Assert.Contains("flare-tabs--text-indicator", html, StringComparison.Ordinal);
        Assert.Contains("flare-tabs--rotated", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostSuppliesTheDocumentViewTabTrailingContent()
    {
        await using var provider = BuildProvider(new StyledViewPlugin());
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        documents.Open(StyledViewPlugin.Type);
        RenderFragment<LierneDocumentViewGroupContext> tabsEnd = context => builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "host-tabs-end");
            builder.AddContent(2, context.AvailableViews.Count);
            builder.CloseElement();
        };

        var html = await RenderWorkspaceAsync(provider, new Dictionary<string, object?>
        {
            [nameof(LierneWorkspace.DocumentViewTabsEnd)] = tabsEnd
        });

        Assert.Contains("host-tabs-end", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersADocumentViewSplitWithFlareSplitPane()
    {
        await using var provider = BuildProvider(new SplitViewPlugin());
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(SplitViewPlugin.Type).Data!;

        var html = await RenderAsync(provider);

        Assert.Contains("flare-split-pane", html, StringComparison.Ordinal);
        Assert.Contains("summary-body", html, StringComparison.Ordinal);
        Assert.Contains("details-body", html, StringComparison.Ordinal);

        await using var renderer = new InteractiveRenderer(provider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var splitPane = renderer.GetSplitPane();
            Assert.Equal(0.4, splitPane.Fraction);
            Assert.True(documents.SetSplitFraction(document.Id, 0, 0.7).Success);
            Assert.Equal(0.7, splitPane.Fraction);
        });
    }

    [Fact]
    public async Task AThrowingDocumentViewShowsAnErrorWithoutBreakingTheRestOfTheLayout()
    {
        ThrowingViewComponent.Fail = true;
        try
        {
            await using var provider = BuildProvider(new FailingViewPlugin());
            var documents = provider.GetRequiredService<ILierneDocumentService>();
            documents.Open(FailingViewPlugin.Type);

            var html = WebUtility.HtmlDecode(await RenderAsync(provider));

            Assert.Contains("This view stopped working", html, StringComparison.Ordinal);
            Assert.Contains("summary-body", html, StringComparison.Ordinal);
            Assert.DoesNotContain("details-body", html, StringComparison.Ordinal);
            Assert.Contains("Summary", html, StringComparison.Ordinal);
            Assert.Contains("Details", html, StringComparison.Ordinal);
        }
        finally
        {
            ThrowingViewComponent.Fail = false;
        }
    }

    [Fact]
    public async Task RetryingAFailedDocumentViewRestoresIt()
    {
        ThrowingViewComponent.Fail = true;
        try
        {
            await using var provider = BuildProvider(new FailingViewPlugin());
            var documents = provider.GetRequiredService<ILierneDocumentService>();
            documents.Open(FailingViewPlugin.Type);
            await using var renderer = new InteractiveRenderer(provider);

            await renderer.Dispatcher.InvokeAsync(async () =>
            {
                await renderer.StartAsync();
                Assert.Null(renderer.FindComponent<ThrowingViewComponent>());
                var boundaries = renderer.FindComponents<LierneViewErrorBoundary>();
                Assert.NotEmpty(boundaries);

                ThrowingViewComponent.Fail = false;
                foreach (var boundary in boundaries)
                {
                    boundary.Recover();
                }

                Assert.NotNull(renderer.FindComponent<ThrowingViewComponent>());
            });
        }
        finally
        {
            ThrowingViewComponent.Fail = false;
        }
    }

    [Fact]
    public async Task MarksPreviewAndPinnedDocumentTabs()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new DocumentTypeId("app.document"), preview: true).Data!;

        var preview = await RenderAsync(provider);

        Assert.Contains("data-lierne-marker=\"preview\"", preview, StringComparison.Ordinal);
        Assert.DoesNotContain("data-lierne-marker=\"pin\"", preview, StringComparison.Ordinal);

        Assert.True(documents.SetPreview(document.Id, false).Success);
        Assert.True(documents.SetPinned(document.Id, true).Success);
        var pinned = await RenderAsync(provider);

        Assert.DoesNotContain("data-lierne-marker=\"preview\"", pinned, StringComparison.Ordinal);
        Assert.Contains("data-lierne-marker=\"pin\"", pinned, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersATabActionThatClosesADocument()
    {
        await using var provider = BuildProvider();
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        documents.Open(new DocumentTypeId("app.document"));

        var html = await RenderAsync(provider);

        Assert.Contains("aria-label=\"Close Document\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RendersCommandPlacementsWithTheirPresentation()
    {
        var plugin = new PlacementPlugin();
        await using var provider = BuildProvider(plugin);

        var html = WebUtility.HtmlDecode(await RenderAsync(provider));

        Assert.Contains("Placed Group", html, StringComparison.Ordinal);
        Assert.Contains("Placed Override", html, StringComparison.Ordinal);
        Assert.Contains("Placed Disabled", html, StringComparison.Ordinal);
        Assert.Contains("Status Run", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PlacedCommandsRefreshWhenContextAndShortcutChange()
    {
        var command = new CommandId("app.contextCommand");
        var group = new RibbonGroupId("app.contextGroup");
        var plugin = new TestContribution("app.context", builder =>
        {
            builder.AddCommand(new(command, StringKey.Literal("Context command"), DefaultShortcut: "Ctrl+Y"),
                (_, _) => Task.FromResult(LierneCommandResult.Ok()), state => state.Get<bool>("allowed"));
            builder.AddRibbonGroup(new(group, StringKey.Literal("Group")));
            builder.AddCommandPlacement(new(command, CommandSurface.Ribbon, group.Value));
        });
        await using var provider = BuildProvider(plugin);
        var presentations = provider.GetRequiredService<ICommandPresentationService>();
        var state = provider.GetRequiredService<ILierneContext>();
        var shortcuts = provider.GetRequiredService<ILierneShortcutService>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            Assert.False(presentations.GetPresentation(command).Enabled);
            state.Set("allowed", true);
            Assert.True(presentations.GetPresentation(command).Enabled);
            Assert.True(shortcuts.ApplyOverrides(new Dictionary<string, string> { [command.Value] = "Ctrl+U" }).Success);
            Assert.Equal("Ctrl+U", presentations.GetPresentation(command).ShortcutText);
        });
    }

    [Fact]
    public async Task DefaultDocumentHeaderShowsTheLegacyStatusIcon()
    {
        var plugin = new TestContribution("app.icons",
            builder => builder.Services.AddSingleton<ILierneIconResolver, TestIconResolver>());
        await using var provider = BuildProvider(plugin);
        var documents = provider.GetRequiredService<ILierneDocumentService>();
        var document = documents.Open(new("app.document")).Data!;
        await using var renderer = CreateRenderer(provider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<LierneShell>(ShellParameters);
            Assert.DoesNotContain("data-lierne-marker=\"status\"", root.ToHtmlString(), StringComparison.Ordinal);
            Assert.True(documents.SetStatusIcon(document.Id, "connected", "#abcdef").Success);
            var html = root.ToHtmlString();
            Assert.Contains("data-lierne-marker=\"status\"", html, StringComparison.Ordinal);
            Assert.Contains("#abcdef", html, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task CommandSurfacesCoalesceOneRefreshPerOperation()
    {
        var plugin = new BatchCommandsPlugin(5);
        await using var provider = BuildProvider(plugin);
        var presentations = provider.GetRequiredService<ICommandPresentationService>();
        var state = provider.GetRequiredService<ILierneContext>();
        var tools = provider.GetRequiredService<ILierneToolWindowService>();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            Array.Clear(plugin.Calls);
            var refreshed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnRefreshed() => refreshed.TrySetResult(true);
            presentations.Refreshed += OnRefreshed;
            try
            {
                state.Set("batch.changed", 1);
                Assert.True(tools.Hide(new ToolWindowId("app.explorer")).Success);
                await refreshed.Task.WaitAsync(TestContext.Current.CancellationToken);
            }
            finally
            {
                presentations.Refreshed -= OnRefreshed;
            }

            Assert.All(plugin.Calls, count => Assert.Equal(1, count));
        });
    }

    [Fact]
    public async Task ThePaletteFiltersHundredsOfCommands()
    {
        const int commandCount = 300;
        await using var provider = BuildProvider(new ManyCommandsPlugin(commandCount));
        var palette = provider.GetRequiredService<LiernePaletteService>();
        palette.Open();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var field = renderer.FindComponent<FlareTextField>();
            Assert.NotNull(field);
            var component = renderer.GetPalette();
            var all = component.Results.Count;
            Assert.True(all >= commandCount);

            await field!.ValueChanged.InvokeAsync("bench");
            Assert.Equal(commandCount, component.Results.Count);

            await field.ValueChanged.InvokeAsync("bench.command1");
            Assert.Equal(100, component.Results.Count);

            await field.ValueChanged.InvokeAsync("bench.command199");
            Assert.Single(component.Results);

            await field.ValueChanged.InvokeAsync(string.Empty);
            Assert.Equal(all, component.Results.Count);
        });
    }

    [Fact]
    public async Task RunsACommandFromThePalette()
    {
        var plugin = new PlacementPlugin();
        await using var provider = BuildProvider(plugin);
        provider.GetRequiredService<ILierneLocalizer>().SetCulture("en");
        var palette = provider.GetRequiredService<LiernePaletteService>();
        var presentations = provider.GetRequiredService<ICommandPresentationService>();
        palette.Open();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var descriptor = Assert.Single(presentations.Search("Placed Run"));
            await renderer.GetPalette().ExecuteAsync(descriptor);

            Assert.Equal(1, plugin.Executions);
            Assert.False(palette.IsOpen);
        });
    }

    [Fact]
    public async Task RestoringManyToolsBuildsTheModelOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var storage = new WorkspaceStorage();
        var plugin = new ManyToolsPlugin(5);
        await using (var first = BuildProvider(storage, plugin))
        await using (var scope = first.CreateAsyncScope())
        {
            var persistence = scope.ServiceProvider.GetRequiredService<LierneStatePersistence>();
            await persistence.RestoreWorkspaceAsync(cancellationToken);
            var tools = scope.ServiceProvider.GetRequiredService<ILierneToolWindowService>();
            var panels = scope.ServiceProvider.GetRequiredService<IPanelService>();
            var order = 20;
            foreach (var tool in tools.ToolWindows)
            {
                Assert.True(tools.Hide(tool.Id).Success);
                Assert.True(panels.Move(tool.Id, panels.Get(tool.Id)! with
                {
                    Region = LierneToolRegion.Right,
                    Order = order++
                }).Success);
            }

            await persistence.SaveWorkspaceAsync(new LierneWorkspaceLayout
            {
                Panels = panels.Placements.ToArray()
            }, cancellationToken);
        }

        await using var restored = BuildProvider(storage, plugin);
        var restoredTools = restored.GetRequiredService<ILierneToolWindowService>();
        var restoredPanels = restored.GetRequiredService<IPanelService>();
        var toolChanges = 0;
        var panelChanges = 0;
        restoredTools.Changed += () => toolChanges++;
        restoredPanels.Changed += () => panelChanges++;
        await using var renderer = new InteractiveRenderer(restored);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            var workspace = renderer.GetWorkspace();

            Assert.Equal(1, workspace.ModelBuilds);
            Assert.Equal(1, toolChanges);
            Assert.Equal(1, panelChanges);
        });
    }

    [Fact]
    public async Task AppliesSavedPanelPlacementsToThePanelService()
    {
        var tool = new ToolWindowId("app.explorer");
        await using var provider = BuildProvider();
        await using var renderer = new InteractiveRenderer(provider);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.StartAsync();
            renderer.GetWorkspace().ApplyLayout(new LierneWorkspaceLayout
            {
                Panels =
                [
                    new PanelPlacement(tool, LierneToolRegion.Right, Order: 3)
                ]
            });
        });

        var panels = provider.GetRequiredService<IPanelService>();
        Assert.Equal(LierneToolRegion.Right, panels.Get(tool)!.Region);
        Assert.Equal(3, panels.Get(tool)!.Order);
    }

    private static void RegisterCommand(ILiernePluginBuilder builder, CommandId command) =>
        builder.AddCommand(new CommandDescriptor(command, StringKey.Literal(command.Value)),
            (_, _) => Task.FromResult(LierneCommandResult.Ok()));

    private static ServiceProvider BuildProvider(params ILiernePlugin[] extraPlugins) =>
        BuildProvider(null, extraPlugins);

    private static ServiceProvider BuildProvider(ILierneStateStorage? storage, params ILiernePlugin[] extraPlugins)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFlareLocalization>(new TestLocalization());
        services.AddSingleton<Microsoft.JSInterop.IJSRuntime>(new ModuleJsRuntime());
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        if (storage is not null)
        {
            services.AddSingleton(storage);
        }
        services.AddFlare();
        services.AddFlareIde();
        services.AddLierne(options =>
        {
            options.AddPlugin(new TestPlugin()).AddPlugin<LierneHostPlugin>();
            foreach (var plugin in extraPlugins)
            {
                options.AddPlugin(plugin);
            }
        });
        services.AddLierneComponents();
        return services.BuildServiceProvider();
    }

    private static async Task<string> RenderAsync(IServiceProvider provider)
    {
        await using var renderer = CreateRenderer(provider);
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<LierneShell>(ShellParameters)).ToHtmlString()));
    }

    private static async Task<string> RenderWorkspaceAsync(
        IServiceProvider provider,
        Dictionary<string, object?> parameters)
    {
        provider.GetRequiredService<ILierneLocalizer>().SetCulture("en");
        await using var renderer = CreateRenderer(provider);
        var view = ParameterView.FromDictionary(parameters);
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<LierneWorkspace>(view)).ToHtmlString());
    }

    private static HtmlRenderer CreateRenderer(IServiceProvider provider)
    {
        provider.GetRequiredService<ILierneLocalizer>().SetCulture("en");
        return new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
    }

    private static string SplitKeys(DockNode node) => node switch
    {
        DockSplit split => $"{split.Key};{SplitKeys(split.First)};{SplitKeys(split.Second)}",
        _ => string.Empty
    };

    private static ParameterView ShellParameters => ParameterView.FromDictionary(new Dictionary<string, object?>
    {
        [nameof(LierneShell.StartContent)] =
            (RenderFragment)(content => content.AddContent(0, "Start content")),
        [nameof(LierneShell.BottomPanel)] =
            (RenderFragment)(content => content.AddContent(0, "host-bottom-content"))
    });

    private sealed class TestContribution(string id, Action<ILiernePluginBuilder> configure) : ILiernePlugin
    {
        public PluginId Id { get; } = new(id);
        public StringKey DisplayName => StringKey.Literal("Shared display name");
        public IReadOnlyList<PluginId> DependsOn => [];
        public void Configure(ILiernePluginBuilder builder) => configure(builder);
    }

    private sealed class TestIconResolver : ILierneIconResolver
    {
        public FlareIcon? Resolve(string? iconKey) => iconKey == "connected" ? FlareIcons.PushPin : null;
    }

    private sealed class TestPlugin : ILiernePlugin
    {
        public PluginId Id => new("app.feature");

        public StringKey DisplayName => new("app", "feature");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddDocument(new DocumentDescriptor(
                new DocumentTypeId("app.document"),
                new StringKey("app", "document"),
                null,
                typeof(TestDocumentComponent))
            {
                StateCodec = new LierneDocumentStateCodec(1,
                    payload => JsonSerializer.SerializeToElement(payload),
                    (_, payload) => payload.Deserialize<List<string>>())
            });
            builder.AddToolWindow(new ToolWindowDescriptor(
                new ToolWindowId("app.explorer"),
                new StringKey("app", "explorer"),
                null,
                typeof(TestToolWindowComponent)));
            builder.AddCommand(
                new CommandDescriptor(
                    new CommandId("app.run"),
                    new StringKey("app", "run")),
                (context, cancellationToken) => Task.FromResult(LierneCommandResult.Ok()));
            builder.AddRibbonGroup(new RibbonGroupDescriptor(
                new RibbonGroupId("app.connection"),
                new StringKey("app", "connection")));
            builder.AddRibbonItem(new RibbonItemDescriptor(
                new RibbonItemId("app.run.item"),
                new RibbonGroupId("app.connection"),
                new CommandId("app.run")));
            builder.AddSettingsPage(new SettingsPageDescriptor(
                new SettingsPageId("app.settings"),
                new StringKey("app", "settings"),
                0));
            builder.AddSetting(new SettingDescriptor(
                new SettingsKey("app.timeout"),
                new StringKey("app", "timeout"),
                LierneSettingKind.Integer,
                30,
                Page: new SettingsPageId("app.settings")));
            builder.AddStrings(new LierneStringCatalog("app", TestStrings.ResourceManager));
            builder.AddStatusBarItem(new StatusBarItemDescriptor(
                new StatusBarItemId("app.status"),
                new StringKey("app", "status")));
        }
    }

    public sealed class DirtyHeaderProbe : ComponentBase
    {
        [Parameter] public LierneDocumentHeaderContext Context { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            builder.AddContent(0, Context.Document.Dirty ? "dirty-tab" : "saved-tab");
    }

    public sealed class HeaderStateProbe : ComponentBase
    {
        [Parameter] public LierneDocumentHeaderContext Context { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(
                1,
                "data-header-state",
                $"{Context.Document.Id}|{Context.IsActive}|{Context.IsPinned}");
            builder.CloseElement();
        }
    }

    public sealed class TestDocumentComponent : LierneDocumentComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "test-document");
            builder.AddContent(2, Context.Document.Title.ToString());
            builder.AddContent(3, Context.Document.Payload?.ToString());
            builder.CloseElement();
        }
    }

    private sealed class SplitViewPlugin : ILiernePlugin
    {
        public static readonly DocumentTypeId Type = new("app.splitDocument");
        public static readonly DocumentViewId Summary = new("app.splitSummary");
        public static readonly DocumentViewId Details = new("app.splitDetails");

        public PluginId Id => new("app.splitViews");

        public StringKey DisplayName => StringKey.Literal("Split views");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddDocument(new DocumentDescriptor(
                Type,
                StringKey.Literal("Split document"),
                null,
                typeof(TestDocumentComponent))
            {
                ViewLayout = new DocumentViewSplitLayout(
                    new DocumentViewTabsLayout([Summary]),
                    new DocumentViewTabsLayout([Details]),
                    DocumentViewSplitAxis.Horizontal,
                    0.4)
            });
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Summary,
                StringKey.Literal("Summary"),
                null,
                typeof(SummaryViewComponent)));
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Details,
                StringKey.Literal("Details"),
                null,
                typeof(DetailsViewComponent),
                Order: 10));
        }
    }

    private sealed class FailingViewPlugin : ILiernePlugin
    {
        public static readonly DocumentTypeId Type = new("app.failingDocument");
        public static readonly DocumentViewId Summary = new("app.failingSummary");
        public static readonly DocumentViewId Details = new("app.failingDetails");

        public PluginId Id => new("app.failingViews");

        public StringKey DisplayName => StringKey.Literal("Failing views");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddDocument(new DocumentDescriptor(
                Type,
                StringKey.Literal("Failing document"),
                null,
                typeof(TestDocumentComponent))
            {
                ViewLayout = new DocumentViewSplitLayout(
                    new DocumentViewTabsLayout([Summary]),
                    new DocumentViewTabsLayout([Details]),
                    DocumentViewSplitAxis.Horizontal,
                    0.4)
            });
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Summary,
                StringKey.Literal("Summary"),
                null,
                typeof(SummaryViewComponent)));
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Details,
                StringKey.Literal("Details"),
                null,
                typeof(ThrowingViewComponent),
                Order: 10));
        }
    }

    public sealed class ThrowingViewComponent : LierneDocumentViewComponent
    {
        public static bool Fail { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (Fail)
            {
                throw new InvalidOperationException("The document view failed to render.");
            }

            builder.AddContent(0, "details-body");
        }
    }

    private sealed class StyledViewPlugin : ILiernePlugin
    {
        public static readonly DocumentTypeId Type = new("app.styledViewDocument");
        public static readonly DocumentViewId Summary = new("app.styledSummary");
        public static readonly DocumentViewId Details = new("app.styledDetails");

        public PluginId Id => new("app.styledViews");

        public StringKey DisplayName => StringKey.Literal("Styled views");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddDocument(new DocumentDescriptor(
                Type,
                StringKey.Literal("Styled document"),
                null,
                typeof(TestDocumentComponent))
            {
                ViewLayout = new DocumentViewTabsLayout([Summary])
                {
                    Placement = DocumentViewTabPlacement.Left,
                    Variant = DocumentViewTabVariant.TextIndicator,
                    Rotation = DocumentViewTabRotation.Rotate90,
                    ShowAdditionalViewsMenu = true
                }
            });
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Summary,
                StringKey.Literal("Summary"),
                null,
                typeof(SummaryViewComponent)));
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Details,
                StringKey.Literal("Details"),
                null,
                typeof(DetailsViewComponent),
                Order: 10));
        }
    }

    private sealed class OwnsViewsPlugin : ILiernePlugin
    {
        public static readonly DocumentTypeId Type = new("app.ownsViewsDocument");
        public static readonly DocumentViewId Summary = new("app.ownsSummary");

        public PluginId Id => new("app.ownsViews");

        public StringKey DisplayName => StringKey.Literal("Owns views");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddDocument(new DocumentDescriptor(
                Type,
                StringKey.Literal("Owner document"),
                null,
                typeof(TestDocumentComponent))
            {
                OwnsViews = true
            });
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Summary,
                StringKey.Literal("Summary"),
                null,
                typeof(SummaryViewComponent)));
        }
    }

    private sealed class ViewPlugin : ILiernePlugin
    {
        public static readonly DocumentTypeId Type = new("app.viewDocument");
        public static readonly DocumentViewId Summary = new("app.summary");
        public static readonly DocumentViewId Details = new("app.details");

        public PluginId Id => new("app.views");

        public StringKey DisplayName => StringKey.Literal("Views");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddDocument(new DocumentDescriptor(
                Type,
                StringKey.Literal("View document"),
                null,
                typeof(TestDocumentComponent)));
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Summary,
                StringKey.Literal("Summary"),
                null,
                typeof(SummaryViewComponent)));
            builder.AddDocumentView(new DocumentViewDescriptor(
                Type,
                Details,
                StringKey.Literal("Details"),
                null,
                typeof(DetailsViewComponent),
                Order: 10));
        }
    }

    public sealed class SummaryViewComponent : LierneDocumentViewComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            builder.AddContent(0, "summary-body");
    }

    public sealed class DetailsViewComponent : LierneDocumentViewComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            builder.AddContent(0, "details-body");
    }

    public sealed class TestToolWindowComponent : LierneToolWindowComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "test-tool");
            builder.AddContent(2, "Tool body");
            builder.CloseElement();
        }
    }

    public sealed class BottomToolComponent : LierneToolWindowComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            builder.AddContent(0, "bottom-dock-body");
    }

    public sealed class TestToolbarComponent : LierneToolbarComponent
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "test-toolbar");
            builder.AddContent(2, "Toolbar content");
            builder.CloseElement();
        }
    }

    public sealed class TestStartComponent : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "contributed-start");
            builder.AddContent(2, "Contributed start");
            builder.CloseElement();
        }
    }

    private sealed class ShellPlugin : ILiernePlugin
    {
        public PluginId Id => new("app.shell");

        public StringKey DisplayName => new("app", "shell");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder) =>
            builder.AddShellContent(new ShellContentDescriptor(
                new ShellContentId("app.start"),
                LierneShellSlot.StartPage,
                typeof(TestStartComponent)));
    }

    private sealed class BatchCommandsPlugin(int count) : ILiernePlugin
    {
        private static readonly RibbonGroupId Group = new("app.batch.group");

        public int[] Calls { get; } = new int[count];

        public PluginId Id => new("app.batch");

        public StringKey DisplayName => StringKey.Literal("Batch commands");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddRibbonGroup(new RibbonGroupDescriptor(Group, StringKey.Literal("Batch Group")));
            for (var index = 0; index < count; index++)
            {
                var command = new CommandId($"batch.command{index}");
                builder.AddCommand(
                    new CommandDescriptor(command, StringKey.Literal($"Batch {index}")),
                    (_, _) => Task.FromResult(LierneCommandResult.Ok()));
                builder.AddCommandUpdateHandler(command, new CountingHandler(this, index, command));
                builder.AddCommandPlacement(new CommandPlacementDescriptor(
                    command, CommandSurface.Ribbon, Group.Value, index));
            }
        }

        private sealed class CountingHandler(BatchCommandsPlugin owner, int index, CommandId command)
            : ICommandUpdateHandler
        {
            public ValueTask<CommandPresentation> UpdateAsync(
                LierneCommandContext context,
                CancellationToken cancellationToken = default)
            {
                owner.Calls[index]++;
                return ValueTask.FromResult(new CommandPresentation(
                    command, StringKey.Literal($"Batch {index}")));
            }
        }
    }

    private sealed class ManyToolsPlugin(int count) : ILiernePlugin
    {
        public PluginId Id => new("app.tools");

        public StringKey DisplayName => StringKey.Literal("Many tools");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            for (var index = 0; index < count; index++)
            {
                builder.AddToolWindow(new ToolWindowDescriptor(
                    new ToolWindowId($"app.tool{index}"),
                    StringKey.Literal($"Tool {index}"),
                    null,
                    typeof(TestToolWindowComponent)));
            }
        }
    }

    private sealed class ManyCommandsPlugin(int count) : ILiernePlugin
    {
        public PluginId Id => new("app.many");

        public StringKey DisplayName => StringKey.Literal("Many commands");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            for (var index = 0; index < count; index++)
            {
                var command = new CommandId($"bench.command{index:000}");
                builder.AddCommand(
                    new CommandDescriptor(command, StringKey.Literal($"Bench command {index:000}")),
                    (_, _) => Task.FromResult(LierneCommandResult.Ok()));
            }
        }
    }

    private sealed class PlacementPlugin : ILiernePlugin
    {
        private static readonly CommandId Run = new("app.placement.run");
        private static readonly CommandId Disabled = new("app.placement.disabled");
        private static readonly RibbonGroupId Group = new("app.placement.group");

        public int Executions { get; private set; }

        public PluginId Id => new("app.placement");

        public StringKey DisplayName => StringKey.Literal("Placement");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
            builder.AddCommand(
                new CommandDescriptor(Run, StringKey.Literal("Placed Run")),
                (_, _) =>
                {
                    Executions++;
                    return Task.FromResult(LierneCommandResult.Ok());
                });
            builder.AddCommand(
                new CommandDescriptor(Disabled, StringKey.Literal("Placed Disabled")),
                (_, _) => Task.FromResult(LierneCommandResult.Ok()),
                _ => false);
            builder.AddRibbonGroup(new RibbonGroupDescriptor(Group, StringKey.Literal("Placed Group")));
            builder.AddCommandPlacement(new CommandPlacementDescriptor(
                Run,
                CommandSurface.Ribbon,
                Group.Value,
                10,
                TitleOverride: StringKey.Literal("Placed Override")));
            builder.AddCommandPlacement(new CommandPlacementDescriptor(
                Disabled,
                CommandSurface.Ribbon,
                Group.Value,
                20));
            builder.AddCommandPlacement(new CommandPlacementDescriptor(
                Run,
                CommandSurface.StatusBar,
                "right",
                0,
                TitleOverride: StringKey.Literal("Status Run")));
        }
    }

    private sealed class ToolbarPlugin : ILiernePlugin
    {
        public PluginId Id => new("app.toolbar");

        public StringKey DisplayName => new("app", "toolbar");

        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder) =>
            builder.AddToolbar(new ToolbarDescriptor(
                new ToolbarId("app.toolbar"),
                typeof(TestToolbarComponent)));
    }

#pragma warning disable BL0006 // Test the interactive rendering lifecycle without a browser.
    private sealed class InteractiveRenderer : Renderer
    {
        private int _shellId;
        private int _workspaceId = -1;
        private int _componentId = -1;

        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();
        public int Batches { get; private set; }

        public InteractiveRenderer(IServiceProvider services)
            : base(services, services.GetRequiredService<ILoggerFactory>())
        {
            ElementReferenceContext = new WebElementReferenceContext(
                services.GetRequiredService<Microsoft.JSInterop.IJSRuntime>());
        }

        public Task StartAsync() => StartShellAsync(null);

        public Task StartShellAsync(Dictionary<string, object?>? parameters)
        {
            _shellId = AssignRootComponentId(InstantiateComponent(typeof(LierneShell)));
            return RenderRootComponentAsync(
                _shellId,
                parameters is null ? ShellParameters : ParameterView.FromDictionary(parameters));
        }

        public Task StartWorkspaceAsync(Dictionary<string, object?> parameters)
        {
            _workspaceId = AssignRootComponentId(InstantiateComponent(typeof(LierneWorkspace)));
            return RenderRootComponentAsync(_workspaceId, ParameterView.FromDictionary(parameters));
        }

        public Task StartComponentAsync(Type componentType, Dictionary<string, object?> parameters)
        {
            _componentId = AssignRootComponentId(InstantiateComponent(componentType));
            return RenderRootComponentAsync(_componentId, ParameterView.FromDictionary(parameters));
        }

        public Task UpdateComponentAsync(Dictionary<string, object?> parameters) =>
            RenderRootComponentAsync(_componentId, ParameterView.FromDictionary(parameters));

        public T? FindInRoot<T>() where T : class, IComponent => FindIn<T>(_componentId);

        public LierneWorkspace GetRootWorkspace() =>
            (LierneWorkspace)GetComponentState(_workspaceId).Component;

        public FlareDockWorkspace GetDockWorkspace() =>
            FindIn<FlareDockWorkspace>(_workspaceId) ??
            throw new InvalidOperationException("The workspace did not render a dock workspace.");

        public FlareTabs GetBottomRail() =>
            FindIn<FlareTabs>(_workspaceId, tabs => tabs.BarOnly) ??
            throw new InvalidOperationException("The workspace did not render a bottom rail.");

        public FlareTab GetBottomRailTab(string key) =>
            FindIn<FlareTab>(_workspaceId, tab => tab.Key == key) ??
            throw new InvalidOperationException("The workspace did not render the requested rail tab.");

        public Task SetShellOptionsAsync(LierneShellOptions options) =>
            RenderRootComponentAsync(_shellId, ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(LierneShell.Options)] = options
            }));

        public LierneWorkspace GetWorkspace() => Find<LierneWorkspace>("workspace");

        public LierneCommandPalette GetPalette() => Find<LierneCommandPalette>("command palette");

        public Flare.Components.FlareSplitPane GetSplitPane() => Find<Flare.Components.FlareSplitPane>("split pane");

        public T? FindComponent<T>() where T : class, IComponent => FindIn<T>(_shellId);

        private T Find<T>(string name) where T : class, IComponent =>
            FindIn<T>(_shellId) ?? throw new InvalidOperationException($"The shell did not render a {name}.");

        public IReadOnlyList<T> FindComponents<T>() where T : class, IComponent
        {
            var components = new List<T>();
            CollectIn(_shellId, components);
            return components;
        }

        private void CollectIn<T>(int componentId, List<T> components) where T : class, IComponent
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType != RenderTreeFrameType.Component)
                {
                    continue;
                }

                if (frame.Component is T component)
                {
                    components.Add(component);
                }

                if (frame.ComponentId != 0)
                {
                    CollectIn(frame.ComponentId, components);
                }
            }
        }

        private T? FindIn<T>(int componentId, Func<T, bool>? matches = null) where T : class, IComponent
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var index = 0; index < frames.Count; index++)
            {
                var frame = frames.Array[index];
                if (frame.FrameType != RenderTreeFrameType.Component)
                {
                    continue;
                }

                if (frame.Component is T component && (matches is null || matches(component)))
                {
                    return component;
                }

                if (frame.ComponentId != 0 && FindIn(frame.ComponentId, matches) is { } nested)
                {
                    return nested;
                }
            }

            return null;
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
        {
            Batches++;
            return Task.CompletedTask;
        }

        protected override void HandleException(Exception exception) =>
            throw new InvalidOperationException("The shell failed to render.", exception);
    }
#pragma warning restore BL0006

    private sealed class WorkspaceStorage(bool blockFirstWrite = false) : ILierneStateStorage
    {
        private string? _workspace;
        private string? _preferences;
        public int WorkspaceWrites { get; private set; }
        public int PreferencesWrites { get; private set; }
        public TaskCompletionSource FirstWriteStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstWriteCompletion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask<string?> ReadAsync(LierneStateSection section, CancellationToken cancellationToken) =>
            ValueTask.FromResult(section switch
            {
                LierneStateSection.Workspace => _workspace,
                LierneStateSection.Preferences => _preferences,
                _ => null
            });

        public async ValueTask WriteAsync(LierneStateSection section, string json, CancellationToken cancellationToken)
        {
            if (section == LierneStateSection.Workspace)
            {
                if (++WorkspaceWrites == 1 && blockFirstWrite)
                {
                    FirstWriteStarted.SetResult();
                    await FirstWriteCompletion.Task.WaitAsync(cancellationToken);
                }
                _workspace = json;
            }
            else if (section == LierneStateSection.Preferences)
            {
                PreferencesWrites++;
                _preferences = json;
            }
        }
    }
}
