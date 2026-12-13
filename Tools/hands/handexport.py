# 게임에 넣는다: Assets/Resources/Hands/MyHands.bytes + 그림 (FirstPersonHands.cs 가 읽는다). 길이는 미터.
import struct, os, uuid, numpy as np, handrig as hr, handshape as hs, handsleeve as sl
from PIL import Image
DST = "D:/game/Assets/Resources/Hands/"; CH = "D:/game/Assets/Resources/Characters/"
def mesh(b, v, n, t, uv, f, o, w):
    b += struct.pack("<ii", len(v), len(f) * 3) + (v / 1000).astype("<f4").tobytes() + n.astype("<f4").tobytes() + t.astype("<f4").tobytes() + uv.astype("<f4").tobytes() + o.astype("u1").tobytes() + w.astype("<f4").tobytes() + f.astype("<i4").tobytes(); return b
def main():
    os.makedirs(DST, exist_ok=True); M = dict(np.load("D:/sdgen/hand/mix_mesh.npz")); s = np.load("D:/sdgen/hand/shape.npz"); o, w = hr.weights(s["v"], s["f"])
    b = b"MYH1" + struct.pack("<f", -hs.ELBOW / 1000)
    for n in hr.ORDER:                                                 # 손가락마다: 마디 셋의 자리, 마디 길이 셋, 배율, 축 (손끝, 손등, 옆)
        F = [x for x in hr.FR if x[0] == n][0]
        for p in hr.JOINT[n]: b += struct.pack("<3f", *(p / 1000))
        b += struct.pack("<4f", *[x / 1000 for x in F[5]], F[6])
        for a in hr.AXIS[n]: b += struct.pack("<3f", *a)
    b = mesh(b, M["v"], M["n"], M["t"], M["uv"], M["f"], o[M["vm"]], w[M["vm"]])
    V, f, N, U, T = sl.build(); z = np.zeros((len(V), 4)); z[:, 0] = 1; b = mesh(b, V, N, T, U, f, np.zeros((len(V), 4), int), z); open(DST + "MyHands.bytes", "wb").write(b)
    for a, c in (("tex", "myhand_tex"), ("nrm", "myhand_nrm"), ("msk", "myhand_msk")): Image.open(f"D:/sdgen/hand/mix_{a}.png").convert("RGB").save(DST + c + ".jpg", quality=95, subsampling=0)
    for a, c in zip(sl.maps(), ("mysleeve_tex", "mysleeve_nrm", "mysleeve_msk")): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(DST + c + ".jpg", quality=94, subsampling=0)
    for n in os.listdir(DST): print(n, os.path.getsize(DST + n) // 1024, "KB")
if __name__ == "__main__": main()
