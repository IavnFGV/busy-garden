"""Makes data/fonts/BusyGardenPetal.ttf, the letters of names: Onest SemiBold with the corners cut like a petal. The rules are in style/look.md.
Needs scripts/petal-requirements.txt, best in a venv outside the repository. --check: the font in the repository is the one this script gives."""
import io, math, pathlib, sys

import pathops
from fontTools import subset
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

fonts = pathlib.Path(__file__).resolve().parent.parent / 'data' / 'fonts'
target = fonts / 'BusyGardenPetal.ttf'
FAMILY, VERSION, WEIGHT = 'Busy Garden Petal', '1.000', 600
RUSSIAN, LATIN = 'АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ', 'ABCDEFGHIJKLMNOPQRSTUVWXYZ'
PLAIN = ' \u00a0–-·()«»+/'  # Kept as they are in Onest.
LETTERS = RUSSIAN + RUSSIAN.lower() + LATIN + LATIN.lower() + '0123456789.,:;!?&' + PLAIN
CUT = 118      # The longest cut along a side, of 1000 in the em; a stem is about as wide.
SHORTEST = 45  # A side shorter than this is the notch between a stem and its bowl: a cut would leave a bump.
POINTED = 'MМ'  # The point in the middle of these stays.


def middle(a, b, t=.5): return tuple(x + (y - x) * t for x, y in zip(a, b))
def length(side): return math.dist(side[0], side[-1])


def direction(a, b):
    far = math.dist(a, b) or 1
    return (b[0] - a[0]) / far, (b[1] - a[1]) / far


def contours(path):
    """Closed contours of sides: two points are a line, three are a curve."""
    found = []
    for verb, points in path.segments:
        if verb == 'moveTo':
            at = start = points[0]
            found.append([])
        elif verb == 'lineTo':
            if points[0] != at: found[-1].append([at, points[0]])
            at = points[0]
        elif verb == 'qCurveTo':
            for i, control in enumerate(points[:-1]):
                end = points[-1] if i == len(points) - 2 else middle(control, points[i + 1])
                found[-1].append([at, control, end])
                at = end
        elif at != start:
            found[-1].append([at, start])
    return [contour for contour in found if contour]


def split(side, t):
    if len(side) == 2:
        point = middle(*side, t)
        return [side[0], point], [point, side[1]]
    a, b = middle(side[0], side[1], t), middle(side[1], side[2], t)
    point = middle(a, b, t)
    return [side[0], a, point], [point, b, side[2]]


def wanted(before, after):
    """How deep to cut the corner between two sides, 0 for a corner that stays."""
    u, v = direction(*before[-2:]), direction(*after[:2])
    turn, out = u[0] * v[1] - u[1] * v[0], (u[0] - v[0], u[1] - v[1])
    # Only outer corners, only the upper right and the lower left ones.
    if turn < .35 or out[0] * out[1] < .05 or min(length(before), length(after)) < SHORTEST: return 0
    along = u[0] * v[0] + u[1] * v[1]
    return CUT * (1 - .6 * max(0, along))  # A blunt corner of a slanting stroke gets less, or the stroke grows thin.


def petal(contour, keep):
    count = len(contour)
    want = [0 if keep(contour[i][0]) else wanted(contour[i - 1], contour[i]) for i in range(count)]
    cut = [min(want[i], length(contour[i - 1]) * (.49 if want[i - 1] else 1), length(contour[i]) * (.49 if want[(i + 1) % count] else 1)) for i in range(count)]
    left = []
    for i, side in enumerate(contour):
        whole, end = length(side), cut[(i + 1) % count]
        if cut[i]: side = split(side, min(1, cut[i] / whole))[1]
        if end: side = split(side, max(0, 1 - end / length(side)) if length(side) else 0)[0]
        left.append(side)
    made = []
    for i, side in enumerate(left):
        made.append(side)
        after = (i + 1) % count
        if cut[after]:
            start, corner, end = side[-1], contour[after][0], left[after][0]
            a, b = middle(start, corner, .586), middle(end, corner, .586)
            made += [[start, a, middle(a, b)], [middle(a, b), b, end]]
    return [side for side in made if length(side) >= 1]


def draw(glyphs, name, letter):
    path = pathops.Path()
    glyphs[name].draw(path.getPen(glyphSet=glyphs))
    path.simplify(fix_winding=True, keep_starting_points=False)
    if letter not in PLAIN:
        low, high = path.bounds[1], path.bounds[3]
        keep = lambda point: letter in POINTED and low + 1 < point[1] < high - 1
        made = pathops.Path()
        pen = made.getPen()
        for contour in contours(path):
            sides = petal(contour, keep)
            pen.moveTo(sides[0][0])
            for side in sides: pen.lineTo(side[1]) if len(side) == 2 else pen.qCurveTo(*side[1:])
            pen.closePath()
        clean = pathops.Path(made)
        clean.simplify(fix_winding=True)
        assert abs(abs(clean.area) - abs(made.area)) < 30, f'{letter}: the outline crosses itself'
        path = made
    pen = TTGlyphPen(None)
    path.draw(pen)
    return pen.glyph()


def build():
    font = instantiateVariableFont(TTFont(fonts / 'Onest.ttf', recalcTimestamp=False), {'wght': WEIGHT})
    names, glyphs = font.getBestCmap(), font.getGlyphSet()
    for name, glyph in {names[ord(c)]: draw(glyphs, names[ord(c)], c) for c in LETTERS}.items():
        font['glyf'][name] = glyph
        glyph.recalcBounds(font['glyf'])
        font['hmtx'][name] = font['hmtx'][name][0], getattr(glyph, 'xMin', 0)  # The widths and the pairs are those of Onest.
    options = subset.Options(hinting=False, layout_features=['kern'], name_IDs=[0, 13, 14], notdef_outline=True)
    cutter = subset.Subsetter(options)
    cutter.populate(text=LETTERS)
    cutter.subset(font)
    post = 'BusyGardenPetal-Regular'
    for number, text in {1: FAMILY, 2: 'Regular', 3: f'{VERSION};{post}', 4: FAMILY, 5: f'Version {VERSION}', 6: post,
                         10: 'Onest SemiBold with the corners cut like a petal, for names of programs.'}.items():
        font['name'].setName(text, number, 3, 1, 0x409)
    font['OS/2'].usWeightClass = WEIGHT
    font['OS/2'].fsSelection = 0xC0  # Regular, and the line is as high as in Onest.
    font['head'].macStyle = 0
    font['head'].fontRevision = float(VERSION)
    file = io.BytesIO()
    font.save(file)
    return file.getvalue()


made = build()
if '--check' in sys.argv:
    old, new = TTFont(target), TTFont(io.BytesIO(made))
    tables = lambda font: {tag: font.getTableData(tag) for tag in font.keys() if tag not in ('head', 'GlyphOrder')}
    assert tables(old) == tables(new), 'BusyGardenPetal.ttf is old: run python scripts/petal.py'
else:
    target.write_bytes(made)
    print(target.name, len(made))
