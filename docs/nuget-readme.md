# Lierne

Lierne is a .NET 11 framework for composing IDE-style Blazor applications on
[Flare](https://github.com/jrfrigat/Flare). Plugins provide documents, tool windows, commands and
settings. The host chooses its plugins and creates a workspace from their contributions.

Install the package and the Flare themes your application offers; `Flare.Blazor` comes with Lierne:

```sh
dotnet add package Lierne
# plus the Flare theme packages your application offers
```

Register Lierne with the plugins and theme instances of your application. This example enables the
built-in options document.

```csharp
using Flare.Abstractions.Tokens;
using Flare.Theme.YourTheme;
using Lierne;

var theme = new YourTheme();
builder.Services.AddLierne(options =>
{
    options.AddPlugin<LierneHostPlugin>();
    options.AddTheme(theme);
    options.DefaultTheme = theme;
    options.DefaultMode = ThemeMode.Dark;
});
builder.Services.AddLierneBrowserStateStorage("my-ide");
```

Add your plugins to the registration and place `<LierneShell />` on an interactive page inside
the Flare theme and localization providers. `AddLierne` registers Flare when it has not been
registered, adds the supplied themes and composes the shell services. The package includes guides
under `docs/articles/en` and `docs/articles/ru`.

## Русский

Lierne - фреймворк для IDE-подобных Blazor-приложений на .NET 11 и Flare. Плагины объявляют
документы, окна инструментов, команды и настройки. Хост выбирает плагины и собирает из их
вкладов рабочую область.

Зарегистрируйте Lierne с плагинами и экземплярами тем вашего приложения, как показано выше.
`AddLierne` сам регистрирует Flare, если приложение этого не сделало, добавляет переданные темы
и собирает сервисы оболочки. Приложение подключает свои темы и палитры; настройки Themes в Lierne
только выбирают среди них. В примере подключён встроенный документ параметров.

Добавьте свои плагины и разместите `<LierneShell />` на интерактивной странице внутри провайдеров
темы и локализации Flare. Для восстановления настроек и документов в браузере зарегистрируйте
`AddLierneBrowserStateStorage("my-ide")`. В пакет входят руководства в `docs/articles/ru` и
`docs/articles/en`.

## Links

- [Repository and guides](https://github.com/jrfrigat/Lierne#documentation)
- [Architecture notes](https://github.com/jrfrigat/Lierne/blob/main/docs/architecture.md)
- [Changelog](https://github.com/jrfrigat/Lierne/blob/main/CHANGELOG.md)
- [История изменений](https://github.com/jrfrigat/Lierne/blob/main/CHANGELOG.ru.md)

## License

MIT
