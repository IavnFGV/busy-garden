"""Goes round the programs of docs/family.json: conform.py checks what a script can, then Copilot reads the code and judges the rest.
python -X utf8 scripts/patrol.py                 only prints, without Copilot
python -X utf8 scripts/patrol.py --look <file>   looks, with Copilot when it is installed, and keeps what is seen in the file
python -X utf8 scripts/patrol.py --tell <file>   writes the page of answers, ticks what is mended in the tickets of the rounds and opens one ticket for what is new. Needs gh
Programs are only read. Looking and telling are apart: who reads the code cannot write to GitHub.
Exit code: 0 - all were looked at, 2 - some were not."""
import datetime, hashlib, json, os, pathlib, re, shutil, subprocess, sys, tempfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import conform

TITLE, LABEL, ROUND = 'Требования и ответы программ', 'patrol', 'прогон'
FAMILY = json.loads((conform.GARDEN / 'docs/family.json').read_text('utf-8'))
CREDITS = 30  # At most for one program; Copilot takes no smaller limit. The monthly allowance belongs to the author.
DIFF = '.garden-diff.patch'
BROKEN, DONE = 'нарушено: ', ' закрыт: сделано'
BLOB = 'https://github.com/IavnFGV/busy-garden/blob/main/'


def run(*words, text=None, **more):
    done = subprocess.run(words, input=text, capture_output=True, text=True, encoding='utf-8', errors='replace', **more)
    if words[0] == 'copilot': print(done.stderr.strip()[-400:], file=sys.stderr)  # What it has cost.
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

Главный тикет закрыт как сделанный. Проверь по коду и ответь про каждое: "fixed" или "broken". Промолчал – спросим снова:
{chr(10).join(f'- {name}: {note}' for name, state, note, _ in rows if state == conform.SAID and note.endswith(DONE)) or '- ничего'}

В прошлый раз ты нашёл:
{known}
Ответь про каждую: осталась – повтори с тем же rule, исправлена – verdict "fixed" и место, где это видно. Промолчал – считается, что осталась.

Человек проверил и отклонил. Не повторяй, пока причина верна:
{no}

В конце ответа дай один блок ```json со списком, пустой список тоже годится. verdict: broken – нарушение, fixed – было и исправлено, unsure – не уверен, script-wrong – скрипт ошибся. whose: чей код виноват, программы или общий код сада.
[{{"rule": "имя правила", "verdict": "broken, fixed, unsure или script-wrong", "whose": "program или garden", "where": "путь/файл:строка", "why": "одно-два простых предложения по-русски: что сейчас и что нужно"}}]'''


def judged(answer, folder):
    """Only what names a known rule and a file that is there: a model may invent both."""
    blocks = re.findall(r'```json\s*(.*?)```', answer, re.S)
    if not blocks: raise ValueError('в ответе нет списка')
    names, kept = {name for name, *_ in conform.rules()}, []
    for one in json.loads(blocks[-1]):
        rule, verdict, where, why = (str(one.get(key, '')).strip() for key in ('rule', 'verdict', 'where', 'why'))
        place = re.fullmatch(r'([^:]+?)(?::(\d+)(?:-\d+)?)?', where.replace('\\', '/'))
        if verdict not in ('broken', 'fixed', 'unsure', 'script-wrong') or rule not in names or not why or not place: continue
        file = (pathlib.Path(folder) / place[1]).resolve()
        if not file.is_relative_to(pathlib.Path(folder).resolve()) or not file.is_file(): continue
        if place[2] and int(place[2]) > len(file.read_text('utf-8', errors='replace').splitlines()): continue
        kept.append({'rule': rule, 'verdict': verdict, 'where': where.replace('\\', '/'), 'why': why[:400]} | ({'whose': 'garden'} if one.get('whose') == 'garden' else {}))
    return kept


def read(folder, rows, before, declined=(), only=None, new=()):
    answer = run('copilot', '-p', task(folder, rows, before, declined, only, new), '--no-ask-user', '--disable-builtin-mcps', '--no-custom-instructions', '--no-auto-update',
                 '--available-tools=view,grep,glob', f'--add-dir={conform.GARDEN}', f'--max-ai-credits={CREDITS}', cwd=folder, timeout=900)
    return [one for one in judged(answer, folder) if not one['where'].startswith(DIFF)]


def merged(old, said):
    """Silence mends nothing: what was found stays until the reader says otherwise about the same rule."""
    told = {one['rule'] for one in said}
    return [one for one in old if one['verdict'] == 'broken' and one['rule'] not in told] + [one for one in said if one['verdict'] != 'fixed']


def answered(rows, marks, new, said):
    """A closed ticket needs a plain answer. Without one the rule stays unread, so it is asked again the next time."""
    told = {one['rule'] for one in said if one['verdict'] in ('fixed', 'broken')}
    for name, state, note, _ in rows:
        if state == conform.SAID and note.endswith(DONE) and name in new and name not in told: marks.pop(name, None)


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
            said = [one for one in reader(folder, rows, old, declined, only=new) if one['rule'] in new]
            kept += merged(old, said)
            answered(rows, marks, new, said)
        return {'commit': commit, 'marks': marks, 'found': kept}
    diff = ''
    if was is not None and conform.git(folder, 'cat-file', '-t', before['commit']) == 'commit': diff = conform.git(folder, 'diff', before['commit'], commit)
    file = pathlib.Path(folder, DIFF)
    if 0 < len(diff) < 200_000: file.write_text(diff, 'utf-8')  # A bigger one is as good as reading everything anew.
    old = [one for one in found if one['rule'] in marks]
    try: said = [one for one in reader(folder, rows, old, declined, new=new if diff else ()) if one['rule'] in marks]
    finally: file.unlink(missing_ok=True)
    found = merged(old, said)
    answered(rows, marks, new, said)
    return {'commit': commit, 'marks': marks, 'found': found}


def led(name):
    """How the main ticket of a problem stands: open, completed, not_planned or duplicate."""
    repo, number = conform.TICKET.match(name).groups()
    got = json.loads(run('gh', 'api', f'repos/{repo}/issues/{number}'))
    return 'open' if got['state'] == 'open' else got.get('state_reason') or 'completed'


def followed(rows, state_of):
    """What is in work stays silent while its main ticket is open. A closed one is a claim, and the check has the last word. Also: what is claimed."""
    known, after, claimed, unknown = {}, [], [], []
    for name, state, note, demand in rows:
        if state == conform.WORK:
            main, sees = conform.TICKET.match(note)[0], note.split('. Сейчас: ', 1)[1]
            if main not in known:
                try: known[main] = state_of(main)
                except Exception: known[main] = None
            if known[main] is None: unknown.append(main)
            elif known[main] in ('not_planned', 'duplicate'):
                state, note = conform.NO, f'{main} закрыт без работы, а в ответах причины нет: записать её или главный тикет; {sees}'
            elif known[main] != 'open':
                broken = sees.startswith(BROKEN)
                state, note = (conform.NO, f'{main} закрыт, а проблема осталась: {sees[len(BROKEN):]}') if broken else (conform.SAID, main + DONE)
                if not broken: claimed.append(name)
        after.append((name, state, note, demand))
    return after, claimed, sorted(set(unknown))


def look(folder, old, reader=None, declined=(), common=False, state_of=led):
    rows, strange = conform.report(conform.Program(folder, common))
    rows, claimed, unknown = followed(rows, state_of)
    commit = conform.git(folder, 'rev-parse', '--short', 'HEAD')
    seen = {'commit': commit, 'states': {name: state for name, state, *_ in rows}, 'broken': {name: note for name, state, note, _ in rows if state == conform.NO},
            'excused': {name: note for name, state, note, _ in rows if state == conform.EXCUSED}, 'strange': strange, 'unknown': unknown, 'claimed': claimed, 'read': old.get('read'),
            'work': {name: conform.TICKET.match(note)[0] for name, state, note, _ in rows if state == conform.WORK}}
    if reader:
        try: seen['read'] = reading(folder, commit, rows, old.get('read') or {}, reader, declined)
        except Exception as error: seen['unread'] = f'{type(error).__name__}: {error}'[:300]
    # A claim that Copilot has not read yet is not a «да».
    told = {name for name, *_ in asked(rows)}
    was = (seen['read'] or {}).get('marks') or {}
    seen['waits'] = [name for name in claimed if name in told and was.get(name) != mark(next(row for row in rows if row[0] == name))]
    return seen


def doubts(got): return [one for one in (got.get('read') or {}).get('found', []) if one['verdict'] == 'broken' and one['rule'] not in got.get('work', {})]


def standing(got, rule):
    """One word for the page. What the check sees goes before what the program says."""
    state = got.get('states', {}).get(rule)
    if state is None: return 'не проверено'
    if rule in got.get('work', {}): return f'в работе {got["work"][rule]}'
    if state == conform.NO or any(one['rule'] == rule for one in doubts(got)): return '**нет**'
    if rule in got.get('waits', []): return 'тикет закрыт, сверить'
    return {conform.LOOK: 'нет ответа', conform.SAID: 'да', conform.EXCUSED: 'исключение', conform.SKIP: '–'}.get(state, state)


def open_items(repo, got):
    """What is to be mended or answered: the name it is known by in tickets, and the words."""
    items = {}
    for name, note in got['broken'].items(): items[f'{repo} {name} no'] = f'`{name}`: {cell(note)[:400]}'
    for one in doubts(got):
        key = f'{repo} {one["rule"]} no'
        items[key] = f'{items[key]}<br>Copilot: {cell(one["where"])}: {cell(one["why"])}' if key in items else said(one)[2:] + ' (Copilot)'
        if one['rule'] in got.get('claimed', []): items[key] += '<br>Тикет закрыт, а проблема осталась.'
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
    head = f'Прогон завершён, нового: {count}. Каждой проблеме – главный тикет в программе, ссылка на него – в `docs/answers`. Порядок – [requirements.md]({BLOB}docs/requirements.md). Галочку ставит следующий прогон: у пункта есть главный тикет или ответ, либо он исправлен.'
    return count, '\n'.join([head, *lines]) + '\n' if count else ''


def ticked(body, seen):
    """The same ticket with what is mended now. A program that was not looked at keeps its lines."""
    looked = {repo: open_items(repo, got) for repo, got in seen.items() if 'failed' not in got}
    def line(found):
        repo = found[3].split()[0]
        done = found[1] != ' ' if repo not in looked else found[3] not in looked[repo]
        return f'- [{"x" if done else " "}] {found[2]}'
    return LINE.sub(line, body)


def matrix(seen):
    head = [one['name'] for one in FAMILY]
    lines = ['', f'| Требование | {" | ".join(head)} |', '| --- |' + ' --- |' * len(head)]
    return lines + [f'| `{name}` | ' + ' | '.join(standing(seen[one['repo']], name) for one in FAMILY) + ' |' for name, *_ in conform.rules()]


def page(seen, when, version):
    lines = [f'Проверено {when} по правилам Делового сада {version}. Эту страницу ведёт `scripts/patrol.py`, руками не править.', '',
             f'Что значит каждое требование – [style/rules.md]({BLOB}style/rules.md). Ответы программ – [docs/answers]({BLOB}docs/answers), порядок – [requirements.md]({BLOB}docs/requirements.md). Новое приходит отдельным тикетом с меткой `{ROUND}`.', '',
             '**нет** – проверка видит нарушение, что бы ни говорила программа. «нет ответа» – проверка сама увидеть не может, а программа не сказала. «–» – требование не для неё. «в работе» – проблему ведёт главный тикет в программе, прогон о ней молчит, пока он открыт.', *matrix(seen)]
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
    state = json.dumps({repo: {key: got.get(key) for key in ('commit', 'states', 'broken', 'excused', 'strange', 'read', 'work', 'waits', 'claimed')} for repo, got in seen.items() if 'broken' in got}, ensure_ascii=False)
    return '\n'.join(lines) + f'\n\n<!-- state {state.replace("--", "- -")} -->\n'


def issue():
    found = json.loads(run('gh', 'issue', 'list', '--label', LABEL, '--state', 'all', '--json', 'number,body,state', '--limit', '1'))
    return found[0] if found else None


def around(old, reader):
    seen = {}
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        for one in FAMILY:
            repo = one['repo']
            place = pathlib.Path(folder, repo.split('/')[1])
            try:
                run('git', 'clone', '-q', '--filter=blob:none', f'https://github.com/{repo}', str(place))
                seen[repo] = look(place, old.get(repo, {}), reader, one.get('declined', []), one.get('common', False))
            except Exception as error: seen[repo] = old.get(repo, {}) | {'failed': f'{type(error).__name__}: {error}'}  # One program does not stop the round.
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
            run('gh', 'issue', 'close', number, '--comment', 'Прогон проверил: у всего из этого тикета есть главный тикет или ответ, либо оно исправлено.')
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
    if mode == '--tell':
        seen = json.loads(pathlib.Path(file).read_text('utf-8'))
        print(tell(seen))
    else:
        before = issue() if mode == '--look' and os.environ.get('GH_REPO') else None
        seen = around(remembered(before['body']) if before else {}, read if mode == '--look' and shutil.which('copilot') else None)
        if mode == '--look': pathlib.Path(file).write_text(json.dumps(seen, ensure_ascii=False), 'utf-8')
        print(page(seen, 'сегодня', 'здесь').split('<!-- state')[0])
        print(ticket(seen, set())[1])
    failed = {repo: got['failed'] for repo, got in seen.items() if 'failed' in got}
    for repo, why in failed.items(): print(f'{repo}: {why}', file=sys.stderr)
    return 2 if failed and mode != '--look' else 0


if __name__ == '__main__': sys.exit(main())
