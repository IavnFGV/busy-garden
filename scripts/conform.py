"""Checks a program against style/rules.md and changes nothing in it: python -X utf8 scripts/conform.py <folder of the program>
What a script cannot see is listed for a person or an agent, with the place to look at. --rules: the list is whole and agrees with this file.
--common: the program keeps its own look ("common" in docs/family.json), only the rules for «все» are checked.
Exit code: 0 - nothing is broken, 1 - something is, 2 - the check did not run."""
import json, os, pathlib, re, subprocess, sys

GARDEN = pathlib.Path(__file__).resolve().parent.parent
OK, NO, LOOK, SKIP = 'да', 'нет', 'посмотреть', 'не касается'
SAID, EXCUSED, WORK = 'ответ', 'исключение', 'в работе'  # SAID: the program answers «да», a script cannot see it. WORK: said in the report, see patrol.py.
TICKET = re.compile(r'([\w.-]+/[\w.-]+)#(\d+)')
CYRILLIC = re.compile('[А-Яа-яЁё]')
EMOJI = re.compile('[\U0001F300-\U0001FAFF\u2600-\u26FF\u2705\u274C\u2728]')


def git(folder, *words):
    done = subprocess.run(['git', '-C', str(folder), *words], capture_output=True, text=True, encoding='utf-8')
    return done.stdout.strip() if done.returncode == 0 else ''


def rules():
    """Rows of style/rules.md: name, demand, for whom, how it is checked."""
    text = (GARDEN / 'style' / 'rules.md').read_text('utf-8')
    return [tuple(part.strip() for part in row) for row in re.findall(r'^\| `([a-z-]+)` \| (.+?) \| ([^|]+) \| ([^|]+) \|\r?$', text, re.M)]


class Program:
    def __init__(self, folder, common=False):
        """common: a program that keeps its own look, only the rules for «все» are for it."""
        self.common = common
        self.folder = pathlib.Path(folder).resolve()
        top = git(self.folder, 'rev-parse', '--show-toplevel')
        self.git = bool(top) and pathlib.Path(top).resolve() == self.folder
        modules = self.read('.gitmodules')
        found = re.search(r'path = (\S+)\s+url = \S*/(?:busy-garden|palisadnik)(?:\.git)?\s*$', modules, re.M)
        self.garden = found[1] if found else None
        if self.git: names = git(self.folder, '-c', 'core.quotepath=off', 'ls-files').splitlines()
        else: names = [p.relative_to(self.folder).as_posix() for p in self.folder.rglob('*') if p.is_file()]
        away = {'bin', 'obj', '.git', 'node_modules', 'dist', 'runtime'}
        self.files = [n for n in names if not away & set(n.split('/')) and not (self.garden and (n + '/').startswith(self.garden + '/')) and (self.folder / n).is_file()]
        self.code = {n: self.read(n) for n in self.files if n.endswith(('.cs', '.xaml')) and not re.search(r'(^|/)[^/]*tests?[^/]*/', n, re.I)}
        self.texts = {n: self.read(n) for n in self.files if re.search(r'(^|/)texts/[a-z]{2}\.json$', n)}
        self.projects = {n: self.read(n) for n in self.files if n.endswith('.csproj')}
        self.windows = any('<UseWPF>true' in text for text in self.projects.values())
        self.tray = bool(self.find(r'\bnew (TrayIcon|NotifyIcon)\b|\bShell_NotifyIcon'))
        self.net = bool(self.find(r'HttpClient|UpdateChecker|WebSocket'))
        flower = re.search(r'Theme\.Attach\(\s*\w+\s*,\s*"([\w-]+)"', '\n'.join(self.code.values()))
        self.flower = flower[1] if flower else None

    def read(self, name):
        file = self.folder / name
        return file.read_text('utf-8-sig', errors='replace') if file.is_file() else ''

    def find(self, pattern, files=None):
        """Places as file:line."""
        found = []
        for name, text in (self.code if files is None else files).items():
            for match in re.finditer(pattern, text):
                line = text.count('\n', 0, match.start()) + 1
                start = text.rfind('\n', 0, match.start()) + 1
                if not text[start:match.start()].lstrip().startswith(('//', '<!--')): found.append(f'{name}:{line}')
        return list(dict.fromkeys(found))

    def says(self, words): return bool(self.find(re.escape(words)) or self.find(re.escape(words), self.texts))

    def dictionary(self, language):
        """All keys of one language. A broken file is a broken rule, not a broken check."""
        keys = {}
        for name, text in self.texts.items():
            if not name.endswith(f'texts/{language}.json'): continue
            try: keys |= json.loads(text)
            except ValueError: pass
        return keys


def some(places, count=6): return ', '.join(places[:count]) + (f' и ещё {len(places) - count}' if len(places) > count else '')
def need(places, missing): return (OK, some(places, 2)) if places else (NO, missing)
def free(places, bad, state=NO): return (state, f'{bad}: {some(places)}') if places else (OK, '')


def garden_version(p):
    if not p.garden: return NO, 'Деловой сад не подключён'
    commit = git(p.folder, 'rev-parse', f'HEAD:{p.garden}') if p.git else ''
    if not commit: return LOOK, 'папка без Git, выпуск не виден'
    tags = [t for t in git(GARDEN, 'tag', '--sort=-v:refname').splitlines() if re.fullmatch(r'v\d+\.\d+\.\d+', t)]
    if not tags: return LOOK, 'у Делового сада здесь нет тегов: git fetch --tags'
    mine = [t for t in git(GARDEN, 'tag', '--points-at', commit).splitlines() if t in tags]
    if not mine: return NO, f'стоит не на выпуске, а на коммите {commit[:7]}; последний выпуск {tags[0]}'
    return (OK, mine[0]) if tags[0] in mine else (NO, f'{mine[0]}, последний выпуск {tags[0]}')


def garden_no_copy(p):
    common = {f.name for f in (GARDEN / 'src').rglob('*.cs') if not {'bin', 'obj'} & set(f.parts)}
    return free([n for n in p.code if pathlib.Path(n).name in common], 'файлы с именами как в саду, сравнить', LOOK)


def garden_dotnet(p):
    ours = re.search(r'net(\d+)\.', (GARDEN / 'src/BusyGarden.Wpf/BusyGarden.Wpf.csproj').read_text('utf-8'))[1]
    other = [n for n, text in p.projects.items() for v in re.findall(r'<TargetFrameworks?>net(\d+)\.', text) if v != ours]
    return free(other, f'не .NET {ours}')


def garden_theme(p):
    if not p.flower: return NO, 'нет Theme.Attach с именем цветка'
    return (OK, p.flower) if (GARDEN / f'data/flowers/{p.flower}.json').exists() else (NO, f'цветка {p.flower} нет в Деловом саду')


def russian(p):
    file = GARDEN / f'data/flowers/{p.flower}.json'
    return json.loads(file.read_text('utf-8'))['name'] if p.flower and file.exists() else None


def name_approved(p):
    name = russian(p)
    row = next((r for r in (GARDEN / 'style/flowers.md').read_text('utf-8').splitlines() if name and r.startswith('|') and f'| {name}, ' in r), None)
    if not row: return NO, 'программы нет в style/flowers.md'
    return (OK, name) if 'утверждено' in row.rsplit('|', 2)[1] else (NO, f'{name}: ещё не утверждено')


def plain(text): return re.sub(r'\s+', ' ', re.sub(r'\[([^\]]+)\]\([^)]*\)', r'\1', text)).replace('ё', 'е').strip()


def readme_why(p):
    name = russian(p)
    if not name: return NO, 'цветок не выбран'
    story = re.search(rf'^\*\*{name}(?: \([^)]*\))?\.\*\* (.+?)\r?$', (GARDEN / 'style/flowers.md').read_text('utf-8'), re.M)
    readme = p.read('README.md')
    if f'## Почему {name}' not in readme: return NO, f'нет раздела «Почему {name}»'
    if not story or plain(story[1]) not in plain(readme): return NO, 'история не совпадает со style/flowers.md'
    return (OK, '') if 'Деловом саду' in readme else (NO, 'нет строки о Деловом саде')


def readme_languages(p):
    mine, other = p.read('README.md'), p.read('README.en.md')
    if not mine or not other: return NO, 'нет ' + ('README.md' if not mine else 'README.en.md')
    heads = [len(re.findall(r'^## ', text, re.M)) for text in (mine, other)]
    if '](README.md#разработка)' in other: heads[1] += 1  # How to build it is told once, in Russian.
    if heads[0] != heads[1]: return NO, f'разделов {heads[0]} и {heads[1]}'
    if p.git:
        last = [git(p.folder, 'log', '-1', '--format=%h', '--', f) for f in ('README.md', 'README.en.md')]
        if last[0] != last[1]: return LOOK, f'менялись порознь: {last[0]} и {last[1]}'
    return OK, ''


def look_names(p):
    shown = {n: text for n, text in p.code.items() if not re.search(r'Demo\.(cs|xaml)$|(^|/)Themes/[^/]+\.xaml$', n)}  # Not the look of the program: pictures of a demo; and a theme is where colours get their names.
    number = r'\s*(?:0x[0-9A-Fa-f]+|\d+)\s*,'  # A colour that is counted from another one is not a number in the code.
    colours = p.find(rf'"#(?:[0-9A-Fa-f]{{6}}|[0-9A-Fa-f]{{8}})"|Color\.FromRgb\({number}|Color\.FromArgb\([^,]+,{number}', shown)
    letters = p.find(r'FontSize="\d|FontSize = \d|Property="FontSize" Value="\d|new FontFamily\("|FontFamily="[^{]|"Segoe|"Consolas', shown)
    return free(colours + letters, 'числом или мимо имён')


def words_service(p):
    ru, en = p.dictionary('ru'), p.dictionary('en')
    pairs = r'\bSpeech\.Of\(|\{\w+:Say '
    if not ru or not en:
        count = sum(len(re.findall(pairs, text)) for text in p.code.values())
        return NO, 'нет словарей texts/ru.json и texts/en.json' + (f', фраз парами в коде: {count}' if count else '')
    old = p.find(pairs)
    if old: return NO, f'фразы в коде, а не в словаре, мест {len(old)}: {some(old)}'
    used = {key for text in p.code.values() for key in re.findall(r'\bSpeech\.Text\(\s*"([^"]+)"|\{\w+:Text ([\w.-]+)\}', re.sub(r'(?m)^\s*//.*$', '', text)) for key in key if key}
    lost = sorted(used - set(ru))
    return (NO, 'ключей нет в словаре: ' + some(lost)) if lost else need(p.find(r'\bSpeech\.Load\('), 'словари не подключены: Speech.Load')


def words_languages(p):
    ru, en = p.dictionary('ru'), p.dictionary('en')
    if set(ru) != set(en): return NO, 'только в одном словаре: ' + some(sorted(set(ru) ^ set(en)))
    alone = []
    for name, text in p.code.items():
        # A phrase stands inside the call, however many lines it takes.
        covered = [m.span() for m in re.finditer(r"Speech\.Of\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)|\{\w+:Say [^}]*\}|<!--.*?-->|^\s*//.*?$", text, re.S | re.M)]
        for match in re.finditer(r'"[^"\n]*[А-Яа-яЁё][^"\n]*"', text):
            if not any(a <= match.start() < b for a, b in covered): alone.append(f'{name}:{text.count(chr(10), 0, match.start()) + 1}')
    return free(list(dict.fromkeys(alone)), 'русские слова прямо в коде', LOOK)


def motion_spec(p):
    return (OK, '') if (p.folder / 'docs/motion.md').is_file() else (NO, 'нет docs/motion.md')


def tray_open(p):
    if not p.find(r'\bnew TrayIcon\b'): return NO, 'значок у часов свой, а не общий TrayIcon'
    return need(p.find(r'\.OpenAsked \+='), 'двойной щелчок не подключён: OpenAsked')


def tray_flight(p):
    """A window that is only hidden by the cross has to fly. Whether every other window does, is seen in the code."""
    hidden = {n: text for n, text in p.code.items() if 'WindowFrame.Follow(' in text and re.search(r'\bOnClosing\(|\bClosing \+=', text) and re.search(r'\bHide\b', text) and not re.search(r'\w*Flight\.\w+\(', text)}
    bad = p.find(r'\bWindowFrame\.Follow\(', hidden)
    if bad: return NO, 'окно прячется без полёта к часам, нужен FrameFlight: ' + some(bad)
    own = p.find(r'\b(?!Window|Frame)\w+Flight\.\w+\(')
    if own: return LOOK, 'свой полёт вместо общего, сравнить: ' + some(own, 3)
    flies = p.find(r'\.OpenFrom\(|\b(?:Window|Frame)Flight\.Open\(')
    return (LOOK, f'полёт есть: {some(flies, 3)}; проверить остальные окна, которые открывают от часов') if flies else (NO, 'окна открываются без полёта: нет OpenFrom и FrameFlight')


def since(p, rule):
    """What the garden does by itself is there as soon as the program has a garden that knows the rule. None: the garden of the program is not seen."""
    commit = git(p.folder, 'rev-parse', f'HEAD:{p.garden}') if p.git and p.garden else ''
    if not commit or not git(GARDEN, 'cat-file', '-t', commit): return None
    if f'| `{rule}` |' in git(GARDEN, 'show', f'{commit}:style/rules.md'): return ''
    tags = [t for t in git(GARDEN, 'tag', '--sort=-v:refname').splitlines() if re.fullmatch(r'v\d+\.\d+\.\d+', t)]
    released = tags and f'| `{rule}` |' in git(GARDEN, 'show', f'{tags[0]}:style/rules.md')
    return f'поставить сад {tags[0]}' if released else 'в саду исправлено, ждёт его выпуска'


def look_button_stays(p):
    old = since(p, 'look-button-stays')
    if old: return NO, f'на странице «Обновление» нажатая кнопка исчезает; {old}'
    hides = p.find(r'\b\w*Button\.Visibility = |Show\(\w*Button,')
    return LOOK, 'кнопки, которые прячут: ' + some(hides) if hides else 'в своих окнах: гаснет ли нажатая кнопка на месте'


def others(p):
    """Where to see how it is done in the other programs. Made from the list of the family, so nobody has to keep it fresh."""
    family = json.loads((GARDEN / 'docs/family.json').read_text('utf-8'))
    return 'как сделано у других: ' + ', '.join(f'{one["name"]} https://github.com/{one["repo"]}/blob/HEAD/docs/motion.md' for one in family if one['name'] != russian(p))


def update_flower(p):
    bars = p.find(r'<(?:\w+:)?ProgressBar\b|\bnew ProgressBar\b')
    if bars: return NO, f'полоса вместо своей анимации: {some(bars)}; {others(p)}'
    own = p.find(r'\.ProgressView = ')
    if own: return LOOK, f'свой рисунок загрузки, сделан ли он из цветка: {some(own)}; {others(p)}'
    file = GARDEN / f'data/flowers/{p.flower}.json'
    lantern = p.flower and file.exists() and 'lantern' in json.loads(file.read_text('utf-8'))  # It could do it before the others.
    old = '' if lantern else since(p, 'update-flower')
    if old: return NO, f'на странице «Обновление» полоса вместо своей анимации; {old}; {others(p)}'
    return LOOK, ('выпуск сада не виден; ' if old is None else '') + f'своя ли анимация и в духе ли остальных; {others(p)}'


def update_install(p):
    scripts = {n: p.read(n) for n in p.files if n.endswith('.ps1') and not re.search(r'(^|/)[^/]*tests?[^/]*', n, re.I)}
    setups = {n: p.read(n) for n in p.files if n.endswith('.iss')}
    old = '' if p.common else since(p, 'update-install')
    first = f'; {old}, до этого окно установщика не прятать' if old else ''
    seen = p.find(r'(?<![\w-])/SILENT\b', scripts)
    if seen: return NO, f'при обновлении видно окно установщика, нужно /VERYSILENT: {some(seen)}{first}'
    shared = p.find(r'busy-garden[\\/]installer[\\/]update\.ps1', scripts)
    if not shared and not p.find(r'/VERYSILENT\b', scripts): return LOOK, 'чем запускается установщик при обновлении, не видно'
    if p.common: return LOOK, 'виден ли ход установки, пока программа закрыта'
    if not shared: return NO, 'свой installer/update.ps1 вместо общего из сада' + first
    if not p.find(r'progress\.iss', setups): return NO, 'установщик не говорит, сколько поставлено: installer/progress.iss из сада' + first
    own = p.find(r'\bInstalling = ')
    if not own: return NO, 'нет своей анимации установки: UpdateSource.Installing' + first
    if not p.find(r'\bReport = '): return NO, 'после неудачной установки не предложен отчёт: UpdateSource.Report' + first
    return LOOK, f'своя ли анимация установки, сделана ли она из цветка: {some(own)}'


def update_open(p):
    if p.common or not p.windows: return LOOK, 'спрашивает ли о новой версии каждый раз, когда «Обновление» открывают'
    if not p.find(r'\bUpdatePage\b'): return NO, 'нет общей страницы UpdatePage'
    if not p.find(r'\.Begin\(\)'): return NO, 'страница «Обновление» не спрашивает сама: UpdatePage.Begin не вызван'
    old = since(p, 'update-open')
    if old: return NO, f'страница показывает старый ответ и ждёт «Проверить ещё раз»; {old}'
    return LOOK, ('выпуск сада не виден; ' if old is None else '') + 'зовут ли UpdatePage.Begin при каждом показе раздела: ' + some(p.find(r'\.Begin\(\)'))


def update_versions(p):
    if p.common or not p.windows: return LOOK, 'стоят ли рядом и крупно установленная и новая версии'
    if not p.find(r'\bUpdatePage\b'): return NO, 'нет общей страницы UpdatePage'
    old = since(p, 'update-versions')
    if old: return NO, f'установленная и новая версии не стоят рядом крупно; {old}'
    return (LOOK, 'выпуск сада не виден') if old is None else (OK, 'общая страница')


def update_daily(p):
    place = p.find(r'\bUpdateSchedule\b')
    if place: return need(p.find(r'\.Start\(\)') and place, 'UpdateSchedule есть, но Start не вызван')
    once = p.find(r'\.CheckAsync\(')
    return NO, ('проверяет без расписания: ' + some(once)) if once else 'сама не проверяет'


def feedback_key(p):
    if not p.git: return LOOK, 'папка без Git'
    kept = [n for n in p.files if pathlib.Path(n).name == 'report-hub.json']
    keys = re.compile(r'ghp_\w{20}|github_pat_\w{20}|sk-[\w-]{20}|hf_\w{20}|AKIA[A-Z0-9]{16}|-----BEGIN [A-Z ]*PRIVATE KEY')
    text = {n: p.read(n) for n in p.files if pathlib.Path(n).suffix.lower() in ('.cs', '.json', '.yml', '.yaml', '.ps1', '.py', '.md', '.txt', '.env', '.iss', '.xml', '.config')}
    return free(kept + [n for n, body in text.items() if keys.search(body)], 'похоже на ключ')


def feedback_crash(p):
    if not p.code: return LOOK, 'не .NET: проверить, что падение попадает в журнал и в отчёт'
    if not p.find(r'\bCrash\.Watch\('): return NO, 'падение не записывается: нет Crash.Watch'
    return need(not p.windows and ['окон нет'] or p.find(r'\bRescueWindow\b'), 'после падения человеку ничего не показано: нет RescueWindow')


def feedback_hung(p):
    if not p.code: return LOOK, 'не .NET: что видно, если первая копия зависла'
    single = p.find(r'\bnew EventWaitHandle\([^;\n]*\bout\b|\bSingleInstance\b')
    if p.find(r'\bhung: '): return LOOK, 'отвечает ли первая копия из нити окон: ' + some(single)
    if not single: return LOOK, 'что делает вторая копия, не видно'
    old = '' if p.common else since(p, 'feedback-hung')
    return NO, 'вторая копия не ждёт ответа первой: ' + some(single, 2) + (f'; окно для этого: {old}' if old else '')


def look_no_flash(p):
    pages = p.find(r'\bnew WebView2\b|<(?:\w+:)?WebView2\b')
    if pages and not p.find(r'\bDefaultBackgroundColor\b'): return NO, 'страница белая до загрузки, нужен DefaultBackgroundColor: ' + some(pages)
    return LOOK, 'показано ли окно уже нарисованным'


def calm_cost(p):
    table = p.read('docs/cost.md')
    if not table: return NO, 'не измерено: нет docs/cost.md'
    gone = [word for word in ('Покой', 'Обычная работа') if not re.search(rf'^\| *{word} *\|(?:[^|]*\|){{2}}[^|]*\d', table, re.M)]
    return (NO, 'в docs/cost.md нет замера: ' + ', '.join(gone)) if gone else (LOOK, 'docs/cost.md: понятны ли пределы и причины, не старше ли замер самой программы')


def settings_same(p):
    words = ['Тема и цвета', 'Язык', 'Как в Windows', 'Анимация', 'Вернуть как было'] + (['Запускать вместе с Windows'] if p.tray else [])
    gone = [w for w in words if not p.says(w)]
    return (NO, 'нет слов: ' + ', '.join(f'«{w}»' for w in gone)) if gone else (LOOK, 'слова есть, посмотреть порядок')


def net_told(p):
    if not p.find(r'\bNetwork = '): return NO, 'в «О программе» не сказано: AboutInfo.Network'
    return LOOK, 'сверить README и «О программе» с адресами в коде: ' + (some(p.find(r'https?://|HttpClient')) or 'только общие службы')


def release_ci(p):
    flows = {n: p.read(n) for n in p.files if n.startswith('.github/workflows/')} or {f'.github/workflows/{f.name}': f.read_text('utf-8') for f in (p.folder / '.github/workflows').glob('*.y*ml')}
    return need([n for n, text in flows.items() if re.search(r'^\s+(push|pull_request):', text, re.M)], 'проверок на GitHub нет')


def release_build(p):
    gone = [n for n in ('VERSION', 'BUILD', '.github/workflows/release.yml') if not (p.folder / n).is_file()]
    return (NO, 'нет ' + ', '.join(gone)) if gone else (OK, '')


def release_licences(p):
    known = p.read('THIRD-PARTY.md')
    gone = [n for n in ('Onest', 'Busy Garden Petal') if n not in known]
    return (NO, 'в THIRD-PARTY.md нет: ' + ', '.join(gone)) if gone else (OK, '')


CHECKS = {
    'garden-version': garden_version, 'garden-no-copy': garden_no_copy, 'garden-dotnet': garden_dotnet, 'garden-theme': garden_theme,
    'name-approved': name_approved, 'readme-why': readme_why, 'readme-languages': readme_languages,
    'look-names': look_names, 'look-button-stays': look_button_stays, 'look-no-flash': look_no_flash, 'look-no-emoji': lambda p: free(p.find(EMOJI.pattern), 'эмодзи'),
    'words-service': words_service, 'words-languages': words_languages, 'motion-spec': motion_spec,
    'motion-times': lambda p: free(p.find(r'new (?:Double|Color|Thickness)Animation\b|Duration="0:'), 'своё движение, проверить время', LOOK),
    'tray-open': tray_open, 'tray-flight': tray_flight,
    'update-page': lambda p: need(p.garden and p.find(r'\bUpdatePage\b'), 'нет общей страницы UpdatePage'), 'update-open': update_open, 'update-versions': update_versions, 'update-flower': update_flower, 'update-install': update_install, 'update-daily': update_daily,
    'update-dot': lambda p: need(p.find(r'Moves\.(?:Set)?Dot\b|\bDot = '), 'точки новой версии нет'),
    'update-off': lambda p: need(p.find(r'\bDailyChosen = '), 'проверку нельзя выключить: UpdateSource.Daily'),
    'feedback-page': lambda p: need(p.garden and p.find(r'\bFeedbackPage\b'), 'нет общей страницы FeedbackPage'), 'feedback-key': feedback_key, 'feedback-crash': feedback_crash, 'feedback-hung': feedback_hung, 'calm-cost': calm_cost,
    'settings-same': settings_same,
    'settings-kept': lambda p: need(p.find('LocalApplicationData|LOCALAPPDATA'), 'не видно папки в %LOCALAPPDATA%'),
    'settings-reset': lambda p: need(p.says('Вернуть как было') and ['есть'], 'нет «Вернуть как было»'),
    'net-told': net_told, 'release-ci': release_ci, 'release-build': release_build,
    'release-installer': lambda p: need([n for n in p.files if n.endswith('.iss')], 'нет установщика'), 'release-licences': release_licences,
}


def repo(folder):
    """The name of the program on GitHub: a folder may be called anything."""
    return re.sub(r'\.git$', '', git(folder, 'remote', 'get-url', 'origin').replace('\\', '/').rstrip('/').split('/')[-1]) or pathlib.Path(folder).name


def answers(name):
    """docs/answers/<repository>.md: rule, answer, where or why, when the author allowed it."""
    file = GARDEN / f'docs/answers/{name}.md'
    rows = re.findall(r'^\| `([a-z-]+)` \| ([^|]+) \| ([^|]*) \| ([^|]*) \|\r?$', file.read_text('utf-8') if file.is_file() else '', re.M)
    return {rule: (word.strip(), why.strip(), when.strip()) for rule, word, why, when in rows}


def exceptions(p):
    """docs/garden.md of the program, the old place of exceptions: it still counts, an answer in the garden goes first."""
    return {name: (EXCUSED, why.strip(), when.strip()) for name, why, when in re.findall(r'^\| *`?([a-z][a-z-]+)`? *\| *([^|]+)\| *([^|]*)\|', p.read('docs/garden.md'), re.M)}


def allowed(why, when): return bool(why) and bool(re.search(r'\d{2}\.\d{2}\.\d{4}', when))


def report(p):
    told = exceptions(p) | answers(repo(p.folder))
    rows, own = [], not p.common
    fits = {'все': True, 'окна': own and p.windows, 'часы': own and p.windows and p.tray, 'сеть': own and p.net}
    for name, demand, whom, how in rules():
        if not fits[whom]: state, note = SKIP, f'правило для «{whom}»'
        elif name in CHECKS: state, note = CHECKS[name](p)
        else: state, note = LOOK, how
        if name in told and state in (NO, LOOK):
            word, why, when = told[name]
            if word == OK: state, note = (SAID, why) if state == LOOK else (NO, f'{note}; в ответах программы стоит «да»')
            elif allowed(why, when): state, note = word, f'{why} ({when})'
            else: note = f'{note}; исключение без причины или без слова автора'
        rows.append((name, state, note, demand))
    return rows, sorted(set(told) - {name for name, *_ in rules()})


def agree():
    listed = rules()
    names = [name for name, *_ in listed]
    assert len(names) == len(set(names)) and len(names) > 40, 'style/rules.md: a rule is there twice or the table is not read'
    whole = len(re.findall(r'^\| `', (GARDEN / 'style/rules.md').read_text('utf-8'), re.M))
    assert whole == len(names), f'style/rules.md: {whole - len(names)} rows are not read'
    assert all(whom in ('все', 'окна', 'часы', 'сеть') for _, _, whom, _ in listed), 'style/rules.md: for whom'
    script = {name for name, _, _, how in listed if 'скрипт' in how}
    assert script == set(CHECKS), f'rules and checks differ: {sorted(script ^ set(CHECKS))}'
    family = {one['repo'].split('/')[1] for one in json.loads((GARDEN / 'docs/family.json').read_text('utf-8'))}
    there = {file.stem for file in (GARDEN / 'docs/answers').glob('*.md')}
    assert family == there, f'docs/answers and docs/family.json differ: {sorted(family ^ there)}'
    for name in sorted(there):
        whole = len(re.findall(r'^\| `', (GARDEN / f'docs/answers/{name}.md').read_text('utf-8'), re.M))
        assert whole == len(answers(name)), f'docs/answers/{name}.md: a rule is there twice or a row is not read'
        for rule, (word, why, when) in answers(name).items():
            assert rule in names, f'docs/answers/{name}.md: no rule {rule}'
            assert word in (OK, EXCUSED, SKIP) and why, f'docs/answers/{name}.md: {rule} needs a known answer and where or why'
            assert word == OK or allowed(why, when), f'docs/answers/{name}.md: {rule} needs the day the author allowed it'


def main():
    words = [w for w in sys.argv[1:] if w not in ('--rules', '--common')]
    agree()
    if not words: return 0
    if not os.path.isdir(words[0]):
        print(f'нет папки {words[0]}', file=sys.stderr)
        return 2
    p = Program(words[0], '--common' in sys.argv)
    rows, strange = report(p)
    version = git(GARDEN, 'describe', '--tags', '--always')
    print(f'# Проверка по правилам Делового сада\n\nПрограмма: {p.folder.name}, цветок: {russian(p) or "не выбран"}. Правила: {version}.')
    if p.git:
        if behind := git(p.folder, 'rev-list', '--count', 'HEAD..@{upstream}').strip('0'): print(f'\n**Копия отстаёт от GitHub на {behind} правок: сначала обновить её.**')
        if git(p.folder, 'status', '--porcelain', '--untracked-files=no'): print('\n**В копии есть незаписанные правки, проверены вместе с ними.**')
    if strange: print('\nВ docs/garden.md названы правила, которых нет: ' + ', '.join(strange))
    count = {state: sum(row[1] == state for row in rows) for state in (NO, LOOK, SAID, EXCUSED, OK, SKIP)}
    print('\n' + ', '.join(f'{state}: {n}' for state, n in count.items() if n))
    for state in (NO, LOOK, SAID, EXCUSED, OK, SKIP):
        if part := [row for row in rows if row[1] == state]:
            print(f'\n## {state[0].upper() + state[1:]}\n\n| Правило | Что видно | Что требуется |\n| --- | --- | --- |')
            for name, _, note, demand in part: print(f'| `{name}` | {note.replace("|", "/") or "–"} | {demand} |')
    return int(count[NO] > 0)


if __name__ == '__main__':
    try: sys.exit(main())
    except AssertionError as error:
        print(error, file=sys.stderr)
        sys.exit(2)
