# Ответы: Физалис

Форма и порядок – в [requirements.md](../requirements.md). Чего здесь нет и что не проверил скрипт, на странице стоит как «нет ответа».

| Требование | Ответ | Где или почему | Разрешено |
| --- | --- | --- | --- |
| `name-places` | да | Имя с делом в установщике, `busy-physalis.iss:46`, и у часов, `Phrases.Tip` | – |
| `name-font` | да | Имя пишет общая `AboutPage`, `MainWindow.cs:323` | – |
| `look-window` | да | `MainWindow.cs:13` | – |
| `look-screens` | да | Все разделы, обе темы, оба языка, три ширины: LockBlock#5 | – |
| `words-languages` | да | По-русски в коде только название языка, `MainWindow.cs:190` | – |
| `motion-off` | да | `App.cs:41` | – |
| `icons-common` | да | `MainWindow.cs:113` | – |
| `tray-menu` | да | `App.cs:164` | – |
| `tray-close` | да | `HideOnClose`, `MainWindow.cs:33`; второй запуск зовёт первый, `Program.cs:13` | – |
| `tray-flight` | да | `App.cs:197`, окно одно | – |
| `update-flower` | да | Фонарик складывается в стрелку, золото капает: таблица `UP` в `docs/motion.md` | – |
| `update-ask` | да | Качает только общая страница по нажатию, своего вызова нет | – |
| `update-quiet` | да | Общий `UpdateSchedule`, `Services.cs:37` | – |
| `feedback-journal` | да | Имя состояния и тип ошибки, `Services.cs:62`, `Services.cs:70` | – |
| `settings-same` | да | Сделано в LockBlock#3 | – |
| `settings-broken` | да | Версия файла проверяется, испорченный остаётся рядом, `AppSettings.cs:34` | – |
| `calm-processor` | да | 0 % за минуту, LockBlock#5 | – |
| `calm-memory` | да | 76,0 → 75,7 МБ за десять минут, LockBlock#5 | – |
| `calm-still` | да | Своих таймеров и кадров нет | – |
| `net-told` | да | `about.network` в «О программе» и README | – |
| `net-only` | да | Своих обращений нет, только общие обновление и отзывы | – |
