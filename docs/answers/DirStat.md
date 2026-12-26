# Ответы: Подсолнух

Форма и порядок – в [requirements.md](../requirements.md). Чего здесь нет и что не проверил скрипт, на странице стоит как «нет ответа».

| Требование | Ответ | Где или почему | Разрешено |
| --- | --- | --- | --- |
| `name-places` | да | Имя с делом в установщике, `busy-sunflower.iss`, и у часов, `Phrases.Tip` | – |
| `name-font` | да | Имя пишет общая `AboutPage`, `SettingsWindow.cs:351` | – |
| `readme-languages` | да | Разделы те же, меняются вместе | – |
| `readme-fresh` | да | Снимки сделаны `--shot` из версии 2.0.0, диски выдуманные | – |
| `look-window` | да | Карта – большое окно, `MapWindow.cs:56`, настройки – `BusyGardenWindow` | – |
| `look-screens` | да | Все экраны, обе темы, оба языка, две ширины: `--shot`, DirStat#5 | – |
| `look-one-button` | да | На карте главная одна, «Проверить диск» | – |
| `look-access` | да | Всё, что есть на карте, есть и в списке под ней, он ходит с клавиатуры; у значков имена, `MapWindow.Reword` | – |
| `words-languages` | да | По-русски в коде только название языка, `SettingsWindow.cs:218` | – |
| `motion-off` | да | `App.cs:71`; ход работы виден и без анимации, таблица `FD` в `docs/motion.md` | – |
| `motion-free` | да | Смыкание лепестков кончается щелчком, `MapView.OnMouseLeftButtonUp` | – |
| `icons-common` | да | `MapWindow.cs:62`, свой значок «карта» в `icons.json` | – |
| `tray-menu` | да | `App.Fill` | – |
| `tray-close` | да | `MapWindow.OnClosing`; второй запуск зовёт первый, `Program.cs:28` | – |
| `tray-flight` | да | Карта – `FrameFlight`, `MapWindow.cs:182`, настройки – `OpenFrom`, `App.cs:366` | – |
| `update-flower` | да | Семечки вырастают по спирали и осыпаются в ящичек, `SeedBox.cs`, таблица `UP` в `docs/motion.md` | – |
| `update-ask` | да | Качает только общая страница по нажатию, своего вызова нет | – |
| `update-quiet` | да | Общий `UpdateSchedule`, `Services.cs:42` | – |
| `feedback-journal` | да | Имя действия, итог, числа и тип ошибки, `Services.cs:80`. Имён файлов, папок и дисков нет | – |
| `journal-bench` | да | Раздел «Повторить сбой» в `docs/how-it-works.md` | – |
| `settings-same` | да | `SettingsWindow.cs:205` | – |
| `settings-broken` | да | `AppSettings.cs:40`, пороги – `MonitorConfig.Load` | – |
| `calm-processor` | да | 0,3 % одного ядра за минуту, проверка установщика в DirStat#5 | – |
| `calm-memory` | да | 51,3 → 52,3 МБ за десять минут, WORKLOG.md. Правка войдёт в сборку после 0001 | – |
| `calm-still` | да | Кадры только при чтении диска, это проверяет `AppTests`. Раз в пять секунд программа спрашивает свободное место | – |
| `net-told` | да | `about.network` в «О программе» и README | – |
| `net-only` | да | Своих обращений нет, только общие обновление и отзывы | – |
| `journal-run` | да | `RunLog.Start`, `Ready`, `Exit` с причиной и общим `run` | – |
| `journal-state` | да | `App.TellState`: поля поимённо, введённое – только «своё» или «нет» | – |
| `journal-work` | да | Сеть и WSL с итогом и временем, `Calls.cs` | – |
| `journal-place` | да | `Place.LookAsync` | – |
| `journal-real` | да | Журнал всегда из обычной папки, строки примера отмечены `demo`, `Services.cs:40` | – |
