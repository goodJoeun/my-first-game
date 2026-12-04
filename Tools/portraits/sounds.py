# CC0 녹음 → 게임 소리 (Resources/Sounds/*.wav). 걸음을 하나씩 잘라 잡음을 줄이고 직업별 묶음을 만든다.
# 사용: python sounds.py 출력폴더
import os, sys, json
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, stft, istft, resample_poly, spectrogram
from math import gcd
R = 44100; HERE = "D:/sdgen/sounds/"


def load(p):
    r, x = wavfile.read(HERE + p); x = x.astype(np.float64) / (np.iinfo(x.dtype).max if np.issubdtype(x.dtype, np.integer) else 1)
    if x.ndim > 1: x = x.mean(1)
    if r != R: g = gcd(r, R); x = resample_poly(x, R // g, r // g)
    return x - x.mean()


def filt(x, lo=None, hi=None, order=2):
    if lo: x = sosfilt(butter(order, lo, "hp", fs=R, output="sos"), x)
    if hi: x = sosfilt(butter(order, hi, "lp", fs=R, output="sos"), x)
    return x


def denoise(x, k=1.6, floor=.06):
    """조용한 구간의 소리 결을 빼낸다 (오래된 녹음의 테이프 잡음)"""
    f, t, Z = stft(x, R, nperseg=1024, noverlap=768); m = np.abs(Z); e = m.sum(0); q = m[:, e <= np.percentile(e, 25)]; n = q.mean(1) + k * q.std(1)
    g = np.clip((m - n[:, None]) / np.maximum(m, 1e-9), floor, 1); g = np.apply_along_axis(lambda a: np.convolve(a, np.ones(3) / 3, "same"), 1, g); _, y = istft(Z * g, R, nperseg=1024, noverlap=768); return y[:len(x)]


def env(x, ms=6): n = int(R * ms / 1000); return np.sqrt(np.convolve(x ** 2, np.ones(n) / n, "same"))


def steps(x, mingap=.22, thr=.22):
    """걸음 시작 위치들 (가장 큰 걸음의 thr 배를 넘는 봉우리)"""
    e = env(x); top = np.percentile(e, 99.7); out = []; i = 0
    while i < len(e):
        if e[i] > thr * top:
            w = e[i:i + int(.10 * R)]; pk = i + int(np.argmax(w)); s = pk
            while s > 0 and pk - s < .03 * R and e[s] > .12 * e[pk]: s -= 1
            out.append((s, pk, e[pk])); i = pk + int(mingap * R)
        else: i += 1
    return out


def tonal(y):
    """걸음 조각에 음높이가 있는 소리(구두 밑창의 삑, 마루의 웅)가 계속 남아 있는가. 사람 목소리처럼 들린다.
    (가장 튀어나온 주파수가 이웃보다 몇 배 큰가, 소리가 나는 동안 그 주파수가 계속 있는가)"""
    f, t, S = spectrogram(y, R, nperseg=2048, noverlap=1536); e = S.sum(0); S = S[:, e > .15 * e.max()]
    b = (f > 250) & (f < 3500); sp = S[b].mean(1); loc = np.array([np.median(sp[max(0, i - 10):i + 10]) for i in range(len(sp))]); pk = sp / (loc + 1e-12)
    i = np.argmax(pk); return pk[i] > 25 and (S[b][i] / (S[b].max(0) + 1e-12) > .3).mean() > .8


def cut(x, want, length, pre=.004, thr=.22, mingap=.22):
    """소리가 고르고 다음 걸음과 떨어진 것부터 want 개. 음높이가 남는 조각(tonal)은 뺀다"""
    st = steps(x, mingap, thr); e = env(x); med = np.median([s[2] for s in st]) if st else 0; c = []
    for k, (s, p, a) in enumerate(st):
        nxt = st[k + 1][0] if k + 1 < len(st) else len(x); room = min(length, (nxt - s) / R - .02)
        if room < length * .6 or s + int(length * R) > len(x): continue
        tail = e[min(p + int(room * .9 * R), len(e) - 1)] / a; c.append((abs(np.log(a / med)) + tail * 2, s, room))
    c.sort(); c = [q for q in c if not tonal(x[max(0, q[1] - int(pre * R)):q[1] + int(q[2] * R)])]; r = []
    for _, s, room in sorted(c[:want], key=lambda q: q[1]):
        y = x[max(0, s - int(pre * R)):s + int(room * R)].copy(); n = min(len(y), int(.05 * R)); y[-n:] *= np.linspace(1, 0, n) ** 1.5; m = int(.0015 * R); y[:m] *= np.linspace(0, 1, m); r.append(y)
    return r, len(st)


def pitch(y, f):
    n = int(len(y) / f); return np.interp(np.arange(n) * f, np.arange(len(y)), y)


def norm(y, pk=.8): return y / (np.abs(y).max() + 1e-9) * pk


def soft(y, t): return np.tanh(y / t) * t


def rustle(n, seed):                       # 비옷·패딩 스치는 소리: 진짜 봉지 소리 대신 녹음(0179 의 끌림)을 높은 대역만 남겨 얇게 깐다
    x = filt(load("bsb/0179.wav"), 2500, 9000); r = np.random.default_rng(seed); s = r.integers(0, len(x) - n); y = x[s:s + n]; return norm(y * np.hanning(n), 1)


def save(out, name, y, pk):
    y = norm(y, pk); wavfile.write(os.path.join(out, name + ".wav"), R, (np.clip(y, -1, 1) * 32767).astype(np.int16))


def loop(x, sec, fade=.6):
    f = int(fade * R); n = min(int(sec * R), len(x) - f - 1); x = x[:n + f]; k = np.linspace(0, 1, f); y = x[:n].copy(); y[:f] = x[:f] * np.sqrt(k) + x[n:n + f] * np.sqrt(1 - k); return y


if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); rep = {}
    src = {
        "leather": ("red/R10-23-Steady Leather Shoe.wav", .34, .25, dict(lo=60)), "tile": ("red/R10-22-Shoes on Tile Floor.wav", .32, .25, dict(lo=70)), "heel": ("red/R10-19-High Heels on Tile Floor.wav", .26, .25, dict(lo=120)),
        "boot": ("red/R10-09-Heavy Boots on Wooden Floor.wav", .38, .25, dict(lo=45)), "boot2": ("red/R10-21-Walking with Boots on Wooden Floor.wav", .36, .25, dict(lo=45)), "light": ("red/R10-25-Steady Light Steps.wav", .30, .25, dict(lo=60)),
        "slow": ("red/R10-26-Slow Footsteps on Tile and Wooden Floor.wav", .40, .25, dict(lo=50)), "slip": ("bsb/0179.wav", .46, .3, dict(lo=80)), "slip2": ("bsb/0373.wav", .42, .3, dict(lo=80)), "sneak": ("bsb/0514.wav", .26, .2, dict(lo=50)), "heel2": ("bsb/0166.wav", .26, .25, dict(lo=100)), "fast": ("bsb/1318.wav", .24, .18, dict(lo=60)),
    }
    S = {}
    for k, (p, ln, gap, f) in src.items():
        x = filt(denoise(load(p)), **f); S[k], n = cut(x, 8, ln, mingap=gap); e = env(x); snr = 20 * np.log10(np.percentile(e, 99.5) / (np.percentile(e, 20) + 1e-6)); rep[k] = (n, len(S[k]), round(snr, 1)); print(k, "steps found", n, "kept", len(S[k]), "snr dB", round(snr, 1))
    g = lambda k, i: S[k][i % len(S[k])]
    # 직업별 발소리. (원본, 음높이, 저역통과, 크기, 덧소리)
    roles = {
        "office": ("leather", 1.0, 9000, .80), "drunk": ("tile", .93, 6500, .78), "elder": ("slow", .96, 5200, .62), "nurse": ("light", 1.06, 3600, .42), "driver": ("light", .88, 4200, .60), "student": ("sneak", 1.10, 6500, .55), "college": ("sneak", 1.0, 5200, .55),
        "sport": ("sneak", 1.18, 7500, .50), "heavy": ("sneak", .80, 3800, .70), "heels": ("heel", 1.0, 12000, .80), "heels2": ("heel2", 1.04, 12000, .74), "hiker": ("boot", 1.08, 5200, .78), "labor": ("boot", .90, 4200, .88), "courier": ("boot2", 1.06, 4600, .74), "rider": ("boot2", .96, 4200, .78),
        "rubber": ("boot2", .86, 2400, .70), "slipper": ("slip", 1.0, 7000, .62), "shuffle": ("slip2", .92, 5200, .55), "casual": ("sneak", .96, 4400, .50), "mother": ("light", 1.0, 4800, .48),
    }
    for role, (k, p, hi, vol) in roles.items():
        for i in range(6):
            y = filt(pitch(g(k, i + (3 if role in ("college", "rider", "casual") else 0)), p * (1 + .015 * ((i * 37) % 5 - 2))), hi=hi)
            y = norm(y, 1)
            if role == "hiker": y = y + .22 * norm(np.pad(filt(pitch(g("slow", i), 1.1), 1200), (0, max(0, len(y))))[:len(y)], 1)      # 등산화 밑창의 거친 소리
            if role in ("rider", "rubber"): r = rustle(int(.20 * R), i); y[: len(r)] += .20 * r[: len(y)]                              # 비옷
            if role in ("drunk",): r = filt(g("slip", i), 600, 5000); n = min(len(r), len(y)); y[:n] += .30 * norm(r, 1)[:n]            # 발을 끈다
            if role == "labor": y = soft(y * 1.2, .9)
            save(out, f"step_{role}_{i + 1}", y, vol)
    # 노인의 지팡이 (걸음 두 번에 한 번)
    for i in range(3): save(out, f"cane_{i + 1}", filt(pitch(g("heel", i), .72)[: int(.14 * R)], 150, 4200), .5)
    # 매장 소리
    save(out, "chime", load("bsb/2079.wav")[: int(2.2 * R)] * np.r_[np.ones(int(1.4 * R)), np.linspace(1, 0, max(0, min(len(load("bsb/2079.wav")), int(2.2 * R)) - int(1.4 * R)))][: min(len(load("bsb/2079.wav")), int(2.2 * R))], .6)
    x = load("bsb/0063.wav"); e = env(x, 30); on = np.nonzero(e > .2 * e.max())[0]; save(out, "ring", x[max(0, on[0] - 400): on[0] + int(1.5 * R)], .6)
    save(out, "payphone_ring", x[max(0, on[0] - 400): on[0] + int(4.0 * R)], .55); save(out, "alarm", load("bsb/0268.wav"), .6); save(out, "beep", load("bsb/1417.wav"), .4)
    save(out, "fridge_hum", loop(filt(load("bsb/1157.wav"), 40, 3000)[int(6 * R):], 12), .35); save(out, "neon_buzz", loop(filt(load("bsb/2118.wav"), 80, 5000)[int(.5 * R):], 9), .25); save(out, "vent", loop(load("bsb/0032.wav"), min(6, len(load("bsb/0032.wav")) / R - .8)), .25)
    x = load("bsb/1158.wav"); e = env(x, 20); on = np.nonzero(e > .45 * e.max())[0]; save(out, "fridge_door", x[max(0, on[0] - 3000): on[0] + int(1.2 * R)], .5)
    x = filt(load("bsb/0680.wav"), 50, 2600); w = int(20 * R); q = [np.percentile(env(x[i:i + w], 40), 99) for i in range(0, len(x) - w - R, int(4 * R))]; i = int(np.argmin(q)) * int(4 * R); save(out, "outside_ambience", loop(x[i:i + w + R], 19), .35)
    print("files", len(os.listdir(out)), "MB", round(sum(os.path.getsize(os.path.join(out, f)) for f in os.listdir(out)) / 1e6, 1))
