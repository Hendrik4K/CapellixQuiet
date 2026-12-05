# Builds the window images for the GIF from the recordings of rec.ps1 (setup wizard and app).
#   python prep.py <setup-rec-de> <setup-pid-de> <marks-de> <app-rec-de> <app-pid-de>  <the same five for en>
# The marks file comes from the recording script: one line per click, "<step> <frame> <x> <y>",
# with the steps welcome, check, choose, done (setup) and off, on (app). The frame is the one the
# click was aimed at, so it shows the page right before the click.
# Writes shots/<lang>/*.png, shots/win.js and shots/app-icon.png.
#   welcome          the first page
#   checkNN          the check page while the lines come in; the last one is finished ("Next" turns blue)
#   choose           quick setup / customize
#   runNN            the recorded install steps
#   done             "Up and running."
#   app-off, appNN   the app switched off, then the states after the click on the switch
# Click targets are measured on the images themselves (the blue primary button, the yellow switch).
# Every image loses the 1 px black frame PrintWindow draws; the scene draws its own border.
import sys, json, os, glob, shutil
from PIL import Image, ImageChops, ImageStat

HERE = os.path.dirname(os.path.abspath(__file__))
FOOT = (380, 450, 602, 511)         # right part of the wizard footer (frame coordinates): the primary button
TOGGLE = (380, 30, 540, 130)        # the switch in the app card
SPIN = (30, 170, 70, 210)           # the busy line's spinner in the app (iCUE restarts)

def yellow(p): return p[0] > 225 and 165 < p[1] < 230 and p[2] < 90
def blue(p): return p[2] > 230 and 160 < p[1] < 215 and p[0] < 130

def area(im, box, test=yellow):
    return [(x, y) for x in range(box[0], min(box[2], im.width), 2) for y in range(box[1], min(box[3], im.height), 2) if test(im.getpixel((x, y)))]

def centre(im, box, test=yellow):
    """Centre of the coloured area in frame coordinates, moved by -1 for the cropped frame."""
    pts = area(im, box, test); xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    return [(min(xs) + max(xs)) // 2 - 1, (min(ys) + max(ys)) // 2 - 1]

def states(rec, pid):
    """Distinct window states as (ms, image), half-drawn frames skipped."""
    out, prev = [], None
    for f in sorted(glob.glob(os.path.join(rec, '*_%s.png' % pid))):
        try: im = Image.open(f).convert('RGB')
        except Exception: continue
        if ImageStat.Stat(im.convert('L')).mean[0] > 70: continue
        if prev is not None and prev.size == im.size and ImageStat.Stat(ImageChops.difference(prev, im).convert('L')).mean[0] < 0.12: continue
        out.append((int(os.path.basename(f).split('_')[0]), im)); prev = im
    return out

def marks(path):
    m = {}
    for line in open(path, encoding='utf-8'):
        p = line.split()
        if len(p) >= 2: m[p[0]] = int(p[1].split('_')[0])
    return m

def clean(im):
    w, h = im.size
    return im.crop((1, 1, w - 1, h - 1))

def save(im, lang, name, d=None):
    f = 'shots/%s/%s.png' % (lang, name); clean(im).save(os.path.join(HERE, f))
    r = {'f': f, 'h': im.height - 2}
    if d is not None: r['d'] = round(d, 2)
    return r

def seq(st, lang, prefix, idx, last=0):
    """The states idx with the time until the next state (the last one gets `last`)."""
    out = []
    for n, i in enumerate(idx):
        d = (st[i + 1][0] - st[i][0]) / 1000 if n + 1 < len(idx) else last
        out.append(save(st[i][1], lang, '%s%02d' % (prefix, n), d))
    return out

def at(st, ms):
    """Index of the state shown at ms (the last state that started at or before it)."""
    return max(i for i, (t, _) in enumerate(st) if t <= ms)

a = sys.argv[1:]
jobs = {'de': a[0:5], 'en': a[5:10]}
WIN = {}
for lang, (rec, spid, mfile, arec, apid) in jobs.items():
    d = os.path.join(HERE, 'shots', lang); shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
    st, mk = states(rec, spid), marks(mfile)
    ready = [len(area(im, FOOT, blue)) > 20 for _, im in st]     # primary button enabled
    w, c, ch, dn = at(st, mk['welcome']), at(st, mk['check']), at(st, mk['choose']), at(st, mk['done'])
    # check page: from the first state after the welcome click until "Next" is enabled
    c0 = w + 1
    c1 = next(i for i in range(c0, len(st)) if ready[i])
    # run: after the choose click until the done page (the button is enabled again)
    r0 = ch + 1
    r1 = next(i for i in range(r0, len(st)) if ready[i])
    files = {
        'welcome': save(st[w][1], lang, 'welcome'),
        'check': seq(st, lang, 'check', range(c0, c1 + 1)),
        'choose': save(st[ch][1], lang, 'choose'),
        'run': seq(st, lang, 'run', range(r0, r1)),
        'done': save(st[dn][1], lang, 'done'),
        'next1': centre(st[w][1], FOOT, blue),
        'next2': centre(st[c1][1], FOOT, blue),
        'install': centre(st[ch][1], FOOT, blue),
        'finish': centre(st[dn][1], FOOT, blue),
        'setupW': st[0][1].width - 2,
    }

    # app: the last busy group (switching on), the switched-off state right before it, then up to the first idle state
    ap = states(arec, apid)
    busy = [len(area(im, SPIN)) > 3 for _, im in ap]
    k = max(i for i, b in enumerate(busy) if b)
    while k - 1 >= 0 and busy[k - 1]: k -= 1
    off = k - 1
    files['appOff'] = save(ap[off][1], lang, 'app-off')
    end = next((i for i in range(k, len(ap)) if not busy[i] and len(area(ap[i][1], TOGGLE)) > 20), len(ap) - 1)   # idle and on
    files['app'] = seq(ap, lang, 'app', range(k, end + 1))
    files['toggle'] = centre(ap[end][1], TOGGLE)
    files['appW'] = ap[0][1].width - 2
    WIN[lang] = files
    print(lang, 'check', len(files['check']), 'run', len(files['run']), 'app', len(files['app']),
          'targets', files['next1'], files['next2'], files['install'], files['finish'], files['toggle'],
          'sizes', st[0][1].size, ap[0][1].size)

with open(os.path.join(HERE, 'shots', 'win.js'), 'w', encoding='utf-8') as fh:
    fh.write('window.WIN = ' + json.dumps(WIN) + ';\n')
ico = Image.open(os.path.join(HERE, '..', 'src', 'logo.ico')); ico.size = max(ico.ico.sizes())
ico.convert('RGBA').save(os.path.join(HERE, 'shots', 'app-icon.png'))
