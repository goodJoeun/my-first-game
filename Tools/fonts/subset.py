# 게임에 넣은 고정 글꼴(instance.py 로 만든 것)에서 쓰지 않는 글자를 비운다. fontTools 없이 (REVIEW_REFACTOR_1211 5, 12-11).
# 남기는 것: 한글 음절 11,172자 전부·자모·라틴·문장 부호·기호(KS X 1001 의 한자 아닌 글자 포함), 그리고 게임 글(코드·데이터·영어 번역)에 나오는 모든 글자.
# 비우는 것: 게임 글에 없는 한자·가나 따위, cmap 에 없는 글리프(GSUB 대체 글자. Unity IMGUI 는 셰이핑을 하지 않는다).
# 글리프 번호는 그대로 두고 비운 글리프의 glyf 만 0 바이트로 한다 (GSUB·GPOS·hmtx·vmtx 를 고칠 필요가 없다). cmap 은 남긴 글자로 다시 쓴다.
# 한글은 다 남기므로 대사를 고쳐도 다시 할 일이 거의 없다. 새 한자·가나·드문 기호를 쓰면 LangCheck 가 'font missing' 을 알린다:
#   그때는 원본(비우기 전) 글꼴에서 다시 만든다. 원본은 git 에 있다:
#   git show d89967d:Assets/Resources/Fonts/NotoSansKR.ttf > full/NotoSansKR.ttf   (NotoSansKR-Bold·NotoSerifKR 도)
# 쓰기 (게임 폴더에서):  python Tools/fonts/subset.py full/NotoSansKR.ttf Assets/Resources/Fonts/NotoSansKR.ttf
import struct, sys, os, math

def u16(b, o): return struct.unpack_from('>H', b, o)[0]
def u32(b, o): return struct.unpack_from('>I', b, o)[0]

src, dst = sys.argv[1], sys.argv[2]
data = open(src, 'rb').read()
tabs = {}
for i in range(u16(data, 4)):
    tag, cs, off, ln = struct.unpack_from('>4sIII', data, 12 + 16 * i)
    tabs[tag.decode('latin1')] = data[off:off + ln]

# ---- 남길 글자
keep_cp = set(range(0x20, 0x7F))
for a, b in [(0xA0, 0x24F), (0x370, 0x4FF), (0x1100, 0x11FF), (0x2000, 0x27BF), (0x3000, 0x303F), (0x3130, 0x318F),
             (0x3200, 0x32FF), (0xAC00, 0xD7A3), (0xFF00, 0xFFEF)]:
    keep_cp.update(range(a, b + 1))
for hi in range(0xA1, 0xAD):   # KS X 1001 의 기호·로마 숫자·괘선·단위·원문자·가나·그리스·키릴 (한자 줄 0xCA~ 은 빼고)
    for lo in range(0xA1, 0xFF):
        try: keep_cp.update(ord(ch) for ch in bytes([hi, lo]).decode('euc-kr'))
        except UnicodeDecodeError: pass
used = set()
for root, exts in [('Assets/Scripts', ('.cs',)), ('Assets/Resources', ('.json', '.txt')), ('Docs/lang', ('.tsv',))]:
    for d, _, files in os.walk(root):
        for f in files:
            if f.endswith(exts):
                used.update(ord(ch) for ch in open(os.path.join(d, f), encoding='utf-8-sig').read() if ord(ch) >= 0x20)
keep_cp |= used

# ---- cmap (3,10) 형식 12, 없으면 (3,1) 형식 4
cm = tabs['cmap']
cmap = {}
subs = {}
for i in range(u16(cm, 2)):
    pid, eid, so = struct.unpack_from('>HHI', cm, 4 + 8 * i)
    subs[(pid, eid, u16(cm, so))] = so
so = subs.get((3, 10, 12))
if so is not None:
    for k in range(u32(cm, so + 12)):
        s, e, g = struct.unpack_from('>III', cm, so + 16 + 12 * k)
        for c in range(s, e + 1): cmap[c] = g + c - s
else:
    so = subs[(3, 1, 4)]
    seg = u16(cm, so + 6) // 2
    ends, starts = so + 14, so + 16 + seg * 2
    deltas, ranges = starts + seg * 2, starts + seg * 4
    for k in range(seg):
        e, s, dl, ro = u16(cm, ends + 2 * k), u16(cm, starts + 2 * k), u16(cm, deltas + 2 * k), u16(cm, ranges + 2 * k)
        for c in range(s, e + 1):
            if c == 0xFFFF: continue
            if ro == 0: g = (c + dl) & 0xFFFF
            else:
                g = u16(cm, ranges + 2 * k + ro + 2 * (c - s))
                if g: g = (g + dl) & 0xFFFF
            if g: cmap[c] = g
kept = {c: g for c, g in cmap.items() if c in keep_cp}

# ---- 남길 글리프 (복합 글리프의 부품까지)
n = u16(tabs['maxp'], 4)
head = bytearray(tabs['head'])
long_loca = struct.unpack_from('>h', head, 50)[0] == 1
loca = tabs['loca']
off = [u32(loca, 4 * i) for i in range(n + 1)] if long_loca else [u16(loca, 2 * i) * 2 for i in range(n + 1)]
glyf = tabs['glyf']
keep_g = {0} | set(kept.values())
todo = list(keep_g)
while todo:
    g = todo.pop()
    b = glyf[off[g]:off[g + 1]]
    if len(b) < 10 or struct.unpack_from('>h', b, 0)[0] >= 0: continue
    p = 10
    while True:
        flags, comp = struct.unpack_from('>HH', b, p)
        if comp not in keep_g: keep_g.add(comp); todo.append(comp)
        p += 4 + (4 if flags & 1 else 2)
        p += 2 if flags & 8 else 4 if flags & 0x40 else 8 if flags & 0x80 else 0
        if not flags & 0x20: break

newglyf = bytearray(); newloca = bytearray()
for g in range(n):
    newloca += struct.pack('>I', len(newglyf))
    if g in keep_g:
        newglyf += glyf[off[g]:off[g + 1]]
        while len(newglyf) % 4: newglyf.append(0)
newloca += struct.pack('>I', len(newglyf))
struct.pack_into('>h', head, 50, 1)       # long loca
struct.pack_into('>I', head, 8, 0)        # checkSumAdjustment 은 끝에

# ---- 새 cmap: 형식 4 (BMP) + 형식 12 (전부)
def fmt4(m):
    cps = sorted(c for c in m if c < 0xFFFF)
    segs = []
    for c in cps:
        if segs and c == segs[-1][1] + 1 and m[c] - c == m[segs[-1][0]] - segs[-1][0]: segs[-1][1] = c
        else: segs.append([c, c])
    segs.append([0xFFFF, 0xFFFF])
    sc = len(segs); es = int(math.log2(sc)); sr = 2 * 2 ** es
    body = bytearray()
    body += b''.join(struct.pack('>H', e) for s, e in segs) + b'\0\0'
    body += b''.join(struct.pack('>H', s) for s, e in segs)
    body += b''.join(struct.pack('>H', (m[s] - s) & 0xFFFF if s != 0xFFFF else 1) for s, e in segs)
    body += b'\0\0' * sc
    return struct.pack('>HHHHHHH', 4, 14 + len(body), 0, sc * 2, sr, es, sc * 2 - sr) + body

def fmt12(m):
    groups = []
    for c in sorted(m):
        if groups and c == groups[-1][1] + 1 and m[c] == groups[-1][2] + c - groups[-1][0]: groups[-1][1] = c
        else: groups.append([c, c, m[c]])
    return struct.pack('>HHIII', 12, 0, 16 + 12 * len(groups), 0, len(groups)) + b''.join(struct.pack('>III', *g) for g in groups)

t4, t12 = fmt4(kept), fmt12(kept)
recs = [(0, 3, 0), (0, 4, 1), (3, 1, 0), (3, 10, 1)]
o4 = 4 + 8 * len(recs); o12 = o4 + len(t4)
newcmap = struct.pack('>HH', 0, len(recs)) + b''.join(struct.pack('>HHI', p, e, o4 if w == 0 else o12) for p, e, w in recs) + t4 + t12

out_tabs = dict(tabs)
out_tabs.pop('DSIG', None)
out_tabs.update({'glyf': bytes(newglyf), 'loca': bytes(newloca), 'head': bytes(head), 'cmap': newcmap})

def checksum(b):
    b = b + b'\0' * ((4 - len(b) % 4) % 4)
    return sum(struct.unpack('>%dI' % (len(b) // 4), b)) & 0xFFFFFFFF

tags = sorted(out_tabs)
nt = len(tags)
es = int(math.log2(nt)); sr = (2 ** es) * 16
hdr = bytearray(struct.pack('>IHHHH', 0x00010000, nt, sr, es, nt * 16 - sr))
pos = 12 + 16 * nt
body = bytearray(); dirs = bytearray()
for t in tags:
    b = out_tabs[t]
    dirs += struct.pack('>4sIII', t.encode('latin1'), checksum(b), pos + len(body), len(b))
    body += b
    while len(body) % 4: body.append(0)
font = bytearray(hdr + dirs + body)
hoff = 12 + 16 * nt + sum((len(out_tabs[t]) + 3) // 4 * 4 for t in tags[:tags.index('head')])
struct.pack_into('>I', font, hoff + 8, (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF)
open(dst, 'wb').write(font)
lost = sorted(c for c in used if c not in cmap and c >= 0x20 and not 0xD800 <= c <= 0xDFFF)
print('%s: %d -> %d bytes, glyphs kept %d/%d, chars %d (used in text %d, not in font %d%s)' % (
    os.path.basename(dst), len(data), len(font), len(keep_g), n, len(kept), len(used), len(lost),
    ': ' + ''.join(chr(c) for c in lost[:40]) if lost else ''))
