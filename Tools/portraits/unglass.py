# 사진에 그려진 안경테를 텍스처에서 지운다 (그 자리는 RealVisXL 로 맨 살을 다시 그린다). 게임이 3D 안경테를 씌우게 하려고.
#   그려진 테는 얼굴 면에 붙어 있어 옆에서 보면 뺨에 인쇄한 것처럼 납작하다 (12-11 f_20 "종이를 접은 것 같다").
#   지운 얼굴은 CharacterModels.GlassesErased 에 넣어야 3D 테가 씌워진다. 지운 뒤에는 maps.py(사진 주름 노멀), lidtex.py(감은 눈) 를 다시.
#   python unglass.py <Characters 폴더> <id> [-n|-m]   -n: 텍스처는 그대로, unglass_prev/<id>.jpg 에 정면 전·후만. -m: 지울 곳만
#   한 번만 (두 번 돌리면 지운 자리를 또 다시 그린다).
import os, sys
import numpy as np, cv2
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr

PXM = 8.0                 # 정면 그림: 1mm 당 화소
DARK, BRIGHT = .10, .09   # 테로 보는 밝기 차 (둘레보다 어두운 검은 테, 밝은 은빛 테)
BAND = 1.5                # 찾은 렌즈 테 둘레에서 이만큼(mm) 안팎을 지운다
SD = "D:/sdgen/RealVisXL"
PROMPT = "close-up photo of the bare face of an older Korean man, eyes, eyebrows, cheeks and nose bridge, natural skin texture, sun-tanned wrinkled skin"
PROMPT2 = "photorealistic skin, pores, soft studio light, sharp focus"
NEG = "glasses, eyeglasses, spectacles, frame, rim, lines, metal, reflection, sunglasses"
NEG2 = "blurry, smooth plastic skin, painting, cartoon, makeup, tattoo, scar"


def view(c, tex, cen, W, H, side=0):
    """텍스처 그대로(빛 없이) 찍은 그림, 화소마다 UV·3D 자리, 메시가 덮인 곳.
    side 0: 앞에서 (화면 오른쪽 = 손님 왼쪽). side ±1: 손님의 ±x 옆에서 (얼굴 앞이 화면 왼쪽, 뒤통수가 오른쪽)"""
    P = c.P - np.array(cen)
    if side == 0: u, d = -P[:, 0], P[:, 2]
    else: u, d = -P[:, 2], P[:, 0] * side
    XY = np.stack([W / 2 + u * 1000 * PXM, H / 2 - P[:, 1] * 1000 * PXM], 1)
    o = npr.raster(XY, d, c.F, np.hstack([c.UV, c.P]), W, H)
    m = ~np.isnan(o[..., 0]); th, tw = tex.shape[:2]
    im = np.full((H, W, 3), .8, np.float32)
    im[m] = tex[np.clip(((1 - o[m][:, 1]) * th).astype(int), 0, th - 1), np.clip((o[m][:, 0] * tw).astype(int), 0, tw - 1)]
    return im, o, m, XY


def lines(im, m):
    """테처럼 가는 선: 둘레보다 어둡거나(검은 테) 밝은(은빛 반사) 곳의 세기"""
    lum = im @ np.array([.3, .59, .11], np.float32); k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (31, 31))
    bh = cv2.morphologyEx(lum, cv2.MORPH_BLACKHAT, k); tp = cv2.morphologyEx(lum, cv2.MORPH_TOPHAT, k)
    return cv2.GaussianBlur((bh + tp) * m, (0, 0), 2), bh * m, tp * m


def trace_ring(S, c0, r0=14., r1=36., NB=144, NR=89, lam=.004):
    """렌즈 가운데 c0 에서 각도마다 테까지 거리를 고른다: 선 세기가 큰 곳, 옆 각도와 거리가 갑자기 바뀌지 않게 (닫힌 고리 DP)"""
    from scipy.ndimage import map_coordinates
    ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi; rr = np.linspace(r0, r1, NR) * PXM
    xs = c0[0] + np.cos(ang)[:, None] * rr[None]; ys = c0[1] + np.sin(ang)[:, None] * rr[None]
    V = map_coordinates(S, [ys.ravel(), xs.ravel()], order=1, mode="constant").reshape(NB, NR)
    V = V / (np.percentile(V, 99) + 1e-6)
    jump = lam * np.abs(np.arange(NR)[:, None] - np.arange(NR)[None]) ** 1.5
    best = None
    for start in range(0, NR, 4):                                   # 고리가 닫히게: 처음 거리를 정하고 마지막이 그 거리로 돌아오게
        cost = np.full(NR, 1e9); cost[start] = -V[0, start]; back = []
        for i in range(1, NB):
            t = cost[None, :] + jump; j = t.argmin(1); cost = t[np.arange(NR), j] - V[i]; back.append(j)
        total = cost + jump[:, start]; e = int(total.argmin())
        if best is None or total[e] < best[0]:
            path = [e]
            for j in reversed(back): path.append(int(j[path[-1]]))
            best = (total[e], path[::-1])
    R = rr[np.array(best[1])]
    c1 = np.array([(c0[0] + np.cos(ang) * R).mean(), (c0[1] + np.sin(ang) * R).mean()])
    return c1, R


def ring_dist(c0, R, xx, yy):
    NB = len(R); a = np.arctan2(yy - c0[1], xx - c0[0]); r = np.hypot(xx - c0[0], yy - c0[1])
    f = (a + np.pi) / (2 * np.pi) * NB - .5; i0 = np.floor(f).astype(int) % NB; t = f - np.floor(f)
    return r - (R[i0] * (1 - t) + R[(i0 + 1) % NB] * t)


def straight(S, m, start, side, reach=36., spread=35.):
    """경첩에서 옆으로 뻗은 곧은 다리: 각도·시작 높이를 바꿔 가며 선 세기 평균이 가장 큰 직선 (얼굴 밖에서 멈춘다)"""
    best = (-1, None)
    for a in np.radians(np.arange(-spread, spread + .1, 1.5)):
        for dy in np.arange(-3, 3.1, .5) * PXM:
            pts = []
            for t in np.arange(0, reach * PXM, 2):
                x = int(start[0] + side * np.cos(a) * t); y = int(start[1] + dy - np.sin(a) * t)
                if not (0 <= x < S.shape[1] and 0 <= y < S.shape[0]) or not m[y, x]: break
                pts.append((x, y))
            if len(pts) < 8 * PXM / 2: continue
            v = np.mean([S[y, x] for x, y in pts[:int(18 * PXM / 2)]])
            if v > best[0]: best = (v, pts)
    return best[1] or []


def bridge(S, a, b, up=5.):
    """두 렌즈 안쪽 끝 사이 코걸이: 열마다 위아래로 조금씩만 옮기며 선 세기가 큰 길"""
    x0, x1 = sorted([int(a[0]), int(b[0])]); y0 = int((a[1] + b[1]) / 2); ys = np.arange(int(y0 - up * PXM), int(y0 + up * PXM))
    V = np.stack([S[ys, x] / (S[ys, x].max() + 1e-6) for x in range(x0, x1)]); cost = -V[0]; back = []
    for i in range(1, len(V)):
        t = np.stack([np.roll(cost, 1), cost, np.roll(cost, -1)]) + np.array([[.15], [0], [.15]]); t[0, 0] = t[2, -1] = 1e9; j = t.argmin(0)
        cost = t[j, np.arange(len(ys))] - V[i]; back.append(j)
    k = int(cost.argmin()); path = [k]
    for j in reversed(back): k = k + (j[k] - 1); path.append(k)
    return [(x0 + i, ys[k]) for i, k in enumerate(path[::-1])]


def find_frame(im, m, eyes, W, H, X, Y):
    S, bh, tp = lines(im, m)
    dark = (bh > DARK) & m; arm = np.zeros((H, W), np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(dark.astype(np.uint8), 8)
    frame = lab == (np.argmax(st[1:, cv2.CC_STAT_AREA]) + 1)          # 두 렌즈가 코걸이로 이어진 가장 큰 덩어리 (코걸이·코받침)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); band = np.zeros((H, W), np.uint8); rings = []; inner = []; ends = []
    for e in eyes:
        c0 = np.array([X(e[0]), Y(e[1]) + 5 * PXM])                     # 렌즈 가운데는 눈보다 조금 아래
        for _ in range(2): c0, R = trace_ring(S, c0)
        rings.append((c0, R))
        band |= (np.abs(ring_dist(c0, R, xx, yy)) < BAND * PXM).astype(np.uint8)
        # 다리: 테의 바깥 위 끝(경첩)에서 옆으로
        side = int(np.sign(c0[0] - W / 2)); NB = len(R); ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi
        px = c0[0] + np.cos(ang) * R; py = c0[1] + np.sin(ang) * R; up = py < c0[1] - R.min() * .2
        i = np.argmax(px * side * up - 1e9 * (~up)); hinge = (px[i], py[i])
        path = straight(S, m, hinge, side)
        for p in path: cv2.circle(arm, (int(p[0]), int(p[1])), int(1.4 * PXM), 1, -1)
        ends.append((side, path[-1] if path else hinge))
        j = np.argmax(-px * side * up - 1e9 * (~up)); inner.append((px[j], py[j]))
    for p in bridge(S, *inner): cv2.circle(band, (int(p[0]), int(p[1])), int(1.4 * PXM), 1, -1)
    ell = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(r * PXM) * 2 + 1,) * 2)
    near = cv2.dilate(band | arm, ell(3)).astype(bool)
    mask = band.astype(bool) | arm.astype(bool) | (cv2.dilate(frame.astype(np.uint8), ell(.4)).astype(bool) & near)
    # 테 바로 안쪽에 비껴 남은 은빛 반사: 각도마다 테 안쪽 4mm 까지에서 가장 밝은 선이 뚜렷하면 그 둘레도 지운다
    from scipy.ndimage import map_coordinates
    tps = cv2.GaussianBlur(tp, (0, 0), 1.5)
    for c0, R in rings:
        NB = len(R); ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi; dr = np.arange(-4, 1.01, .25) * PXM
        rr = R[:, None] + dr[None]; V = map_coordinates(tps, [c0[1] + np.sin(ang)[:, None] * rr, c0[0] + np.cos(ang)[:, None] * rr], order=1)
        k = V.argmax(1); R2 = np.where(V.max(1) > BRIGHT, R + dr[k], np.nan)
        d = ring_dist(c0, np.nan_to_num(R2, nan=-1e3), xx, yy)
        mask |= np.abs(d) < .9 * PXM
    # 다리 둘레의 굵은 경첩 덩어리 (black-hat 창보다 커서 어두운 정도로 본다)
    lum = im @ np.array([.3, .59, .11], np.float32)
    mask |= cv2.dilate(((lum < .22) & cv2.dilate(arm, ell(3)).astype(bool)).astype(np.uint8), ell(.6)).astype(bool)
    return mask & m, ends


def paint(im, mask, seed=7, strength=.55, prompt=PROMPT):
    """mask 자리를 다시 그린다 (밖은 그대로). 먼저 둘레 색으로 메워 테 모양을 없앤 뒤(Telea), 그 위에 RealVisXL 로 살결을 입힌다.
    처음부터 RealVisXL 에 맡기면 둘레의 렌즈 빛·자국을 보고 투명한 테를 다시 그린다."""
    import torch
    from diffusers import StableDiffusionXLInpaintPipeline, DPMSolverMultistepScheduler
    fill = cv2.inpaint((im * 255).astype(np.uint8), mask.astype(np.uint8) * 255, 7, cv2.INPAINT_TELEA).astype(np.float32) / 255
    wide = cv2.dilate(mask.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(2 * PXM) | 1,) * 2))
    ys, xs = np.nonzero(wide); H, W = mask.shape; pad = int(10 * PXM)
    x0, x1, y0, y1 = max(xs.min() - pad, 0), min(xs.max() + pad, W), max(ys.min() - pad, 0), min(ys.max() + pad, H)
    crop = fill[y0:y1, x0:x1]; cm = wide[y0:y1, x0:x1]
    s = 1344 / max(crop.shape[:2]); w8 = int(round(crop.shape[1] * s / 64)) * 64; h8 = int(round(crop.shape[0] * s / 64)) * 64
    img = Image.fromarray((crop * 255).astype(np.uint8)).resize((w8, h8), Image.LANCZOS)
    mk = Image.fromarray(cm * 255).resize((w8, h8), Image.BILINEAR)
    pipe = StableDiffusionXLInpaintPipeline.from_pretrained(SD, dtype=torch.float16, variant="fp16", use_safetensors=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
    pipe.enable_model_cpu_offload()
    out = pipe(prompt=prompt, prompt_2=PROMPT2, negative_prompt=NEG, negative_prompt_2=NEG2, image=img, mask_image=mk,
               width=w8, height=h8, strength=strength, num_inference_steps=40, guidance_scale=5.0,
               generator=torch.Generator("cuda").manual_seed(seed)).images[0]
    out = np.asarray(out.resize((x1 - x0, y1 - y0), Image.LANCZOS)).astype(np.float32) / 255
    soft = cv2.GaussianBlur(cm.astype(np.float32), (0, 0), 1.5 * PXM / 2)[..., None]
    res = fill.copy(); res[y0:y1, x0:x1] = crop * (1 - soft) + out * soft
    return res, cv2.GaussianBlur(wide.astype(np.float32), (0, 0), 1.5 * PXM / 2) > .01


def write_back(c, tex, o, m, res, mask):
    """정면 그림에서 다시 그린 자리를 텍스처 칸에 옮긴다 (그 칸에 떨어진 화소들의 평균)"""
    th, tw = tex.shape[:2]; soft = cv2.GaussianBlur(cv2.dilate(mask.astype(np.float32), np.ones((9, 9), np.uint8)), (0, 0), 2)
    sel = m & (soft > .01); uv = o[sel][:, :2]
    ti = np.clip(((1 - uv[:, 1]) * th).astype(int), 0, th - 1); tj = np.clip((uv[:, 0] * tw).astype(int), 0, tw - 1)
    acc = np.zeros((th, tw, 3)); cnt = np.zeros((th, tw)); wa = np.zeros((th, tw))
    np.add.at(acc, (ti, tj), res[sel]); np.add.at(cnt, (ti, tj), 1); np.add.at(wa, (ti, tj), soft[sel])
    hit = cnt > 0; out = tex.copy(); a = (wa[hit] / cnt[hit])[:, None]
    out[hit] = tex[hit] * (1 - a) + (acc[hit] / cnt[hit][:, None]) * a
    # 조각 밖 여백(겹쳐 읽히는 테두리)에도 옆 칸 색을 번지게 한다: 남은 테가 조각 경계에 점선으로 보이지 않게
    cov = np.isnan(npr.raster(np.stack([c.UV[:, 0] * tw, (1 - c.UV[:, 1]) * th], 1), np.zeros(len(c.P)), c.F, np.ones((len(c.P), 1)), tw, th)[..., 0])
    near = cv2.dilate(hit.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) & cov
    if near.any():
        from scipy.ndimage import distance_transform_edt
        _, (iy, ix) = distance_transform_edt(~hit, return_indices=True)
        out[near] = out[iy[near], ix[near]]
    return out


def side_arm(S, m, im, start):
    """옆에서 본 그림: 관자놀이에서 귀 쪽(화면 오른쪽)으로 머리카락 가장자리를 따라가는 다리. 시작은 앞 그림에서 찾은 다리 끝"""
    arm = np.zeros(S.shape, np.uint8); path = straight(S, m, start, 1, reach=60., spread=14.)
    for p in path: cv2.circle(arm, (int(p[0]), int(p[1])), int(1.6 * PXM), 1, -1)
    ell = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(r * PXM) * 2 + 1,) * 2)
    lum = im @ np.array([.3, .59, .11], np.float32); near = cv2.dilate(arm, ell(2.5)).astype(bool)
    _, bh, tp = lines(im, m)
    mask = arm.astype(bool) | cv2.dilate((((bh > DARK) | (tp > BRIGHT) | (lum < .22)) & near).astype(np.uint8), ell(.4)).astype(bool)
    return mask & m, path


def main(D, fid, prev):
    c = Chr(f"{D}/{fid}.bytes"); sp = c.spots; eyes = [np.array(sp["eye_left"]), np.array(sp["eye_right"])]; ey = (eyes[0] + eyes[1]) / 2
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255
    W, H = int(200 * PXM), int(120 * PXM); cen = (ey[0], ey[1] - .005, ey[2])
    X = lambda x: W / 2 - (x - cen[0]) * 1000 * PXM; Y = lambda y: H / 2 - (y - cen[1]) * 1000 * PXM
    im, o, m, _ = view(c, tex, cen, W, H)
    mask, ends = find_frame(im, m, eyes, W, H, X, Y)
    vis = (im * 255).astype(np.uint8).copy(); vis[mask] = (vis[mask] * .4 + np.array([255, 0, 0]) * .6).astype(np.uint8)
    os.makedirs("unglass_prev", exist_ok=True)
    if prev == "mask":
        rows = [vis]; out = tex
    else:
        res, changed = paint(im, mask)
        rows = [np.vstack([vis, (res * 255).astype(np.uint8)])]
        out = write_back(c, tex, o, m, res, changed)
    # 옆머리로 넘어간 다리: 앞에서 찾은 다리 끝에서 옆 그림으로 이어 찾는다
    for side, (px, py) in ends:
        p3 = o[int(py), int(px), 2:5]; cam = -int(np.sign(px - W / 2)); sc = (cen[0], cen[1], cen[2] - .06)
        im2, o2, m2, _ = view(c, out, sc, W, H, cam)
        u = W / 2 - (p3[2] - sc[2]) * 1000 * PXM; v = H / 2 - (p3[1] - sc[1]) * 1000 * PXM
        S2, _, _ = lines(im2, m2); mk2, _ = side_arm(S2, m2, im2, (u, v))
        v2 = (im2 * 255).astype(np.uint8).copy(); v2[mk2] = (v2[mk2] * .4 + np.array([255, 0, 0]) * .6).astype(np.uint8)
        cv2.circle(v2, (int(u), int(v)), 10, (0, 255, 0), 3)
        if prev == "mask": rows.append(v2); continue
        if not mk2.any(): continue
        res2, ch2 = paint(im2, mk2, prompt="close-up photo of the side of an older Korean man's head, temple, short grey hair, ear, sun-tanned skin")
        out = write_back(c, out, o2, m2, res2, ch2)
        rows.append(np.vstack([v2, (res2 * 255).astype(np.uint8)]))
    if prev == "mask":
        Image.fromarray(np.vstack(rows)).resize((W // 2, H * len(rows) // 2)).save(f"unglass_prev/{fid}_mask.jpg", quality=90); return
    if prev:
        Image.fromarray(np.hstack(rows)).resize((W * len(rows) // 2, H)).save(f"unglass_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    print(fid, "erased", int(mask.sum() / PXM / PXM), "mm2 in front")


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("-")]
    main(a[0], a[1], "mask" if "-m" in sys.argv else "-n" in sys.argv)
