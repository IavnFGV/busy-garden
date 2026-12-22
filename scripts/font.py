"""Makes data/fonts/PalisadnikRays.ttf from data/letters.json. Needs scripts/font-requirements.txt, best in a venv outside the repository.
--check: the font in the repository is the one these letters give."""
import io, json, pathlib, sys

import pathops
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

data = pathlib.Path(__file__).resolve().parent.parent / 'data'
target = data / 'fonts' / 'PalisadnikRays.ttf'
letters = json.loads((data / 'letters.json').read_text('utf-8'))
UNIT = 45  # of 1000 in the em: the capitals with their round ends are 720 high
FLOOR = letters['base'] + letters['stroke'] / 2  # the round ends of the rays stand on the baseline


def strokes(lines):
    """Lines that go on from each other's ends are one stroke."""
    chains = []
    for line in lines:
        points = line['points']
        if chains and chains[-1][-1][-1] == points[0]:
            chains[-1].append(points)
        else:
            chains.append([points])
    return chains


def draw(glyph):
    outline = pathops.Path()
    for chain in strokes(glyph['lines']):
        at = lambda p: ((p[0] + glyph['sides'][0]) * UNIT, (FLOOR - p[1]) * UNIT)
        path = pathops.Path()
        path.moveTo(*at(chain[0][0]))
        for points in chain:
            if len(points) == 2: path.lineTo(*at(points[1]))
            else: path.quadTo(*at(points[1]), *at(points[2]))
        path.stroke(letters['stroke'] * UNIT, pathops.LineCap.ROUND_CAP, pathops.LineJoin.ROUND_JOIN, 4)
        path.convertConicsToQuads(.25)
        path.simplify(fix_winding=True, keep_starting_points=False)
        outline.addPath(path)
    pen = TTGlyphPen(None)
    outline.draw(Cu2QuPen(pen, 1, reverse_direction=True))
    return pen.glyph()


def build():
    name = lambda char: f'uni{ord(char):04X}'
    glyphs = letters['glyphs']
    order = ['.notdef', 'space'] + [name(c) for c in glyphs]
    font = FontBuilder(1000, isTTF=True)
    font.setupGlyphOrder(order)
    cmap = {0x20: 'space', 0xA0: 'space'} | {ord(c): name(c) for c in glyphs} | {ord(c): name(to) for c, to in letters['same'].items()}
    font.setupCharacterMap(cmap)
    box = {'sides': [1, 1], 'lines': [{'points': [[0, 0], [8, 0]]}, {'points': [[8, 0], [8, 14]]}, {'points': [[8, 14], [0, 14]]}, {'points': [[0, 14], [0, 0]]}]}
    font.setupGlyf({'.notdef': draw(box), 'space': TTGlyphPen(None).glyph()} | {name(c): draw(g) for c, g in glyphs.items()})
    wide = {'.notdef': 10, 'space': letters['space']} | {name(c): g['width'] + sum(g['sides']) for c, g in glyphs.items()}
    font.setupHorizontalMetrics({g: (round(w * UNIT), font.font['glyf'][g].xMin if hasattr(font.font['glyf'][g], 'xMin') else 0) for g, w in wide.items()})
    font.setupHorizontalHeader(ascent=950, descent=-250)
    version = letters['version']
    font.setupNameTable({
        'copyright': 'Copyright 2026 Ivan Drozda (https://github.com/IavnFGV/palisadnik)',
        'familyName': letters['family'], 'styleName': 'Regular', 'uniqueFontIdentifier': f"{version};PalisadnikRays",
        'fullName': letters['family'], 'psName': 'PalisadnikRays-Regular', 'version': f'Version {version}', 'designer': 'Ivan Drozda',
        'licenseDescription': 'This Font Software is licensed under the SIL Open Font License, Version 1.1.',
        'licenseInfoURL': 'https://openfontlicense.org'})
    small, cap = ((letters['base'] - letters[k] + letters['stroke']) * UNIT for k in ('small', 'cap'))
    font.setupOS2(sTypoAscender=950, sTypoDescender=-250, sTypoLineGap=0, usWinAscent=950, usWinDescent=250, sxHeight=small, sCapHeight=cap,
                  usWeightClass=600, fsType=0, fsSelection=0x40, achVendID='PLSD')
    font.setupPost(underlinePosition=-120, underlineThickness=letters['stroke'] * UNIT)
    font.updateHead(fontRevision=float(version), created=3849465600, modified=3849465600)  # fixed, so that the same letters give the same file
    font.font.recalcTimestamp = False
    pairs = [f"pos {name(k['first'])} {name(c)} {round(k['by'] * UNIT)};" for k in letters['kerning'] for c in k['second']]
    addOpenTypeFeaturesFromString(font.font, 'languagesystem DFLT dflt; languagesystem latn dflt; languagesystem cyrl dflt;\n'
                                  'feature kern {\n' + '\n'.join(pairs) + '\n} kern;')
    file = io.BytesIO()
    font.save(file)
    return file.getvalue()


made = build()
if '--check' in sys.argv:
    old, new = TTFont(target), TTFont(io.BytesIO(made))
    tables = lambda font: {tag: font.getTableData(tag) for tag in font.keys() if tag not in ('head', 'GlyphOrder')}
    assert tables(old) == tables(new), 'PalisadnikRays.ttf is old: run python scripts/font.py'
else:
    target.write_bytes(made)
    print(target.name, len(made))
