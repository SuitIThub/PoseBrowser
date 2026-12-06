import os, sys
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = r'H:\Dateien\Dokumente\Repos\PoseBrowser\src\PoseBrowser\Help\img'
FONT = r'C:\Windows\Fonts\bahnschrift.ttf'
# raw shots: hb/ next to this script, or the promo source folder (HB_SRC)
SRC = os.environ.get('HB_SRC', r'D:\Honey Select\BepInEx\_promo\_source')
def load(p):
    q = os.path.join(HERE, p)
    return Image.open(q if os.path.exists(q) else os.path.join(SRC, p)).convert('RGB')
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
if 'save' in what:
    # gallery column: bar from the plain shot (button not dimmed), below it the open save dialog; the seam is the
    # gap between bar and tiles
    X0, X1, Y0, YS, Y1 = 402, 1165, 96, 154, 760
    bar = load('hb/bar.png').crop((X0, Y0, X1, YS))
    dlg = load('hb/save_dialog.png').crop((X0, YS, X1, Y1))
    im = Image.new('RGB', (X1 - X0, Y1 - Y0)); im.paste(bar, (0, 0)); im.paste(dlg, (0, YS - Y0))
    save(mark(im, [(861 - 34 - X0, 137 - Y0), (965 - X0, 667 - Y0), (1012 - X0, 720 - Y0)]), 'save_pose.jpg')

WIN = (166, 92, 1510, 1268)  # Pose Browser window in the raw shots of 2026-12-06 (measured by pixel difference)
def window(p):
    im = load(p).crop(WIN)
    # the "Update 6.1.0" badge only showed because the running DLL was older than the latest release
    d = ImageDraw.Draw(im)
    for y in range(4, 32):  # row by row from the empty header left of it (the header has a gradient)
        d.line((1128, y, 1232, y), fill=im.getpixel((1010, y)))
    return im
if 'overview' in what:
    im = window('hb/overview.png')
    save(mark(im, [(12, 17), (186, 17), (1180, 17), (150, 437), (500, 46), (618, 540), (1173, 200)], 34), 'overview.jpg')
if 'gallery' in what:
    im = window('hb/multi.png')
    save(mark(im, [(337, 220), (395, 46), (755, 17), (828, 17), (930, 17), (1180, 78)], 34), 'gallery.jpg')
