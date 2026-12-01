import struct, numpy as np
class Chr:
    def __init__(s, path):
        b=open(path,'rb').read(); assert b[:4] in (b'CHR1',); nv,nt,nb,ns=struct.unpack_from('<iiii',b,4); o=20
        def take(n,ty,shape):
            nonlocal o
            a=np.frombuffer(b,ty,n,o).reshape(shape).copy(); o+=a.nbytes; return a
        s.P=take(nv*3,'<f4',(-1,3)).astype(float); s.N=take(nv*3,'<f4',(-1,3)).astype(float); s.UV=take(nv*2,'<f4',(-1,2)).astype(float)
        s.bi=take(nv*4,np.uint8,(-1,4)); s.bw=take(nv*4,'<f4',(-1,4)).astype(float); s.F=take(nt*3,'<i4',(-1,3)).astype(int)
        s.bones=[]; s.spots={}
        for _ in range(nb):
            l=b[o]; n=b[o+1:o+1+l].decode(); o+=1+l; p,x,y,z=struct.unpack_from('<i3f',b,o); o+=16; s.bones.append((n,p,np.array([x,y,z])))
        for _ in range(ns):
            l=b[o]; n=b[o+1:o+1+l].decode(); o+=1+l; s.spots[n]=np.array(struct.unpack_from('<3f',b,o)); o+=12
    @property
    def W(s):
        W=np.zeros((len(s.P),len(s.bones))); 
        for k in range(4): np.add.at(W,(np.arange(len(s.P)),s.bi[:,k]),s.bw[:,k])
        return W
