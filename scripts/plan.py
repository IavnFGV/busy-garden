"""Writes the table of steps in docs/plan.md and docs/plan.js for the map from docs/plan.json."""
import json, pathlib, sys

docs = pathlib.Path(__file__).resolve().parent.parent / 'docs'
steps = json.loads((docs / 'plan.json').read_text('utf-8'))
names = {'done': 'готово', 'work': 'в работе', 'review': 'на проверке', 'wait': 'ждёт'}
seen = set()
for step in steps:
    assert step['state'] in names, f"step {step['n']}: unknown state {step['state']}"
    assert set(step['after']) <= seen, f"step {step['n']} depends on a later step"
    if step['state'] != 'wait':
        late = [n for n in step['after'] if steps[n]['state'] != 'done']
        assert not late, f"step {step['n']} has begun before {late}"
    seen.add(step['n'])
rows = ['| № | Шаг | Что | Кто | После | Состояние |', '| --- | --- | --- | --- | --- | --- |']
rows += [f"| {s['n']} | {s['title']} | {s['what']} | {s['who']} | {', '.join(map(str, s['after'])) or '—'} | {names[s['state']]} |" for s in steps]
text = (docs / 'plan.md').read_text('utf-8')
head, rest = text.split('<!-- steps -->\n', 1)
tail = rest.split('<!-- /steps -->', 1)[1]
made = {'plan.md': head + '<!-- steps -->\n' + '\n'.join(rows) + '\n<!-- /steps -->' + tail,
        'plan.js': '// Made by scripts/plan.py from plan.json.\nwindow.PLAN = ' + json.dumps(steps, ensure_ascii=False, indent=1) + ';\n'}
for name, body in made.items():
    file = docs / name
    if '--check' in sys.argv:
        assert file.exists() and file.read_text('utf-8') == body, f'{name} is old: run python scripts/plan.py'
    else:
        file.write_text(body, 'utf-8', newline='\n')
