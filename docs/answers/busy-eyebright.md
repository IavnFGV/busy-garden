# Ответы: Очанка

Форма и порядок – в [requirements.md](../requirements.md). Чего здесь нет и что не проверил скрипт, на странице стоит как «нет ответа».

| Требование | Ответ | Где или почему | Разрешено |
| --- | --- | --- | --- |
| `name-font` | да | Имя пишет общая `AboutPage`, `SettingsWindow.cs:287` | – |
| `look-window` | да | Настройки – `BusyGardenWindow`, большое окно доски – `WindowFrame.Follow`, `BoardWindow.cs:34` | – |
| `words-languages` | да | По-русски в коде только название языка, `SettingsWindow.cs:154` | – |
| `motion-off` | да | `App.cs:45` | – |
| `icons-common` | да | `SettingsWindow.cs:99`, `BoardWindow.cs:40` | – |
| `tray-menu` | да | `App.cs:227` | – |
| `tray-flight` | да | `App.cs:271`, `BoardWindow.cs:121` | – |
| `update-ask` | да | Качает только общая страница по нажатию, своего вызова нет | – |
| `update-quiet` | да | Общий `UpdateSchedule`, `Services.cs:37` | – |
| `feedback-journal` | да | Имя действия и тип ошибки, `Services.cs:63`, `Services.cs:71` | – |
