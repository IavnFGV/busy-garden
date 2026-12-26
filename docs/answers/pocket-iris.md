# Ответы: Ирис

Форма и порядок – в [requirements.md](../requirements.md). Чего здесь нет и что не проверил скрипт, на странице стоит как «нет ответа».

| Требование | Ответ | Где или почему | Разрешено |
| --- | --- | --- | --- |
| `look-names` | исключение | Цвет выделения и размер букв числом есть только в `Pictures.cs`, на картинке для README: она изображает чужую программу | 24.12.2026 |
| `name-font` | да | Имя пишет общая `AboutPage`, `MainWindow.cs:299` | – |
| `look-window` | да | Оба окна – `BusyGardenWindow`: `MainWindow.cs:13`, `TextWindow.cs:10` | – |
| `look-screens` | да | Снимки в обеих темах, на двух языках и в наименьшей ширине проверены в pocket-iris#15 | – |
| `look-access` | да | Клавиатура и контраст не ниже 4,59 проверены в pocket-iris#15 | – |
| `words-languages` | да | По-русски в коде только имена состояний, слово на картинке и название языка | – |
| `words-danger` | да | «Вернуть исходную», `TablePage.cs` | – |
| `motion-off` | да | `App.cs:43` | – |
| `icons-common` | да | `MainWindow.cs:123`, `TextWindow.cs:31` | – |
| `tray-menu` | да | `App.cs:155` | – |
| `tray-close` | да | `HideOnClose`, `MainWindow.cs:29`; второй запуск зовёт первый, `Program.cs:17` | – |
| `tray-flight` | да | `App.cs:193` | – |
| `update-ask` | да | Качает только общая страница по нажатию, своего вызова нет | – |
| `update-quiet` | да | Общий `UpdateSchedule`, `Services.cs:35` | – |
| `feedback-journal` | да | Имя действия и тип ошибки, `Services.cs:58`, `Services.cs:68` | – |
| `settings-same` | да | Сделано в pocket-iris#12 | – |
| `settings-broken` | да | Испорченный файл остаётся рядом, `AppFolder.cs:38` | – |
| `calm-processor` | да | 0 % за минуту, pocket-iris#15 | – |
| `calm-memory` | да | За десять минут не выросла, pocket-iris#15 | – |
| `calm-still` | да | Кадры идут, только пока видна подсказка, `HintScene.cs:117` | – |
