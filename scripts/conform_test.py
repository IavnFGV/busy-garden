"""The checker sees what is broken and lets through what is right. An invented program in a temporary folder."""
import pathlib, sys, tempfile, unittest
from unittest import mock

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import conform

STORY = next(line.split('** ', 1)[1] for line in (conform.GARDEN / 'style/flowers.md').read_text('utf-8').splitlines() if line.startswith('**Ирис.**'))
GOOD = {
    'src/App/App.csproj': '<Project><TargetFramework>net10.0-windows</TargetFramework><UseWPF>true</UseWPF></Project>',
    'src/App/App.cs': '''Theme.Attach(this, "iris"); tray = new TrayIcon(draw, Speech.Text("tray.name")); Speech.Load(typeof(App).Assembly);
Crash.Watch(journal, Crash.Restart); new RescueWindow(name, source, feedback, about); tray.OpenAsked += Open; var schedule = new UpdateSchedule(checker, () => on); schedule.Start(); // просто слова
var a = new UpdateSource(app, checker) { Daily = () => on, DailyChosen = x => on = x };''',
    'src/App/texts/ru.json': '{"tray.name": "Ирис: исправляет (почти всё)", "view.reset": "Вернуть как было"}', 'src/App/texts/en.json': '{"tray.name": "Busy Iris", "view.reset": "Reset"}',
    'README.md': f'# Ирис\n## Почему Ирис\n\n{STORY}\n\nИрис растёт в [Деловом саду](https://example.com).\n',
    'README.en.md': '# Busy Iris\n## Why Iris\n',
    '.github/workflows/ci.yml': 'on:\n  push:\n',
}


class Conform(unittest.TestCase):
    def check(self, **changed):
        with tempfile.TemporaryDirectory() as folder:
            for name, text in (GOOD | {k: v for k, v in changed.pop('files', {}).items()}).items():
                file = pathlib.Path(folder, name)
                file.parent.mkdir(parents=True, exist_ok=True)
                file.write_text(text, 'utf-8')
            rows, self.strange = conform.report(conform.Program(folder))
            return {name: (state, note) for name, state, note, _ in rows}

    def test_rules_and_checks_agree(self): conform.agree()

    def test_good_program_passes(self):
        rows = self.check()
        for name in ('garden-theme', 'garden-dotnet', 'readme-why', 'readme-languages', 'tray-open', 'update-daily', 'update-off', 'look-names', 'words-service', 'words-languages', 'settings-reset', 'release-ci', 'feedback-crash'):
            self.assertEqual(rows[name][0], conform.OK, (name, rows[name]))

    def test_broken_places_are_named(self):
        bad = 'Theme.Attach(this, "iris");\nvar c = "#FF0000";\nvar t = "Только по-русски"; checker.CheckAsync();\nnew TrayIcon(a, b);'
        rows = self.check(files={'src/App/App.cs': bad, 'README.md': '# Ирис\n## Почему Ирис\nДругая история.\n## Ещё\n'})
        self.assertEqual(rows['look-names'], (conform.NO, 'числом или мимо имён: src/App/App.cs:2'))
        self.assertEqual(rows['words-languages'][0], conform.LOOK)
        self.assertIn('src/App/App.cs:3', rows['words-languages'][1])
        for name in ('tray-open', 'update-daily', 'update-off', 'readme-why', 'readme-languages'): self.assertEqual(rows[name][0], conform.NO, name)

    def test_texts_live_in_dictionaries(self):
        code = GOOD['src/App/App.cs']
        rows = self.check(files={'src/App/App.cs': code + '\nSpeech.Of("Да", "Yes");'})
        self.assertEqual(rows['words-service'], (conform.NO, 'фразы в коде, а не в словаре, мест 1: src/App/App.cs:4'))
        self.assertIn('no.key', self.check(files={'src/App/App.cs': code + 'Speech.Text("no.key")'})['words-service'][1])
        self.assertEqual(self.check(files={'src/App/App.cs': code + '\n/// Text="{w:Text some.key}"'})['words-service'][0], conform.OK)
        rows = self.check(files={'src/App/texts/en.json': '{"tray.name": "Busy Iris"}'})
        self.assertEqual(rows['words-languages'], (conform.NO, 'только в одном словаре: view.reset'))
        self.assertEqual(self.check(files={'src/App/texts/en.json': '{'})['words-service'][0], conform.NO)
        rows = self.check(files={'src/App/texts/en.json': '{}', 'src/App/A.xaml': "<A T=\"{garden:Say 'Да', 'Yes'}\" U=\"{garden:Say 'Нет', 'No'}\"/>"})
        self.assertIn('фраз парами в коде: 2', rows['words-service'][1])

    def test_download_is_shown_by_the_flower(self):
        self.assertEqual(self.check()['update-flower'][0], conform.LOOK)  # Without Git the garden of the program is not seen.
        rows = self.check(files={'src/App/A.xaml': '<Grid>\n<ProgressBar Maximum="1"/></Grid>'})
        self.assertEqual(rows['update-flower'][0], conform.NO)
        self.assertIn('src/App/A.xaml:2', rows['update-flower'][1])
        self.assertIn('/busy-daisy/', rows['update-flower'][1])  # The examples are the other programs of the family,
        self.assertNotIn('/pocket-iris/', rows['update-flower'][1])  # and not the program itself.
        rows = self.check(files={'src/App/B.cs': 'updates.ProgressView = ring; SaveButton.Visibility = Visibility.Collapsed;'})
        self.assertEqual(rows['update-flower'][0], conform.LOOK)
        self.assertIn('src/App/B.cs:1', rows['look-button-stays'][1])

    def test_update_page_asks_when_opened_and_names_both_versions(self):
        code = GOOD['src/App/App.cs'] + '\nvar page = new UpdatePage();'
        rows = self.check(files={'src/App/App.cs': code})
        self.assertEqual(rows['update-open'][0], conform.NO)
        self.assertEqual(rows['update-versions'][0], conform.LOOK)  # Without Git the garden of the program is not seen.
        with mock.patch.object(conform, 'since', return_value='поставить сад v9.0.0'):
            rows = self.check(files={'src/App/App.cs': code + ' page.Begin();'})
            for name in ('update-open', 'update-versions'): self.assertEqual((rows[name][0], 'поставить сад v9.0.0' in rows[name][1]), (conform.NO, True))
        with mock.patch.object(conform, 'since', return_value=''):
            rows = self.check(files={'src/App/App.cs': code + ' page.Begin();'})
            self.assertEqual((rows['update-open'][0], rows['update-versions'][0]), (conform.LOOK, conform.OK))

    def test_installer_is_not_seen_at_an_update(self):
        def said(**files): return self.check(files={name.replace('__', '/').replace('_ps1', '.ps1').replace('_cs', '.cs').replace('_iss', '.iss'): text for name, text in files.items()})['update-install']
        seen = said(installer__update_ps1="a\n$arguments = '/SILENT /SP-'")
        self.assertEqual((seen[0], 'installer/update.ps1:2' in seen[1]), (conform.NO, True))
        self.assertIn('общего', said(installer__update_ps1="$arguments = '/VERYSILENT /SP-'")[1])
        files = {'package_ps1': 'Copy-Item busy-garden\\installer\\update.ps1 $payload'}
        self.assertIn('progress.iss', said(**files)[1])
        files['installer__a_iss'] = '#include "..\\busy-garden\\installer\\progress.iss"'
        self.assertIn('своей анимации', said(**files)[1])
        self.assertIn('отчёт', said(**files, src__App__U_cs='Installing = Movie()')[1])
        own = said(**files, src__App__U_cs='Installing = Movie(), Report = words => letter.Problem(words)')
        self.assertEqual((own[0], 'src/App/U.cs:1' in own[1]), (conform.LOOK, True))
        self.assertEqual(said(installer__test_ps1="Run '/SILENT'")[0], conform.LOOK)  # A test of the installer is not an update.

    def test_old_garden_is_named(self):
        kept, known = conform.git, {'v9.0.0': False}
        def fake(folder, *words):
            if words[0] == 'rev-parse': return 'abc'
            if words[0] == 'cat-file': return 'commit'
            if words[0] == 'tag': return 'v9.0.0'
            return '| `update-flower` | да |' if words[0] == 'show' and known.get(words[1].split(':')[0]) else ''
        p = type('P', (), {'git': True, 'garden': 'garden', 'folder': '.', 'flower': 'iris', 'find': lambda *a: []})()
        try:
            conform.git = fake
            self.assertIn('ждёт его выпуска', conform.update_flower(p)[1])
            known['v9.0.0'] = True
            self.assertIn('поставить сад v9.0.0', conform.update_flower(p)[1])
            known['abc'] = True
            self.assertEqual(conform.update_flower(p)[0], conform.LOOK)  # Whether it is its own one, a script cannot see.
        finally: conform.git = kept

    def test_counted_colours_and_demo_pictures_are_let_through(self):
        fine = {'src/App/Ink.cs': 'Color.FromRgb((byte)(ink >> 16), g, b); Color.FromArgb(0x70, text.R, text.G, text.B);', 'src/App/PlayerDemo.cs': 'Color.FromRgb(0x23, 0x3b, 0x5c)',
                'src/App/Themes/Dark.xaml': '<SolidColorBrush x:Key="MicCut" Color="#FF8080"/>'}
        self.assertEqual(self.check(files=fine)['look-names'][0], conform.OK)
        rows = self.check(files={'src/App/Ink.cs': 'Color.FromRgb(1, 2, 3);\nColor.FromArgb(90, 120, 110, 240);'})
        self.assertIn('Ink.cs:1, src/App/Ink.cs:2', rows['look-names'][1])

    def test_window_flies_to_the_clock_and_back(self):
        self.assertEqual(self.check()['tray-flight'][0], conform.NO)
        settings = {'src/App/Settings.cs': 'settings.OpenFrom(near);'}
        self.assertEqual(self.check(files=settings)['tray-flight'][0], conform.LOOK)
        board = 'WindowFrame.Follow(this);\nvoid OnClosing(CancelEventArgs e) { e.Cancel = true; Dispatcher.BeginInvoke(Hide); }'
        self.assertEqual(self.check(files=settings | {'src/App/Board.cs': board})['tray-flight'], (conform.NO, 'окно прячется без полёта к часам, нужен FrameFlight: src/App/Board.cs:1'))
        self.assertIn('свой полёт', self.check(files=settings | {'src/App/Board.cs': board + 'OwnFlight.Leave(this);'})['tray-flight'][1])
        board = board.replace('Hide)', '() => FrameFlight.Hide(this, sign, near))')
        self.assertEqual(self.check(files=settings | {'src/App/Board.cs': board})['tray-flight'][0], conform.LOOK)

    def test_exception_needs_reason_and_word_of_the_author(self):
        head = '| Правило | Почему | Разрешено |\n| --- | --- | --- |\n'
        broken = {'src/App/App.cs': 'Theme.Attach(this, "iris"); new TrayIcon(a, b);'}
        rows = self.check(files=broken | {'docs/garden.md': head + '| tray-open | Окна нет | 24.12.2026 |\n| `update-daily` | Не нужно | |\n| no-such-rule | Так | 24.12.2026 |\n'})
        self.assertEqual(rows['tray-open'], ('исключение', 'Окна нет (24.12.2026)'))
        self.assertEqual(rows['update-daily'][0], conform.NO)
        self.assertEqual(self.strange, ['no-such-rule'])

    def test_answer_does_not_hide_what_the_script_sees(self):
        said = {'tray-open': ('да', 'App.cs', ''), 'tray-menu': ('да', 'App.cs:5', ''), 'tray-close': ('не касается', 'Окна нет', '24.12.2026'), 'tray-flight': ('исключение', 'Так', '')}
        with mock.patch.object(conform, 'answers', return_value=said):
            rows = self.check(files={'src/App/App.cs': 'Theme.Attach(this, "iris"); new TrayIcon(a, b);'})
        self.assertEqual(rows['tray-open'][0], conform.NO)
        self.assertIn('стоит «да»', rows['tray-open'][1])
        self.assertEqual(rows['tray-menu'], (conform.SAID, 'App.cs:5'))
        self.assertEqual(rows['tray-close'], (conform.SKIP, 'Окна нет (24.12.2026)'))
        self.assertIn('без слова автора', rows['tray-flight'][1])

    def test_english_may_send_to_russian_for_development(self):
        files = {'README.md': GOOD['README.md'] + '## Разработка\n'}
        self.assertEqual(self.check(files=files)['readme-languages'][0], conform.NO)
        files['README.en.md'] = GOOD['README.en.md'] + 'How to build it: [Russian README](README.md#разработка).\n'
        self.assertEqual(self.check(files=files)['readme-languages'][0], conform.OK)

    def test_failure_is_written_down_and_shown(self):
        silent = 'Theme.Attach(this, "iris");'
        self.assertIn('Crash.Watch', self.check(files={'src/App/App.cs': silent})['feedback-crash'][1])
        self.assertIn('RescueWindow', self.check(files={'src/App/App.cs': silent + 'Crash.Watch(journal);'})['feedback-crash'][1])

    def test_second_start_waits_for_the_first(self):
        one = 'using var show = new EventWaitHandle(false, EventResetMode.AutoReset, "a", out var first);\nif (!first) { show.Set(); return 0; }'
        self.assertEqual(self.check()['feedback-hung'][0], conform.LOOK)
        self.assertEqual(self.check(files={'src/App/P.cs': one})['feedback-hung'], (conform.NO, 'вторая копия не ждёт ответа первой: src/App/P.cs:1'))
        self.assertEqual(self.check(files={'src/App/P.cs': one + 'Rescue(hung: true);'})['feedback-hung'][0], conform.LOOK)

    def test_page_is_not_white_before_it_loads(self):
        page = {'src/App/V.cs': 'view = new WebView2();'}
        self.assertEqual(self.check(files=page)['look-no-flash'][0], conform.NO)
        self.assertEqual(self.check(files={'src/App/V.cs': page['src/App/V.cs'] + 'view.DefaultBackgroundColor = color;'})['look-no-flash'][0], conform.LOOK)

    def test_cost_is_measured(self):
        self.assertIn('нет docs/cost.md', self.check()['calm-cost'][1])
        rest = '| Когда | Что | Предел | Замер | Почему |\n| --- | --- | --- | --- | --- |\n| Покой | диск | 10 МБ/ч | 0 МБ/ч | |\n| Обычная работа | диск | 200 МБ/ч | | |\n'
        self.assertEqual(self.check(files={'docs/cost.md': rest})['calm-cost'], (conform.NO, 'в docs/cost.md нет замера: Обычная работа'))
        self.assertEqual(self.check(files={'docs/cost.md': rest.replace('| | |', '| 90 МБ/ч | |')})['calm-cost'][0], conform.LOOK)

    def test_program_with_its_own_look_has_only_common_rules(self):
        with tempfile.TemporaryDirectory() as folder:
            for name, text in (GOOD | {'src/App/App.cs': ''}).items():
                file = pathlib.Path(folder, name)
                file.parent.mkdir(parents=True, exist_ok=True)
                file.write_text(text, 'utf-8')
            rows = {name: state for name, state, *_ in conform.report(conform.Program(folder, common=True))[0]}
        self.assertEqual((rows['garden-theme'], rows['feedback-crash'], rows['release-ci']), (conform.SKIP, conform.NO, conform.OK))

    def test_program_without_windows_has_only_common_rules(self):
        rows = self.check(files={'src/App/App.csproj': '<Project/>', 'src/App/App.cs': ''})
        self.assertEqual(rows['garden-theme'][0], conform.SKIP)
        self.assertEqual(rows['readme-languages'][0], conform.OK)


if __name__ == '__main__': unittest.main()
