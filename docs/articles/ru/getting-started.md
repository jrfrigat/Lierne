# Подключение Blazor-хоста

[English](../en/getting-started.md)

Lierne работает в приложении Blazor на .NET 11. Хост перечисляет плагины рабочей области
и передаёт экземпляры тем, которые использует приложение; Lierne регистрирует Flare и эти темы
и управляет выбором среди зарегистрированных тем и палитр через настройки Themes. Сама темы
и палитры Lierne не поставляет, не устанавливает и не регистрирует.

## Установка

```sh
dotnet add package Lierne
# добавьте один или несколько пакетов темы Flare на ваш выбор
```

Пакет `Lierne` подключает Flare, включая `Flare.Blazor`. Добавьте один или несколько пакетов темы
Flare на ваш выбор; Lierne не поставляет тему.

## Запустите пример

Выполните команду из корня репозитория с установленным .NET 11 SDK.

```sh
dotnet run --project samples/Lierne.SampleIde
```

Откройте адрес из терминала. Выберите **New note**, введите несколько строк и перезагрузите
страницу. Пример восстановит заметку из браузерного хранилища. В **Tools → Options** можно
изменить сочетание клавиш для **New note** или заголовок новых заметок по умолчанию.

## Подключите своё приложение

В Blazor Web App добавьте ссылку на проект `src/Lierne/Lierne.csproj` из исходников
или установите пакет `Lierne`. Подключите те пакеты темы Flare, которые предлагает ваше
приложение; `Flare.Blazor` поставляется вместе с Lierne.

Для интерактивного серверного хоста зарегистрируйте сервисы до `builder.Build()`. В своём
приложении замените `NotesPlugin` на собственный плагин.

```csharp
using Flare.Abstractions.Tokens;
using Flare.Theme.YourTheme;
using Lierne;
using Lierne.SampleIde;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var theme = new YourTheme();
builder.Services.AddLierne(options =>
{
    options.AddPlugin<LierneHostPlugin>().AddPlugin<NotesPlugin>();
    options.AddTheme(theme);
    options.DefaultTheme = theme;
    options.DefaultMode = ThemeMode.Dark;
});
builder.Services.AddLierneBrowserStateStorage("my-ide");

var app = builder.Build();
app.MapStaticAssets();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
```

`AddLierne` регистрирует Flare, если приложение ещё не сделало это само, добавляет переданные
экземпляры тем и собирает сервисы оболочки. Если приложение уже вызывает `AddFlare`, Lierne
не меняет его опции и только добавляет переданные темы; `AddLierneCore` — регистрация без Flare
для Core-хостов.

Подключите скрипт и стили Flare в HTML-оболочке приложения. В `data-default-theme` укажите тему,
с которой стартует приложение. Собственного стилевого файла у Lierne нет.

```html
<script src="_content/Flare.Components/js/flare-bootstrap.js" data-default-theme="your-theme-id"></script>
<link rel="stylesheet" href="_content/Flare.Components/css/flare-components.css" />
<link rel="stylesheet" href="_content/Flare.Components.IDE/css/flare-ide.css" />
```

Разместите оболочку на интерактивной странице внутри провайдеров Flare.

```razor
@page "/"
@using Flare.Components
@using Lierne
@using Microsoft.AspNetCore.Components.Web
@rendermode @(new InteractiveServerRenderMode(prerender: false))

<FlareLocalizationProvider>
    <FlareThemeProvider>
        <LierneShell />
    </FlareThemeProvider>
</FlareLocalizationProvider>
```

`LierneHostPlugin` добавляет встроенный документ параметров, включая страницу Themes, которая
переключает зарегистрированные приложением темы и палитры. Браузерное хранилище подключается по
желанию. [Руководство по плагинам](plugins.md) описывает первый вклад,
а [руководство по рабочей области](workspace.md) - хранение и компоновку.

## Обновите хост, который использовал Lattice

Подключите `src/Lierne/Lierne.csproj` или пакет `Lierne`. Если хост напрямую ссылается на ядро
или контракты, обновите эти ссылки до `Lierne.Core` и `Lierne.Abstractions`. Замените импорты
на `using Lierne;`, а префикс `Lattice` в именах API - на `Lierne`, как в `AddLierne`,
`ILiernePlugin` и `LierneShell`. Удалите старую ссылку на стилевой файл Lattice: Lierne больше
не поставляет CSS, оболочку оформляет тема Flare приложения.

Сохраните ключ приложения для браузерного хранилища или каталог для файлового. Lierne читает
существующие рабочие области и экспортированные настройки с их исходными идентификаторами.
