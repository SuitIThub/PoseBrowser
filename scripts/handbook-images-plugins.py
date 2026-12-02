import os, sys
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = r'H:\Dateien\Dokumente\Repos\PoseBrowser\src\PoseBrowser\Help\img'
FONT = r'C:\Windows\Fonts\bahnschrift.ttf'
def load(p): return Image.open(os.path.join(HERE, p)).convert('RGB')
def mark(im, markers, size=28):
    d = ImageDraw.Draw(im); f = ImageFont.truetype(FONT, int(size * 0.62))
    for n, (x, y) in enumerate(markers, 1):
        r = size / 2
        d.ellipse((x - r - 3, y - r - 3, x + r + 3, y + r + 3), fill=(255, 255, 255))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(214, 30, 40))
        t = str(n); w = d.textlength(t, font=f)
        d.text((x - w / 2, y - size * 0.36), t, font=f, fill=(255, 255, 255))
    return im
def save(im, name, maxw=1400):
    if im.width > maxw: im = im.resize((maxw, round(im.height * maxw / im.width)), Image.LANCZOS)
    im.save(os.path.join(OUT, name), 'JPEG', quality=82, optimize=True)
    print(name, im.size, os.path.getsize(os.path.join(OUT, name)) // 1024, 'KB')
what = sys.argv[1:]
if 'plugins' in what:
    im = load('hb/tab_plugins.png').crop((1655, 70, 2000, 630))
    save(mark(im, [(228, 84), (170, 162), (215, 201), (210, 288), (228, 420)]), 'plugins.jpg')
if 'history' in what:
    im = load('hb/tab_history3.png').crop((1655, 70, 2000, 700))
    save(im, 'history.jpg')
    save(im.crop((0, 0, 345, 180)), 'stash.jpg')
if 'settings' in what:
    for i in (1, 3):
        save(load('hb/settings%d.png' % i).crop((925, 376, 1365, 1016)), 'settings%d.jpg' % i)
if 'radial' in what:
    im = load('hb/ring3.png').crop((1830, 470, 2630, 1030))
    save(im, 'radial.jpg', 1000)
