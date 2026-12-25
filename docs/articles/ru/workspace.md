# Настройка и сохранение рабочей области

[English](../en/workspace.md)

`LierneShell` собирает IDE из каталога плагинов: панель команд, докинг рабочей области, строку
состояния, палитру команд и хост уведомлений. Для собственного содержимого приложения
используйте стартовую страницу или стандартные слоты оболочки. Плагин может добавить панель
команд, элемент строки состояния или компонент для одного из слотов.

Рабочая область сопоставляет документы и окна инструментов с `FlareDockWorkspace`. Пользователь
может переносить вкладки, делить группы, менять порядок и размеры; Lierne принимает изменение
и обновляет сервисы документов и панелей. Lierne требует Flare 0.74.0 или выше; средний клик по
закрываемой вкладке дока закрывает её.

## Соберите оболочку

`LierneShellOptions` включает и выключает отдельные поверхности. Параметры `CommandBarContent`,
`WorkspaceContent`, `CommandPaletteContent` и `NotificationsContent` заменяют поверхность
разметкой приложения. Хост может оставить рабочую область Lierne и передать собственное
оформление или использовать `LierneCommandBar`, `LierneWorkspace`, `LierneStatusBar`,
`LierneCommandPalette` и `LierneNotificationHost` по отдельности.

```razor
<LierneShell Options="@(new LierneShellOptions { ShowRibbon = false })">
    <StatusBar>Своя строка состояния</StatusBar>
</LierneShell>
```

## Ограничьте зоны переноса

Задайте `DropZones` у `LierneShell` или `LierneWorkspace` - это флаги `DockDropZones`, которые
хост разрешает для докинга. Например, центр и горизонтальные края оставляют перенос и
горизонтальные split, но убирают вертикальные цели.

```razor
<LierneShell DropZones="@(DockDropZones.Into | DockDropZones.Start | DockDropZones.End)" />
```

## Скройте подсказку докинга

Задайте `ShowDropGuide="false"` у `LierneShell` или `LierneWorkspace`, чтобы оставить зоны переноса
активными без базовой подсветки Flare. Хост может показать собственную подсказку.

```razor
<LierneShell ShowDropGuide="false" />
```

## Настройте вкладки документов

Задайте один шаблон `DocumentHeaderContent` для центра, левой и правой областей. Шаблон
получает текущий документ, локализованный заголовок и состояние вкладки через `IsActive` и
`IsPinned`. `IsActive` истинно для выбранной вкладки в её группе дока, а `IsPinned` совпадает с
`Document.Pinned`. Lierne обновляет заголовок при смене активности и закрепления, поэтому
оформлению хоста не нужны CSS-селекторы дока. Вкладка сохраняет доступное имя и элементы
управления.

```razor
@using Flare.Components
@using Flare.Icons
@using Lierne

<LierneShell>
    <DocumentHeaderContent Context="tab">
        @if (tab.IsPinned)
        {
            <FlareIconView Value="@FlareIcons.PushPin" />
        }
        <span class="@(tab.IsActive ? "active-document" : null)">@tab.Title</span>
    </DocumentHeaderContent>
</LierneShell>
```

Lierne использует один и тот же шаблон в заголовке вкладки для центра, левого и правого доков.
Вкладка сохраняет доступное имя и кнопку закрытия.

Задайте `StatusIconColor` документа через `ILierneDocumentService.SetStatusIcon`, чтобы показать
его как акцентную полосу активной вкладки дока: Lierne передаёт цвет в `DockItem.AccentColor` и
пересоздаёт только те элементы дока, чьё оформление изменилось.

## Сообщайте о сбоях представлений документов

Сбой представления документа остаётся внутри своей панели и предлагает повторить. Зарегистрируйте
один или несколько сервисов `ILierneViewErrorReporter`, чтобы пользователь мог отправить
исключение из границы ошибок: граница показывает кнопку «Сообщить об ошибке», которая передаёт
исключение каждому репортёру. Исключение репортёра логируется и не останавливает остальные, а
пока отчёт выполняется, кнопка отключена.

```csharp
services.AddScoped<ILierneViewErrorReporter, TelemetryErrorReporter>();
```

## Настройте контекстное меню вкладок

Задайте `UseTabContextMenu` у `LierneShell` или `LierneWorkspace`, чтобы перенести действия
вкладок с краёв полос в меню, которое открывается с вкладки правой кнопкой, клавишей
контекстного меню или Shift+F10. Задайте `TabContextMenuTemplate`, чтобы заменить пункты меню
по умолчанию. Шаблон получает `LierneTabContext` с документом вкладки (`Document`, или `null`
для окна инструмента), ключом и элементом вкладки (`Key`, `Item`), контекстом Flare
`DockTabContext` (`Dock`, его `Group` - группа дока вкладки), `CanClose` и `CanSplit`, а также
действиями `CloseAsync()` и `SplitAsync(DockAxis)`.

```razor
@using Flare.Components
@using Flare.Components.IDE
@using Lierne

<LierneShell UseTabContextMenu>
    <TabContextMenuTemplate Context="tab">
        <FlareMenuItem OnClick="tab.CloseAsync" Disabled="@(!tab.CanClose)">Закрыть</FlareMenuItem>
        <FlareMenuItem OnClick="@(() => tab.SplitAsync(DockAxis.Horizontal))"
                       Disabled="@(!tab.CanSplit)">Разделить справа</FlareMenuItem>
    </TabContextMenuTemplate>
</LierneShell>
```

## Группируйте документы в основной области

Перенос или разделение вкладки документа в основной области создаёт ещё одну основную группу
документов. Lierne сохраняет такие разделения при открытии, изменении и закрытии документов,
позволяет переносить документ между основными группами и удаляет группу, когда в ней не осталось
вкладок. Выбор и заголовки вкладок следуют за группами документов.

## Закрепляйте вкладки документов

Закрепите вкладку документа, чтобы держать её в группе на выбранной стороне основной полосы
вкладок; на вкладке появляется значок закрепления. `ILierneDocumentService.NewTabPlacement`
возвращает сторону для новых и закреплённых вкладок, а `SetNewTabPlacement` переключает её: при
`LierneTabPlacement.Left` закреплённые вкладки остаются в начале основной полосы, а новые
появляются после них; при `LierneTabPlacement.Right` (по умолчанию) закреплённые вкладки
остаются в конце, а новые появляются перед ними. Закрепление или открепление основного документа
через `SetPinned` переносит его к границе группы закреплённых на выбранной стороне.
Перетаскивание вкладки в основной области передаёт порядок документов через
`Reorder(IReadOnlyList<string>)`: метод принимает каждый открытый документ ровно один раз и иначе
возвращает `lattice.document.invalid_order`. Перенос вкладки через границу закреплённых в основной
области отклоняется согласно текущему размещению.

## Спрашивайте перед закрытием документа

Зарегистрируйте одну или несколько реализаций `ILierneDocumentCloseGuard`, чтобы подтверждать
закрытие документа, например при несохранённых изменениях. Lierne асинхронно опрашивает guard'ы
перед закрытием документа кнопкой закрытия вкладки, контекстным меню вкладки, средним кликом,
кнопкой закрытия боковой панели и любым другим действием закрытия в доке; возврат `false`
оставляет документ открытым. Пока guard выполняется, повторные запросы закрытия того же документа
игнорируются. Если окно guard'а изменило раскладку рабочей области, например активировало другой
документ, запрошенный документ всё равно закрывается.

```csharp
using Lierne;
using Microsoft.Extensions.DependencyInjection;

services.AddScoped<ILierneDocumentCloseGuard, UnsavedChangesCloseGuard>();
```

## Сворачивайте области инструментов

Задайте `EnableSidePanels`, чтобы закреплять, сворачивать и открывать поверх рабочей области
левую и правую области. `EnableBottomPanel` добавляет те же возможности нижней области: в её
заголовке появляются кнопки закрепления и сворачивания, вкладки рисуются по нижнему краю, а
свёрнутый нижний док уступает место компактной полосе видимых инструментов.

```razor
@using Flare.Components

@code {
    private readonly LierneDockOptions dockOptions = new(
        LierneDockLayout.BottomFullWidth,
        new LiernePanelTabsOptions(TabsPlacement.Bottom),
        new LiernePanelTabsOptions(TabsPlacement.Bottom),
        new LiernePanelTabsOptions(TabsPlacement.Bottom))
    {
        Documents = new LierneDocumentTabsOptions(TabsPlacement.Top, TabsVariant.Outlined)
        {
            IconSize = "0.875rem"
        }
    };
}

<LierneShell EnableSidePanels
             EnableBottomPanel
             DockOptions="@dockOptions" />
```

Выбор вкладки в свёрнутой полосе открывает док и активирует инструмент, не меняя состояние
закрепления: незакреплённый нижний док открывается overlay-ом над полосой и закрывается по Escape
или клику вне, а закреплённый остаётся пристыкованным. Нижний док занимает всю ширину окна под
боковыми областями, поэтому боковые полосы заканчиваются над ним, а пока док не
закреплён, его единственная полоса вкладок - нижняя полоса (вкладки по нижнему краю панели
появляются только у закреплённого дока). `DockOptions` настраивает каждую панель отдельно:
`LierneDockLayout` выбирает, занимает ли нижний док всю ширину или находится между боковыми
доками, а `LiernePanelTabsOptions` для `Left`, `Right` и `Bottom` задаёт размещение закреплённой
полосы (`TabsPlacement`), варианты закреплённой полосы и свёрнутого rail (`TabsVariant`),
поворот подписей (`TabLabelRotation`) и необязательный `IconSize` раскрытой группы инструментов.
Свойство `Documents` задаёт каждую основную группу документов, включая группы после разделения
основной области, через `LierneDocumentTabsOptions.Placement`, `Variant`, `Rotation` и
`IconSize`. Если `Documents` не задан, основные группы сохраняют верхнее размещение Flare,
вариант по умолчанию, нулевой поворот и отсутствие переопределения размера иконок.
`IconSize = null` оставляет общую роль размера иконок вкладок из темы. Контекст rail-шаблона
отдаёт `Placement`, `Variant` и `Rotation`. `BottomPanelCaption` заменяет заголовок по умолчанию,
`BottomPanelRail` - полосу; оба получают `LierneSidePanelContext`, чей `Items` перечисляет нижние
инструменты в порядке дока. Состояние закрепления и сворачивания сохраняется вместе с рабочей
областью, а `ShowBottomPanel` по-прежнему независимо управляет хост-содержимым нижней панели.
`EnableBottomPanel` не меняет боковые области, а `EnableSidePanels` не влияет на нижнюю.
Стандартные заголовки боковой и нижней панелей показывают кнопку закрытия рядом с закреплением,
когда активный элемент панели можно закрыть; `LierneSidePanelContext` отдаёт `CanClose` и `Close`
собственным заголовкам и действиям. Вкладки панелей больше не содержат кнопку закрытия, а
вкладки документов её сохраняют. Вызов `Show` для уже видимого окна инструмента выбирает его
вкладку в доке и раскрывает область.

## Выберите хранилище

Подключите хранилище для восстановления настроек, сочетаний клавиш, расположения панелей и
открытых документов. `LierneWorkspace` загружает сохранённое состояние при переходе в
интерактивный режим и применяет сохранённые `PanelPlacement`.

Для веб-хоста задайте стабильный ключ приложения. Данные хранятся в local storage текущего
браузера для данного источника страницы.

```csharp
services.AddLierneBrowserStateStorage("my-ide");
```

Для настольного приложения или Blazor Hybrid подключите файловое хранилище в каталоге
данных приложения.

```csharp
using Lierne;
using Microsoft.Extensions.DependencyInjection;

var stateDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "MyIde");

services.AddScoped<ILierneStateStorage>(_ => new LierneFileStateStorage(stateDirectory));
```

Настройки и рабочая область сохраняются как отдельные версионированные секции JSON. Настройки
содержат пользовательские значения и сочетания клавиш. Рабочая область содержит видимость и
расположение окон инструментов, позиции и выбор документов, выбранный view каждой группы
раскладки документа и долю каждого split'а. `LierneFileStateStorage` заменяет каждый файл
атомарно. Для другого хранилища реализуйте `ILierneStateStorage`.

## Восстанавливайте содержимое документов

Тип документа по умолчанию участвует в восстановлении. Укажите `Persistent: false` в описателе,
чтобы исключить его. Документ с непустым `Payload` требует `StateCodec` в описателе. Используйте
стабильный идентификатор типа и поддерживайте чтение ранее сохранённых версий данных.

Для текстовых данных присвойте `DocumentDescriptor.StateCodec` кодек по примеру ниже.

```csharp
new LierneDocumentStateCodec(
    1,
    payload => JsonSerializer.SerializeToElement(payload as string),
    (version, payload) => version == 1
        ? payload.GetString()
        : throw new JsonException("Unsupported note payload version."))
```

При изменении данных вызовите `Context.Documents.SetPayload(Context.Document.Id, newValue)`
в компоненте документа. Оболочка может объединить частые изменения в одну запись. Чтобы
дождаться отложенных записей при явном завершении работы или передаче состояния, вызовите
`LierneStatePersistence.FlushAsync()`.

При чтении Lierne пропускает документ, если его тип отсутствует или кодек не может прочитать
данные. Для обновления старой секции настроек или рабочей области хост может зарегистрировать
`LierneStateMigration`. Секция неподдерживаемой версии остаётся в хранилище.
