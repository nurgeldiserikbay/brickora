# Writes the procedural voxel sketches (rocket, lighthouse, cottage, fortress)
# into Models/. Hand-drawn sketches such as 01_robot.txt are not touched.
#   python3 Tools/LevelForge/make_sketches.py Tools/LevelForge/Models
# Then run the forge to turn sketches into level assets.
import math, sys
out=sys.argv[1]
def grid(w,d,fn):
    rows=[]
    for z in range(d):
        rows.append(''.join(fn(x,z) or '.' for x in range(w)))
    # trim nothing; keep fixed width
    return rows
def disc(cx,cz,r):
    return lambda x,z: (x+.5-cx)**2+(z+.5-cz)**2<=r*r
def ring(cx,cz,r,t):
    return lambda x,z: (r-t)**2<(x+.5-cx)**2+(z+.5-cz)**2<=r*r
class M:
    def __init__(s,name,file,seed=1): s.lines=[f"name: {name}",f"file: {file}",f"seed: {seed}"]
    def stage(s,n): s.lines.append("stage: "+n)
    def sl(s,kind,rows,at=None):
        if not any(c!='.' for r in rows for c in r): raise Exception('empty slice')
        s.lines.append(kind+(f" @{at}" if at is not None else ""))
        s.lines+=rows
    def save(s,path): open(path,'w').write('\n'.join(s.lines)+'\n')

# Rocket ------------------------------------------------------------
m=M("Star Rocket","Z52_StarRocket",3)
W=D=10;c=5
m.stage("Engines")
m.sl("bricks",grid(W,D,lambda x,z:'K' if disc(c,c,2.6)(x,z) else None))
m.sl("plates",grid(W,D,lambda x,z:'O' if disc(c,c,3.2)(x,z) else None))
m.stage("Fins")
fin=lambda x,z: (abs(x+.5-c)<1 and (z<2 or z>=D-2)) or (abs(z+.5-c)<1 and (x<2 or x>=W-2))
for k in range(2):
    m.sl("bricks",grid(W,D,lambda x,z:'R' if fin(x,z) and not disc(c,c,3.2)(x,z) else ('W' if disc(c,c,3.2)(x,z) else None)))
m.sl("plates",grid(W,D,lambda x,z:'R' if disc(c,c,3.2)(x,z) or fin(x,z) else None))
m.stage("Body")
for k in range(5):
    def f(x,z,k=k):
        if not disc(c,c,3.2)(x,z): return None
        if k==2 and z<=1 and abs(x+.5-c)<1.2: return 'B'
        return 'W'
    m.sl("bricks",grid(W,D,f))
m.sl("plates",grid(W,D,lambda x,z:'R' if disc(c,c,3.2)(x,z) else None))
m.stage("Nose")
for r,col in [(2.6,'W'),(2.1,'R'),(1.5,'R'),(0.8,'Y')]:
    m.sl("bricks",grid(W,D,lambda x,z,r=r,col=col:col if disc(c,c,r)(x,z) else None))
m.save(out+"/02_rocket.txt")

# Lighthouse ---------------------------------------------------------
m=M("Harbor Lighthouse","Z53_HarborLighthouse",5)
W=D=12;c=6
m.stage("Island")
m.sl("plates",grid(W,D,lambda x,z:'G' if disc(c,c,5.6)(x,z) else None))
m.sl("plates",grid(W,D,lambda x,z:'G' if disc(c,c,5.6)(x,z) else None))
m.sl("bricks",grid(W,D,lambda x,z:'K' if disc(c,c,4.4)(x,z) else None))
m.sl("plates",grid(W,D,lambda x,z:'W' if disc(c,c,3.6)(x,z) else None))
m.stage("Tower")
for k in range(8):
    col='R' if (k//2)%2==0 else 'W'
    def f(x,z,k=k,col=col):
        if not disc(c,c,3.0)(x,z): return None
        if disc(c,c,1.2)(x,z): return None
        if k==1 and z>=10-1-6 and z<=2 and abs(x+.5-c)<1: return 'K'
        return col
    m.sl("bricks",grid(W,D,f))
m.stage("Gallery")
m.sl("plates",grid(W,D,lambda x,z:'K' if disc(c,c,4.0)(x,z) else None))
m.sl("bricks",grid(W,D,lambda x,z:'K' if ring(c,c,4.0,1.5)(x,z) else ('Y' if disc(c,c,1.8)(x,z) else None)))
m.stage("Lantern")
m.sl("bricks",grid(W,D,lambda x,z:'Y' if disc(c,c,1.8)(x,z) else None))
m.sl("plates",grid(W,D,lambda x,z:'R' if disc(c,c,2.3)(x,z) else None))
m.sl("bricks",grid(W,D,lambda x,z:'R' if disc(c,c,1.7)(x,z) else None))
m.sl("bricks",grid(W,D,lambda x,z:'R' if disc(c,c,0.75)(x,z) else None))
m.save(out+"/03_lighthouse.txt")

# Cottage ------------------------------------------------------------
m=M("Garden Cottage","Z54_GardenCottage",11)
W,D=14,12
x0,x1,z0,z1=2,12,2,10   # walls rectangle [x0,x1) x [z0,z1)
def wall(x,z): return x0<=x<x1 and z0<=z<z1 and (x in(x0,x1-1) or z in(z0,z1-1))
m.stage("Garden")
m.sl("plates",grid(W,D,lambda x,z:'G'))
m.sl("plates",grid(W,D,lambda x,z:'G' if not(x0<=x<x1 and z0<=z<z1) and not(z<z0 and 6<=x<8) else None),at=1)
m.sl("plates",grid(W,D,lambda x,z:'K' if x0<=x<x1 and z0<=z<z1 else ('Y' if z<z0 and 6<=x<8 else None)),at=1)
m.stage("Walls")
for k in range(5):
    def f(x,z,k=k):
        if not wall(x,z): return None
        if z==z0 and 6<=x<8 and k<3: return None  # door
        if k in(1,2) and z==z0 and x in(3,4,9,10): return 'B'  # windows
        if k in(1,2) and z==z1-1 and x in(4,5,8,9): return 'B'
        if k in(1,2) and x in(x0,x1-1) and z in(5,6): return 'B'
        return 'W'
    m.sl("bricks",grid(W,D,f))
m.stage("Roof")
for k in range(5):
    zz0,zz1=z0-1+k,z1+1-k
    def f(x,z,zz0=zz0,zz1=zz1,k=k):
        if not(x0-1<=x<x1+1 and zz0<=z<zz1): return None
        if k>=3 or z in(zz0,zz0+1,zz1-2,zz1-1) or x in(x0-1,x0,x1-1,x1): return 'R'
        return None
    m.sl("bricks" if k<4 else "plates",grid(W,D,f))
m.stage("Chimney")
for k in range(2):
    m.sl("bricks",grid(W,D,lambda x,z:'K' if 9<=x<11 and 5<=z<7 else None))
m.save(out+"/04_cottage.txt")

# Castle -------------------------------------------------------------
m=M("Royal Fortress","Z55_RoyalFortress",17)
W=D=20
def tower(x,z,cx,cz): return disc(cx,cz,3.1)(x,z)
towers=[(3,3),(17,3),(3,17),(17,17)]
def intower(x,z): return any(tower(x,z,a,b) for a,b in towers)
def castle_wall(x,z): return (3<=x<17 and (z in(2,3) or z in(16,17))) or (3<=z<17 and (x in(2,3) or x in(16,17)))
m.stage("Courtyard")
m.sl("plates",grid(W,D,lambda x,z:'G'))
m.sl("plates",grid(W,D,lambda x,z:'G' if not(2<=x<18 and 2<=z<18) else None),at=1)
m.sl("plates",grid(W,D,lambda x,z:'K' if 2<=x<18 and 2<=z<18 else None),at=1)
m.stage("Towers")
for k in range(7):
    m.sl("bricks",grid(W,D,lambda x,z,k=k:('B' if k==4 and (x,z) in((3,0),(17,0),(0,3),(0,17)) else 'W') if intower(x,z) and not any(disc(a,b,1.6)(x,z) for a,b in towers) else None))
m.stage("Walls")
for k in range(5):
    def f(x,z,k=k):
        if not castle_wall(x,z) or intower(x,z): return None
        if z in(2,3) and 8<=x<12 and k<3: return None  # gate
        return 'W' if k<4 else 'K'
    m.sl("bricks @%d"%(2+3*k),grid(W,D,f))
m.stage("Gatehouse")
m.sl("plates @17",grid(W,D,lambda x,z:'K' if 7<=x<13 and 1<=z<5 else None))
for k in range(2):
    m.sl("bricks",grid(W,D,lambda x,z,k=k:('Y' if k==0 and z==1 and x in(9,10) else 'W') if 7<=x<13 and 1<=z<5 and not(8<=x<12 and 2<=z<4) else None))
m.sl("plates",grid(W,D,lambda x,z:'R' if 7<=x<13 and 1<=z<5 else None))
m.stage("Battlements")
for k in range(2):
    m.sl(("bricks @23" if k==0 else "bricks"),grid(W,D,lambda x,z,k=k:'K' if intower(x,z) and not any(disc(a,b,1.6)(x,z) for a,b in towers) and (k==0 or ((x+z)%2==0)) else None))
m.stage("Roofs")
m.sl("plates",grid(W,D,lambda x,z:'R' if any(disc(a,b,2.6)(x,z) for a,b in towers) else None))
for r in (1.9,1.2,0.75):
    m.sl("bricks",grid(W,D,lambda x,z,r=r:'R' if any(disc(a,b,r)(x,z) for a,b in towers) else None))
m.save(out+"/05_castle.txt")
