# Draws the 16x16 pixel icons with simple geometry (so edges stay straight and symmetric)
# and writes them to icons.txt. Codes: . transparent, # outline, w paper, l light, m mid grey,
# o accent, + light accent, - dark accent.
import math, sys

ICONS = []

class G:
    def __init__(self):
        self.p = [['.'] * 16 for _ in range(16)]
    def px(self, x, y, c):
        if 0 <= x < 16 and 0 <= y < 16:
            self.p[y][x] = c
    def rect(self, x0, y0, x1, y1, fill, line='#'):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                edge = x in (x0, x1) or y in (y0, y1)
                if edge and line:
                    self.px(x, y, line)
                elif fill:
                    self.px(x, y, fill)
    def fill(self, x0, y0, x1, y1, c):
        self.rect(x0, y0, x1, y1, c, c)
    def h(self, x0, x1, y, c='#'):
        for x in range(x0, x1 + 1):
            self.px(x, y, c)
    def v(self, x, y0, y1, c='#'):
        for y in range(y0, y1 + 1):
            self.px(x, y, c)
    def disc(self, cx, cy, r, fill, line='#'):
        # pixel circle: centre between pixels when cx/cy end in .5
        inside = lambda x, y: (x - cx) ** 2 + (y - cy) ** 2 <= r * r
        for y in range(16):
            for x in range(16):
                if inside(x + .5, y + .5):
                    edge = not all(inside(x + .5 + dx, y + .5 + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                    self.px(x, y, line if edge and line else fill)
    def row(self, y, text):
        for x, c in enumerate(text):
            self.px(x, y, c)
    def rows(self):
        return [''.join(r) for r in self.p]

def icon(name, category, accent):
    def wrap(f):
        g = G()
        f(g)
        ICONS.append((name, category, accent, g.rows()))
        return f
    return wrap

SLATE, STEEL, TAN, SAGE, ROSE, BUTTER, LILAC = '#56616B', '#8B9DAB', '#B9AA91', '#87998B', '#A1817F', '#E8D48A', '#B9A2C8'

# ---------------- study ----------------
@icon('book', 'study', STEEL)
def _(g):
    g.rect(2, 1, 12, 12, 'o')             # cover
    g.h(3, 11, 2, '+')                     # top light edge
    g.v(3, 2, 11, '+')
    g.rect(5, 4, 9, 6, 'w')                # label
    g.h(6, 8, 5, 'l')
    g.rect(3, 12, 13, 14, 'w')             # pages under the cover
    g.v(13, 2, 13, '#')
    g.v(12, 2, 11, '#')
    g.px(12, 1, '#'); g.px(13, 1, '.')
    g.fill(4, 13, 12, 13, 'w')
    g.h(4, 12, 13, 'l')

@icon('pencil', 'study', BUTTER)
def _(g):
    # Lies at 45 degrees: s = x + y runs across it, t = x - y along it (eraser top right, point bottom left).
    # The shape is filled first; its border becomes the outline, so the outline has no gaps.
    def part(x, y):
        s, t = x + y, x - y
        if not -11 <= t <= 11:
            return None
        d = abs(s - 15)
        if t <= -4:                                        # sharpened wood, the lead at the very end
            if d > (t + 11) * 0.5 + 0.01:
                return None
            return 'm' if t <= -9 else 'w'
        if d > 3:
            return None
        if t >= 8:
            return 'l'                                     # eraser
        if t >= 6:
            return 'm'                                     # metal band
        return {-2: '+', -1: '+', 0: 'o', 1: 'o', 2: '-'}.get(s - 15, 'o')
    cells = {(x, y): part(x, y) for y in range(16) for x in range(16)}
    for (x, y), c in cells.items():
        if c is None:
            continue
        border = any(cells.get((x + dx, y + dy)) is None for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        g.px(x, y, '#' if border else c)

@icon('cap', 'study', STEEL)
def _(g):
    g.row(2, '.......##.......')
    g.row(3, '.....##oo##.....')
    g.row(4, '...##oo++oo##...')
    g.row(5, '.##oooo++oooo##.')
    g.row(6, '#oooooooooooooo#')
    g.row(7, '.##oooooooooo##.')
    g.row(8, '...##oooooo##.l.')
    g.row(9, '...#-##oo##-#.l.')
    g.row(10, '...#oo-##-oo#.l.')
    g.row(11, '...#oooooooo#.l.')
    g.row(12, '....#oooooo#.###')
    g.row(13, '.....######..#l#')
    g.row(14, '.............###')

@icon('bulb', 'study', BUTTER)
def _(g):
    g.disc(8, 6.5, 5.6, 'o')
    g.px(5, 4, '+'); g.px(6, 3, '+'); g.px(5, 5, '+'); g.px(6, 4, 'w')
    g.rect(5, 11, 10, 14, 'l')
    g.h(6, 9, 12, '#'); g.h(6, 9, 13, 'm')
    g.h(6, 9, 15, '#')
    g.fill(6, 10, 9, 10, 'o'); g.px(5, 10, '#'); g.px(10, 10, '#')

@icon('magnifier', 'study', STEEL)
def _(g):
    # round lens with a glint, handle down to the right
    g.disc(6.5, 6.5, 5.6, 'w')
    g.px(4, 4, '+'); g.px(5, 3, '+'); g.px(3, 5, '+'); g.px(4, 3, '+'); g.px(3, 4, '+')
    for y in range(16):
        for x in range(16):
            s, t = x - y, x + y
            if 21 <= t <= 28 and -2 <= s <= 2:
                g.px(x, y, '#' if abs(s) == 2 or t == 28 else ('o' if s >= 0 else '+'))

@icon('question', 'study', STEEL)
def _(g):
    g.disc(8, 8, 7, 'o')
    for y, r in enumerate(['..wwww..',
                           '.ww..ww.',
                           '.....ww.',
                           '....ww..',
                           '...ww...',
                           '...ww...',
                           '........',
                           '...ww...',
                           '...ww...']):
        for x, c in enumerate(r):
            if c == 'w':
                g.px(x + 4, y + 3, 'w')
    g.px(4, 3, '+'); g.px(3, 4, '+')

# ---------------- words ----------------
@icon('note', 'words', STEEL)
def _(g):
    g.rect(3, 1, 12, 14, 'w')
    for y in (4, 6, 8, 10):
        g.h(5, 10 if y != 10 else 8, y, 'l')
    g.fill(4, 12, 11, 13, 'w')
    g.rect(9, 11, 12, 14, 'o')                  # coloured corner tab
    g.fill(10, 12, 11, 13, '+')

@icon('speech', 'words', STEEL)
def _(g):
    g.rect(1, 2, 14, 10, 'w')
    g.h(3, 12, 4, 'l'); g.h(3, 10, 6, 'l'); g.h(3, 8, 8, 'l')
    g.px(4, 10, 'w'); g.px(5, 10, 'w')
    g.px(4, 11, '#'); g.px(5, 11, 'w'); g.px(6, 11, '#')
    g.px(4, 12, '#'); g.px(5, 12, '#')
    g.v(1, 2, 2, '#')
    g.fill(13, 3, 13, 9, 'o')                   # accent stripe on the right

@icon('letter', 'words', STEEL)
def _(g):
    g.rect(1, 1, 14, 14, 'w')
    # capital A
    g.v(4, 5, 11, '#'); g.v(8, 5, 11, '#'); g.h(5, 7, 4, '#'); g.h(5, 7, 8, '#')
    g.fill(5, 5, 7, 7, 'o'); g.fill(5, 9, 7, 11, 'w')
    # small a
    g.h(10, 12, 7, '#'); g.v(12, 8, 11, '#'); g.h(10, 11, 9, '#'); g.px(10, 10, '#'); g.h(10, 12, 11, '#')
    g.h(2, 13, 13, 'l')

# ---------------- language ----------------
@icon('globe', 'language', SAGE)
def _(g):
    # light grey-blue sea, sage land: the Americas on the left, Europe and Africa on the right
    g.disc(8, 8, 7, 'l')
    land = ['................',
            '................',
            '......ooo.......',
            '....ooooo...oo..',
            '...oooooo..oooo.',
            '...ooooo...oooo.',
            '....ooo....ooo..',
            '.....oo....oooo.',
            '......oo...ooooo',
            '......ooo...ooo.',
            '.......ooo..oo..',
            '.......oo...o...',
            '.......o........',
            '................']
    for y, r in enumerate(land):
        for x, c in enumerate(r):
            if c == 'o' and g.p[y][x] == 'l':
                g.px(x, y, 'o')
    g.px(4, 3, 'w'); g.px(3, 4, 'w'); g.px(5, 2, 'w')

@icon('chat', 'language', STEEL)
def _(g):
    g.rect(0, 1, 9, 7, 'w')
    g.h(2, 7, 3, 'l'); g.h(2, 5, 5, 'l')
    g.px(2, 8, '#'); g.px(3, 8, '#'); g.px(2, 7, 'w')
    g.rect(6, 6, 15, 12, 'o')
    g.h(8, 13, 8, '+'); g.h(8, 11, 10, '+')
    g.px(13, 13, '#'); g.px(12, 13, '#'); g.px(13, 12, 'o')

@icon('flag', 'language', ROSE)
def _(g):
    g.v(2, 1, 14, '#'); g.v(3, 1, 14, 'l'); g.v(4, 1, 14, '#')
    g.h(1, 5, 15, '#')
    g.rect(4, 2, 13, 8, 'o')
    g.fill(5, 3, 7, 4, '+')

# ---------------- computer ----------------
@icon('monitor', 'computer', STEEL)
def _(g):
    g.rect(1, 1, 14, 11, 'l')
    g.rect(3, 3, 12, 9, 'o')
    g.px(4, 4, '+'); g.px(5, 4, '+'); g.px(4, 5, '+')
    g.rect(6, 11, 9, 13, 'l')
    g.rect(4, 13, 11, 14, 'l')

@icon('window', 'computer', STEEL)
def _(g):
    g.rect(0, 1, 15, 14, 'w')
    g.fill(1, 2, 14, 4, 'o')
    g.h(0, 15, 5, '#')
    g.px(13, 3, 'w'); g.px(11, 3, 'w')
    g.h(2, 8, 7, 'l'); g.h(2, 11, 9, 'l'); g.h(2, 6, 11, 'l')

@icon('terminal', 'computer', SLATE)
def _(g):
    g.rect(0, 1, 15, 14, 'o')
    g.fill(1, 2, 14, 3, 'l'); g.h(0, 15, 4, '#')
    g.px(3, 7, 'w'); g.px(4, 8, 'w'); g.px(3, 9, 'w')
    g.h(6, 10, 9, 'w')

@icon('floppy', 'computer', STEEL)
def _(g):
    g.rect(1, 1, 14, 14, 'o')
    g.px(14, 1, '.'); g.px(13, 1, '#'); g.px(14, 2, '#')
    g.rect(4, 1, 11, 6, 'l')
    g.fill(8, 2, 9, 5, 'o')                    # shutter window
    g.rect(3, 9, 12, 14, 'w')
    g.h(5, 10, 11, 'l')

# ---------------- security ----------------
@icon('lock', 'security', TAN)
def _(g):
    g.rect(4, 1, 11, 8, None)
    g.px(4, 1, '.'); g.px(11, 1, '.')
    g.rect(5, 2, 10, 7, None, 'l')
    g.rect(2, 7, 13, 14, 'o')
    g.fill(3, 8, 12, 8, '+')
    g.fill(7, 10, 8, 11, '#'); g.v(7, 12, 12, '#')

@icon('key', 'security', TAN)
def _(g):
    g.disc(4, 8, 4, 'o')                         # bow
    g.fill(3, 7, 4, 8, '#')                      # hole
    g.px(2, 6, '+'); g.px(3, 5, '+')
    g.rect(7, 6, 15, 9, 'o')                     # shaft
    g.h(8, 14, 7, '+')
    g.px(7, 7, 'o'); g.px(7, 8, 'o')             # joins the bow
    g.rect(10, 9, 11, 11, 'o'); g.rect(13, 9, 14, 12, 'o')   # teeth
    for x in (10, 11, 13, 14):
        g.px(x, 9, 'o')
    g.px(10, 9, '#'); g.px(13, 9, '#')

@icon('shield', 'security', STEEL)
def _(g):
    for y in range(1, 15):
        if y <= 8:
            x0, x1 = 2, 13
        else:
            k = y - 8
            x0, x1 = 2 + k, 13 - k
        g.h(x0, x1, y, 'o')
        g.px(x0, y, '#'); g.px(x1, y, '#')
    g.h(2, 13, 1, '#')
    g.fill(3, 2, 7, 8, '+')
    for y in range(9, 14):
        k = y - 8
        g.h(3 + k, 7, y, '+')

@icon('eye', 'security', SAGE)
def _(g):
    for x in range(16):
        d = abs(x - 7.5)
        top = int(round(4 + (d / 7.5) ** 2 * 3.5))
        bot = 15 - top
        g.v(x, top, bot, 'w')
        g.px(x, top, '#'); g.px(x, bot, '#')
    g.disc(8, 8, 3.2, 'o')
    g.fill(7, 7, 8, 8, '#')
    g.px(6, 6, '+')

@icon('bug', 'security', SAGE)
def _(g):
    g.disc(8, 9.5, 4.8, 'o')
    g.v(8, 6, 14, '#')
    g.rect(5, 3, 10, 6, 'l')
    for (y, dx) in ((7, 0), (10, 0), (13, -1)):
        g.h(1, 3 + dx, y, '#'); g.h(12 - dx, 14, y, '#')
    g.px(5, 1, '#'); g.px(6, 2, '#'); g.px(10, 1, '#'); g.px(9, 2, '#')
    g.px(6, 9, '+'); g.px(10, 9, '+'); g.px(6, 11, '+'); g.px(10, 11, '+')

# ---------------- time ----------------
@icon('clock', 'time', STEEL)
def _(g):
    g.disc(8, 8, 7, 'o')
    g.disc(8, 8, 5.6, 'w', 'w')
    g.px(7, 3, 'l'); g.px(8, 3, 'l'); g.px(7, 12, 'l'); g.px(8, 12, 'l')
    g.px(3, 7, 'l'); g.px(3, 8, 'l'); g.px(12, 7, 'l'); g.px(12, 8, 'l')
    g.v(7, 4, 8, '#'); g.h(7, 10, 8, '#')

@icon('hourglass', 'time', TAN)
def _(g):
    g.rect(2, 1, 13, 2, 'o'); g.rect(2, 13, 13, 14, 'o')
    for y in range(3, 13):
        k = min(y - 3, 12 - y)
        x0, x1 = 3 + k, 12 - k
        g.h(x0, x1, y, 'w'); g.px(x0, y, '#'); g.px(x1, y, '#')
    g.h(5, 10, 4, '+'); g.h(6, 9, 5, '+')
    g.px(7, 8, '+'); g.px(8, 8, '+')
    g.h(5, 10, 11, '+'); g.h(6, 9, 10, '+')

@icon('calendar', 'time', ROSE)
def _(g):
    g.rect(1, 2, 14, 14, 'w')
    g.fill(2, 3, 13, 5, 'o')
    g.h(1, 14, 6, '#')
    g.v(4, 1, 3, '#'); g.v(11, 1, 3, '#')
    for y in (8, 10, 12):
        for x in (3, 5, 7, 9, 11):
            g.px(x, y, 'l')
    g.px(9, 10, 'o'); g.px(10, 10, 'o')

# ---------------- places ----------------
@icon('house', 'places', ROSE)
def _(g):
    for y in range(1, 8):
        x0, x1 = 8 - y, 7 + y
        g.h(x0, x1, y, 'o'); g.px(x0, y, '#'); g.px(x1, y, '#')
    g.h(1, 14, 7, '#')
    g.rect(2, 7, 13, 14, 'w')
    g.rect(4, 9, 6, 11, 'l')
    g.rect(9, 9, 11, 14, 'o')
    g.px(10, 1, '.')

@icon('pin', 'places', ROSE)
def _(g):
    g.disc(8, 6, 5.2, 'o')
    for y in range(10, 15):                      # the point
        k = y - 9
        x0, x1 = 3 + k, 12 - k
        if x0 > x1:
            break
        g.h(x0, x1, y, 'o')
        g.px(x0, y, '#'); g.px(x1, y, '#')
    g.disc(8, 6, 2.2, 'w')
    g.px(5, 3, '+'); g.px(4, 4, '+')

# ---------------- emotions ----------------
@icon('heart', 'emotions', ROSE)
def _(g):
    g.row(0, '................')
    g.row(1, '................')
    g.row(2, '..####....####..')
    g.row(3, '.#oooo#..#oooo#.')
    g.row(4, '#o++ooo##oooooo#')
    g.row(5, '#o+oooooooooooo#')
    g.row(6, '#oooooooooooooo#')
    g.row(7, '.#oooooooooooo#.')
    g.row(8, '..#oooooooooo#..')
    g.row(9, '...#oooooooo#...')
    g.row(10, '....#oooooo#....')
    g.row(11, '.....#oooo#.....')
    g.row(12, '......#oo#......')
    g.row(13, '.......##.......')
    g.row(14, '................')
    g.row(15, '................')

@icon('star', 'emotions', TAN)
def _(g):
    g.row(0, '................')
    g.row(1, '.......##.......')
    g.row(2, '......#oo#......')
    g.row(3, '......#oo#......')
    g.row(4, '.....#oooo#.....')
    g.row(5, '######o++o######')
    g.row(6, '#oooooo++oooooo#')
    g.row(7, '.#oooooooooooo#.')
    g.row(8, '..#oooooooooo#..')
    g.row(9, '...#oooooooo#...')
    g.row(10, '...#oooooooo#...')
    g.row(11, '..#oooo##oooo#..')
    g.row(12, '..#ooo#..#ooo#..')
    g.row(13, '.#oo##....##oo#.')
    g.row(14, '.###........###.')
    g.row(15, '................')

@icon('smile', 'emotions', BUTTER)
def _(g):
    g.disc(8, 8, 7, 'o')
    g.fill(5, 5, 5, 6, '#'); g.fill(10, 5, 10, 6, '#')
    g.px(4, 9, '#'); g.px(11, 9, '#'); g.px(5, 10, '#'); g.px(10, 10, '#'); g.h(6, 9, 11, '#')
    g.px(4, 3, '+'); g.px(3, 4, '+')

with open(sys.argv[1], 'w', encoding='utf-8') as out:
    out.write('# Pixel icons, 16x16, in the style of the app\'s own toolbar icons:\n')
    out.write('# a 1 px slate outline, warm paper and grey-blue fills, one soft accent colour.\n')
    out.write('# Generated by art/design.py; legend: . transparent  # outline  w paper  l light grey-blue\n')
    out.write('#   m mid grey  o accent  + light accent  - dark accent\n')
    for name, category, accent, rows in ICONS:
        out.write('\n%s %s %s\n' % (name, category, accent))
        out.write('\n'.join(rows) + '\n')
print(len(ICONS), 'icons')
