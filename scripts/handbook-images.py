import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = r'H:\Dateien\Dokumente\Repos\HS2-Sandbox-PoseBrowserNext\src\PoseBrowser\Help\img'
os.makedirs(OUT, exist_ok=True)
FONT = r'C:\Windows\Fonts\bahnschrift.ttf'
WIN = (97, 80, 1800, 1381)


def load(p):
    return Image.open(os.path.join(HERE, p)).convert('RGB')


def mark(im, markers, size=34):
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype(FONT, int(size * 0.62))
    for n, (x, y) in enumerate(markers, 1):
        r = size / 2
        d.ellipse((x - r - 3, y - r - 3, x + r + 3, y + r + 3), fill=(255, 255, 255))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(214, 30, 40))
        t = str(n)
        w = d.textlength(t, font=f)
        d.text((x - w / 2, y - size * 0.36), t, font=f, fill=(255, 255, 255))
    return im


def save(im, name, maxw=1400):
    if im.width > maxw:
        im = im.resize((maxw, round(im.height * maxw / im.width)), Image.LANCZOS)
    im.save(os.path.join(OUT, name), 'JPEG', quality=82, optimize=True)
    print(name, im.size, os.path.getsize(os.path.join(OUT, name)) // 1024, 'KB')


def crop(p, box):
    return load(p).crop(box)


def W(prev):  # preview (1600 px) coords -> window-crop coords
    return (round(prev[0] * 2.15) - WIN[0], round(prev[1] * 2.15) - WIN[1])


# 1 overview
im = crop('hb/overview.png', WIN)
save(mark(im, [W((65, 44)), W((130, 44)), W((805, 44)), W((95, 250)), W((630, 58)), W((400, 240)), W((757, 150))]), 'overview.jpg')

# 2 gallery: multi-selection
im = crop('hb/multi.png', WIN)
save(mark(im, [W((210, 115)), W((190, 58)), W((597, 58)), W((640, 58)), W((757, 117))]), 'gallery.jpg')

# groups
im = crop('hb/group_expanded.png', WIN)
save(mark(im, [W((190, 120)), W((215, 73)), W((217, 179)), W((200, 260)), (1683, W((757, 259))[1]), (1683, W((720, 290))[1]), (1683, W((720, 342))[1]), (1683, W((757, 372))[1])]), 'groups.jpg')
save(crop('hb/group_more.png', (1440, 380, 1810, 1000)), 'group_more.jpg')

# inspector single + menus
im = crop('hb/single.png', (1450, 120, 1810, 760))
save(mark(im, [(335, 60), (335, 300), (343, 374), (343, 427), (343, 491), (238, 522)], 28), 'inspector.jpg')
a = crop('hb/single_update.png', (1450, 470, 1810, 760))
b = crop('hb/single_more.png', (1450, 470, 1810, 900))
c = Image.new('RGB', (740, 430), (18, 28, 70)); c.paste(a, (0, 0)); c.paste(b, (380, 0))
save(c, 'inspector_menus.jpg')
save(crop('hb/multi_more.png', (1450, 120, 1810, 720)), 'inspector_multi.jpg')

# tabs
save(crop('hb/tab_history.png', (1450, 100, 1810, 700)), 'history.jpg')
save(crop('hb/tab_stash.png', (1450, 100, 1810, 330)), 'stash.jpg')
save(crop('hb/tab_items.png', (1450, 100, 1810, 330)), 'items.jpg')
save(crop('hb/tab_chars.png', (1450, 100, 1810, 420)), 'chars.jpg')

# filters
im = crop('hb/filters.png', (97, 80, 700, 1000))
save(mark(im, [(236, 44), (236, 73), (236, 99), (236, 131), (236, 187), (236, 219), (236, 250), (236, 355), (236, 407), (236, 790), (236, 866)], 26), 'filters.jpg')

# folders
im = crop('hb/folder_menu.png', (97, 800, 700, 1381))
save(mark(im, [(150, 188), (130, 211), (236, 165), (210, 330)], 26), 'folders.jpg')

# menus & dialogs
save(crop('hb/main_menu.png', (1600, 80, 1810, 450)), 'main_menu.jpg')
save(crop('hb/tag_categories.png', (716, 434, 1176, 1032)), 'tag_categories.jpg')
save(crop('hb/repair.png', (737, 617, 1157, 845)), 'repair.jpg')
for i in (1, 3, 4):
    save(crop('hb/settings%d.png' % i, (725, 405, 1165, 1045)), 'settings%d.jpg' % i)

# review (empty group tiles cut out)
win = crop('hb/review.png', WIN)
head = win.crop((0, 0, win.width, 140))
rows = win.crop((0, 640, win.width, win.height))
rv = Image.new('RGB', (win.width, head.height + rows.height)); rv.paste(head, (0, 0)); rv.paste(rows, (0, head.height))
save(mark(rv, [(232, 42), (1196, 42), (1385, 42), (520, 70), (258, 160)]), 'suggestions.jpg')

# smart capture
im = crop('hb/run_dialog.png', (459, 451, 1393, 1006))
save(mark(im, [(370, 46), (20, 114), (20, 190), (20, 246), (20, 329), (20, 370), (685, 258), (683, 462), (874, 500)], 30), 'capture.jpg')
save(crop('v2/a07.png', (1509, 1243, 1931, 1419)), 'capture_progress.jpg')

# minimize / radial
save(crop('radial/r7.png', (1650, 350, 2650, 1100)), 'radial.jpg', 1000)
save(crop('radial/r9_edge.png', (1500, 1150, 2400, 1440)), 'radial_edge.jpg', 900)

# in game: browser + characters
im = crop('hb/overview.png', (97, 40, 3400, 1440))
save(mark(im, [(round(130 * 2.15) - 97, round(44 * 2.15) - 40), (round(1460 * 2.15) - 97, round(77 * 2.15) - 40),
               (round(757 * 2.15) - 97, round(259 * 2.15) - 40)], 44), 'apply.jpg', 1600)

# group folder overview
save(crop('hb/groups_folder.png', WIN), 'groups_folder.jpg')
