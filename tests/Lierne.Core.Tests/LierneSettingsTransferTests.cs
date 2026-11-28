using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace Lierne.Core.Tests;

/// <summary>Tests the settings document the Import/Export page builds and applies.</summary>
public sealed class LierneSettingsTransferTests
{
    [Fact]
    public void ExportThenImportRestoresEverySection()
    {
        var state = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["first"] = "old-first",
            ["second"] = "old-second"
        };
        var transfer = CreateTransfer(state);

        var exported = transfer.Export(EmptyServices);
        Assert.True(exported.Success);
        Assert.NotNull(exported.Data);

        state["first"] = "new-first";
        state["second"] = "new-second";

        var imported = transfer.Import(exported.Data!, EmptyServices);

        Assert.True(imported.Success);
        Assert.Equal("old-first", state["first"]);
        Assert.Equal("old-second", state["second"]);
    }

    [Fact]
    public void FailedImportRestoresTheSectionsAppliedBeforeIt()
    {
        var state = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["first"] = "old-first",
            ["second"] = "old-second"
        };
        var transfer = CreateTransfer(state, failSecond: true);
        var document = """
            {
              "format": "lattice.settings",
              "version": 1,
              "sections": {
                "app.first": "changed-first",
                "app.second": "changed-second"
              }
            }
            """;

        var imported = transfer.Import(document, EmptyServices);

        Assert.False(imported.Success);
        Assert.Equal("app.second.rejected", imported.ErrorCode);
        Assert.Equal("old-first", state["first"]);
        Assert.Equal("old-second", state["second"]);
    }

    [Fact]
    public void SnapshotFailurePreventsWritesToEarlierSections()
    {
        var writes = 0;
        var transfer = CreateTransfer(
            new SettingsTransferDescriptor("app.first", TestDescriptors.Key("first"),
                _ => JsonValue.Create("old"),
                (_, _) =>
                {
                    writes++;
                    return LierneResult.Ok;
                }),
            new SettingsTransferDescriptor("app.second", TestDescriptors.Key("second"),
                _ => throw new IOException("Snapshot unavailable"),
                (_, _) => LierneResult.Ok));

        var imported = transfer.Import(
            """{"format":"lattice.settings","version":1,"sections":{"app.first":"new","app.second":"bad"}}""",
            EmptyServices);

        Assert.Equal("lattice.settings.snapshot_failed", imported.ErrorCode);
        Assert.Equal(0, writes);
    }

    [Fact]
    public void ASectionThatThrowsAfterWritingIsRestored()
    {
        var current = "old";
        var transfer = CreateTransfer(new SettingsTransferDescriptor(
            "app.first", TestDescriptors.Key("first"),
            _ => JsonValue.Create(current),
            (_, value) =>
            {
                current = value!.GetValue<string>();
                return current == "new"
                    ? throw new IOException("Failed after applying")
                    : LierneResult.Ok;
            }));

        var imported = transfer.Import(
            """{"format":"lattice.settings","version":1,"sections":{"app.first":"new"}}""",
            EmptyServices);

        Assert.Equal("lattice.settings.import_failed", imported.ErrorCode);
        Assert.Equal("old", current);
    }

    [Fact]
    public void RejectedRestorationReportsWhichSectionCouldNotBeRestored()
    {
        var transfer = CreateTransfer(
            new SettingsTransferDescriptor("app.first", TestDescriptors.Key("first"),
                _ => JsonValue.Create("old"),
                (_, value) => value!.GetValue<string>() == "old"
                    ? LierneResult.Fail("app.first.rejected", "Cannot restore first.")
                    : LierneResult.Ok),
            new SettingsTransferDescriptor("app.second", TestDescriptors.Key("second"),
                _ => JsonValue.Create("old"),
                (_, _) => LierneResult.Fail("app.second.rejected", "Cannot import second.")));

        var imported = transfer.Import(
            """{"format":"lattice.settings","version":1,"sections":{"app.first":"new","app.second":"bad"}}""",
            EmptyServices);

        Assert.Equal("lattice.settings.rollback_failed", imported.ErrorCode);
        Assert.Contains("app.first", imported.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("Cannot import second", imported.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingSectionKeepsItsCurrentValue()
    {
        var state = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["first"] = "old-first",
            ["second"] = "old-second"
        };
        var transfer = CreateTransfer(state);
        var document = """
            {
              "format": "lattice.settings",
              "version": 1,
              "sections": { "app.first": "changed-first" }
            }
            """;

        var imported = transfer.Import(document, EmptyServices);

        Assert.True(imported.Success);
        Assert.Equal("changed-first", state["first"]);
        Assert.Equal("old-second", state["second"]);
    }

    [Theory]
    [InlineData("", "lattice.settings.empty")]
    [InlineData("{", "lattice.settings.invalid_json")]
    [InlineData("[]", "lattice.settings.invalid_format")]
    [InlineData("""{"format":"other","version":1,"sections":{}}""", "lattice.settings.invalid_format")]
    [InlineData("""{"format":"lattice.settings","version":99,"sections":{}}""", "lattice.settings.unsupported_version")]
    [InlineData("""{"format":"lattice.settings","version":1}""", "lattice.settings.missing_sections")]
    [InlineData("""{"format":"lattice.settings","version":1,"sections":{"app.unknown":{}}}""", "lattice.settings.unknown_section")]
    [InlineData("""{"format":"lattice.settings","version":1,"sections":{"app.first":1,"app.first":2}}""", "lattice.settings.duplicate_section")]
    [InlineData("""{"format":"lattice.settings","\u0066ormat":"lattice.settings","version":1,"sections":{}}""", "lattice.settings.duplicate_property")]
    [InlineData("""{"format":"lattice.settings","version":1,"version":1,"sections":{}}""", "lattice.settings.duplicate_property")]
    public void RejectsDocumentsNamingTheProblem(string json, string errorCode)
    {
        var transfer = CreateTransfer(new Dictionary<string, string>(StringComparer.Ordinal));

        var imported = transfer.Import(json, EmptyServices);

        Assert.False(imported.Success);
        Assert.Equal(errorCode, imported.ErrorCode);
    }

    [Fact]
    public async Task InspectsTheFullFileAndAppliesOnlySelectedSections()
    {
        var state = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["first"] = "current-first",
            ["second"] = "current-second"
        };
        var transfer = CreateTransfer(state);
        const string document = """
            {"format":"lattice.settings","version":1,"sections":{"app.first":"saved","app.second":"other","foreign.section":{}}}
            """;
        using var services = new ServiceCollection().BuildServiceProvider();

        var preview = transfer.Inspect(document);

        Assert.True(preview.Success);
        Assert.Collection(preview.Data!,
            section => Assert.Equal("app.first", section.Section),
            section => Assert.Equal("app.second", section.Section),
            section => Assert.Null(section.Title));
        Assert.Equal("current-first", state["first"]);

        var result = await transfer.ImportAsync(document, services, new HashSet<string> { "app.first" }, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal("saved", state["first"]);
        Assert.Equal("current-second", state["second"]);
    }

    [Fact]
    public async Task ExportDoesNotReadUnselectedSections()
    {
        var transfer = CreateTransfer(
            new SettingsTransferDescriptor("app.first", TestDescriptors.Key("first"),
                _ => throw new InvalidOperationException("The async callback is required."),
                (_, _) => LierneResult.Ok)
            {
                ExportAsync = async (_, _) =>
                {
                    await Task.Yield();
                    return JsonValue.Create("selected");
                }
            },
            new SettingsTransferDescriptor("app.second", TestDescriptors.Key("second"),
                _ => throw new InvalidOperationException("Unselected section was read."),
                (_, _) => LierneResult.Ok));
        using var services = new ServiceCollection().BuildServiceProvider();

        var result = await transfer.ExportAsync(services, new HashSet<string> { "app.first" }, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        var preview = transfer.Inspect(result.Data!);
        Assert.Equal("app.first", Assert.Single(preview.Data!).Section);
    }

    [Fact]
    public async Task AsynchronousFailureRollsBackPreviouslyAppliedSections()
    {
        var state = "original";
        var transfer = CreateTransfer(
            new SettingsTransferDescriptor("app.first", TestDescriptors.Key("first"),
                _ => JsonValue.Create(state), (_, _) => throw new InvalidOperationException())
            {
                ImportAsync = async (_, value, _) =>
                {
                    await Task.Yield();
                    state = value!.GetValue<string>();
                    return LierneResult.Ok;
                }
            },
            new SettingsTransferDescriptor("app.second", TestDescriptors.Key("second"),
                _ => JsonValue.Create("original"), (_, _) => throw new InvalidOperationException())
            {
                ImportAsync = async (_, value, _) =>
                {
                    await Task.Yield();
                    return value!.GetValue<string>() == "bad"
                        ? LierneResult.Fail("app.second.rejected", "Rejected.")
                        : LierneResult.Ok;
                }
            });
        using var services = new ServiceCollection().BuildServiceProvider();

        var result = await transfer.ImportAsync(
            """{"format":"lattice.settings","version":1,"sections":{"app.first":"new","app.second":"bad"}}""",
            services,
            new HashSet<string> { "app.first", "app.second" }, TestContext.Current.CancellationToken);

        Assert.Equal("app.second.rejected", result.ErrorCode);
        Assert.Equal("original", state);
    }

    [Fact]
    public async Task DeclaredSettingsTransferInPageSectionsAndAreValidatedBeforeMutation()
    {
        var page = new SettingsPageId("app.preferences");
        var number = new SettingsKey("app.number");
        var text = new SettingsKey("app.text");
        var catalog = LiernePluginCatalog.Build([new TestPlugin("app.settings", builder =>
        {
            builder.AddSettingsPage(new SettingsPageDescriptor(page, TestDescriptors.Key("preferences")));
            builder.AddSetting(new SettingDescriptor(number, TestDescriptors.Key("number"), LierneSettingKind.Integer, 2, Min: 1, Max: 9, Page: page));
            builder.AddSetting(new SettingDescriptor(text, TestDescriptors.Key("text"), LierneSettingKind.Text, "original", Page: page));
        })]);
        var store = new LierneSettingsStore(catalog);
        using var services = new ServiceCollection().AddSingleton<ISettingsStore>(store).BuildServiceProvider();
        var transfer = new LierneSettingsTransfer(catalog);

        var exported = await transfer.ExportAsync(services, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(exported.Success);
        var root = JsonNode.Parse(exported.Data!)!.AsObject();
        var section = root["sections"]!["lattice.values.app.preferences"]!;
        Assert.Equal("original", section["app.text"]!.GetValue<string>());
        section["app.text"] = "imported";
        section["app.number"] = 10;
        Assert.False((await transfer.ImportAsync(root.ToJsonString(), services, cancellationToken: TestContext.Current.CancellationToken)).Success);
        Assert.Equal("original", store.Get<string>(text));

        section["app.number"] = 8;
        Assert.True((await transfer.ImportAsync(root.ToJsonString(), services, cancellationToken: TestContext.Current.CancellationToken)).Success);
        Assert.Equal(8, store.Get<int>(number));
        Assert.Equal("imported", store.Get<string>(text));
    }

    private static IServiceProvider EmptyServices => new ServiceCollection().BuildServiceProvider();

    private static LierneSettingsTransfer CreateTransfer(params SettingsTransferDescriptor[] sections) =>
        new(LiernePluginCatalog.Build([new TestPlugin("app.settings", builder =>
        {
            foreach (var section in sections)
            {
                builder.AddSettingsTransfer(section);
            }
        })]));

    private static LierneSettingsTransfer CreateTransfer(
        Dictionary<string, string> state,
        bool failSecond = false)
    {
        var plugin = new TestPlugin(
            "app.settings",
            builder =>
            {
                builder.AddSettingsTransfer(new SettingsTransferDescriptor(
                    "app.first",
                    TestDescriptors.Key("first"),
                    _ => JsonValue.Create(state["first"]),
                    (_, value) =>
                    {
                        state["first"] = value?.GetValue<string>() ?? string.Empty;
                        return LierneResult.Ok;
                    }));
                builder.AddSettingsTransfer(new SettingsTransferDescriptor(
                    "app.second",
                    TestDescriptors.Key("second"),
                    _ => JsonValue.Create(state["second"]),
                    (_, value) =>
                    {
                        if (failSecond)
                        {
                            return LierneResult.Fail(
                                "app.second.rejected",
                                "The second section rejects its value.");
                        }

                        state["second"] = value?.GetValue<string>() ?? string.Empty;
                        return LierneResult.Ok;
                    }));
            });

        var catalog = LiernePluginCatalog.Build([plugin]);
        return new LierneSettingsTransfer(catalog);
    }
}
