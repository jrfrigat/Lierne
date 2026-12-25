# Архитектура Lierne

Lierne - workspace-каркас для доменных IDE. Он собирает рабочее пространство из плагинов,
команд, доменных документов и панелей и не содержит редактор кода. Flare - общая визуальная
библиотека Blazor-компонентов, которая не знает о Lierne. Quas - первая IDE на Lierne:
документы подключений, схем, запросов и результатов с таблицами, графиками и формами.

Документ описывает концепцию, границы слоёв и целевую модель, а затем текущее устройство
репозитория. Целевые контракты помечены явно; текущий API сохраняется до миграции.

## 1. Концепция: workspace-каркас

Lierne отвечает не на вопрос "что такое IDE", а на вопрос "из чего состоит рабочее
пространство". Модель состоит из четырёх существительных и одного контейнера.

| Понятие | Что это | Чего Lierne о нём не знает |
| --- | --- | --- |
| Plugin | доменный модуль: документы, views, команды, панели, сервисы, настройки | что именно делает домен |
| Command | универсальное намерение пользователя | какая поверхность его вызвала |
| Document | доменный объект и набор views | что внутри: таблица, график, форма, SQL |
| Panel | инструментальная поверхность с контентом | какие данные в ней живут |
| Workspace | версионированное состояние: раскладка, документы, панели, view state | как устроен конкретный продукт |

Формула: Lierne - это workspace-ядро, в котором плагины описывают доменные документы, команды
и панели, а Flare рисует общую визуальную грамматику.

Следствия:

- Нет редактора как центра. SQL-редактор в Quas - один из views, а не ядро.
- Нет PSI, rope и write actions. Состояние документа определяется кодеком плагина.
- Нет фиксированной оболочки. Lierne - конструктор: можно собрать полный `LierneShell` или
  отдельные поверхности.
- Нет XML-грамматики дескрипторов. Всё код-first: типизированные дескрипторы и точки
  расширения.
- Нет classloader-машинерии. Плагины изолируются DI-scope'ами и disposal; выгрузка плагина
  требует перезапуска.
- Flare не знает Lierne. Это жёсткая граница, а не API/impl split внутри одной платформы.

## 2. Границы Flare, Lierne и Quas

```
Flare
  Flare                  базовые визуальные компоненты, темы, иконки, inputs, menus, tabs, DataGrid
  Flare.Docking          опциональная generic-поверхность докинга, когда она появится
  Flare.Components.IDE   опциональный IDE-пресет и визуальная композиция
        ^
        | адаптер: модель, RenderFragment-контент, intents
Lierne
  Lierne.Abstractions    контракты и описатели, без Flare и Blazor
  Lierne.Core            каталог, команды, документы, панели, workspace, state, readiness, events
  Lierne                 UI-хост: LierneShell, Flare-адаптер, command surfaces, document/panel hosts
        ^
        | описатели плагинов, views, команд и панелей
Quas
  Quas.Plugins.*         доменные документы, views, команды, панели
  Quas.Hosting           composition root приложения
```

Правила зависимостей:

| Слой | Может зависеть от | Не может зависеть от |
| --- | --- | --- |
| Flare | общих .NET/Blazor-зависимостей | Lierne и его типов |
| Lierne.Abstractions | DI-абстракций | Flare и `Microsoft.AspNetCore.Components` |
| Lierne.Core | Lierne.Abstractions | Flare и `Microsoft.AspNetCore.Components` |
| Lierne | Lierne.Abstractions, Lierne.Core, Flare | доменных типов Quas |
| Quas | Lierne, Flare и собственных плагинов | внутренних типов Lierne.Core |

`ArchitectureBoundaryTests` проверяет, что сборки `Lierne.Abstractions` и `Lierne.Core` не
ссылаются на Flare или `Microsoft.AspNetCore.Components`. Нарушение этого теста - дефект
архитектуры, а не повод ослабить проверку.

### Flare

Flare отвечает за повторно используемые визуальные компоненты, темы, иконки, generic docking,
DnD, splitter, tabs и content hosting. Flare не знает о документах, панелях, командах,
плагинах, workspace, персистентности и политике размещения. Flare может выбрать собственную
реализацию и предложить другой механизм, если он закрывает потребности приложения; Lierne
адаптируется через свой adapter.

Темы и палитры принадлежат приложению: хост регистрирует их в Flare, а Lierne не поставляет,
не регистрирует и не требует конкретную тему. Слой компонентов Lierne использует `IThemeService`
только для страницы Themes в настройках - она выбирает среди уже подключённых приложением тем,
палитр и режимов. `ThemeBoundaryTests` проверяет, что сборка `Lierne` не ссылается на
`Flare.Theme.*`.

### Lierne

Lierne отвечает за семантику: доменные документы и views, команды и их презентацию, панели и
раскладку, плагины и точки расширения, состояние и миграции, readiness, progress, события и
disposal. Lierne не содержит редактор кода и не зависит от конкретной визуальной библиотеки в
своём ядре.

### Quas

Quas - первая IDE и первый потребитель. Его плагины определяют документы подключений, схем,
запросов и результатов, views в виде таблиц, графиков, форм и SQL-редактора, команды и панели.
Quas не добавляет доменные типы в Lierne.

## 3. Целевая модель

### 3.1 Плагины

Плагин проходит три стадии: raw descriptors -> resolved catalog -> runtime plugin scopes.

- Raw: плагин объявляет зависимости и вклады, код ещё не создан.
- Resolved: каталог проверяет дубликаты, циклы, отсутствующие зависимости, версии и
  essential closure; каждая диагностика несёт причину и плагин.
- Runtime: плагин получает DI-scope, lazy factories и disposal.

Целевые возможности:

- типизированные точки расширения `IExtensionPoint<T>` для необязательных возможностей;
- essential plugins и их транзитивное замыкание;
- состояния disabled / installed / loaded;
- выгрузка через restart-required, без динамических classloader'ов;
- ленивое создание handler'ов и компонентов.

### 3.2 Команды

Команда - единственная единица намерения. Меню, риббон, тулбар, статус-бар, контекстное меню и
палитра - проекции одной модели.

- `CommandDescriptor`: id, заголовок, группа, иконка, shortcut, threading, RequiresReady.
- `ICommandHandler`: выполнение.
- `ICommandUpdateHandler`: презентация и доступность.
- `CommandPresentation`: заголовок, описание, иконка, enabled/visible/checked, shortcut text.
- `CommandContext`: типизированные ключи и неизменяемый снимок контекста.
- `CommandPlacement`: поверхность, группа, порядок, anchor, переопределения.
- `ICommandService`: единый pipeline с pre-check, reentrancy guard, структурированными ошибками
  и observers.
- `ICommandUpdateService`: версия, инвалидация и батчевое обновление поверхностей.
- `IKeymapService`: кандидаты по жесту, пользовательские переопределения и chords.
- Встроенная command palette.

### 3.3 Документы и views

Документ - доменный объект, а не текст и не редактор.

- `DocumentTypeDescriptor`: id, заголовок, иконка, factory, ReusePolicy, Persistent, views.
- `DocumentInstance`: id, resource key, type, title, icon, state, dirty, version.
- `DocumentViewDescriptor`: id, заголовок, иконка, компонент, applicability, priority,
  default/exclusive, per-view state codec.
- `DocumentHost`: вкладка, выбранный view, preview/pin, close.
- `IDocumentService`: open/reuse/close/activate/move/save и события.
- `IDocumentViewService`: создание views и per-view state.
- `IDocumentSavePipeline`: veto, conflict policy и сохранение.

Документ может быть таблицей, графиком, формой, SQL-редактором или чем угодно ещё. Lierne
предоставляет хост и жизненный цикл, а не содержимое.

### 3.4 Панели и workspace

- `PanelDescriptor`: id, заголовок, иконка, регион по умолчанию, порядок, factory.
- `PanelContentDescriptor`: вкладки внутри панели.
- `PanelPlacement`: region, slot, mode, visible, pinned, order, size, slot size.
- `IPanelService`: show/hide/activate/add/remove/move/pin.
- `IPanelLayoutService`: политика размещения, availability и hide-on-empty,
  activation/displacement stacks.
- `WorkspaceState`: версия схемы, panel placements, document hosts, layout tree, active ids,
  recent.
- `IWorkspaceService`: load/save/restore, best-effort restore, миграции.

Семантическая модель панелей и workspace не зависит от визуального adapter. `LierneWorkspace`
строит из неё модель generic docking Flare и обрабатывает предложенные переходы; произвольные
split-узлы живут в принятой dock-модели сессии, а регион, слот, порядок и видимость панели
остаются данными Lierne.

### 3.5 Foundations

- DI scopes: host -> workspace -> plugin -> document.
- State channels: UserSettings, Workspace, Cache.
- `IReadinessService`: IsReady, WhenReadyAsync, RequiresReady с причинами.
- `IProgressService`: background/modal, cancellation, progress nodes.
- `IEventBus`: типизированные topics, scoped subscriptions, broadcast policy.
- Disposable tree и `IDisposableScope`.
- Diagnostics с plugin id и цепочкой причин.
- Опциональный `IUndoService` на уровне документа или команды.

### 3.6 Shell kit

`LierneShell` - композиция, а не монолит:

- `LierneWorkspace` - docks и document/panel hosts;
- `LierneCommandBar` - menu/ribbon/toolbar;
- `LierneStatusBar`;
- `LierneCommandPalette`;
- `LierneSettingsHost`;
- `LierneNotificationHost`.

Приложение может собрать полный shell или отдельные поверхности и заменить chrome.

## 4. Текущее устройство

Этот раздел описывает API, которое существует сегодня. Целевая модель выше вводится
постепенно, без ломки текущих контрактов.

### 4.1 Контракт плагина

```csharp
public interface ILiernePlugin
{
    PluginId Id { get; }
    StringKey DisplayName { get; }
    IReadOnlyList<PluginId> DependsOn { get; }
    void Configure(ILiernePluginBuilder builder);
}
```

`Configure` вызывается один раз, в порядке зависимостей. Плагин регистрирует сервисы в
`builder.Services` и добавляет описатели вкладов. Метод не резолвит сервисы и не строит UI:
к моменту вызова каталог ещё не собран.

`ILiernePluginBuilder` - типизированный сборщик:

| Метод | Вклад |
| --- | --- |
| `AddDocument` | тип документа в основной области |
| `AddDocumentView` | вкладка (view) в тип документа, в том числе объявленный другим плагином |
| `AddToolWindow` | панель инструментов (Explorer, Properties, Toolbox) |
| `AddCommand` | команда с локализованным заголовком, иконкой, shortcut и типом аргумента |
| `AddRibbonGroup` / `AddRibbonItem` | группа и пункт риббона, пункт ссылается на команду |
| `AddMenuGroup` / `AddMenuItem` | группы и пункты меню |
| `AddSettingsPage` / `AddSetting` | страница настроек и одна настройка по схеме |
| `AddToolbar` | компонент полосы команд, который рисует сам плагин |
| `AddStatusBarItem` | элемент статус-бара с командой или компонентом |
| `AddShellContent` | компонент, заменяющий одну поверхность оболочки |
| `AddSettingsTransfer` | секция импорта/экспорта настроек |
| `AddSettingsResetSection` | секция сброса настроек |
| `AddStrings` | каталог локализованных строк |

Зависимости плагинов задают порядок композиции. Порядок вкладов - сначала порядок плагинов,
затем порядок объявления внутри плагина; это поведение фиксируется тестами.

`ILiernePlugin` может объявить `Version`, `OptionalDependsOn` и `Essential`. Optional-зависимости
упорядочивают присутствующие плагины, но их отсутствие не является ошибкой. `IExtensionPoint<T>`
даёт типизированную точку расширения: плагин объявляет её через `AddExtensionPoint<T>`, другой
плагин добавляет расширение через `GetExtensionPoint<T>`. `TryGetExtensionPoint<T>` проверяет
наличие точки с нужным контрактом и возвращает `false` вместо исключения, если её нет или контракт
другой. Дубликат id даёт диагностику, первое объявление остаётся активным; подписка `Add` снимает
расширение при dispose.

### 4.2 Вклады

#### Документы и tool windows

Это разные вклады. Документ живёт в основной области (`LierneDockLocation.Main/Left/Right`) и
может быть persistent; tool window живёт в боковом или нижнем регионе
(`LierneToolRegion.Left/Right/Bottom`) и имеет собственный toolbar. Обозреватель БД - tool
window, а не документ.

`DocumentDescriptor` и `ToolWindowDescriptor` содержат `Type Component` (Blazor-компонент) и
строковый `IconKey`. Строковый ключ выбран осознанно: `Lierne.Abstractions` не зависит от
Flare, а UI-слой разрешает ключ в `FlareIcon`. Плагин, который хочет Flare-иконку напрямую,
может сделать это в своём компоненте.

`DocumentViewDescriptor` добавляет вкладку (view) к типу документа и адресуется только id:
тип документа может быть объявлен другим плагином, поэтому ссылки между сборками плагинов не
нужны. Описатель задаёт тип документа, id view, локализованный заголовок, иконку, компонент и
порядок. Каталог проверяет, что тип объявлен хотя бы одним плагином, а id view уникален в
пределах типа. `LiernePluginCatalog.DocumentViews` отдаёт все views, а `ViewsFor(typeId)` -
views одного типа по `Order`, затем по `DocumentViewId.Value`.

`DocumentDescriptor.ViewLayout` заменяет одну полосу вкладок раскладкой, которую объявляет тип
документа. Дерево состоит из двух узлов:

- `DocumentViewTabsLayout` - группа вкладок с явным списком `DocumentViewId` и `Placement`
  (`Top`, `Bottom`, `Left` или `Right`). `Variant` задаёт вид вкладок, `Rotation` поворачивает
  подписи. При `null` или пустом списке группа собирает все views, на которые не ссылается дерево,
  в порядке каталога.
- `DocumentViewSplitLayout` - две ветви, ось `Horizontal`/`Vertical` и доля первой ветви
  (`FirstFraction`, эффективно 0.05..0.95). Ось объявлена в Lierne и не зависит от Flare.

View, который не упомянут в дереве явно, добавляется вкладкой в последнюю tabs-группу, поэтому
поздний плагин (профайлер, visual query builder) остаётся видимым без правки описателя.
`LierneDocumentViewLayoutResolver` разрешает дерево в пронумерованные группы и split'ы.
`LierneDocumentHost` рисует группу через `FlareTabs` с `FillHeight`, а split - через
`FlareSplitPane` с контролируемой долей; панели split'а занимают всю высоту документа. Меню
добавления представлений рисуется в `FlareTabs.BarTrailing`, сразу после вкладок; шаблон
`DocumentViewTabsEnd` у `LierneShell`/`LierneWorkspace` заменяет его содержимым приложения и
получает `LierneDocumentViewGroupContext`. Без `ViewLayout` хост показывает одну полосу вкладок,
как раньше, и передаёт компоненту `LierneDocumentViewContext`; приложение может заменить host
целиком через `LierneShell.WorkspaceContent`.

Если документ сам владеет раскладкой, `DocumentDescriptor.OwnsViews` заставляет host отрисовать
компонент документа с обычным контекстом вместо раскладки views. `ViewLayoutFactory` возвращает
актуальную раскладку из scope сервиса документов, и `LierneDocumentService.GetViewLayout`
разрешает и кэширует её; проверки групп, split'ов и дополнительных представлений идут по этой
активной раскладке.

`DocumentDescriptor.ReusePolicy` и `DocumentKey` позволяют переиспользовать открытый документ по
стабильному ключу. `LierneDocumentInstance` хранит `Dirty`, `Version`, выбранный view, preview и
pin, а также per-view state. `SetPayload` увеличивает версию и ставит dirty; `MarkSaved` снимает
dirty только для записанной версии. Состояние view сериализуется через
`LierneDocumentViewStateCodec`.

Раскладка хранит состояние экземпляра: `GroupSelectedViews` - выбранный view каждой группы по
индексу в порядке дерева, `SplitFractions` - доля первой ветви каждого split'а,
`OpenedAdditionalViews` - дополнительные представления, открытые через меню добавления.
`SetGroupSelectedView` меняет выбранный view группы и обновляет `SelectedView` документа, поэтому
команды и сохранение видят активный view; `SetSplitFraction` ограничивает долю диапазоном
0.05..0.95. Дескриптор `DefaultView` выбирается в той группе, где он показан. Эти поля входят
в workspace snapshot и восстанавливаются по актуальной раскладке; снимки без них читаются как
прежде.

#### Команды

`CommandDescriptor` описывает метаданные (id, заголовок, иконка, shortcut, тип аргумента), а
`AddCommand(descriptor, handler, canExecute)` добавляет к ним обработчик и предикат
`CanExecute` над общим состоянием. `ILierneCommandService` валидирует аргумент по типу,
проверяет предикат и уведомляет наблюдателей `ILierneCommandObserver` до и после обработчика.
Исключение обработчика превращается в `LierneCommandResult` с кодом `lattice.command.failed`.
Сбой наблюдателя записывается в трассировку, а остальные наблюдатели и команда продолжают
работу. Встроенные пункты меню, риббона и статус-бара принимают команды без обязательного
аргумента.

`ILierneShortcutService` собирает shortcut'ы из описателей, применяет пользовательские
переопределения (пустой жест снимает привязку), разрешает жест без учёта регистра и сообщает
конфликты (`LierneShortcutConflict`). `Resolve` возвращает первый кандидат, `ResolveAll` -
все кандидаты в порядке регистрации. Нормализация жестов остаётся за клавиатурным роутером
хоста.

`ICommandPresentationService` (реализуется `LierneCommandService`) отдаёт
`CommandPresentation` для поверхности и запускает `ICommandUpdateHandler`; `Search` ищет
команды по id, заголовку, описанию и keywords. `ICommandPlacementService` отдаёт
`CommandPlacementDescriptor` по поверхности. `LierneCommandBar`, `LierneStatusBar` и
`LierneCommandPalette` читают placements и презентации; описатели
`MenuItemDescriptor`/`RibbonItemDescriptor` остаются совместимым путём для старых плагинов.
Если для группы есть placements, оболочка не дублирует уже размещённую команду из legacy-пункта.

#### Риббоны и меню

Описатели групп и пунктов позволяют нескольким плагинам добавлять пункты в одну группу, а
валидатор проверяет, что пункт ссылается на существующую команду и группу.

Меню описаны отдельно: `MenuGroupDescriptor` - верхний уровень (`File`, `View`, `Tools` или
собственный корень плагина), `MenuItemDescriptor` - пункт с командой, порядком, разделителем и
вложенными `Children`. Хост рисует меню через `FlareMenuBar`/`FlareMenu`/`FlareSubMenu` и
рекурсивный `LierneMenuEntry`: локализованный заголовок, эффективный shortcut, `CanExecute` и
выполнение команды. Встроенный `LierneHostPlugin` объявляет группу `lattice.tools`; приложение
добавляет свои пункты в неё, а не создаёт вторую группу с тем же id. Фрагмент `MenuBar` хоста
заменяет меню каталога, если приложению нужна своя полоса.

#### Настройки

`SettingDescriptor` задаёт схему: ключ, локализованную подпись, вид редактора, значение по
умолчанию, допустимый диапазон, варианты выбора и страницу (`SettingsPageId? Page`).
`ISettingsStore` отдаёт значения по схеме, проверяет вид, диапазон и допустимые варианты и
сообщает об изменении ключа. Валидатор каталога проверяет значение по умолчанию и ссылку на
страницу настройки.

`LierneSettingsHost` собирает категории и страницы из каталога плагинов, передаёт
в `FlareSettings` локализованные заголовки и подписи зарегистрированных настроек для поиска.
Хост рендерит настройки из схемы в `FlarePropertyGrid`:
`FlareSelect` для выбора, `FlareNumericField` для целых, `FlareCheckbox` с внешней подписью для
Boolean, `FlareTextField` для текста. Встроенный документ параметров (`LierneOptionsDocument` из
`LierneHostPlugin`) оборачивает её в документ. Значения читаются и пишутся через
`ISettingsStore`, ошибка валидации показывается в странице. `LierneSettingsHost` растягивает
страницу на всю высоту области содержимого настроек (`FlexGrow`, `FlexBasis`, `MinHeight`),
поэтому растущий корень страницы занимает оставшееся место.
`SettingsPageDescriptor.Component` остаётся escape hatch для сложных страниц (например, редактор
горячих клавиш). Scoped-хранилище предоставляет синхронный доступ к уже загруженным значениям.
При наличии `ILierneStateStorage` оболочка автоматически загружает и сохраняет переопределения.

Страница «Сброс настроек» (`LierneHostPlugin.ResetPage`, `LierneResetSettingsPage`) показывает
секции `ISettingsResetService` с флажками и подтверждением через `IDialogService`. Встроенный
`LierneHostPlugin` объявляет секции `PluginSettingsResetSection`, `ShortcutsResetSection` и
`ToolWindowResetSection`: они возвращают объявленные настройки, сочетания клавиш и видимость
окон инструментов к значениям по умолчанию и сохраняют preferences. Плагин добавляет свою секцию
через `AddSettingsResetSection` и `SettingsResetSectionDescriptor` (id, заголовок, порядок и
обработчик `ResetAsync(IServiceProvider, CancellationToken)`); дубликат id даёт диагностику.
Scoped-сервис `ISettingsResetService` (`LierneSettingsResetService`) выполняет выбранные секции
по порядку и останавливается на первом неуспешном результате, превращая исключение секции в
`LierneResult.Fail`.

#### Состояние, документы и tool windows

`ILierneContext` - наблюдаемая типизированная сумка ключей, которые определяют плагины;
`CanExecute`, видимость пунктов и хост читают её. `ILierneDocumentService` и
`ILierneToolWindowService` - scoped-сервисы: документы открываются/активируются/закрываются,
tool windows показываются/скрываются/переключаются. `LierneTabPlacement` (`NewTabPlacement`,
`SetNewTabPlacement`) задаёт сторону новых и закреплённых вкладок основной области, а `Reorder` -
порядок открытых документов. Неизвестный тип или экземпляр возвращает
стабильный код ошибки (`lattice.document.*`, `lattice.toolwindow.*`), а не исключение.

`IPanelService` хранит семантические `PanelPlacement` (region, slot, mode, visible, pinned,
order, size) и делегирует видимость текущему `ILierneToolWindowService`.
`LierneWorkspaceLayout.Panels` сохраняет их в workspace. `LierneWorkspace` строит из этих
данных группы и слоты `FlareDockWorkspace`, а принятые изменения раскладки переводит обратно
в `IPanelService`; режимы `AutoHide`, `Floating` и `Windowed` остаются в модели и ждут
отдельного визуального сценария.

#### Локализация

Плагин добавляет каталог строк через `AddStrings(new LierneStringCatalog(namespace,
resourceManager))`. Строки живут в embedded `.resx`: нейтральный файл содержит английский текст,
`*.ru.resx` - перевод в сателлитной сборке. `ILierneLocalizer` находит каталог по
`StringKey.Namespace` и читает `StringKey.Name` из его `ResourceManager`; fallback на
нейтральные ресурсы делает сам `ResourceManager`, а неизвестный ключ возвращается полным
текстом `StringKey`. `Changed` поднимается при смене культуры. Словари в коде не используются.

### 4.3 Композиция и диагностика

`LiernePluginCatalog.Build`:

1. проверяет дубликаты `PluginId` (первый экземпляр побеждает, второй даёт диагностику);
2. строит порядок обходом в глубину по `DependsOn` с обнаружением циклов;
3. вызывает `Configure` каждого плагина в этом порядке;
4. собирает вклады и проверяет дубликаты id по каждому виду вклада;
5. проверяет, что view документа ссылается на объявленный тип документа, а его id уникален в
   пределах типа, и что `ViewLayout` не ссылается на неизвестный view, не повторяет view и не
   содержит вырожденный split;
6. проверяет, что пункт риббона ссылается на существующие команду и группу;
7. проверяет пункты меню (группа, команда, лист без команды и детей) и настройки (страница);
8. возвращает замороженный каталог и список диагностик.

`AddLierneCore` бросает `LierneCompositionException`, если среди диагностик есть ошибка. Текст
исключения содержит код и сообщение каждой диагностики, а сообщение называет оба плагина.

Коды диагностик:

| Код | Значение |
| --- | --- |
| `lattice.plugin.duplicate` | один `PluginId` зарегистрирован дважды |
| `lattice.plugin.missing_dependency` | `DependsOn` ссылается на незарегистрированный плагин |
| `lattice.plugin.cycle` | цикл в зависимостях |
| `lattice.contribution.duplicate` | один id вклада объявлен двумя плагинами |
| `lattice.documentview.unknown_type` | view документа ссылается на неизвестный тип документа |
| `lattice.documentviewlayout.unknown_view` | раскладка типа документа ссылается на неизвестный view |
| `lattice.documentviewlayout.duplicate_view` | один view указан в раскладке больше одного раза |
| `lattice.documentviewlayout.invalid_split` | у split нет ветви, неизвестная ось или доля вне 0.05..0.95; либо в раскладке нет tabs-группы |
| `lattice.ribbon.unknown_command` | пункт риббона ссылается на неизвестную команду |
| `lattice.ribbon.unknown_group` | пункт риббона ссылается на неизвестную группу |
| `lattice.menu.unknown_group` | пункт меню ссылается на неизвестную группу |
| `lattice.menu.unknown_command` | пункт меню вызывает неизвестную команду |
| `lattice.menu.invalid_item` | у листового пункта нет ни команды, ни детей |
| `lattice.settings.unknown_page` | настройка ссылается на незарегистрированную страницу |
| `lattice.strings.duplicate_namespace` | один namespace строк объявлен двумя плагинами |
| `lattice.strings.missing_manifest` | у каталога строк нет нейтрального ресурса |
| `lattice.extensionpoint.duplicate` | один id точки расширения объявлен двумя плагинами |

### 4.4 Сервисы времени выполнения

`AddLierneCore` регистрирует:

| Сервис | Интерфейс | Время жизни |
| --- | --- | --- |
| Каталог плагинов | `LiernePluginCatalog` | singleton |
| Состояние | `ILierneContext` | scoped |
| Команды | `ILierneCommandService` | scoped |
| Презентации команд | `ICommandPresentationService` | scoped |
| Размещения команд | `ICommandPlacementService` | scoped |
| Документы | `ILierneDocumentService` | scoped |
| Tool windows | `ILierneToolWindowService` | scoped |
| Панели | `IPanelService` | scoped |
| Настройки | `ISettingsStore` | scoped |
| Строки | `ILierneLocalizer` | scoped |
| Shortcut'ы | `ILierneShortcutService` | scoped |

Повторный `AddLierneCore` не пересобирает каталог: наличие `LiernePluginCatalog` в коллекции
останавливает регистрацию. Плагины регистрируют свои сервисы в `ILiernePluginBuilder.Services`
и сами выбирают их время жизни.

Точка входа хоста — `AddLierne` из пакета `Lierne`. Он принимает `LierneHostOptions` с плагинами,
экземплярами тем и опциями Flare: при необходимости вызывает `AddFlare` (если Flare ещё не
зарегистрирован), регистрирует переданные темы через `AddFlareTheme`, вызывает `AddLierneComponents`
и `AddLierneCore`. Если приложение уже зарегистрировало Flare, Lierne не переопределяет его опции;
заданные в `AddLierne` Flare-опции в этом случае приводят к исключению. `AddLierneCore` остаётся
регистрацией каталога и сервисов без Flare для Core-хостов. Lierne по-прежнему не поставляет темы:
приложение передаёт экземпляры выбранных пакетов тем.

### 4.5 Shell kit на Flare

`LierneShell` - композиция поверхностей, а не монолит. Он собирает `LierneCommandBar`,
`LierneWorkspace`, `LierneStatusBar`, `LierneCommandPalette` и `LierneNotificationHost`;
`LierneShellOptions` отключает любую поверхность, а параметры `CommandBarContent`,
`WorkspaceContent`, `CommandPaletteContent` и `NotificationsContent` заменяют её целиком.
`LierneSettingsHost` - самостоятельная поверхность настроек, которую встроенный документ
`LierneOptionsDocument` только оборачивает.

`LierneWorkspace` - adapter семантической модели к generic docking Flare (`FlareDockWorkspace`):

- документы основной области, левого и правого доков становятся группами вкладок;
- видимые tool windows группируются по `PanelPlacement.Region`, `PanelSlot` и `Order`;
- хост-контент нижней панели и стартовая поверхность - отдельные dock-элементы, которые
  нельзя закрыть или переместить; `CanRequest` запрещает такие переходы;
- боковые регионы можно закрепить, свернуть в боковую полосу или открыть поверх рабочей области
  (`EnableSidePanels`), а нижний регион - закрепить, свернуть в полосу вкладок или открыть
  overlay-ом (`EnableBottomPanel`); `FlareDockWorkspace` получает `BottomPanel` с режимом
  Collapsed/Docked/Overlay, а полосу рисует `SideRailTemplate` (`BottomPanelRail` хоста или
  `DefaultBottomRail`), `BottomRailItems` собирает её вкладки, включая хост-поверхность. По
  умолчанию (`BottomFullWidth`) нижний split охватывает всю ширину окна под боковыми split, поэтому
  боковые полосы заканчиваются над ним; `LierneDockLayout.BottomBetweenSides` вкладывает его в
  центральную колонку. `LierneDockOptions` задаёт раскладку, вкладки панелей и основных групп
  документов: `Documents` передаёт placement, variant, rotation и `IconSize` для всех main-групп, а
  `LiernePanelTabsOptions` - placement, варианты pinned/rail, rotation и необязательный `IconSize`
  tool-регионов. `GroupTabs` передаёт эти значения в Flare, а контекст полосы - `Placement`,
  `Variant` свёрнутого состояния и `Rotation`. Выбор вкладки из полосы выбирает
  элемент в layout, сохраняет `Pinned` и раскрывает док; пока док не закреплён, его собственная
  полоса вкладок скрыта (`ShowGroupTabs`), и переключение идёт через нижнюю полосу. Состояние
  `Size/Pinned/Collapsed/ToolKey` нижнего региона входит в `LierneWorkspaceLayout.Bottom`;
- drag, split, reorder, resize и закрытие приходят как `DockLayoutChange`; workspace
  переводит их в `ILierneDocumentService`, `IPanelService` и `ILierneToolWindowService`,
  сохраняет принятую топологию сессии и записывает workspace; перед закрытием документа
  workspace асинхронно опрашивает зарегистрированные `ILierneDocumentCloseGuard` как через
  кнопку закрытия вкладки и боковой панели, так и через `DockAction.Close`, возврат `false`
  оставляет документ открытым, повторные запросы во время ожидания игнорируются, а если guard
  изменил раскладку, например активировал другой документ, запрошенный документ всё равно
  закрывается по актуальному состоянию;
- закреплённые документы основной области группируются на стороне
  `ILierneDocumentService.NewTabPlacement` (`LierneTabPlacement.Left` - в начале полосы,
  `Right` - в конце, по умолчанию `Right`): новые документы вставляются на этой стороне,
  `SetPinned` переносит основной документ к границе группы закреплённых, `SetNewTabPlacement`
  перегруппировывает открытые документы, `Reorder` и перетаскивание вкладок задают порядок
  документов, а перенос вкладки через границу закреплённых отклоняется согласно размещению;
  `LierneDockLayoutAdapter` перестраивает порядок main-групп, сохраняя их split-структуру;
  средний клик по закрываемой вкладке дока закрывает её через Flare 0.74.1;
- `LierneDocumentHost` показывает выбранный view документа через `FlareTabs` или сам документ,
  если views не объявлены; объявленный `DocumentDescriptor.ViewLayout` заменяет одну полосу
  группами вкладок и split'ами `FlareSplitPane` с прозрачным разделителем и сохранённой долей.
  Группы и панели заполняют высоту документа (`FillHeight` и обёртки `FlareStack`), поэтому
  редактор и таблицы получают definite height. Шаблон вкладки workspace учитывает
  `DocumentHeaderContent` хоста и передаёт в него `IsActive` выбранной вкладки своей dock-группы и
  `IsPinned`, а preview и pin отмечаются маркерами состояния. `StatusIconColor` документа
  передаётся в `DockItem.AccentColor` и рисует акцентную полосу активной вкладки. Сбой
  представления удерживает `LierneViewErrorBoundary`; при зарегистрированных
  `ILierneViewErrorReporter` он показывает кнопку отчёта, передаёт исключение каждому репортёру,
  логирует ошибку отдельного репортёра и не останавливает остальные.

`LierneCommandBar` проецирует `CommandPlacementDescriptor` на меню, риббон и тулбар.
`LierneCommandMenuItem`, `LierneCommandButton` и `LierneCommandToolbarButton` читают
`CommandPresentation` (заголовок, описание, иконку, enabled, checked, shortcut) и обновляют
её через `ICommandUpdateHandler`. Вклады `AddMenuGroup`/`AddMenuItem`,
`AddRibbonGroup`/`AddRibbonItem` и `AddStatusBarItem` остаются совместимым путём: оболочка
показывает их, если для группы нет placements, и не дублирует команду, у которой placement уже есть.
`LierneStatusBar` работает по той же схеме; `LierneCommandPalette` ищет команды через
`ICommandPresentationService.Search`, показывает shortcut и описание и выполняет выбранную команду.

Контракт компонентов плагина: `LierneDocumentComponent`, `LierneDocumentViewComponent`,
`LierneToolWindowComponent`, `LierneToolbarComponent` и `LierneStatusBarComponent` с параметром
`Context` (`LierneDocumentContext`, `LierneDocumentViewContext`, `LierneToolWindowContext`,
`LierneToolbarContext`, `LierneStatusBarContext`), который отдаёт экземпляр, команды,
сервис-владелец, локализатор и scoped `IServiceProvider`. View-контекст также даёт per-view
state и выбор другого view.

Иконки описателей - строковые ключи; `ILierneIconResolver` превращает ключ в `FlareIcon`.
По умолчанию резолвер возвращает `null`, приложение-хост регистрирует свой (например, Material
Design 3). `AddLierneComponents()` регистрирует резолвер, сервис уведомлений и сервис палитры.
Это единственная точка, где хост знает о Flare-иконках; сами описатели остаются свободными
от Flare.

Generic docking входит в сборку `Flare.Components.IDE` с версии 0.61.0, где появился
`FlareDockWorkspace`. `Directory.Packages.props` фиксирует версию 0.74.1. Локальная сборка
против sibling checkout Flare включается через `UseLocalFlare`.

### 4.6 Сохранение состояния

`LierneStatePersistence` хранит настройки и рабочую область в независимых JSON-документах.
Хост регистрирует `ILierneStateStorage`. Для веб-хоста `AddLierneBrowserStateStorage` использует
localStorage, для Hybrid `LierneFileStateStorage` атомарно заменяет файлы в каталоге приложения.
`LierneWorkspace` загружает сохранённые данные перед первым интерактивным рендером содержимого
и применяет сохранённые `PanelPlacement` к `IPanelService`.

- Настройки и сочетания сохраняются по стабильным ключам. Для секции старого формата хост может
  зарегистрировать `LierneStateMigration`. Версии, которые приложение не умеет читать, сохраняются
  без перезаписи.
- Снимок рабочего пространства содержит видимость окон инструментов, размеры и состояния панелей,
  активное окно инструментов, выбранные документы и активный документ.
- Документы восстанавливаются по id типа и экземпляра. `Persistent: false` исключает документ из
  снимка. Для документа с payload плагин задаёт `StateCodec` и обрабатывает старые версии
  формата при чтении. При редактировании payload компонент вызывает `SetPayload`, чтобы оболочка
  сохранила новое значение. Типы документов, которых больше нет в каталоге, пропускаются.
- Ключ документа, выбранный view, preview/pin, per-view state, выбранные views групп раскладки и
  доли split'ов сохраняются вместе с документом. Снимок без полей раскладки читается как снимок
  одной группы вкладок. После успешной записи workspace dirty снимается только для записанной
  версии, поэтому параллельное редактирование не теряет новый dirty.
- Quas продолжает восстанавливать свои SQL-документы через собственную модель рабочего
  пространства. Lierne сохраняет настройки, сочетания и панели оболочки Quas.

Целевое состояние разделяет каналы UserSettings, Workspace и Cache. Текущие `Preferences` и
`Workspace` - первый шаг к этой модели. `LierneStateSection.Cache` уже добавлен для
регенерируемых данных, которые можно потерять без потери работы пользователя.

### 4.7 Foundations

`AddLierneCore` регистрирует scoped-сервисы:

| Сервис | Интерфейс | Назначение |
| --- | --- | --- |
| Readiness | `ILierneReadinessService` | области готовности, `WhenReadyAsync`, `BeginPending` |
| Progress | `ILierneProgressService` | handles с `Report`, `Cancel`, `DisposeAsync` |
| Events | `ILierneEventBus` | типизированные подписки и публикация в пределах scope |
| Disposal | `LierneDisposableBag` | освобождение ресурсов в обратном порядке |

Readiness поддерживает вложенные pending-токены и причину ожидания; неизвестная область
считается готовой. Progress публикует Started, Reported, Completed и Canceled и отменяет
handle через `CancellationToken`. Event bus вызывает подписчиков синхронно на потоке
издателя; ошибка одного подписчика логируется и не мешает остальным. Эти сервисы не зависят
от Flare и Blazor.

## 5. Структура репозитория

```
src/Lierne.Abstractions   контракты и описатели, без Flare и Blazor
src/Lierne.Core           каталог, валидация, команды, документы, tool windows, настройки,
                          контекст, локализация, shortcut'ы
src/Lierne                Flare-хост: LierneShell, документы, tool windows, риббон, иконки
tests/Lierne.Core.Tests   тесты каталога, сервисов и границ архитектуры
tests/Lierne.Components.Tests  рендер LierneShell с тестовым плагином
samples/Lierne.SampleIde  интерактивный пример хоста и плагина заметок
```

`Lierne.Abstractions` зависит только от DI-абстракций. `Lierne.Core` - от Abstractions.
`Lierne` зависит от Flare.Components.IDE и Lierne.Core; Core о Flare не знает.

## 6. Принятые решения

- **Flare не знает Lierne.** Общие визуальные компоненты и generic docking остаются в Flare,
  семантика - в Lierne. Flare может выбирать реализацию; Lierne адаптируется.
- **Docking - визуальный механизм, не модель.** `FlareDockWorkspace` владеет геометрией,
  drag и переходами; Lierne владеет регионами, слотами, видимостью, правами на закрытие,
  документами и сохранением. Принятые split-узлы живут в сессии и пересобираются из
  семантической модели при следующем структурном изменении.
- **Ядро без визуальной библиотеки.** `Lierne.Abstractions` и `Lierne.Core` не ссылаются на
  Flare или Blazor. Это позволяет позже добавить другой визуальный adapter.
- **Документ - доменный объект.** Lierne не предполагает текст, PSI или редактор. View может
  быть таблицей, графиком, формой или SQL-редактором.
- **Раскладка views принадлежит типу документа, а не хосту.** Тип объявляет tabs-группы и
  split'ы, поэтому доменный UX (SQL над результатами) остаётся расширяемым: новый плагин
  добавляет view как вкладку, не меняя раскладку. Хост владеет только рендерингом, per-instance
  выбором групп и сохранением долей.
- **Command-first.** Меню, риббон, тулбар, статус-бар и палитра - проекции команд, а не
  отдельные реестры.
- **Workspace - first-class состояние.** Раскладка, открытые документы и view state
  версионируются и мигрируются как данные.
- **Scopes вместо classloader'ов.** Плагины изолируются DI-scope'ами и disposal; выгрузка
  требует перезапуска.
- **Один каталог, много реестров.** Каталог замораживает вклады; реестры модулей читают его.
- **Диагностика вместо исключений в Build.** `Build` возвращает каталог с диагностиками, чтобы
  тесты и инструменты могли показать все проблемы сразу.
- **Прикладные плагины принадлежат хосту.** Lierne не содержит ни одного прикладного плагина.
  Первый плагин (управление подключениями к БД) реализуется в Quas.

## 7. Направление развития

1. Границы и контракты: этот документ и тест архитектурных зависимостей.
2. Foundations: DI scopes, state channels, readiness, progress, events, disposal.
3. Команды: презентация, placements, keymap, палитра.
4. Документы: domain document model, views, hosts, dirty/save.
5. Плагины: extension points, lazy factories, состояния и plugin scopes.
6. Панели и workspace: семантическая модель и persistence - реализовано; adapter к generic
   docking Flare - в `LierneWorkspace`.
7. Shell kit: `LierneWorkspace`, command surfaces, status bar, palette, settings и notifications -
   реализовано как отдельные поверхности с полной композицией в `LierneShell`.
8. Quas: доменные документы, views и команды на новой модели - следующий шаг.

Целевые контракты вводятся постепенно. Текущий API и Quas остаются работоспособными на каждом
шаге; ломающие изменения допускаются только вместе с миграцией и тестами.
