# TripoSR 결과(머리·몸)를 한 번만 만들어 recon/ 에 둔다. 조립(build_npc.py)은 이것만 읽는다.
import sys, os, json, time, pickle
HERE=os.path.dirname(os.path.abspath(__file__)); ids=sys.argv[1:]; sys.argv=[sys.argv[0],"D:/sdgen/trial"]
src=open(os.path.join(HERE,"make_npc.py"),encoding="utf-8").read().split("\nfor fid in a.ids or list(body_pick):")[0]
exec(src)
import numpy as np
os.makedirs(HERE+"/recon",exist_ok=True)
for fid in ids or list(body_pick):
    for part in ("head","body"):
        dst=f"{HERE}/recon/{fid}_{part}.pkl"
        if os.path.exists(dst): continue
        t0=time.time()
        p=f"{HERE}/out3/{fid}_{face_pick[fid]}.png" if part=="head" else f"{HERE}/npc/{fid}_{body_pick[fid]}.png"
        rgb=np.array(Image.open(p).convert("RGB")); r=Recon(rgb,60000,5 if part=="head" else 6)
        eyes=None
        if part=="head": eyes=np.array(manual[fid])*[rgb.shape[1],rgb.shape[0]] if fid in manual else find_eyes(rgb)
        else:
            up=cv2.resize(rgb[:int(rgb.shape[0]*.28)],None,fx=4,fy=4,interpolation=cv2.INTER_CUBIC); e=find_eyes(up); eyes=None if e is None else e/4
        d=dict(S=r.S,R=r.R,f=r.f,c=r.c,off=r.off,al=(r.al*255).astype(np.uint8),front=(r.front*255).astype(np.uint8),pos=r.pos.astype(np.float32),V=np.asarray(r.mesh.vertices,np.float32),F=np.asarray(r.mesh.faces,np.int32),codes=r.codes.cpu().numpy().astype(np.float16),eyes=eyes)
        pickle.dump(d,open(dst,"wb"),protocol=4); print(fid,part,len(d["V"]),"%.0fs"%(time.time()-t0),flush=True)
