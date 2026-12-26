# Ответы: Ромашка

Форма и порядок – в [requirements.md](../requirements.md). Чего здесь нет и что не проверил скрипт, на странице стоит как «нет ответа».

| Требование | Ответ | Где или почему | Разрешено |
| --- | --- | --- | --- |
| `look-window` | исключение | Окно звонка прозрачное, стоит поверх всех окон и сворачивается в полосу. Остальные окна общие | 24.12.2026 |
| `release-build` | исключение | Версия лежит в `overlay/Directory.Build.props`, номер сборки – в `BUILD`, выпуск запускается по тегу | 24.12.2026 |
| `name-font` | да | Имя пишет общая `AboutPage`, `SettingsWindow.xaml:89` | – |
| `words-languages` | да | По-русски в коде только внутренние имена состояний, `NameOnWire.cs`, `GardenModel.cs` | – |
| `motion-off` | да | `App.xaml.cs:55`, настройка идёт в общий `RayMotion` | – |
| `icons-common` | да | `garden:Sign.Icon`, `SettingsWindow.xaml:16` | – |
| `tray-menu` | да | `OverlayWindow.xaml.cs:794` | – |
| `update-flower` | да | Лепестки складываются в кольцо и стрелку: `DownloadRing`, `SettingsWindow.xaml.cs:101` | – |
| `update-ask` | да | Качает только общая страница по нажатию, перезапуск – после «да», `SettingsWindow.xaml.cs:120` | – |
| `update-quiet` | да | Общий `UpdateSchedule`, `OverlayWindow.xaml.cs:134` | – |
| `feedback-journal` | да | Готовые фразы, тип и код ошибки, `CallSupport.cs:101` | – |
