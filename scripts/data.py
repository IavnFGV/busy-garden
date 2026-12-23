"""Writes data/data.js from the JSON files of data/, for pages that are opened as files and cannot fetch."""
import json, pathlib, sys

data = pathlib.Path(__file__).resolve().parent.parent / 'data'
read = lambda file: json.loads(file.read_text('utf-8'))
whole = {name: read(data / f'{name}.json') for name in ('colors', 'timings', 'type', 'icons', 'motion')}
whole['flowers'] = {file.stem: read(file) for file in sorted((data / 'flowers').glob('*.json'))}
for name, flower in whole['flowers'].items():
    assert flower['id'] == name, f"flowers/{name}.json: id is {flower['id']}"
ids = [icon['id'] for icon in whole['icons']['icons']]
assert len(ids) == len(set(ids)), 'icons.json: an id is there twice'
for icon in whole['icons']['icons']:
    assert icon['class'] in ('program', 'object', 'action', 'frame') and icon['name'], f"icons.json, {icon['id']}: class or name"
    assert len(icon.get('rays', range(49))) == 49 and sum(bool(line.get('hero')) for line in icon.get('lines', [{'hero': True}])) == 1, f"icons.json, {icon['id']}: one hero"
body = '// Made by scripts/data.py from the JSON files.\nwindow.DATA = ' + json.dumps(whole, ensure_ascii=False, separators=(',', ':')) + ';\n'
if '--check' in sys.argv:
    assert (data / 'data.js').read_text('utf-8') == body, 'data.js is old: run python scripts/data.py'
else:
    (data / 'data.js').write_text(body, 'utf-8', newline='\n')
