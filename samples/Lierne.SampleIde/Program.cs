using Flare.Abstractions.Tokens;
using Flare.Theme.FluentUI2;
using Flare.Theme.VisualStudio;
using Lierne;
using Lierne.SampleIde;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var visualStudio = new VisualStudioTheme();
builder.Services.AddLierne(options =>
{
    options.AddPlugin<LierneHostPlugin>().AddPlugin<NotesPlugin>();
    options.AddTheme(visualStudio);
    options.AddTheme(new FluentUI2Theme());
    options.DefaultTheme = visualStudio;
    options.DefaultPaletteId = VisualStudioPalettes.BlueId;
    options.DefaultMode = ThemeMode.Dark;
});
builder.Services.AddLierneBrowserStateStorage("sample-ide");

var app = builder.Build();
app.MapStaticAssets();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
