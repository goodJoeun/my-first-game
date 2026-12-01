import sys,numpy as np; sys.path.insert(0,'D:/sdgen')
import npr; from chr_io import Chr; from PIL import Image
game,dst=sys.argv[1:3]; rows=[]
for f in sys.argv[3:]:
    c=Chr(f'{game}/Assets/Resources/Characters/{f}.bytes'); tex=np.array(Image.open(f'{game}/Assets/Resources/Characters/{f}_tex.jpg').convert('RGB'))/255.; F=c.F
    J={n:p for n,_,p in c.bones}; H=c.P[:,1].max(); cy=J['Head'][1]
    r=[npr.view(c.P,F,None,y,(0,H/2,0),H*1.08,300,440,c.N,c.UV,tex) for y in (0,45,90,180)]+[npr.view(c.P,F,None,y,(J['Head'][0],cy+.03,J['Head'][2]),.46,300,440,c.N,c.UV,tex) for y in (0,40,90,180)]
    rows.append(np.concatenate(r,1))
Image.fromarray(np.concatenate(rows,0)).save(dst,quality=92)
