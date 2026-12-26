"""Goes round the programs of docs/family.json: conform.py checks what a script can, then Copilot reads the code and judges the rest.
python -X utf8 scripts/patrol.py                 only prints, without Copilot
python -X utf8 scripts/patrol.py --look <file>   looks, with Copilot when it is installed, and keeps what is seen in the file
python -X utf8 scripts/patrol.py --note <number> shows a new reply in the reports at once, looks at nothing. Needs gh
python -X utf8 scripts/patrol.py --tell <file>   writes the page of answers, ticks what is mended in the tickets of the rounds and opens one ticket for what is new. Needs gh
Programs are only read. Looking and telling are apart: who reads the code cannot write to GitHub.
Exit code: 0 - all were looked at, 2 - some were not."""
import datetime, hashlib, json, os, pathlib, re, shutil, subprocess, sys, tempfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import conform

TITLE, LABEL, ROUND = 'Требования и ответы программ', 'patrol', 'прогон'
FAMILY = json.loads((conform.GARDEN / 'docs/family.json').read_text('utf-8'))
MONTH = 40  # Credits of Copilot for all programs together. A round that has begun to read a program finishes it.
SPENT = []  # What Copilot has cost in this run.
CREDITS = 30  # At most for one program; Copilot takes no smaller limit. The monthly allowance belongs to the author.
DIFF = '.garden-diff.patch'
DONE = 'сделано'
REPLY = re.compile(r'^/ответ (\S+/\S+) ([a-z, -]+): (в работе|сделано|исключение|не касается)[ ,.]*(.*?)\r?$', re.M)
STATUS = '<br>**Статус:** '
BLOB = 'https://github.com/IavnFGV/busy-garden/blob/main/'


def run(*words, text=None, **more):
    done = subprocess.run(words, input=text, capture_output=True, text=True, encoding='utf-8', errors='replace', **more)
    if words[0] == 'copilot':
        print(done.stderr.strip()[-400:], file=sys.stderr)
        SPENT.extend(float(cost) for cost in re.findall(r'AI Credits\s+([\d.]+)', done.stderr))
    if done.returncode: raise RuntimeError(f'{" ".join(words[:2])}: {(done.stderr or done.stdout).strip()[-300:]}')
    return done.stdout.strip()


def asked(rows):
    """What can be judged by reading the code: the rest is for eyes and measuring."""
    whole = {name: how for name, _, _, how in conform.rules()}
    return [row for row in rows if row[1] in (conform.NO, conform.EXCUSED) or row[1] in (conform.LOOK, conform.SAID) and ('код' in whole[row[0]] or row[0] in conform.CHECKS)]


def task(folder, rows, before, declined=(), only=None, new=()):
    """What Copilot is asked. The rules themselves it reads from the garden. only: just these rules, the code is the same.
    new: with a diff at hand, the rules it does not know yet."""
    ask = [f'- {name}: {demand} Скрипт: {state}. {note}' for name, state, note, demand in asked(rows) if only is None or name in only]
    if only is not None: part = '\nКод с прошлого раза не менялся, новые или изменились только эти требования. Проверь их по всей программе.\n'
    elif (pathlib.Path(folder) / DIFF).is_file():
        part = f'\nС прошлого раза в программе изменилось то, что лежит в {DIFF}. Начни с него: какие требования эти правки могли сломать. Остальной код читай, когда он нужен, чтобы понять правку или перепроверить найденное раньше.'
        part += (f' Требования {", ".join(new)} новые или изменились: их проверь по всей программе.' if new else '') + '\n'
    else: part = ''
    known = '\n'.join(f'- {one["rule"]}, {one["where"]}: {one["why"]}' for one in before) or '- ничего'
    no = '\n'.join(f'- {one["rule"]}, {one["where"]}: {one["why"]}' for one in declined) or '- ничего'
    return f'''Ты проверяешь программу в текущей папке по правилам семьи программ «Деловой сад». Сам сад лежит в {conform.GARDEN.as_posix()}: сначала прочитай там style/rules.md, при нужде style/look.md, style/words.md, style/motion.md, docs/wpf.md, docs/support.md. Папка сада внутри программы пустая, это нормально.

Скрипт уже прошёл по программе, но он ищет только по словам. Зайди в код, README и документы программы, прочитай и рассуди сам. Правила, о которых нужно судить:
{chr(10).join(ask)}
{part}
Чего от тебя ждут:
{(conform.GARDEN / 'docs/reviewer.md').read_text('utf-8').split(chr(10), 2)[2]}
«Исключение» и «ответ» в словах скрипта написала сама программа: проверь, правда ли это.

Уже в работе, молчи об этом:
{chr(10).join(f'- {name}: {note}' for name, state, note, _ in rows if state == conform.WORK) or '- ничего'}

Программа говорит, что сделала это. Проверь по коду и ответь про каждое: "fixed" или "broken". Промолчал – спросим снова:
{chr(10).join(f'- {name}: {note}' for name, state, note, _ in rows if state == conform.SAID and note.startswith(DONE)) or '- ничего'}

В прошлый раз ты нашёл:
{known}
Ответь про каждую: осталась – повтори с тем же rule, исправлена – verdict "fixed" и место, где это видно. Промолчал – считается, что осталась.

Человек проверил и отклонил. Не повторяй, пока причина верна:
{no}

В конце ответа дай один блок ```json со списком, пустой список тоже годится. verdict: broken – нарушение, fixed – было и исправлено, unsure – не уверен, script-wrong – скрипт ошибся. whose: чей код виноват, программы или общий код сада.
[{{"rule": "имя правила", "verdict": "broken, fixed, unsure или script-wrong", "whose": "program или garden", "where": "путь/файл:строка", "why": "одно-два простых предложения по-русски: что сейчас и что нужно"}}]'''


def placed(where, folder):
    """The first place that is there: one answer may name several. None: none is."""
    for part in re.split(r'[,;]\s*', where.replace('\\', '/').replace('`', '')):
        place = re.fullmatch(r'([^:]+?)(?::(\d+)(?:-\d+)?)?', part.strip())
        if not place: continue
        file = (pathlib.Path(folder) / place[1]).resolve()
        if not file.is_relative_to(pathlib.Path(folder).resolve()) or not file.is_file(): continue
        if not place[2] or int(place[2]) <= len(file.read_text('utf-8', errors='replace').splitlines()): return part.strip()


def judged(answer, folder):
    """Only what names a known rule and a file that is there: a model may invent both. What is dropped is told in the log."""
    blocks = re.findall(r'```json\s*(.*?)```', answer, re.S)
    if not blocks: raise ValueError('в ответе нет списка')
    names, kept = {name for name, *_ in conform.rules()}, []
    given = json.loads(blocks[-1])
    for one in given:
        rule, verdict, where, why = (str(one.get(key, '')).strip() for key in ('rule', 'verdict', 'where', 'why'))
        if verdict not in ('broken', 'fixed', 'unsure', 'script-wrong') or rule not in names or not why or not (place := placed(where, folder)): continue
        kept.append({'rule': rule, 'verdict': verdict, 'where': place, 'why': why[:400]} | ({'whose': 'garden'} if one.get('whose') == 'garden' else {}))
    for one in given:
        if not any(one.get('rule') == good['rule'] and one.get('verdict') == good['verdict'] for good in kept): print('Not taken:', json.dumps(one, ensure_ascii=False)[:300], file=sys.stderr)
    return kept


def read(folder, rows, before, declined=(), only=None, new=()):
    answer = run('copilot', '-p', task(folder, rows, before, declined, only, new), '--no-ask-user', '--disable-builtin-mcps', '--no-custom-instructions', '--no-auto-update',
                 '--available-tools=view,grep,glob', f'--add-dir={conform.GARDEN}', f'--max-ai-credits={CREDITS}', cwd=folder, timeout=900)
    return [one for one in judged(answer, folder) if not one['where'].startswith(DIFF)]


def merged(old, said):
    """Silence mends nothing: what was found stays until the reader says otherwise about the same rule."""
    told = {one['rule'] for one in said}
    return [one for one in old if one['verdict'] == 'broken' and one['rule'] not in told] + [one for one in said if one['verdict'] != 'fixed']


def silent(rows, new, said):
    """«Сделано» needs a plain answer: the claims that have not got one."""
    told = {one['rule'] for one in said if one['verdict'] in ('fixed', 'broken')}
    return [name for name, state, note, _ in rows if state == conform.SAID and note.startswith(DONE) and name in new and name not in told]


def answers(folder, rows, old, reader, declined, marks, fresh, **how):
    """Among many rules a model forgets some, so the claims without an answer are asked about once more, alone.
    Without an answer again the rule stays unread and waits for the next round."""
    said = [one for one in reader(folder, rows, old, declined, **how) if one['rule'] in marks]
    if left := silent(rows, fresh, said):
        pathlib.Path(folder, DIFF).unlink(missing_ok=True)
        try: said = [one for one in said if one['rule'] not in left] + [one for one in reader(folder, rows, [one for one in old if one['rule'] in left], declined, only=left) if one['rule'] in left]
        except Exception as error: print(f'Asked again without an answer: {error}'[:300], file=sys.stderr)  # The first answer is good all the same.
    for name in silent(rows, fresh, said): marks.pop(name, None)
    return said


def mark(row):
    _, state, note, demand = row
    return hashlib.sha256(f'{demand}{note if state in (conform.SAID, conform.EXCUSED) else ""}'.encode()).hexdigest()[:8]


def reading(folder, commit, rows, before, reader, declined):
    """Spends the allowance only on what is new: the diff of the program and the requirements that have changed. None: nothing is."""
    marks = {row[0]: mark(row) for row in asked(rows)}
    was, found = before.get('marks'), before.get('found', [])
    new = sorted(name for name in marks if was is None or was.get(name) != marks[name])
    if was is not None and before.get('commit') == commit:
        kept = [one for one in found if one['rule'] in marks and one['rule'] not in new]
        if new:
            old = [one for one in found if one['rule'] in new]
            kept += merged(old, [one for one in answers(folder, rows, old, reader, declined, marks, new, only=new) if one['rule'] in new])
        return {'commit': commit, 'marks': marks, 'found': kept}
    diff = ''
    if was is not None and conform.git(folder, 'cat-file', '-t', before['commit']) == 'commit': diff = conform.git(folder, 'diff', before['commit'], commit)
    file = pathlib.Path(folder, DIFF)
    if 0 < len(diff) < 200_000: file.write_text(diff, 'utf-8')  # A bigger one is as good as reading everything anew.
    old = [one for one in found if one['rule'] in marks]
    try: said = answers(folder, rows, old, reader, declined, marks, new, new=new if diff else ())
    finally: file.unlink(missing_ok=True)
    return {'commit': commit, 'marks': marks, 'found': merged(old, said)}


def led(name):
    """Is the main ticket of a problem open."""
    repo, number = conform.TICKET.match(name).groups()
    return json.loads(run('gh', 'api', f'repos/{repo}/issues/{number}'))['state'] == 'open'


def understood(text):
    """What the replies of one comment say, and the lines that are not clear."""
    said, names = {}, {name for name, *_ in conform.rules()}
    good = 0
    for repo, rules, word, rest in REPLY.findall(text):
        rules = [name.strip() for name in rules.split(',')]
        main = conform.TICKET.match(rest)
        day = re.match(r'(\d{2}\.\d{2}\.\d{4})[ ,.]*(.*)', rest)
        if word in (conform.WORK, DONE): fits = main and main[1] in (repo, 'IavnFGV/busy-garden')
        else: fits = day and day[2]
        if not fits or set(rules) - names or repo not in {one['repo'] for one in FAMILY}: continue
        good += 1
        for name in rules:
            said[f'{repo} {name}'] = {'word': word, 'main': main[0], 'why': rest[main.end():].strip(' .,')} if word in (conform.WORK, DONE) else {'word': word, 'why': f'{day[2]} ({day[1]})'}
    return said, len(re.findall(r'^/ответ\b', text, re.M)) - good


def replies():
    """What the programs have written in the reports, open and closed; the last word counts. The repository is open to all: only the owner is heard."""
    found = json.loads(run('gh', 'issue', 'list', '--repo', 'IavnFGV/busy-garden', '--label', ROUND, '--state', 'all', '--json', 'comments', '--limit', '200'))
    said = {}
    for one in sorted((one for report in found for one in report['comments'] if one['authorAssociation'] == 'OWNER'), key=lambda one: one['createdAt']):
        said |= understood(one['body'])[0]
    return said


def followed(rows, said, state_of):
    """What is in work stays silent. «Сделано» is only a claim: the check decides, and where it cannot see, the author does.
    Also: the words for the report and what Copilot has to confirm."""
    after, status, claimed, unknown, known = [], {}, [], set(), {}
    whole = {name: how for name, _, _, how in conform.rules()}
    for name, state, note, demand in rows:
        reply = said.get(name)
        if reply and state in (conform.NO, conform.LOOK, conform.SAID):
            word, main = reply['word'], reply.get('main')
            if word == conform.WORK:
                if main not in known:
                    try: known[main] = state_of(main)
                    except Exception: known[main] = True; unknown.add(main)
                state, status[name] = conform.WORK, f'в работе, {main}' if known[main] else f'{main} закрыт, а итога здесь нет'
            elif word != DONE: state, note = word, reply['why']
            elif state == conform.NO: status[name] = f'сделано, {main}, но проверка не согласна'
            elif 'код' in whole[name] or name in conform.CHECKS:
                state, note = conform.SAID, f'{DONE}, {main}. {reply["why"]}'
                claimed.append(name)
            elif state != conform.SAID: state, status[name] = conform.WORK, f'сделано, {main}; по коду не проверить, решает автор'
        after.append((name, state, note, demand))
    return after, status, claimed, sorted(unknown)


def look(folder, old, reader=None, declined=(), common=False, said=None, state_of=led):
    rows, strange = conform.report(conform.Program(folder, common))
    rows, status, claimed, unknown = followed(rows, said or {}, state_of)
    commit = conform.git(folder, 'rev-parse', '--short', 'HEAD')
    seen = {'commit': commit, 'states': {name: state for name, state, *_ in rows}, 'broken': {name: note for name, state, note, _ in rows if state == conform.NO},
            'excused': {name: note for name, state, note, _ in rows if state == conform.EXCUSED}, 'strange': strange, 'unknown': unknown, 'read': old.get('read'),
            'work': [name for name, state, *_ in rows if state == conform.WORK], 'status': status}
    if reader:
        try: seen['read'] = reading(folder, commit, rows, old.get('read') or {}, reader, declined)
        except Exception as error: seen['unread'] = f'{type(error).__name__}: {error}'[:300]
    # A claim that Copilot has not read yet is not a «да».
    was = (seen['read'] or {}).get('marks') or {}
    seen['waits'] = [name for name in claimed if was.get(name) != mark(next(row for row in rows if row[0] == name))]
    refused = {one['rule'] for one in doubts(seen)}
    for name in claimed:
        if name in refused or name in seen['waits']: status[name] = f'сделано, {said[name]["main"]}, ' + ('ждёт проверки' if name in seen['waits'] else 'но проверка не согласна')
    return seen


def doubts(got): return [one for one in (got.get('read') or {}).get('found', []) if one['verdict'] == 'broken' and one['rule'] not in (got.get('work') or ())]


def standing(got, rule):
    """One word for the page. What the check sees goes before what the program says."""
    state = got.get('states', {}).get(rule)
    if state is None: return 'не проверено'
    if rule in (got.get('work') or ()): return got['status'][rule]
    if state == conform.NO or any(one['rule'] == rule for one in doubts(got)): return '**нет**'
    if rule in (got.get('waits') or ()): return got['status'][rule]
    return {conform.LOOK: 'нет ответа', conform.SAID: 'да', conform.EXCUSED: 'исключение', conform.SKIP: '–'}.get(state, state)


def open_items(repo, got):
    """What is to be mended or answered: the name it is known by in tickets, and the words."""
    items = {}
    for name, note in got['broken'].items(): items[f'{repo} {name} no'] = f'`{name}`: {cell(note)[:400]}'
    for one in doubts(got):
        key = f'{repo} {one["rule"]} no'
        items[key] = f'{items[key]}<br>Copilot: {cell(one["where"])}: {cell(one["why"])}' if key in items else said(one)[2:] + ' (Copilot)'
    for name in got.get('states', {}):
        if standing(got, name) == 'нет ответа': items[f'{repo} {name} ask'] = f'Нет ответа: `{name}`'
    return items


def remembered(body):
    found = re.search(r'<!-- state (.*?) -->', body or '', re.S)
    return json.loads(found[1]) if found else {}


def cell(text): return re.sub(r'\s+', ' ', text).replace('|', '/').replace('<', '‹').replace('>', '›').replace('@', '@\u200b')
def said(one): return f'- `{one["rule"]}`, {cell(one["where"])}: {cell(one["why"])}' + (' Чинить в саду.' if one.get('whose') == 'garden' else '')


LINE = re.compile(r'^- \[([ xX])\] (.*<!-- item (\S+ \S+ (?:no|ask)) -->)\r?$', re.M)


def ticket(seen, known):
    """What no open ticket tells about yet. Empty: nothing new."""
    lines, count = [], 0
    for one in FAMILY:
        new = {key: words for key, words in open_items(one['repo'], seen[one['repo']]).items() if key not in known} if 'failed' not in seen[one['repo']] else {}
        if not new: continue
        count += len(new)
        lines += ['', f'## {one["name"]}', f'[{one["repo"]}](https://github.com/{one["repo"]}), `{seen[one["repo"]]["commit"]}`', '', *(f'- [ ] {words} <!-- item {key} -->' for key, words in new.items() if key.endswith(' no'))]
        ask = [f'- [ ] {words} <!-- item {key} -->' for key, words in new.items() if key.endswith(' ask')]
        if ask: lines += ['', f'<details><summary>Нет ответа: {len(ask)}</summary>', '', *ask, '', '</details>']
    head = f'Прогон завершён, нового: {count}. Программа отвечает комментарием здесь, форма и порядок – [requirements.md]({BLOB}docs/requirements.md#отчёт). Статус и галочки ставит скрипт, руками не править. Галочка – проверка согласна: исправлено или исключение принято.'
    return count, '\n'.join([head, *lines]) + '\n' if count else ''


def lined(box, words, key, status):
    words = words.split(STATUS)[0].split(' <!-- item ')[0]
    return f'- [{box}] {words}{STATUS + cell(status) if status else ""} <!-- item {key} -->'


def ticked(body, seen):
    """The same report as it stands now: a tick is only for what is accepted. A program that was not looked at keeps its lines."""
    looked = {repo: open_items(repo, got) for repo, got in seen.items() if 'failed' not in got}
    def line(found):
        repo, rule, _ = found[3].split()
        if repo not in looked: return found[0]
        got = seen[repo]
        waits = rule in (got.get('work') or ()) or rule in (got.get('waits') or ())
        done = found[1] != ' ' if waits else found[3] not in looked[repo]
        return lined('x' if done else ' ', found[2], found[3], '' if done else (got.get('status') or {}).get(rule))
    return LINE.sub(line, body)


def note(number, comment):
    """A new reply is seen in the reports at once, before any check."""
    said, unclear = understood(comment)
    if unclear: run('gh', 'issue', 'comment', number, '--body', f'Не понял строк: {unclear}. Форма – [requirements.md]({BLOB}docs/requirements.md#отчёт). Проверить имена требований, ссылку на главный тикет, день и причину исключения.')
    if not said: return False
    def line(found):
        reply = said.get(' '.join(found[3].split()[:2]))
        if not reply or found[1] != ' ': return found[0]
        return lined(' ', found[2], found[3], f'в работе, {reply["main"]}' if reply['word'] == conform.WORK else f'{reply["word"]}{", " + reply["main"] if "main" in reply else ""}, ждёт проверки')
    for one in json.loads(run('gh', 'issue', 'list', '--label', ROUND, '--state', 'open', '--json', 'number,body', '--limit', '200')):
        body = LINE.sub(line, one['body'])
        if body != one['body']: run('gh', 'issue', 'edit', str(one['number']), '--body-file', '-', text=body)
    return any(reply['word'] != conform.WORK for reply in said.values())


def matrix(seen):
    head = [one['name'] for one in FAMILY]
    lines = ['', f'| Требование | {" | ".join(head)} |', '| --- |' + ' --- |' * len(head)]
    return lines + [f'| `{name}` | ' + ' | '.join(standing(seen[one['repo']], name) for one in FAMILY) + ' |' for name, *_ in conform.rules()]


def when_month(): return datetime.date.today().strftime('%Y-%m')


def page(seen, when, version):
    lines = [f'Проверено {when} по правилам Делового сада {version}. Эту страницу ведёт `scripts/patrol.py`, руками не править.', '',
             f'Что значит каждое требование – [style/rules.md]({BLOB}style/rules.md). Ответы программ – [docs/answers]({BLOB}docs/answers), порядок – [requirements.md]({BLOB}docs/requirements.md). Новое приходит отдельным тикетом с меткой `{ROUND}`.', '',
             '**нет** – проверка видит нарушение, что бы ни говорила программа. «нет ответа» – проверка сама увидеть не может, а программа не сказала. «–» – требование не для неё. «в работе» – проблему ведёт главный тикет в программе, прогон о ней молчит.', *matrix(seen), '',
             f'Copilot читает код по понедельникам. В этом месяце потрачено {spent(seen, when_month()):.0f} из {MONTH} единиц.']
    for one in FAMILY:
        got = seen[one['repo']]
        lines += ['', f'## {one["name"]}', '']
        if 'failed' in got: lines += [f'**Не удалось проверить:** {cell(got["failed"])}', '']
        if 'broken' not in got: continue
        lines.append(f'[{one["repo"]}](https://github.com/{one["repo"]}), `{got["commit"]}`.' + (f' Задача: {one["repo"]}#{one["task"]}.' if 'task' in one else ''))
        if got['broken']: lines += ['', '| Правило | Что видит скрипт |', '| --- | --- |', *(f'| `{name}` | {cell(note)} |' for name, note in got['broken'].items())]
        else: lines += ['', 'Всё, что видит скрипт, в порядке.']
        found = (got.get('read') or {}).get('found')
        if found is not None:
            broken = [said(f) for f in found if f['verdict'] == 'broken']
            unsure = [said(f) for f in found if f['verdict'] == 'unsure']
            wrong = [said(f) for f in found if f['verdict'] == 'script-wrong']
            lines += ['', f'**Copilot прочитал код** `{got["read"].get("commit") or got["read"].get("key", "").split(" ")[0]}`. Он может ошибаться, проверить перед правкой:', *(broken or ['- нарушений сверх скрипта не нашёл'])]
            if unsure: lines += ['', 'Не уверен, посмотреть самим:', *unsure]
            if wrong: lines += ['', 'Скрипт, по его мнению, ошибся:', *wrong]
        if got.get('unknown'): lines += ['', 'Не удалось узнать, открыты ли: ' + ', '.join(got['unknown'])]
        if got.get('unread'): lines += ['', f'В этот раз Copilot код не прочитал: {cell(got["unread"])}']
        if got['excused']: lines += ['', 'Объяснено:', *(f'- `{name}`: {cell(note)}' for name, note in got['excused'].items())]
        if got['strange']: lines += ['', 'В `docs/garden.md` программы названы правила, которых нет: ' + cell(', '.join(got['strange']))]
    state = json.dumps({repo: {key: got.get(key) for key in ('commit', 'states', 'broken', 'excused', 'strange', 'read', 'work', 'waits', 'status', 'spent')} for repo, got in seen.items() if 'broken' in got}, ensure_ascii=False)
    return '\n'.join(lines) + f'\n\n<!-- state {state.replace("--", "- -")} -->\n'


def issue():
    found = json.loads(run('gh', 'issue', 'list', '--label', LABEL, '--state', 'all', '--json', 'number,body,state', '--limit', '1'))
    return found[0] if found else None


def spent(seen, month):
    """The credits of this month, as the page remembers them."""
    return sum(got['spent'][1] for got in seen.values() if (got.get('spent') or [''])[0] == month)


def around(old, reader):
    seen, said, month = {}, replies(), when_month()
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        for one in FAMILY:
            repo = one['repo']
            place = pathlib.Path(folder, repo.split('/')[1])
            before = old.get(repo, {})
            over = reader and spent(old | seen, month) >= MONTH
            SPENT.clear()
            try:
                run('git', 'clone', '-q', '--filter=blob:none', f'https://github.com/{repo}', str(place))
                seen[repo] = look(place, before, None if over else reader, one.get('declined', []), one.get('common', False),
                                  {key.split()[1]: reply for key, reply in said.items() if key.split()[0] == repo})
                if over: seen[repo]['unread'] = f'предел на месяц, {MONTH} единиц, исчерпан'
            except Exception as error: seen[repo] = before | {'failed': f'{type(error).__name__}: {error}'}  # One program does not stop the round.
            seen[repo]['spent'] = [month, round(spent({repo: before}, month) + sum(SPENT), 2)]
    return seen


def tell(seen):
    now, today = issue(), datetime.date.today().strftime('%d.%m.%Y')
    tickets = json.loads(run('gh', 'issue', 'list', '--label', ROUND, '--state', 'open', '--json', 'number,body', '--limit', '200'))
    known, closed = set(), []
    for one in tickets:
        body, number = ticked(one['body'], seen), str(one['number'])
        boxes = LINE.findall(body)
        known |= {key for box, _, key in boxes if box == ' '}
        if body != one['body']: run('gh', 'issue', 'edit', number, '--body-file', '-', text=body)
        if boxes and all(box != ' ' for box, *_ in boxes):
            run('gh', 'issue', 'close', number, '--comment', 'Прогон проверил: всё из этого отчёта исправлено или принято как исключение.')
            closed.append(number)
    count, body = ticket(seen, known)
    if count:
        run('gh', 'label', 'create', ROUND, '--force', '--color', 'B3541E', '--description', 'Что нового нашёл прогон')
        made = run('gh', 'issue', 'create', '--title', f'Прогон {today}: нового – {count}', '--label', ROUND, '--body-file', '-', text=body)
    # The page goes last: if anything above fails, the next round tells it again.
    body = page(seen, today, conform.git(conform.GARDEN, 'describe', '--tags', '--always'))
    if not now:
        run('gh', 'label', 'create', LABEL, '--force', '--color', '00716B', '--description', 'Требования и ответы программ')
        run('gh', 'issue', 'create', '--title', TITLE, '--label', LABEL, '--body-file', '-', text=body)
    else:
        if now['state'] == 'CLOSED': run('gh', 'issue', 'reopen', str(now['number']))
        run('gh', 'issue', 'edit', str(now['number']), '--title', TITLE, '--body-file', '-', text=body)
    return (f'новое: {made}' if count else 'ничего нового') + (f'; закрыто: {", ".join(closed)}' if closed else '')


def main():
    conform.agree()
    mode, file = sys.argv[1:] if len(sys.argv) == 3 else (None, None)
    if mode == '--note':
        print('look' if note(file, os.environ['REPLY']) else 'noted')
        return 0
    if mode == '--tell':
        seen = json.loads(pathlib.Path(file).read_text('utf-8'))
        print(tell(seen))
    else:
        before = issue() if mode == '--look' and os.environ.get('GH_REPO') else None
        seen = around(remembered(before['body']) if before else {}, read if mode == '--look' and os.environ.get('COPILOT') == 'yes' and shutil.which('copilot') else None)
        if mode == '--look': pathlib.Path(file).write_text(json.dumps(seen, ensure_ascii=False), 'utf-8')
        print(page(seen, 'сегодня', 'здесь').split('<!-- state')[0])
        print(ticket(seen, set())[1])
    failed = {repo: got['failed'] for repo, got in seen.items() if 'failed' in got}
    for repo, why in failed.items(): print(f'{repo}: {why}', file=sys.stderr)
    return 2 if failed and mode != '--look' else 0


if __name__ == '__main__': sys.exit(main())
