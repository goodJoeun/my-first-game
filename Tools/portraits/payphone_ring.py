# 공중전화 벨 (Assets/Resources/Sounds/payphone_ring.wav)을 만든다. 12-12 사용자: "야외 순찰 중 공중전화가 너무 집 전화기 소리다".
# 예전 것은 440+480Hz 를 20Hz 로 떨게 한 전자식 벨(집 전화)이었다. 길가 공중전화는 쇠 상자 속 기계식 벨이다:
# 망치(클래퍼)가 두 개의 쇠 종을 1초에 20번 번갈아 때린다. 종마다 배음이 정수배가 아니고(쇠 접시의 떨림), 맞을 때마다 '틱' 하는
# 금속 소리가 나고, 울림이 다음 타격과 겹쳐 '따르르르릉' 하고 거칠게 떤다. 쇠 상자가 소리를 조금 울린다(짧은 반향, 대역 좁게).
# 한국 전화 벨 주기: 1초 울리고 2초 쉰다. 고리로 되풀이되므로 앞뒤가 이어지게 만든다 (3.2초).
# 사용: python payphone_ring.py  →  payphone_ring.wav 와 검사 그림 payphone_ring.png
import os, numpy as np, soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "../../Assets/Resources/Sounds/payphone_ring.wav"))
SR = 44100
RING, LOOP = 1.15, 3.2
rng = np.random.default_rng(12)

# 쇠 종 둘: (기본 높이, 배음 비, 크기, 울림 시간)
MODES = [1.0, 1.594, 2.136, 2.296, 2.653, 2.918, 3.156, 3.501, 4.06]
AMPS = [1.0, 0.75, 0.55, 0.30, 0.42, 0.25, 0.22, 0.15, 0.10]
DECAY = [0.42, 0.30, 0.22, 0.20, 0.16, 0.13, 0.11, 0.09, 0.07]
GONGS = [1180.0, 1365.0]

n = int(LOOP * SR)
y = np.zeros(n + SR)   # 끝의 여운은 앞으로 접어 넣는다
t = np.arange(int(0.9 * SR)) / SR
strikes = np.arange(0.0, RING, 1 / 19.5)
PH = [[rng.random() * 2 * np.pi for _ in MODES] for _ in GONGS]   # 같은 종은 같은 결로 다시 울린다 (맞을 때마다 결이 바뀌면 '웅웅' 맥놀이)
for k, s0 in enumerate(strikes):
    gi = k % 2
    g = GONGS[gi] * (1 + rng.normal(0, 0.001))
    hit = (0.8 + 0.2 * rng.random()) * min(1.0, (k + 1) / 2.5)   # 처음 두어 번은 덜 세다 (망치가 흔들리기 시작)
    last = k >= len(strikes) - 2
    # 울리는 동안은 망치가 곧 다시 와서 종을 누른다: 한 번 맞은 울림이 짧다 (따르르르). 마지막 두 번만 길게 남는다
    short = 1.0 if last else 0.28
    s = np.zeros_like(t)
    for j, (m, a, d) in enumerate(zip(MODES, AMPS, DECAY)):
        s += a * np.sin(2 * np.pi * g * m * t + PH[gi][j]) * np.exp(-t / (d * short * (0.8 if last else 1.0)))
    # 망치가 닿는 '틱' (짧은 쇳소리 잡음)
    click = rng.normal(0, 1, len(t)) * np.exp(-t / 0.0025)
    click = np.convolve(click, [1, -0.7], "same")
    s = s * hit + click * 0.9 * hit
    # 망치가 종을 누르고 있는 동안 울림이 눌린다 (다음 타격 직전까지 반쯤 막힌다): 거칠게 떠는 소리
    damp = 1 - 0.45 * np.exp(-((t - 0.012) / 0.006) ** 2)
    s *= damp
    i0 = int(s0 * SR)
    y[i0:i0 + len(t)] += s
# 고리: 끝을 앞에 더한다
y[:SR] += y[n:n + SR]
y = y[:n]

# 쇠 상자: 짧은 반향(여러 갈래 지연) + 높은 쪽·낮은 쪽을 깎는다
def comb(x, delay, fb):
    d = int(delay * SR); out = x.copy()
    for i in range(d, len(out)): out[i] += fb * out[i - d]
    return out
box = 0.6 * y + 0.22 * comb(y, 0.0031, 0.35) + 0.18 * comb(y, 0.0047, 0.3)
from scipy.signal import butter, sosfiltfilt
box = sosfiltfilt(butter(2, [420, 7200], "bandpass", fs=SR, output="sos"), box)
# 아주 조금 찌그러진다 (오래된 벨, 상자 떨림)
box = np.tanh(box / (np.abs(box).max() * 0.7))
# 크기: 예전 파일의 소리 나는 부분 평균에 맞춘다
old_rms = 0.11
if os.path.exists(OUT):
    o, r = sf.read(OUT)
    if o.ndim > 1: o = o.mean(1)
    a = np.abs(o); thr = a.max() * 0.1
    w = np.convolve(a > thr, np.ones(441) / 441, "same") > 0.5
    if w.any(): old_rms = float(np.sqrt((o[w] ** 2).mean()))
on = np.arange(n) < int((RING + 0.25) * SR)
box *= old_rms / np.sqrt((box[on] ** 2).mean())
peak = np.abs(box).max()
if peak > 0.95: box *= 0.95 / peak
sf.write(OUT, box.astype(np.float32), SR, subtype="PCM_16")
print("wrote", OUT, "%.2fs" % (n / SR), "rms %.3f peak %.3f" % (np.sqrt((box[on] ** 2).mean()), np.abs(box).max()))

def sheet(x, path):
    """파형과 스펙트로그램 (0~8kHz) 그림"""
    from scipy.signal import spectrogram
    from PIL import Image
    f, tt, S = spectrogram(x, SR, nperseg=1024, noverlap=768)
    S = 10 * np.log10(S[f < 8000] + 1e-10); S = np.clip((S - S.max() + 70) / 70, 0, 1)[::-1]
    img = (np.stack([S ** 0.8, S ** 1.6, S ** 3], -1) * 255).astype(np.uint8)
    sp = Image.fromarray(img).resize((900, 240))
    wave = np.full((120, 900), 255, np.uint8)
    xs = np.linspace(0, len(x) - 1, 900).astype(int)
    for i in range(899):
        seg = x[xs[i]:xs[i + 1] + 1]
        lo, hi = int(60 - seg.max() * 58), int(60 - seg.min() * 58)
        wave[max(0, lo):min(120, hi + 1), i] = 0
    out = Image.new("RGB", (900, 360)); out.paste(Image.fromarray(wave).convert("RGB"), (0, 0)); out.paste(sp, (0, 120)); out.save(path)


if __name__ == "__main__":
    sheet(box, os.path.join(HERE, "payphone_ring.png"))
