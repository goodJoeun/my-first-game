# 밤의 배경 소리 여섯 (12-11, PLAN_RELEASE 6-1): 합성 드론 대신 CC0 음원을 쓴다.
# 사용: D:/sdgen/.venv/Scripts/python.exe music_build_1211.py          → Assets/Resources/Sounds/bgm_<분위기>.ogg
#       ... music_build_1211.py fridge                                 → 냉장고 소리에 가운데 음역 (12-16)
#       ... music_build_1211.py --dry                                   → 재기만 (게임 폴더는 그대로)
#       ... music_build_1211.py tense                                   → 그 분위기만
#
# 원본: D:/sdgen/sounds/music1211/ (dl = OpenGameArt 원본, x = 압축을 푼 것, fs = Freesound 미리 듣기 hq.ogg). 모두 페이지에 CC0.
# 고른 기준 (들어 보지 않고 스펙트로그램·크기 곡선으로): 꾸준한 드론·느린 화음만. 두드림·으르렁·딸깍·말소리처럼
#   게임의 단서(냉장고 소리·발소리·차임·호출벨)나 놀람과 헷갈릴 사건 소리가 든 곡은 뺐다.
# 하는 일: 44.1kHz 스테레오, 30Hz 밑 빼기, 구간 자르기, (이음매 없는 원본이 아니면) 끝을 처음에 겹쳐 되풀이 이음,
#   크기 맞추기: 평균 크기는 지금 합성 드론(-11dB)을 넘지 않고, A 가중 크기는 합성 드론(-32dB)보다 6dB 까지만 크게.
#   합성 드론은 거의 40~165Hz 라 귀에는 작다. 가운데 음역이 많은 곡을 평균 크기로만 맞추면 훨씬 크게 들린다.
#   저음뿐인 곡(blackout)은 봉우리 때문에 평균 크기가 못 미쳐 tanh 로 부드럽게 눌러 올린다(sat):
#   눌리면서 생기는 배음(100~300Hz)이 작은 스피커에서도 들리게 해 준다. 화음이 있는 곡은 누르지 않는다(찌그러진다).
import io, os, sys
import numpy as np
import soundfile  # libsndfile 1.2: flac·mp3·ogg 읽기, ogg 쓰기 (D:/sdgen/.venv)
from scipy.signal import resample_poly, butter, sosfiltfilt
from math import gcd
R=44100
def load(p, r_out=R):
    x,r=soundfile.read(io.BytesIO(open(p,'rb').read()),dtype='float64',always_2d=True)
    if x.shape[1]==1: x=np.repeat(x,2,1)
    x=x[:,:2]
    if r!=r_out: g=gcd(r,r_out); x=resample_poly(x,r_out//g,r//g,axis=0)
    return x
def db(v): return 20*np.log10(max(float(v),1e-9))
def rms_db(x): return db(np.sqrt(np.mean(np.asarray(x)**2)))
def a_db(x, r=R):
    """A 가중 평균 크기 (모노로 섞어 주파수 쪽에서 가중)"""
    m=x.mean(1) if x.ndim>1 else x
    n=1<<20; acc=0.0; cnt=0
    for i in range(0,len(m),n):
        s=m[i:i+n]
        if len(s)<4096: break
        X=np.fft.rfft(s); f=np.fft.rfftfreq(len(s),1/r); f2=f*f
        ra=(12194.0**2*f2*f2)/((f2+20.6**2)*np.sqrt((f2+107.7**2)*(f2+737.9**2))*(f2+12194.0**2)+1e-30)
        w=ra*10**(2.0/20)
        acc+=np.sum(np.abs(X*w)**2)*2/len(s)**2*len(s); cnt+=len(s)
    return db(np.sqrt(acc/max(cnt,1)))
def hp(x, hz, r=R): return sosfiltfilt(butter(2,hz,'hp',fs=r,output='sos'),x,axis=0)
def loop_xfade(x, sec, r=R):
    """끝 sec 초를 처음에 겹쳐(같은 세기 곡선) 이음매 없는 되풀이를 만든다. 길이는 sec 만큼 줄어든다"""
    n=int(sec*r)
    if sec<0.5:   # 짧게 겹칠 때(딸깍만 없애기)는 곧은 곡선: 이어지는 저음은 서로 닮아 같은 세기 곡선이면 불룩해진다
        w=np.linspace(0,1,n)[:,None]; head=x[:n]*w+x[-n:]*(1-w)
    else:
        t=np.linspace(0,np.pi/2,n)[:,None]; head=x[:n]*np.sin(t)+x[-n:]*np.cos(t)
    return np.concatenate([head,x[n:-n]],0)
def save_ogg(path, x, r=R, q=0.5):
    x=np.clip(x,-1,1)
    with soundfile.SoundFile(path,'w',samplerate=r,channels=x.shape[1],format='OGG',subtype='VORBIS',compression_level=1-q) as f:
        for i in range(0,len(x),r*4): f.write(x[i:i+r*4])

def bp(x, lo, hi, r=R): return sosfiltfilt(butter(2,[lo,hi],'bp',fs=r,output='sos'),x,axis=0)
def mid(x, amount, cut=70):
    """저음뿐인 소리에 가운데 음역을 더한다 (12-16 재평가: 6일차 blackout 은 98%, 냉장고 소리도 98% 가 120Hz 밑이라
    노트북·작은 스피커에서 거의 안 들렸다). 40~220Hz 를 세게 눌러(tanh)·접어(abs) 배음을 만들고 150~1600Hz 만 남겨 섞는다.
    같은 음의 배음이라 음정·분위기는 그대로이고, 70Hz 밑의 울림은 덜어 낸다. amount: 섞은 뒤 가운데 음역이 차지할 몫(0~1, 대략)"""
    low = bp(x, 40, 220)
    k = 1.0 / (np.sqrt(np.mean(low ** 2)) * 3 + 1e-9)
    h = np.tanh(low * k * 2.5) + 0.6 * (np.abs(low * k) - np.mean(np.abs(low * k)))
    h = bp(h, 150, 1600)
    base = hp(hp(x, cut), cut)   # 4차: 12-16 녹음에서 6일차만 바탕이 8dB 컸다 (거의 다 120Hz 밑)
    eb, eh = np.mean(base ** 2), np.mean(h ** 2)
    return base + h * np.sqrt(amount / (1 - amount) * eb / (eh + 1e-20))

SRC = "D:/sdgen/sounds/music1211/"
OUT = "D:/game/Assets/Resources/Sounds/"
SYNTH_RMS, SYNTH_A, A_ROOM = -11.0, -32.0, 6.0

# 분위기: (원본, 시작초, 끝초(None=끝까지), 겹칠 초(0.1 밑은 이음매의 딸깍만 없앤다), [sat], 출처 글)
RECIPES = {
    "empty_store":  ("dl/outpost_loop.flac", 0, None, 0.03,
                     "OpenGameArt 'The World Fell Silent' 묶음의 Outpost (되풀이판), Tsorthan Grove"),
    "missing_news": ("dl/the_world_fell_silent_loop.flac", 0, 102, 5,
                     "OpenGameArt 'The World Fell Silent' (되풀이판), Tsorthan Grove: 앞 102초 (뒤쪽의 부딪는 소리는 뺐다)"),
    "uneasy":       ("dl/The_Surreal_Truth.mp3", 0, 54.5, 3,
                     "OpenGameArt 'Ambience Pack 1 -- Sci Fi Horror' 의 The Surreal Truth, Joth: 끝의 빈 4초를 빼고 이음"),
    # 12-12 사용자: "쿵 쿵 거리는 소리가 반복돼 너무 거슬린다". 예전 곡(Freesound #457046 Horror Pulsating Drone Loop)은 13초짜리로,
    # 크기가 1초에 0.9번씩 출렁였다(변조 깊이 0.59, 다른 곡들은 0.1~0.2Hz 의 느린 숨뿐). 박동 없는 긴 곡으로 바꾸고 90Hz 밑의 둔한 울림도 뺀다.
    "tense":        ("x/horror_music__horror_loop.mp3", 0, None, 4, "hp90",
                     "OpenGameArt 'Horror Loop', TinyWorlds (mp3)"),
    "blackout":     ("fs/fs_512510.ogg", 30, 150, 5, "sat", "mid",
                     "Freesound #512510 Horror Drone Ambience, shelbyshark (미리 듣기 hq.ogg): 30~150초, 가운데 음역 배음을 더함(12-16)"),
    "last_night":   ("x/ambient_horror_track_01_0__ambient_horror_track01.wav", 0, None, 3,
                     "OpenGameArt 'Ambient Horror Track 01', CleytonKauffman (wav): 앞의 빈 구간을 빼고 이음"),
}


def build(name):
    r = RECIPES[name]
    src, a, b, xf, note = r[0], r[1], r[2], r[3], r[-1]
    sat = "sat" in r
    x = load(SRC + src)
    x = x[int(a * R): int(b * R) if b else len(x)]
    loud = np.where(np.abs(x).max(1) > 10 ** (-60 / 20))[0]   # 앞뒤의 빈 구간(-60dB 밑)은 뺀다
    x = x[loud[0]: loud[-1] + 1]
    x = hp(x, 90 if "hp90" in r else 30)
    if xf: x = loop_xfade(x, xf)
    if "mid" in r: x = mid(x, 0.4, 90)
    for _ in range(4 if sat else 1):
        g = min(SYNTH_RMS - rms_db(x), SYNTH_A + A_ROOM - a_db(x))
        x = x * 10 ** (g / 20)
        if not sat or np.abs(x).max() <= 0.97: break
        x = np.tanh(x / 0.9) * 0.9
    pk = np.abs(x).max()
    if pk > 0.97: x = x * (0.97 / pk)
    return x, note


def fridge(dry):
    """냉장고 소리(fridge_hum.wav, 녹음본)에도 같은 배음을. 원본은 D:/sdgen/sounds/orig1216/ 에 둔다 (게임 쪽 파일을 덮어쓰므로).
    평균 크기(rms)는 원본과 같게 맞춘다: 귀에는 커지지만(A 가중) 바탕 소리라 이 정도에서 멈춘다"""
    x, r = soundfile.read("D:/sdgen/sounds/orig1216/fridge_hum.wav", dtype='float64', always_2d=True)
    y = mid(x, 0.2, 50) if r == R else x
    y = loop_xfade(y, 0.03, r)
    y = y * 10 ** ((rms_db(x) - rms_db(y)) / 20)
    path = (SRC + "out/" if dry else OUT) + "fridge_hum.wav"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    soundfile.write(path, np.clip(y, -1, 1), r, subtype='PCM_16')
    print("fridge_hum   rate %d  rms %.1f→%.1f  A %.1f→%.1f" % (r, rms_db(x), rms_db(y), a_db(x, r), a_db(y, r)))


if __name__ == "__main__":
    dry = "--dry" in sys.argv
    if "fridge" in sys.argv: fridge(dry); sys.exit()
    print("%-13s %6s %6s %6s %5s %6s" % ("분위기", "초", "rms", "A", "peak", "MB"))
    only = [a for a in sys.argv[1:] if a in RECIPES]
    for name in only or RECIPES:
        x, note = build(name)
        path = (SRC + "out/" if dry else OUT) + "bgm_" + name + ".ogg"
        os.makedirs(os.path.dirname(path), exist_ok=True)
        save_ogg(path, x, q=0.5)
        print("%-13s %6.1f %6.1f %6.1f %5.2f %6.2f  %s" % (name, len(x) / R, rms_db(x), a_db(x), np.abs(x).max(), os.path.getsize(path) / 1e6, note))
