# 가변 글꼴(TrueType glyf + gvar + HVAR)에서 굵기 하나짜리 고정 글꼴을 만든다. fontTools 없이 (PLAN_RELEASE 4-1, 12-08).
# 왜: Google Fonts 의 NotoSansKR[wght]·NotoSerifKR[wght] 는 기본 굵기가 가장 가는 것(100·200)이라
#     Unity(가변 축을 모름)가 그대로 쓰면 글씨가 아주 가늘다. 그래서 400(보통)·700(굵게) 고정 글꼴을 만들어 넣는다.
# 받은 곳: https://github.com/google/fonts/tree/main/ofl/notosanskr · .../notoserifkr (SIL OFL 1.1)
# 쓰기 (게임 폴더에서):
#   python Tools/fonts/instance.py NotoSansKR[wght].ttf  Assets/Resources/Fonts/NotoSansKR.ttf      400
#   python Tools/fonts/instance.py NotoSansKR[wght].ttf  Assets/Resources/Fonts/NotoSansKR-Bold.ttf 700
#   python Tools/fonts/instance.py NotoSerifKR[wght].ttf Assets/Resources/Fonts/NotoSerifKR.ttf     400
# 줄 높이: 넷째 인자 'asc,desc,gap'(글꼴 단위, 1000 기준)로 hhea·OS/2 win 값을 바꾼다. 예전 OS 글꼴과 줄 간격을 같게 해
#   화면 배치가 그대로이게 한다 (12-08: Noto 는 1.45em, 맑은 고딕 1.33em(1088,-242,0), 바탕 1.148em(858,-142,148)):
#   ... NotoSansKR.ttf 400 1088,-242,0   ·   ... NotoSansKR-Bold.ttf 700 1088,-242,0   ·   ... NotoSerifKR.ttf 400 858,-142,148
# 확인: python Tools/fonts/compare.py <가변> <고정> out.png <굵기>  (Pillow 가 가변 글꼴을 그 굵기로 그린 것과 글자 728개를 맞대 본다. 12-08: 차이 0)
import struct, sys, math

def u16(b, o): return struct.unpack_from('>H', b, o)[0]
def i16(b, o): return struct.unpack_from('>h', b, o)[0]
def u32(b, o): return struct.unpack_from('>I', b, o)[0]
def f2(b, o): return i16(b, o) / 16384.0
def otround(v): return int(math.floor(v + 0.5))

src, dst, wght = sys.argv[1], sys.argv[2], float(sys.argv[3])
VMET = tuple(int(v) for v in sys.argv[4].split(',')) if len(sys.argv) > 4 else None
data = open(src, 'rb').read()
ntab = u16(data, 4)
tabs = {}
for i in range(ntab):
    tag, cs, off, ln = struct.unpack_from('>4sIII', data, 12 + 16 * i)
    tabs[tag.decode('latin1')] = data[off:off + ln]

# ---- 축 값 정규화 (fvar + avar)
fv = tabs['fvar']
aoff, acount, asize = u16(fv, 4), u16(fv, 8), u16(fv, 10)
assert acount == 1
tag, mn, df, mx = struct.unpack_from('>4siii', fv, aoff)
mn, df, mx = mn / 65536.0, df / 65536.0, mx / 65536.0
v = max(mn, min(mx, wght))
n = (v - df) / (df - mn) if v < df else ((v - df) / (mx - df) if v > df else 0.0)
if 'avar' in tabs:
    av = tabs['avar']
    cnt = u16(av, 8)
    pairs = [(f2(av, 10 + 4 * k), f2(av, 12 + 4 * k)) for k in range(cnt)]
    for k in range(1, len(pairs)):
        a0, b0 = pairs[k - 1]; a1, b1 = pairs[k]
        if a0 <= n <= a1:
            n = b0 + (n - a0) * (b1 - b0) / (a1 - a0) if a1 != a0 else b0
            break
coord = n
print('normalized', wght, '->', round(coord, 5))

def scalar(peak, start=None, end=None):
    if peak == 0: return 1.0
    if coord == 0: return 0.0
    if start is not None:
        if start > peak or peak > end or (start < 0 and end > 0):
            return 1.0
        if coord < start or coord > end: return 0.0
        if coord == peak: return 1.0
        return (coord - start) / (peak - start) if coord < peak else (end - coord) / (end - peak)
    if coord < min(0, peak) or coord > max(0, peak): return 0.0
    return 1.0 if coord == peak else coord / peak

# ---- loca/glyf 읽기
head = bytearray(tabs['head'])
locfmt = i16(head, 50)
maxp = tabs['maxp']; nglyphs = u16(maxp, 4)
loca = tabs['loca']; glyf = tabs['glyf']
offs = [u16(loca, 2 * k) * 2 for k in range(nglyphs + 1)] if locfmt == 0 else [u32(loca, 4 * k) for k in range(nglyphs + 1)]

ON, XS, YS, REP, XSAME, YSAME, OVL = 1, 2, 4, 8, 16, 32, 64

def parse(gid):
    g = glyf[offs[gid]:offs[gid + 1]]
    if len(g) == 0: return None
    nc = i16(g, 0)
    if nc >= 0:
        ends = [u16(g, 10 + 2 * k) for k in range(nc)]
        p = 10 + 2 * nc
        il = u16(g, p); ins = g[p + 2:p + 2 + il]; p += 2 + il
        npts = ends[-1] + 1 if nc else 0
        flags = []
        while len(flags) < npts:
            f = g[p]; p += 1; flags.append(f)
            if f & REP:
                r = g[p]; p += 1; flags.extend([f] * r)
        xs = []; x = 0
        for f in flags:
            if f & XS:
                d = g[p]; p += 1; x += d if f & XSAME else -d
            elif not (f & XSAME):
                x += i16(g, p); p += 2
            xs.append(x)
        ys = []; y = 0
        for f in flags:
            if f & YS:
                d = g[p]; p += 1; y += d if f & YSAME else -d
            elif not (f & YSAME):
                y += i16(g, p); p += 2
            ys.append(y)
        return {'simple': True, 'ends': ends, 'ins': ins, 'flags': flags, 'pts': list(zip(xs, ys)),
                'bbox': (i16(g, 2), i16(g, 4), i16(g, 6), i16(g, 8))}
    comps = []; p = 10; more = True; last = 0
    while more:
        fl = u16(g, p); gi = u16(g, p + 2); p += 4
        if fl & 1: a1, a2 = i16(g, p), i16(g, p + 2); p += 4
        else:
            if fl & 2: a1, a2 = struct.unpack_from('>bb', g, p)
            else: a1, a2 = struct.unpack_from('>BB', g, p)
            p += 2
        tr = None
        if fl & 0x8: tr = (f2(g, p),); p += 2
        elif fl & 0x40: tr = (f2(g, p), f2(g, p + 2)); p += 4
        elif fl & 0x80: tr = (f2(g, p), f2(g, p + 2), f2(g, p + 4), f2(g, p + 6)); p += 8
        traw = g[p - {0: 0, 1: 2, 2: 4, 4: 8}[len(tr) if tr else 0]:p]
        comps.append({'flags': fl, 'gid': gi, 'a1': a1, 'a2': a2, 'tr': tr, 'traw': traw})
        more = bool(fl & 0x20)
    ins = b''
    if any(c['flags'] & 0x100 for c in comps):
        il = u16(g, p); ins = g[p + 2:p + 2 + il]
    return {'simple': False, 'comps': comps, 'ins': ins, 'bbox': (i16(g, 2), i16(g, 4), i16(g, 6), i16(g, 8))}

# ---- hmtx
hhea = bytearray(tabs['hhea']); nhm = u16(hhea, 34)
hm = tabs['hmtx']
adv = []; lsb = []
for k in range(nglyphs):
    if k < nhm: adv.append(u16(hm, 4 * k)); lsb.append(i16(hm, 4 * k + 2))
    else: adv.append(adv[nhm - 1]); lsb.append(i16(hm, 4 * nhm + 2 * (k - nhm)))

# ---- gvar
gv = tabs['gvar']
axc, shc, shoff, gcount, gflags, darr = u16(gv, 4), u16(gv, 6), u32(gv, 8), u16(gv, 12), u16(gv, 14), u32(gv, 16)
assert axc == 1 and gcount == nglyphs
goffs = [u32(gv, 20 + 4 * k) for k in range(gcount + 1)] if gflags & 1 else [u16(gv, 20 + 2 * k) * 2 for k in range(gcount + 1)]
shared = [f2(gv, shoff + 2 * k) for k in range(shc)]

def read_points(b, p):
    c = b[p]; p += 1
    if c == 0: return None, p
    if c & 0x80: c = ((c & 0x7F) << 8) | b[p]; p += 1
    pts = []; last = 0
    while len(pts) < c:
        ctl = b[p]; p += 1; run = (ctl & 0x7F) + 1
        for _ in range(run):
            if ctl & 0x80: last += u16(b, p); p += 2
            else: last += b[p]; p += 1
            pts.append(last)
    return pts, p

def read_deltas(b, p, cnt):
    out = []
    while len(out) < cnt:
        ctl = b[p]; p += 1; run = (ctl & 0x3F) + 1
        if (ctl & 0xC0) == 0xC0:
            for _ in range(run): out.append(struct.unpack_from('>i', b, p)[0]); p += 4
        elif ctl & 0x80: out.extend([0] * run)
        elif ctl & 0x40:
            for _ in range(run): out.append(i16(b, p)); p += 2
        else:
            for _ in range(run): out.append(struct.unpack_from('>b', b, p)[0]); p += 1
    return out, p

def iup(coords, ends, touched, dx, dy):
    # coords: 기본 좌표, touched: 점 번호 집합, dx/dy: 닿은 점의 델타 (그 밖은 채운다)
    start = 0
    for e in ends:
        idx = list(range(start, e + 1)); start = e + 1
        t = [k for k in idx if k in touched]
        if not t: continue
        if len(t) == 1:
            for k in idx:
                if k not in touched: dx[k] = dx[t[0]]; dy[k] = dy[t[0]]
            continue
        L = len(idx)
        for ti in range(len(t)):
            a = t[ti]; b2 = t[(ti + 1) % len(t)]
            # a 와 b2 사이 (고리 순서)의 안 닿은 점
            k = a
            seg = []
            while True:
                k = idx[0] + ((k - idx[0] + 1) % L)
                if k == b2: break
                seg.append(k)
            for j, arr, cidx in ((0, dx, 0), (1, dy, 1)):
                x1, x2 = coords[a][cidx], coords[b2][cidx]
                d1, d2 = arr[a], arr[b2]
                for k2 in seg:
                    x = coords[k2][cidx]
                    if x1 == x2:
                        arr[k2] = d1 if d1 == d2 else 0.0
                        continue
                    lo, hi, dl, dh = (x1, x2, d1, d2) if x1 < x2 else (x2, x1, d2, d1)
                    if x <= lo: arr[k2] = dl
                    elif x >= hi: arr[k2] = dh
                    else: arr[k2] = dl + (x - lo) * (dh - dl) / (hi - lo)

def glyph_deltas(gid, g):
    # 점마다 (dx, dy) 합. 점 = 윤곽 점(또는 부품) + 유령 점 4
    if g is None: npts, coords, ends = 0, [], []
    elif g['simple']: npts, coords, ends = len(g['pts']), g['pts'], g['ends']
    else: npts, coords, ends = len(g['comps']), None, []
    total = npts + 4
    sx = [0.0] * total; sy = [0.0] * total
    gd = gv[darr + goffs[gid]: darr + goffs[gid + 1]]
    if len(gd) == 0: return sx, sy
    tvc = u16(gd, 0); doff = u16(gd, 2)
    count = tvc & 0x0FFF
    p = 4; hdrs = []
    for _ in range(count):
        size, ti = u16(gd, p), u16(gd, p + 2); p += 4
        if ti & 0x8000: peak = f2(gd, p); p += 2
        else: peak = shared[ti & 0x0FFF]
        st = en = None
        if ti & 0x4000: st, en = f2(gd, p), f2(gd, p + 2); p += 4
        hdrs.append((size, ti, peak, st, en))
    q = doff
    sharedpts = None
    if tvc & 0x8000: sharedpts, q = read_points(gd, q)
    for size, ti, peak, st, en in hdrs:
        endq = q + size
        sc = scalar(peak, st, en)
        if ti & 0x2000: pts, q2 = read_points(gd, q)
        else: pts, q2 = sharedpts, q
        allpts = pts is None
        cnt = total if allpts else len(pts)
        xd, q3 = read_deltas(gd, q2, cnt)
        yd, q4 = read_deltas(gd, q3, cnt)
        q = endq
        if sc == 0: continue
        if allpts:
            for k in range(total): sx[k] += sc * xd[k]; sy[k] += sc * yd[k]
            continue
        dx = [0.0] * total; dy = [0.0] * total
        touched = set()
        for k, pn in enumerate(pts):
            if pn < total: dx[pn] = xd[k]; dy[pn] = yd[k]; touched.add(pn)
        if g is not None and g['simple'] and npts:
            iup(coords, ends, touched, dx, dy)
        for k in range(total): sx[k] += sc * dx[k]; sy[k] += sc * dy[k]
    return sx, sy

# ---- HVAR
def read_ivs(b, base):
    fmt, rlo, dcount = u16(b, base), u32(b, base + 2), u16(b, base + 6)
    rl = base + rlo
    rax, rcount = u16(b, rl), u16(b, rl + 2)
    regions = []
    for r in range(rcount):
        o = rl + 4 + r * 6 * rax
        s, pk, e = f2(b, o), f2(b, o + 2), f2(b, o + 4)
        regions.append(scalar(pk, s, e))
    datas = []
    for d in range(dcount):
        o = base + u32(b, base + 8 + 4 * d)
        ic, wdc, ric = u16(b, o), u16(b, o + 2), u16(b, o + 4)
        longw = bool(wdc & 0x8000); wc = wdc & 0x7FFF
        ri = [u16(b, o + 6 + 2 * k) for k in range(ric)]
        p = o + 6 + 2 * ric
        rows = []
        for it in range(ic):
            row = []
            for k in range(ric):
                if k < wc:
                    if longw: row.append(struct.unpack_from('>i', b, p)[0]); p += 4
                    else: row.append(i16(b, p)); p += 2
                else:
                    if longw: row.append(i16(b, p)); p += 2
                    else: row.append(struct.unpack_from('>b', b, p)[0]); p += 1
            rows.append(row)
        datas.append((ri, rows))
    return regions, datas

def hvar_delta(gid):
    hv = tabs['HVAR']
    ivs = u32(hv, 4); amap = u32(hv, 8)
    regions, datas = HV
    if amap == 0: outer, inner = 0, gid
    else:
        fmt, ef = hv[amap], hv[amap + 1]
        if fmt == 0: mc = u16(hv, amap + 2); p = amap + 4
        else: mc = u32(hv, amap + 2); p = amap + 6
        es = ((ef & 0x30) >> 4) + 1; ib = (ef & 0x0F) + 1
        k = min(gid, mc - 1)
        e = int.from_bytes(hv[p + k * es: p + (k + 1) * es], 'big')
        outer, inner = e >> ib, e & ((1 << ib) - 1)
    ri, rows = datas[outer]
    row = rows[inner]
    return sum(regions[ri[k]] * row[k] for k in range(len(ri)))

HV = None
if 'HVAR' in tabs:
    hv = tabs['HVAR']
    HV = read_ivs(hv, u32(hv, 4))

# ---- 글리프마다 새 좌표
parsed = [parse(k) for k in range(nglyphs)]
newpts = {}; newadv = [0] * nglyphs; newlsb = [0] * nglyphs; ppx = [0] * nglyphs
mism = 0
for gid in range(nglyphs):
    g = parsed[gid]
    sx, sy = glyph_deltas(gid, g)
    npts = 0 if g is None else (len(g['pts']) if g['simple'] else len(g['comps']))
    xmin = g['bbox'][0] if g is not None else 0
    pp1x = xmin - lsb[gid]; pp2x = pp1x + adv[gid]
    a_g = otround((pp2x + sx[npts + 1]) - (pp1x + sx[npts]))
    if HV is not None:
        a_h = otround(adv[gid] + hvar_delta(gid))
        if a_h != a_g: mism += 1
        newadv[gid] = a_h
    else:
        newadv[gid] = a_g
    ppx[gid] = pp1x + sx[npts]
    if g is None: continue
    if g['simple']:
        newpts[gid] = [(otround(x + sx[k]), otround(y + sy[k])) for k, (x, y) in enumerate(g['pts'])]
    else:
        newpts[gid] = [(otround(c['a1'] + sx[k]), otround(c['a2'] + sy[k])) if c['flags'] & 2 else (c['a1'], c['a2'])
                       for k, c in enumerate(g['comps'])]
print('advance gvar/HVAR mismatches', mism)

# ---- 말줄임표(U+2026): Noto KR 은 가운데 점 셋(한·중·일 식)이라 영어에서 'Hi···' 로 보인다.
#      예전 OS 글꼴(맑은 고딕)처럼 바닥선의 마침표 셋으로 바꾼다 (마침표 글리프를 세 번 부르는 겹 글리프).
def cmap_lookup(cp):
    cm = tabs['cmap']; n = u16(cm, 2); best = None
    for k in range(n):
        pid, eid, off = u16(cm, 4 + 8 * k), u16(cm, 6 + 8 * k), u32(cm, 8 + 8 * k)
        fmt = u16(cm, off)
        if pid == 3 and fmt == 12:
            ng = u32(cm, off + 12)
            for j in range(ng):
                a, b, g = struct.unpack_from('>III', cm, off + 16 + 12 * j)
                if a <= cp <= b: return g + cp - a
            return 0
        if pid == 3 and fmt == 4 and best is None: best = off
    if best is None: return 0
    off = best; segx2 = u16(cm, off + 6); seg = segx2 // 2
    ends = off + 14; starts = ends + segx2 + 2; deltas = starts + segx2; ranges = deltas + segx2
    for j in range(seg):
        e, st = u16(cm, ends + 2 * j), u16(cm, starts + 2 * j)
        if st <= cp <= e:
            d, ro = i16(cm, deltas + 2 * j), u16(cm, ranges + 2 * j)
            if ro == 0: return (cp + d) & 0xFFFF
            gi = u16(cm, ranges + 2 * j + ro + 2 * (cp - st))
            return (gi + d) & 0xFFFF if gi else 0
    return 0

ELL = cmap_lookup(0x2026); DOT = cmap_lookup(0x2E)
if ELL and DOT and parsed[DOT] is not None:
    padv = newadv[DOT]
    parsed[ELL] = {'simple': False, 'ins': b'', 'bbox': (0, 0, 0, 0), 'comps': [
        {'flags': 0x1 | 0x2 | (0x20 if k < 2 else 0), 'gid': DOT, 'a1': k * padv, 'a2': 0, 'tr': None, 'traw': b''} for k in range(3)]}
    newpts[ELL] = [(k * padv, 0) for k in range(3)]
    newadv[ELL] = 3 * padv
    ppx[ELL] = 0
    print('ellipsis gid', ELL, '-> 3 x period gid', DOT, 'advance', 3 * padv)

# ---- 경계 상자 (부품 글리프는 따라 들어가 계산)
bboxcache = {}
def outline(gid, depth=0):
    g = parsed[gid]
    if g is None: return []
    if g['simple']: return newpts[gid]
    out = []
    for k, c in enumerate(g['comps']):
        pts = outline(c['gid'], depth + 1)
        tr = c['tr']
        ox, oy = newpts[gid][k] if c['flags'] & 2 else (0, 0)
        for x, y in pts:
            if tr is None: X, Y = x, y
            elif len(tr) == 1: X, Y = x * tr[0], y * tr[0]
            elif len(tr) == 2: X, Y = x * tr[0], y * tr[1]
            else: X, Y = x * tr[0] + y * tr[2], x * tr[1] + y * tr[3]
            out.append((X + ox, Y + oy))
    return out

def bbox(gid):
    pts = outline(gid)
    if not pts: return (0, 0, 0, 0)
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    return (int(math.floor(min(xs))), int(math.floor(min(ys))), int(math.ceil(max(xs))), int(math.ceil(max(ys))))

# ---- glyf 다시 쓰기
def enc_simple(g, pts, bb):
    out = bytearray(struct.pack('>hhhhh', len(g['ends']), *bb))
    for e in g['ends']: out += struct.pack('>H', e)
    out += struct.pack('>H', len(g['ins'])) + g['ins']
    fl = []; xb = bytearray(); yb = bytearray()
    px = py = 0
    for k, (x, y) in enumerate(pts):
        f = g['flags'][k] & ON
        if k == 0: f |= g['flags'][0] & OVL
        dx, dy = x - px, y - py; px, py = x, y
        if dx == 0: f |= XSAME
        elif -255 <= dx <= 255: f |= XS | (XSAME if dx > 0 else 0); xb.append(abs(dx))
        else: xb += struct.pack('>h', dx)
        if dy == 0: f |= YSAME
        elif -255 <= dy <= 255: f |= YS | (YSAME if dy > 0 else 0); yb.append(abs(dy))
        else: yb += struct.pack('>h', dy)
        fl.append(f)
    k = 0
    while k < len(fl):
        r = 0
        while k + r + 1 < len(fl) and fl[k + r + 1] == fl[k] and r < 255: r += 1
        if r >= 1: out += bytes([fl[k] | REP, r]); k += r + 1
        else: out.append(fl[k]); k += 1
    out += xb + yb
    return out

def enc_comp(g, pts, bb):
    out = bytearray(struct.pack('>hhhhh', -1, *bb))
    for k, c in enumerate(g['comps']):
        f = (c['flags'] | 1)   # 늘 16비트 인자
        a1, a2 = pts[k]
        out += struct.pack('>HH', f, c['gid'])
        if f & 2: out += struct.pack('>hh', a1, a2)
        else: out += struct.pack('>HH', a1 & 0xFFFF, a2 & 0xFFFF)
        out += c['traw']
    if g['ins'] or any(c['flags'] & 0x100 for c in g['comps']):
        out += struct.pack('>H', len(g['ins'])) + g['ins']
    return out

newglyf = bytearray(); newloca = []
gb = {}
for gid in range(nglyphs):
    newloca.append(len(newglyf))
    g = parsed[gid]
    if g is None: gb[gid] = None; continue
    bb = bbox(gid); gb[gid] = bb
    rec = enc_simple(g, newpts[gid], bb) if g['simple'] else enc_comp(g, newpts[gid], bb)
    newglyf += rec
    while len(newglyf) % 4: newglyf.append(0)
newloca.append(len(newglyf))
for gid in range(nglyphs):
    bb = gb[gid]
    newlsb[gid] = otround(bb[0] - ppx[gid]) if bb is not None else 0

# ---- 다른 표 고치기
loca_b = b''.join(struct.pack('>I', o) for o in newloca)
struct.pack_into('>h', head, 50, 1)
bbs = [b for b in gb.values() if b is not None and b != (0, 0, 0, 0)]
struct.pack_into('>hhhh', head, 36, min(b[0] for b in bbs), min(b[1] for b in bbs), max(b[2] for b in bbs), max(b[3] for b in bbs))
struct.pack_into('>I', head, 8, 0)
hmtx_b = bytearray()
for k in range(nglyphs):
    if k < nhm: hmtx_b += struct.pack('>Hh', newadv[k], newlsb[k])
    else: hmtx_b += struct.pack('>h', newlsb[k])
struct.pack_into('>H', hhea, 10, max(newadv[:nhm]))
if VMET:
    struct.pack_into('>hhh', hhea, 4, VMET[0], VMET[1], VMET[2])
mins = [newlsb[k] for k in range(nglyphs) if gb[k]]
struct.pack_into('>h', hhea, 12, min(mins))
struct.pack_into('>h', hhea, 14, min(newadv[k] - newlsb[k] - (gb[k][2] - gb[k][0]) for k in range(nglyphs) if gb[k]))
struct.pack_into('>h', hhea, 16, max(newlsb[k] + (gb[k][2] - gb[k][0]) for k in range(nglyphs) if gb[k]))

os2 = bytearray(tabs['OS/2']); struct.pack_into('>H', os2, 4, int(wght))
if VMET:
    struct.pack_into('>HH', os2, 74, VMET[0], -VMET[1])   # usWinAscent·usWinDescent
# 이름: 굵기 하나짜리 보통 글꼴로 (가변 글꼴 이름·축 이름은 뺀다)
STYLE = 'Bold' if wght >= 700 else 'Regular'
nm = tabs['name']; ncnt, nso = u16(nm, 2), u16(nm, 4)
fam = None; recs = []
for k in range(ncnt):
    pid, eid, lid, nid, ln, off = struct.unpack_from('>HHHHHH', nm, 6 + 12 * k)
    raw = nm[nso + off:nso + off + ln]
    if pid == 3 and nid == 16 and lid == 0x409: fam = raw.decode('utf-16-be')
    if pid != 3 or nid in (1, 2, 4, 6, 16, 17, 25) or nid >= 256: continue
    recs.append((pid, eid, lid, nid, raw))
fam = fam or 'Noto Sans KR'
for nid, val in ((1, fam), (2, STYLE), (4, fam + (' Bold' if STYLE == 'Bold' else '')), (6, fam.replace(' ', '') + '-' + STYLE)):
    recs.append((3, 1, 0x409, nid, val.encode('utf-16-be')))
recs.sort(key=lambda r: r[:4])
stor = bytearray(); rb = bytearray()
for pid, eid, lid, nid, raw in recs:
    rb += struct.pack('>HHHHHH', pid, eid, lid, nid, len(raw), len(stor)); stor += raw
name_b = struct.pack('>HHH', 0, len(recs), 6 + 12 * len(recs)) + bytes(rb) + bytes(stor)
struct.pack_into('>H', head, 44, 1 if STYLE == 'Bold' else 0)
struct.pack_into('>H', os2, 62, 0x20 if STYLE == 'Bold' else 0x40)
print('names', fam, STYLE)

out_tabs = dict(tabs)
for t in ('fvar', 'gvar', 'avar', 'HVAR', 'STAT', 'MVAR', 'cvar'):
    out_tabs.pop(t, None)
out_tabs.update({'name': name_b, 'glyf': bytes(newglyf), 'loca': loca_b, 'head': bytes(head), 'hmtx': bytes(hmtx_b), 'hhea': bytes(hhea), 'OS/2': bytes(os2)})

def checksum(b):
    b = b + b'\0' * ((4 - len(b) % 4) % 4)
    return sum(struct.unpack('>%dI' % (len(b) // 4), b)) & 0xFFFFFFFF

tags = sorted(out_tabs)
nt = len(tags)
es = int(math.log2(nt)); sr = (2 ** es) * 16
hdr = bytearray(struct.pack('>IHHHH', 0x00010000, nt, sr, es, nt * 16 - sr))
off = 12 + 16 * nt
body = bytearray(); dirs = bytearray()
for t in tags:
    b = out_tabs[t]
    dirs += struct.pack('>4sIII', t.encode('latin1'), checksum(b), off + len(body), len(b))
    body += b
    while len(body) % 4: body.append(0)
font = bytearray(hdr + dirs + body)
hoff = 12 + 16 * nt + sum((len(out_tabs[t]) + 3) // 4 * 4 for t in tags[:tags.index('head')])
adj = (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF
struct.pack_into('>I', font, hoff + 8, adj)
open(dst, 'wb').write(font)
print('wrote', dst, len(font), 'bytes; glyf', len(newglyf), 'orig glyf', len(glyf))
