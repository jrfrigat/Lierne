# Композиция плагинов

[English](../en/plugins.md)

Хост выбирает плагины при запуске. Каждый плагин реализует `ILiernePlugin`, объявляет стабильный
идентификатор и зависимости и регистрирует вклады через `ILiernePluginBuilder`. Метод
`AddLierne` вызывает `Configure` в порядке зависимостей и создаёт общий каталог.
Сервисы выполнения, в том числе команды, документы, настройки и наблюдаемый контекст,
относятся к текущей области приложения.

## Добавьте документ и команду

Этот плагин открывает документ по команде. Добавьте его в хост через
`options.AddPlugin<WelcomePlugin>()`. Компонент `WelcomeDocument` получает экземпляр
документа и сервисы области через `Context`.

```csharp
using Lierne;
using Microsoft.Extensions.DependencyInjection;

public sealed class WelcomePlugin : ILiernePlugin
{
    private static readonly DocumentTypeId Welcome = new("sample.welcome");
    private static readonly CommandId Open = new("sample.welcome.open");
    private static readonly RibbonGroupId Group = new("sample.welcome.ribbon");

    public PluginId Id => new("sample.welcome");
    public StringKey DisplayName => StringKey.Literal("Welcome");
    public IReadOnlyList<PluginId> DependsOn => [];

    public void Configure(ILiernePluginBuilder builder)
    {
        builder.AddDocument(new DocumentDescriptor(
            Welcome, StringKey.Literal("Welcome"), null, typeof(WelcomeDocument)));

        builder.AddCommand(new CommandDescriptor(Open, StringKey.Literal("Open welcome")),
            static (context, _) =>
            {
                var documents = context.Services.GetRequiredService<ILierneDocumentService>();
                var result = documents.Open(Welcome);
                return Task.FromResult(result.Success
                    ? LierneCommandResult.Ok(result.Data)
                    : LierneCommandResult.Fail(result.ErrorCode!, result.ErrorMessage!));
            });

        builder.AddRibbonGroup(new RibbonGroupDescriptor(Group, DisplayName));
        builder.AddRibbonItem(new RibbonItemDescriptor(
            new RibbonItemId("sample.welcome.open.ribbon"), Group, Open));
    }
}
```

```razor
@inherits Lierne.LierneDocumentComponent

<p>@Context.Localizer.Get(Context.Document.Title)</p>
```

## Выберите вклад

| Задача | Регистрация |
| --- | --- |
| Открываемый документ или окно инструментов | `AddDocument` или `AddToolWindow` |
| Дополнительная вкладка в тип документа другого плагина | `AddDocumentView` с `DocumentViewDescriptor` |
| Команда и сочетание клавиш | `AddCommand` с `CommandDescriptor` |
| Пункт ленты или меню, который вызывает команду | `AddRibbonItem` или `AddMenuItem` |
| Своя панель команд, элемент строки состояния или содержимое оболочки | `AddToolbar`, `AddStatusBarItem` или `AddShellContent` |
| Страница параметров и типизированные настройки | `AddSettingsPage` и `AddSetting` |
| Переводы или секция импорта и экспорта настроек | `AddStrings` или `AddSettingsTransfer` |
| Секция сброса настроек | `AddSettingsResetSection` с `SettingsResetSectionDescriptor` |

Страницы декларативных настроек автоматически участвуют в переносе. Для настроек из собственного хранилища зарегистрируйте отдельную секцию. Если хранилище асинхронное, задайте обработчики ExportAsync и ImportAsync. Перед импортом пользователь видит состав файла и отмечает нужные секции. Каждая страница настроек заполняет область содержимого настроек в оболочке, поэтому страница с растущим корнем, например flex-колонка или сетка, использует оставшуюся высоту документа.

Страница «Сброс настроек» (`lattice.settings.reset`) даёт выбрать секции и подтвердить сброс. Встроенные секции возвращают к значениям по умолчанию объявленные настройки плагинов, сочетания клавиш команд и видимость окон инструментов. Свою секцию добавьте через `AddSettingsResetSection`: плагин владеет обработчиком сброса, а `ISettingsResetService` выполняет выбранные секции по порядку и останавливается на первой ошибке.

Объявите типизированную точку расширения через `AddExtensionPoint<T>` и добавляйте расширения через `GetExtensionPoint<T>`. Чтобы проверить наличие точки с нужным контрактом до вклада, используйте `TryGetExtensionPoint<T>`: метод возвращает `false`, а не исключение, если точка отсутствует или объявлена с другим контрактом.

Зарегистрируйте `ILierneSettingsErrorHandler` в scoped-сервисах приложения, чтобы передавать ошибки встроенных страниц настроек в его диагностику. `TryHandle` получает `LierneSettingsError` с источником, кодом, локализованным сообщением и деталями и возвращает `true`, если ошибка показана; тогда Lierne не выводит её рядом.

Хосты, регистрирующие команды вне каталога плагинов, реализуют `ILierneCommandSettingsSource`. Страница настроек команд показывает такие команды и выводит необязательный локализованный `Context` каждой команды в колонке «Контекст»; поиск также учитывает его.

Окно инструментов наследуется от `LierneToolWindowComponent` и может располагаться слева,
справа или внизу. Документ наследуется от `LierneDocumentComponent`, его можно перемещать между
центром и боковыми областями. Оба компонента получают сервисы текущей области через свой `Context`.

Вкладка документа добавляется к типу, объявленному любым плагином, и ссылается на него только
через `DocumentTypeId`, поэтому плагинам не нужны ссылки друг на друга. Хост читает вкладки из
`LiernePluginCatalog.ViewsFor` и рисует их сам.

## Задайте раскладку views

По умолчанию все views типа документа показываются одной полосой вкладок. Тип может объявить
`DocumentDescriptor.ViewLayout` - дерево групп вкладок и split'ов. Дерево описано кодом и не
зависит от Flare.

```csharp
builder.AddDocument(new DocumentDescriptor(
    Query, StringKey.Literal("Query"), null, typeof(QueryDocument))
{
    ViewLayout = new DocumentViewSplitLayout(
        new DocumentViewTabsLayout([SqlView]),
        new DocumentViewTabsLayout { Placement = DocumentViewTabPlacement.Bottom },
        DocumentViewSplitAxis.Vertical,
        0.55)
});
```

- `DocumentViewTabsLayout` перечисляет свои views явно. При `null` или пустом списке группа
  собирает все views, на которые не ссылается остальное дерево, в порядке каталога. `Placement` -
  `Top` (по умолчанию), `Bottom`, `Left` или `Right`; левая или правая полоса идёт вертикально
  рядом с views. `Variant` выбирает вид вкладок, а `Rotation` поворачивает подписи.
- `DocumentViewSplitLayout` располагает две раскладки слева и справа (`Horizontal`) или сверху и
  снизу (`Vertical`). `FirstFraction` задаёт начальную долю первой ветви; хост ограничивает её
  диапазоном 0.05..0.95.
- View, который дерево не упоминает, добавляется вкладкой в последнюю tabs-группу дерева, поэтому
  поздний view (профайлер или visual query builder) остаётся видимым без правки описателя.

Задайте `DocumentViewTabsEnd` у `LierneShell` или `LierneWorkspace`, чтобы передать завершающее
содержимое полосы вкладок, например кнопку добавления, принадлежащую приложению. Шаблон получает
`LierneDocumentViewGroupContext` с группой, views, доступными через меню добавления, и обратным
вызовом `Open`. Без шаблона Lierne рисует собственное меню добавления рядом с вкладками, если
включён `ShowAdditionalViewsMenu`.

Хост отдаёт каждой группе и панели split'а всю высоту документа (`FlareTabs` с `FillHeight` и
flex-обёртки), поэтому view может растянуться на 100% высоты. Для каждого экземпляра документа
хост помнит выбранный view каждой группы и долю каждого split'а.
`ILierneDocumentService.SetGroupSelectedView(instanceId, groupIndex, view)` и
`SetSplitFraction(instanceId, splitIndex, fraction)` меняют их; выбор view в группе обновляет и
`SelectedView` документа, поэтому команды и сохранение видят активный view. Индексы групп и
split'ов следуют порядку разрешённого дерева и сохраняются в workspace snapshot. `DefaultView`
описателя выбирается в той группе, где он показан.

Тип документа может сам управлять раскладкой. Установите `DocumentDescriptor.OwnsViews`, чтобы
хост отрисовал компонент документа с обычным контекстом вместо раскладки views; `ViewLayoutFactory`
возвращает актуальную раскладку из scope сервиса документов, поэтому компонент может выбирать
раскладку во время работы. Lierne проверяет взаимодействия с группами и split'ами по этой
активной раскладке и хранит доли split'ов, выбор групп и открытые дополнительные views вместе с
документом.

Каталог отвергает раскладку со ссылкой на неизвестный view, с повторной ссылкой на view и со
split'ом без ветви, с неизвестной осью или с долей первой ветви вне 0.05..0.95. Коды диагностик:
`lattice.documentviewlayout.unknown_view`, `lattice.documentviewlayout.duplicate_view` и
`lattice.documentviewlayout.invalid_split`.

Используйте `StringKey.Literal` для постоянного текста или подключите каталог ресурсов через
`AddStrings(new LierneStringCatalog(namespace, resourceManager))`. Нейтральный файл ресурсов
служит запасным вариантом перевода. Хост может зарегистрировать собственный `ILierneIconResolver`
для преобразования ключей в иконки Flare.

Сохраняйте идентификаторы между версиями. Каталог сообщает о дубликатах, отсутствующих
зависимостях, циклах и неверных ссылках на команды и группы через `LierneCompositionException`.
Команда может объявить тип аргумента и предикат `CanExecute`. Обычные пункты меню и ленты
вызывают команды без аргументов. Для команды с аргументом подключите свой компонент.
