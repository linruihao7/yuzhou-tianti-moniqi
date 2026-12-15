"""Blender modelling helpers. Coordinates are local to each flight assembly in Godot."""
from math import sin, cos, tau
from mathutils import Vector, Matrix

# RGB is the same sRGB pigment used by the flight shader. Alpha is a material class.
PALETTE = dict(porcelain='cdd3d4', pearl='a0b6c7', slate='415b75', ink='102033',
    titanium='7089a1',steel='a2b4c0',brass='cb934d',copper='a86338',teal='107e83',
    aqua='258f99',glass='133b59',solar='193768',leaf='2e8768',
    ice='b4edff',mint='6bffdb',honey='ffd491',red='f25538',amber='f0a22e')
LAMP={'ice','mint','honey','red'}
METAL={'brass','copper','steel','titanium'}
GLAZE={'aqua','glass','solar'}
def code(name):
    return .22 if name in LAMP else .48 if name in GLAZE else .75 if name in METAL else 1.
def axes(d):
    z=Vector(d).normalized()
    assert z.length > .99
    x=Vector((0,1,0) if abs(z.y)<.9 else (1,0,0)).cross(z).normalized()
    return x,z.cross(x),z

class Part:
    def __init__(self):
        self.groups={}
        self.part('Shell')
    def part(self,name):
        self.v,self.f,self.m=self.groups.setdefault(name,([],[],[]))
    def mesh(self,verts,faces,mat):
        if mat not in PALETTE: raise KeyError(mat)
        idx=len(self.v)
        # Right-handed change of basis to Blender Z up. glTF exports back to Y up.
        self.v.extend((x,-z,y) for x,y,z in verts)
        for face in faces:
            self.f.append(tuple(idx+i for i in face))
            self.m.append(mat)
    def box(self,center,size,mat,bevel=0,rot=None):
        half=Vector(size)*.5
        center=Vector(center)
        assert min(half)>0
        b=min(bevel,min(half)*.86)
        corners=[Vector((1 if i&1 else -1,1 if i&2 else -1,1 if i&4 else -1)) for i in range(8)]
        faces=[];verts=[]
        # Each corner is cut by three chamfer planes. Shared edge loops remain editable.
        def add(ids):
            p,q,r=[verts[i] for i in ids[:3]]
            if (q-p).cross(r-p).dot(p)<0: ids=ids[::-1]
            faces.append(ids)
        for v in corners:
            for axis in range(3 if b else 1):
                verts.append(Vector([v[k]*(half[k]-(b if k!=axis else 0)) for k in range(3)]))
        for k in range(3):
            a=1<<((k+1)%3);c=1<<((k+2)%3)
            for side in (0,1<<k):
                ids=(side,side|a,side|a|c,side|c)
                add([3*i+k if b else i for i in ids])
        if b:
            for i in range(8):
                add([3*i,3*i+1,3*i+2])
                for j in range(3):
                    if i&(1<<j): continue
                    q=3*(i|(1<<j));s=(j+1)%3;t=(j+2)%3
                    add([3*i+s,q+s,q+t,3*i+t])
        self.mesh([center+(rot@p if rot is not None else p) for p in verts],faces,mat)
    def beam(self,a,b,w,mat,h=None):
        a,b=Vector(a),Vector(b)
        mat3=Matrix(axes(b-a)).transposed()
        self.box((a+b)*.5,(w,h or w,(b-a).length),mat,rot=mat3)
    def cyl(self,a,b,r,mat,n=12,r2=None):
        a,b=Vector(a),Vector(b)
        x,y,_=axes(b-a)
        ray=[x*cos(i*tau/n)+y*sin(i*tau/n) for i in range(n)]
        r2=r if r2 is None else r2
        f=[list(range(n))[::-1]]
        if r2:
            v=[a+r*d for d in ray]+[b+r2*d for d in ray]
            f.append(list(range(n,2*n)))
            f.extend([i,(i+1)%n,(i+1)%n+n,i+n] for i in range(n))
        else:
            v=[a+r*d for d in ray]+[b]
            f.extend([i,(i+1)%n,n] for i in range(n))
        self.mesh(v,f,mat)
    def ring(self,center,axis,inner,outer,depth,mat,n=32):
        x,y,z=axes(axis);center=Vector(center)
        assert outer>inner>0 and depth>0
        path=[(inner,-1),(outer,-1),(outer,1),(inner,1)]
        v=[center+(x*cos(tau*i/n)+y*sin(tau*i/n))*r+z*(s*depth*.5) for r,s in path for i in range(n)]
        faces=[]
        for row in range(4):
            a=row*n;b=((row+1)%4)*n
            for i in range(n):
                q=(i+1)%n
                faces.append([a+i,a+q,b+q,b+i])
        self.mesh(v,faces,mat)
