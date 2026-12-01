import numpy as np, numba as nb
@nb.njit(cache=True)
def _ras(X,Y,Z,F,C,img,zb):
    H,W=zb.shape
    for t in range(F.shape[0]):
        a,b,c=F[t]; x0=X[a];x1=X[b];x2=X[c];y0=Y[a];y1=Y[b];y2=Y[c]
        den=(y1-y2)*(x0-x2)+(x2-x1)*(y0-y2)
        if abs(den)<1e-12: continue
        l=max(int(np.floor(min(x0,x1,x2)-.5)),0); r=min(int(np.ceil(max(x0,x1,x2)-.5)),W-1); u=max(int(np.floor(min(y0,y1,y2)-.5)),0); d=min(int(np.ceil(max(y0,y1,y2)-.5)),H-1)
        for j in range(u,d+1):
            for i in range(l,r+1):
                px=i+.5;py=j+.5
                w0=((y1-y2)*(px-x2)+(x2-x1)*(py-y2))/den; w1=((y2-y0)*(px-x2)+(x0-x2)*(py-y2))/den; w2=1-w0-w1
                if w0<-1e-5 or w1<-1e-5 or w2<-1e-5: continue
                z=w0*Z[a]+w1*Z[b]+w2*Z[c]
                if z>zb[j,i]:
                    zb[j,i]=z
                    for k in range(C.shape[1]): img[j,i,k]=w0*C[a,k]+w1*C[b,k]+w2*C[c,k]
def raster(XY,Z,F,C,W,H):
    img=np.full((H,W,C.shape[1]),np.nan); zb=np.full((H,W),-1e18)
    _ras(XY[:,0].astype(float),XY[:,1].astype(float),np.asarray(Z,float),np.asarray(F,np.int64),np.asarray(C,float),img,zb); return img
def normals(V,F):
    n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); N=np.zeros_like(V)
    for k in range(3): np.add.at(N,F[:,k],n)
    return N/(np.linalg.norm(N,axis=1,keepdims=True)+1e-12)
def view(V,F,col=None,yaw=0,center=(0,.9,0),span=1.9,W=300,H=420,N=None,uv=None,tex=None,ss=2):
    """앞(+z)에서 본다. yaw: 카메라가 도는 각도. 화면 오른쪽 = 손님의 왼쪽(-x)"""
    W*=ss;H*=ss; c,s=np.cos(np.radians(yaw)),np.sin(np.radians(yaw)); P=V-np.array(center); X=P[:,0]*c-P[:,2]*s; Z=P[:,0]*s+P[:,2]*c
    if N is None: N=normals(V,F)
    k=H/span; XY=np.stack([W/2-X*k,H/2-P[:,1]*k],1); L=np.array([.35,.45,.82])
    Nc=np.stack([N[:,0]*c-N[:,2]*s,N[:,1],N[:,0]*s+N[:,2]*c],1); sh=.42+.6*np.clip(Nc@L,0,1)
    if uv is not None: A=np.hstack([uv,sh[:,None]])
    else: A=np.hstack([np.full((len(V),3),.75) if col is None else col,sh[:,None]])
    o=raster(XY,Z,F,A,W,H); m=~np.isnan(o[...,0]); im=np.full((H,W,3),.82)
    if uv is not None:
        th,tw=tex.shape[:2]; im[m]=tex[np.clip(((1-o[m][:,1])*th).astype(int),0,th-1),np.clip((o[m][:,0]*tw).astype(int),0,tw-1)]*o[m][:,2:3]
    else: im[m]=o[m][:,:3]*o[m][:,3:4]
    im=np.clip(im,0,1).reshape(H//ss,ss,W//ss,ss,3).mean((1,3)); return (im*255).astype(np.uint8)
