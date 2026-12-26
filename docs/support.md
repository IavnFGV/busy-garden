# Опора программы

`BusyGarden.Support` работает с журналом, выпусками GitHub, скачиванием установщика и отчётами Report Hub. Все службы одной программы получают один `AppInfo`.

- `Id` — имя программы, зарегистрированное в Report Hub. `Repo` — репозиторий выпусков, `Asset` — начало имени установщика.
- `DataFolder` — отдельная папка данных программы. `From` читает версию, номер сборки и коммит из сборки.
- `ReportSettings` — путь к созданному при выпуске `report-hub.json` с полями `url` и `token`. При необходимости `ReportAddress` явно задаёт адрес. Без файла с ключом отчёт можно только сохранить. Ключ в Git не хранится.
- Для автоматической установки на Windows нужны `InstallRoot`, `InstallId` (AppId установщика с фигурными скобками), `ExeName` и скрипт `installer/update.ps1` в папке установки. Исполняемый файл находится в подпапке `app`. По умолчанию имя файла равно `Asset + ".exe"`.
- `UpdateEnvironmentPrefix` — префикс переменных скрипта. По умолчанию `APP_UPDATE_`, для старого скрипта Стенографа — `STENO_UPDATE_`. Протокол READY → GO → EXIT и файл результата сохраняются.
- `OtherCopyMessage` и `WindowExitMessage` — полные тексты о второй копии и закрытии программы, с нужным склонением имени. Без них используются общие тексты.

```csharp
var app = AppInfo.From(typeof(Program).Assembly, "alfa", "owner/alfa",
    "Alfa", dataFolder, "{00000000-0000-0000-0000-000000000001}") with
{
    ReportSettings = Path.Combine(installRoot, "report-hub.json"),
    InstallRoot = installRoot,
    ExeName = "AlfaLauncher.exe",
    OtherCopyMessage = "Из этой папки работает ещё одна копия Альфы. Закройте её.",
    WindowExitMessage = "Альфа не успела закрыться. Попробуйте обновиться вручную."
};
var journal = new Journal(app);
var feedback = new Feedback(app, journal);
var checker = new UpdateChecker(app);
var download = new UpdateDownload(app, journal);
// Windows:
var install = new UpdateInstall(app, journal, demo: false);
```

Программа показывает результат `Feedback.Describe` перед отправкой, вызывает `SendAsync` только по нажатию пользователя и предлагает `Save`, если отправка недоступна. Формат ZIP, имена записей, JSON и протокол отправки сохранены.

Что программа обязана писать в журнал – в [style/journal.md](../style/journal.md).

## Если программа упала
Раньше падение не оставляло следа: программа закрывалась, отчёт приходил пустым, а написать из неё было нельзя.

- `Crash.Watch(journal, Crash.Restart)` – в самом начале `Main` или `OnStartup`, до настроек, служб и окон. Необработанная ошибка попадает в журнал: вид, код и места в коде, без её текста. Потом `Crash.Restart` запускает ту же программу с `--rescue`.
- С `--rescue` программа не загружает ничего своего, показывает `RescueWindow` (см. [wpf.md](wpf.md#готовые-страницы)) и после него закрывается. Во второй раз `Restart` не передают, иначе падение пойдёт по кругу. Для `--demo` его тоже не передают.
- `Feedback.Build` сам добавляет в отчёт записи Windows о падениях и зависаниях этой программы за 14 дней (журнал Application, `wevtutil`). Так видно и то, что программа записать не успела. Текста исключений, имён и путей в них нет. Одно падение, записанное обоими, входит один раз.
- `DispatcherUnhandledException` программа обрабатывает сама и пишет в журнал через `Crash.Describe(ошибка)`.
- Свой `Main`: до цикла сообщений у потока нет `SynchronizationContext`, и ответ на `await` приходит в чужой поток. Поставить `DispatcherSynchronizationContext` первым делом. На этом упал Limits Meter.

```csharp
var rescue = e.Args.Contains(Crash.Argument);
Crash.Watch(journal, demo || rescue ? null : Crash.Restart);
if (rescue)
{
    var window = new RescueWindow("Альфа", new UpdateSource(app, checker) { Download = download, Install = install }, feedback, "Личного в журнале нет.");
    window.Closed += (_, _) => Shutdown();
    window.Show();
    return;
}
```

Новое в этих файлах повторить в `src/AppSupport` Limits Meter: у него своя копия опоры.

## Когда проверять
`UpdateSchedule` сам спрашивает GitHub о новом выпуске: через десять секунд после запуска и потом раз в сутки, пока программа работает. Компьютер спал – проверит, когда проснётся. Сеть не ответила – молчит и пробует через час. Скачивать и ставить он не умеет: это только по нажатию.

```csharp
var schedule = new UpdateSchedule(checker, () => settings.CheckUpdates);
schedule.Checked += ShowDot;   // checker.State == UpdateState.Available
schedule.Start();              // из потока окон, туда же придёт и ответ
// При выходе:
schedule.Dispose();
```

Галочку «Проверять обновления раз в сутки» показывает сама страница «Обновление»: `new UpdateSource(app, checker) { Daily = () => settings.CheckUpdates, DailyChosen = on => { settings.CheckUpdates = on; settings.Save(); } }`.

Для сборки без номера выпуска `Start` не вызывают. Кнопка «Проверить» на странице «Обновление» работает и при выключенной настройке.

## Если репозиторий переименовали
Установленная программа знает старый адрес `Repo`, а GitHub перенаправляет с него на новый. Опора принимает такой переход сама, каждый адрес проверяет: только `https`, обычный порт, без имени и пароля в адресе, хост точно из списка.

- Проверка обновлений: только `api.github.com` и `github.com`, не больше трёх переходов. Иначе проверка считается неудачной.
- Скачивание: с `github.com` на `github.com` – только к тому же файлу того же выпуска, поменяться могут владелец и имя репозитория. Дальше, как и раньше, только хранилище файлов GitHub. Не больше пяти переходов.

Имя файла, номер выпуска и контрольная сумма сверяются как обычно. Начало имени установщика (`Asset`) при переименовании репозитория менять нельзя: старые версии ищут файл по нему. Занимать старый адрес другим репозиторием тоже нельзя: GitHub перестанет перенаправлять.

Версии, выпущенные до этой правки, переходить не умеют. Поэтому сначала выпуск программы с новой опорой, потом переименование.

## Отличия копий

| Отличие копий | Что выбрано и почему |
| --- | --- |
| AppInfo: Limits Meter передаёт AppId установщика | Сохранён InstallId, добавлены параметры пути, exe, настроек отчёта, префикса и текстов. |
| Feedback: разные проверки размера и картинок | Из Стенографа взяты запас 64 КиБ на multipart-заголовки, проверка изображений до сборки архива и PictureType. Сохранены Fits и TooLarge с единым пределом. |
| UpdateChecker: в Стенографе есть демонстрационный выпуск | Сохранён UseDemoRelease. |
| UpdateInstall: жёсткие имена, AppId и STENO_UPDATE_ у Стенографа, APP_UPDATE_ у Limits Meter | Настройки передаёт AppInfo. Оба старых скрипта получают свои переменные; имя exe не зависит от имени файла выпуска, тексты задаёт программа. |
| Journal и UpdateDownload | Одинаковая логика, перенесены с новым пространством имён. |