# Окна для Windows

`BusyGarden.Wpf` даёт программе тему, шрифты, стили, окно, меню и три готовые страницы. Всё это видно в витрине:

```
dotnet run --project gallery/BusyGarden.Gallery                       окно и значок у часов
dotnet run --project gallery/BusyGarden.Gallery -- --shot <папка>     снимки в обеих темах, без окон на экране
```

Данные в витрине выдуманные, в сеть она не ходит.

## Подключить
```csharp
protected override void OnStartup(StartupEventArgs e)
{
    base.OnStartup(e);
    var theme = Theme.Attach(this, "iris"); // цветок программы, один раз до первого окна; его пара цветов берётся сама
}
```

`theme.Choose(...)` и `theme.ChoosePair(...)` меняют вид сразу во всех окнах. Выбор пользователя программа хранит сама. Высокая контрастность Windows важнее выбора.

В XAML всё берётся по имени через `DynamicResource`. Ресурсы самой программы сильнее общих.

| Что | Имена |
| --- | --- |
| Цвета | `Surface`, `Raised`, `Ink`, `Muted`, `Line`, `Accent`, `OnAccent`, `AccentText`, `Tint`, `Others`, `Hero`, `SignFirst`, `SignSecond`, `Record`, `Warning`, `WarningTint` |
| Шрифты | `TextFont`, `NameFont`, `MonoFont`; размеры `PageSize`, `SectionSize`, `TextSize`, `NoteSize` |
| Тексты | `PageText`, `SectionText`, `BodyText`, `NoteText`; `NumberText` – цифры ровной ширины |
| Кнопки | Обычная без имени, `Primary`, `Quiet`, `Bare`, `Plain` |
| Остальное | `Field`, `Choice` на подложке `ChoicePlate`, `PaletteChoice`, `SectionList`, `MessageBar`, `WarningBar`, `Icon`, `Focus` |

Флажок, список, полоса хода, меню, прокрутка и подсказка получают вид сами.

Onest и шрифт названий Busy Garden Petal лежат внутри библиотеки. Лицензия у них одна и сама копируется в `licenses/Onest-OFL.txt` рядом с программой: в установщик её тоже надо взять.

## Окно
```xml
<w:BusyGardenWindow ... Title="Настройки" Width="792" Height="592" MinWidth="672" MinHeight="492">
```

- `Sign` – место цветка или значка, 34 × 34. `HeaderContent` – свои кнопки в шапке.
- Тень лежит внутри окна: к размерам из `style/look.md` прибавляют по 32.
- Esc и крестик закрывают окно. `HideOnClose` – только прячут; совсем закрывает `CloseForGood()`. Для окна, где Esc не нужен, – `CloseOnEscape = false`.
- `AppearOnShow = false` – если в окно влетает цветок и своё появление лишнее.
- На весь экран такое окно не раскрывается. Большому рабочему окну нужна обычная рамка Windows: `WindowFrame.Follow(window)` до показа. Она красит рамку в цвета темы и убирает вспышку.
- `Animations.User = false` выключает движение окон и меню.

## Полёт окна

```csharp
window.OpenFrom(button); // или прямоугольник значка у часов в пикселях экрана
```

Знак кнопки летит в шапку, под ним растёт живая картинка окна. Само окно показывается в конце. При закрытии знак возвращается к источнику, а если тот исчез — окно гаснет. Без анимации окно открывается и закрывается сразу. `AppearOnShow` выключается автоматически.

Для подвижного значка у часов можно передать `Func<Rect?>`, которая возвращает его текущий прямоугольник или `null`, если значка уже нет.

Окно с обычной рамкой Windows, например доска на весь экран, летает через `FrameFlight`:

```csharp
FrameFlight.Open(window, sign, place); // sign – цветок или значок в шапке, place – прямоугольник значка у часов или кнопки, или null
FrameFlight.Hide(window, sign, place);
FrameFlight.Open(window, sign, place, "records"); // вылет из пункта меню: его значок станет цветком
```

Летит живая картинка окна, вместе со встроенной страницей, если она есть. Окно надо закрывать через `Hide`, а не прятать самому. Обе функции можно ждать: они кончаются, когда окно на месте или спрятано. Если программа при показе делает больше, чем `Show`, она передаёт это в `show`.

## Выбор цвета
`<w:PairPicker/>` в настройках программы: показывает все пары и сразу меняет тему. Событие `Chosen` даёт id, программа хранит его у себя и при запуске отдаёт в `Theme.Attach(this, "iris", pair: id)`. Без него берётся первая пара цветка. `ChangesTheme = false` – красить только часть окна.

## Два языка
Фразы лежат в двух словарях программы, в коде – только ключ.

```json
{ "update.check": "Проверить", "update.version": "Версия {0}, сборка {1}" }
```
```xml
<EmbeddedResource Include="texts\*.json" LogicalName="texts/%(Filename)%(Extension)" />
```
```csharp
Speech.Load(typeof(App).Assembly);          // до первого окна
Speech.Text("update.version", "1.2.0", 3);  // в коде
```
В XAML: `Content="{w:Text update.check}"`.

- Ключ – экран и смысл через точку, латиницей. Числа и имена подставляются в `{0}`, фразу из кусков не склеивают: порядок слов в языках разный.
- `Load` не принимает словари, где ключи или `{0}` разошлись. Забытый ключ виден на экране как есть, а `conform.py` находит его раньше.
- `Speech.Choose` меняет язык сразу: `w:Text` в открытых окнах обновляется сам, тексты из кода программа ставит заново по `Speech.Changed`.
- `Speech.Of("Проверить", "Check")` и `{w:Say 'Проверить', 'Check'}` – прежний способ, фразы в коде. В новых местах не использовать.
- Общие страницы меняют свой язык сами. Тексты программы на них – история, журнал, ссылки – приходят с новым `Connect`.
- Ключи сада начинаются с `garden.`, программа так свои не называет.

Язык выбирает сам `Theme.Attach`: первый в списке языков пользователя в Windows, потому что сам Windows у русского человека бывает английским. Выбор из настроек – `Speech.Choose(LanguageChoice.English)` . Программа, которая ещё не переведена, ставит `Speech.Choose(LanguageChoice.Russian)` до `Theme.Attach`, иначе общие страницы окажутся на другом языке. `AboutInfo.Name` – имя без Busy, страница добавит его сама.

## Сцена программы
`SceneLayer` – прозрачный слой поверх окон для своей сцены: не берёт клавиатуру и мышь, его нет в Alt+Tab. `Present(пиксели экрана)` ставит его на место, `Draw(...)` рисует кадр, цвета – `SceneLayer.BrushFor("Raised")` и `Palette`. Место без панели задач – `SceneLayer.WorkArea(точка)`. Слой берут размером со сцену, а не с экран. Пример – черновик подсказки Ириса в `gallery/BusyGarden.Gallery/Iris`.

## Значок у часов и меню
```csharp
var icon = new TrayIcon((canvas, size) => Draw(canvas, size, theme.IconColors), "Ирис: готов");
var menu = new TrayMenu("Ирис") { Sign = new FlowerSign() };
menu.Items = [new("Начать", Start) { Icon = "start" }, new("Выйти", Shutdown) { Separated = true }];
icon.MenuAsked += () => menu.Toggle(icon.Bounds());
icon.OpenAsked += () => { menu.Dismiss(); window.Show(); window.Activate(); }; // двойной щелчок
```

- Картинку рисует программа, цвета `IconColors` уже подобраны под панель задач. Та же функция годится для `Window.Icon`: `IconPicture.ForWindow(draw)`; обновлять её по `theme.IconChanged`.
- Знак в меню сам встаёт над значками пунктов, имя – над их словами. Отступы не подгонять.
- Во время действия пункта `menu.Place` – место этого пункта и его значка на экране: из него окно вылетает через `OpenFrom(menu.Place.Icon)`. `Near` говорит, что к пункту подошли, и тяжёлое окно можно приготовить заранее.
- Состояние меняет `icon.Update(...)` и `menu.SetState(...)`. При выходе нужен `icon.Dispose()`, иначе значок повиснет.
- Контекстное меню: `ContextMenus.Create(element)`, добавить `MenuItem` и открыть. Для кнопки – `ContextMenus.ForButton(button)`.

## Готовые страницы
Службы описаны в [support.md](support.md).

- `UpdatePage.Connect(new UpdateSource(app, checker) { Download, Install, Busy, Freeze, Unfreeze, Close })`. Страница крупно называет установленную версию и новую. `Begin()` – при каждом показе страницы: она сама спросит о новой версии один раз на открытие окна, `WorkChanged()` – когда программа занялась или освободилась, `Stop()` – при выходе. `Daily` и `DailyChosen` – галочка «Проверять обновления раз в сутки». По `Ready` программа может спросить о перезапуске и вызвать `RestartAsync()`. Загрузку показывает цветок программы, делать ничего не нужно. Свой рисунок из того же цветка: `ProgressView` и событие `Progressed`. `Installing` – анимация, которая идёт, пока программа закрыта: [support.md](support.md#пока-ставится-обновление).
- `FeedbackPage.Connect(feedback, "Что бывает в журнале и чего в нём нет.")`. `Attach(пути)` прикладывает картинки сама, например снимок окна. Снимок из буфера человек вставляет по Ctrl+V: страница ловит его во всём окне, пока она видна, а поля вне страницы получают своё.
- `new RescueWindow(имя, источник обновлений, feedback, "Что бывает в журнале.")` – окно после падения: «Обновление» и «Написать разработчику». Когда его открывать, сказано в [support.md](support.md#если-программа-упала). С `hung: true` – то же окно, когда уже запущенная копия [не отвечает](support.md#если-программа-зависла).
- `AboutPage.Connect(new AboutInfo(имя, что делает, версия, легенда), цветок)`. Имя страница пишет сама, по-английски вместе с Busy. `Network` – куда программа обращается, когда и что отправляет.

## Значок кнопки
Кнопке и пункту меню нужно только имя значка. Рисунок, превращение в цветок программы под мышью, возврат, подсказка и имя для диктора у кнопки без текста приходят сами.

```xml
<Button w:Sign.Icon="settings" Content="Настройки"/>
<MenuItem w:Sign.Icon="copy" Header="Копировать"/>
<ListBoxItem w:Sign.Icon="view" Content="Вид"/>
<Button w:Sign.Icon="delete"/>
```

Общие значки – в `data/icons.json`, все видны в витрине на странице любого цветка. Свои программа добавляет до первого окна: `Icons.Register(json)`, заменить общий – `Icons.Register(json, "settings")`. Свой цвет – `"color": "Record"` у значка. Имени нет в словаре – ошибка сразу при создании окна. Правила – в `style/icons.md`.

## Живой цветок

`FlowerSign` сам берёт цветок программы и цвета темы. В шапке можно включить движение под мышью. `TransformToIcon(size)` и `TransformToFlower()` превращают знак с текущего кадра.

У цветка-фонарика знаку можно дать `Stage`: `new LanternState(on, RayMotion.Current)` показывает работу программы, `LanternHeader` добавляет поворот при смене страницы. Один `Stage` можно отдать нескольким знакам. Значок у часов повторяет его: `icon.Follow(theme.Flower, state)`. Время для `Work` и `Failed` – `Animations.Now`. Страница «Обновление» показывает загрузку фонариком сама.

У Очанки свой `Stage`, `EyeState`: программа говорит, кто ждёт человека, а глаз смотрит туда или дремлет. Значок у часов – отдельный `EyeState` без последнего ответа: смотреть там некуда, видно одно веко. На странице «Обновление» он показывает загрузку, как любой цветок: `FlowerUpdate`.

```csharp
var board = new EyeState(theme.Flower, RayMotion.Current, id => ВСторонуКарточки(id)); // вектор от глаза к карточке, она уже на месте
var clock = new EyeState(theme.Flower, RayMotion.Current);
sign.Stage = board;
icon.Follow(theme.Flower, clock);
board.Waits(chat, Animations.Now);    // чат задал вопрос; то же для clock
board.Answered(chat, Animations.Now); // ответили
```

Чужой `Stage` знак не слушает. Кадры глаз и фонарик просят, только пока движутся. Для `Window.Icon` – `EyePainter.Icon(theme.Flower, () => EyePose.Calm)`. Фонарик и глаз окна рисуют одним путём, `LiveSign`; цветок из лучей рисует `RayPainter`.

```xml
<w:FlowerSign Width="34" Height="34" BloomOnHover="True"/>
```

`NameView` – цветок и рядом имя шрифтом Busy Garden Petal. `Text` – имя, `Fold()` прячет его в цветок, `Animate()` выпускает обратно.

`Animations.User` — общий выключатель движения. Настройка Windows тоже действует сразу. Скрытые и выгруженные элементы кадров не запрашивают.

## Переходы
Страницы, галочки, рамка выбора, смена темы, скриншоты, отправка отзыва и имя в «О программе» двигаются сами, по таблицам из [motion.md](../style/motion.md). Программа отмечает только своё:

```xml
<Grid w:Moves.Pages="True">…</Grid>                <!-- страницы настроек: видна одна -->
<Ellipse w:Moves.Dot="{Binding HasUpdate}"/>        <!-- точка новой версии -->
```
- `Moves.Words(block, text)` – слова о состоянии сменились на том же месте.
- `TrayHint` – карточка у значка у часов: `new TrayHint(name) { Sign = new FlowerSign() }`, потом `Say(слова, пояснение, icon.Bounds())`. Клавиатуру не берёт, уходит сама. Открылось меню – `Leave()`.
- Своё движение программы ведёт `PoseMotion` по её таблице.
