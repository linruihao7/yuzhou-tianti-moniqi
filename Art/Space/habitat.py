"""Three matching profiles for the six families of rotating habitats."""
from math import cos,sin,tau
from mathutils import Vector
import axle,hull,wings
Y=(0,1,0)
Z=(0,0,1)
LIVERY=['amber','solar','teal','copper','leaf','steel']

def keys():
    for style in range(6):
        yield 'CSignature_'+str(style)
    for level in range(3):
        for family in ('Frame','Stator'):
            for paint in (2,3):
                yield f'C{family}_{paint}_{level}'
    for family in ('Greenhouse','Sector'):
        for paint in (2,3):
            for bay in range(4):
                yield f'C{family}_{paint}_{bay}'
    for block in range(5):
        yield 'CStreet_3_'+str(block)

def frame(g,form,paint,i,lod):
    stripe=LIVERY[paint]
    if form=='Stator':
        g.cyl((0,-1.46,0),(0,2.34 if i==0 else 5.65,0),.78,'slate',12 if lod else 6)
        g.cyl((0,-1.03,0),(0,1.03,0),1.37,'steel',16 if lod else 6)
        if lod:
            for s in (-1,1):
                g.cyl((0,s*.92,0),(0,s*1.19,0),1.5,stripe,16)
                g.cyl((0,s*1.16,0),(0,s*1.31,0),1.18,'brass',16)
        return
    r=12.7+5.85*i
    n=16+8*i
    g.ring((0,0,0),Y,1.44,2.5,1.42,'steel',n)
    if lod:
        for y in (-.84,.84):
            g.ring((0,y,0),Y,r-1.71,r-1.19,.38,'pearl',n*2)
        g.ring((0,0,0),Y,r-1.52,r-1.23,1.41,'slate',n*2)
        g.ring((0,0,0),Y,r-1.66,r-1.52,.38,stripe,n*2)
    else:g.ring((0,0,0),Y,r-1.75,r-1.15,1.83,'steel',n)
    for j in range(n//4):
        a=tau*j/(n//4)
        def p(t,y=0,x=0):return (t*sin(a)+x*cos(a),y,t*cos(a)-x*sin(a))
        g.beam(p(2),p(r-1.32),.86,'pearl')
        if lod:
            for s in (-1,1):
                g.beam(p(2,.42*s),p((r-1)*.58,1.29*s),.32,stripe)
                g.beam(p((r-1)*.58,1.29*s),p(r-1.4,.82*s),.33,'porcelain')
                g.beam(p(2,0,.6*s),p(r-1.39,0,1.32*s),.2,'brass')
                g.beam(p(r-1.39,.81,1.32*s),p(r-1.39,-.81,1.32*s),.27,'pearl')
    if i==0:
        for j in (3,4,5,11,12,13):
            a=tau*(j-.5)/n;b=a+tau/n
            g.beam((r*sin(a),0,r*cos(a)),(r*sin(b),0,r*cos(b)),.67,'titanium')

def cabin(g,form,paint,i,lod):
    garden=form=='Greenhouse'
    g.box((0,0,0),(4.32,2.75,2.17),'teal' if garden else 'pearl',.56 if lod else 0)
    if not lod:return
    for s in (-1,1):
        g.box((s*1.91,0,0),(.22,2.88,2.29),'porcelain',.10)
        g.box((s*2.2,0,0),(.52,1.83,1.51),'slate')
        g.box((0,0,s*1.092),(3.6,1.02,.08),'glass')
        for j in range(5):
            g.box(((j-2)*.646,0,s*1.146),(.517,.61,.061),
                  ('mint' if garden else 'honey') if (i+j)%3 else 'aqua')
        g.box((0,s*1.39,0),(3.21,.24,1.27),LIVERY[paint],.09)
        g.box((0,s*1.53,0),(2.92,.47 if garden else .13,1.06),'aqua' if garden else 'slate',.12 if garden else 0)

def landmark(g,style,lod):
    if style in (2,3) and lod==2:
        wings.build(g,'Signature',style,0)
        return
    n=[6,12,24][lod]
    b=[0,0,.094][lod]
    if style==0:
        for s in (-1,1):
            x=s*.77
            g.beam((s*1.61,0,1),(s*1.61,0,7.46),.37,'steel')
            for j in range(3):
                z=2.31+j*1.9
                g.box((x,0,z),(1.45,1.77,1.78),'pearl' if j==1 else 'amber',b)
                if not lod:continue
                for y in (-.83,.83):
                    g.box((x,y,z),(1.26,.21,1.44),'slate',b)
                    g.box((x,y*1.15,z),(.86,.066,1.34),'pearl' if j==1 else 'copper')
                    if lod==2:
                        for k in range(5):
                            g.box((x,y*1.2,z+.24*(k-2)),(1.02,.055,.088),'brass')
                        g.box((x-.51,y*1.2,z),(.12,.07,.83),'honey')
                g.box((x,0,z+.86),(1.52,1.82,.16),'ink',b)
        g.beam((-1.72,0,7.33),(1.72,0,7.33),.31,'brass')
    elif style==1:
        g.beam((0,0,1),(0,0,8.22),.55,'pearl')
        for s in (-1,1):
            x=s*3.28
            g.beam((0,0,8.13),(x,0,8.13),.42,'brass')
            g.beam((0,0,5.3),(x,0,7.55),.21,'steel')
            g.cyl((x,0,6.79),(x,0,9.35),.63,'porcelain',n,.82)
            g.cyl((x,0,9.32),(x,0,9.66),.73,'aqua',n,.52)
            g.ring((x,0,9.6),Z,.71,.91,1.66,'solar',n)
            if lod:
                for j in range(2+lod):
                    g.ring((x,0,7.2+j*.92),Z,.65,.936,.132,'brass',n)
            if lod==2:
                for j in range(12):
                    a=j*tau/12
                    g.beam((x+.7*sin(a),.7*cos(a),7.19),(x+.9*sin(a),.9*cos(a),9.86),.062,'pearl')
                g.cyl((x,0,9.61),(x,0,9.7),.23,'ice',16)
                g.cyl((x,-.4,7.64),(x,-1.63,7.64),.33,'titanium',12,.184)
    elif style==2:
        g.beam((0,0,1),(0,0,4.7),.8,'steel')
        g.ring((0,0,4.95),Y,2.27,2.88,.54,'teal',n*2)
        for j in range(7):
            x=2.56*cos(j*tau/6) if j<6 else 0
            z=4.95+(2.56*sin(j*tau/6) if j<6 else 0)
            r=.87 if j<6 else 1.52
            if j<6 and lod:g.beam((0,0,4.95),(x,0,z),.27,'steel')
            g.cyl((x,-.8*r,z),(x,.32*r,z),r*.66,'pearl',n,r)
            g.cyl((x,.32*r,z),(x,1.16*r,z),r*.94,'aqua',n,r*.29)
            if lod:
                g.cyl((x,.27*r,z),(x,.37*r,z),r,'brass',n)
                g.cyl((x,.33*r,z),(x,.84*r,z),r*.935,'aqua',n,r*.79)
    elif style==3:
        g.box((0,0,1.43),(3.61,1.47,.92),'steel')
        for s in (-1,1):
            x=s*2.9
            g.beam((s*.87,0,1.33),(x,0,4.91),.93,'pearl')
            g.box((x,0,5.51),(2.49,1.6,3.61),'porcelain',.56 if lod else 0)
            g.cyl((x,0,7.17),(x,0,7.89),.76,'slate',8)
            if lod:
                g.ring((x,0,7.79),Z,.49,.79,.22,'brass',8)
                for y in (-.81,.81):
                    g.box((x,y,5.65),(1.7,.17,2.46),'ink')
                    for k in (-1,1):g.box((x+k*.78,y*1.14,5.65),(.14,.13,2.33),'ice')
    elif style==4:
        for k in range(-2,3):
            p=Vector((k*.79,0,1.04))
            point=p+Vector((k*.36,1.92*(-1)**k,2.44))
            end=point+Vector((k*.68,-1.25*(-1)**k,2.12))
            g.beam(p,point,.43,'porcelain');g.beam(point,end,.29,'steel')
            g.box(end,(.86,.73,.93),'pearl',b)
            if lod:
                g.cyl(point-Vector((.41,0,0)),point+Vector((.41,0,0)),.427,'brass',n)
                g.box(end+Vector((0,0,.484)),(.57,.29,.17),'red')
            if lod==2:
                for s in (-1,1):
                    g.beam(point+Vector((s*.18,.18,0)),end+Vector((s*.18,.18,0)),.076,'copper')
                    g.ring(point+Vector((s*.41,0,0)),(1,0,0),.21,.367,.081,'slate',12)
                for j in range(4):
                    g.box(end+Vector((0,.36,(j-1.5)*.18)),(.58,.14,.08),'titanium')
    else:
        for s in (-1,1):
            p=Vector((.74*s,0,1))
            end=Vector((4.02*s,0,9.45))
            g.beam(p,end,.32,'brass')
            for k in range(7):
                c=p.lerp(end,(k+.5)/7)
                g.box(c,(2.9+.31*k,.18,1.06),'solar',b)
                if lod:
                    g.box(c+Vector((0,.16,0)),(2.41+.27*k,.18,.96),'pearl')
                    g.box(c+Vector((0,.31,0)),(1.81+.26*k,.13,.79),'glass')
                if lod==2:
                    for j in range(9):
                        g.box(c+Vector(((j-4)*(.204+.029*k),.38,0)),(.026,.035,.72),'steel')
                    g.box(c+Vector((0,.14,.49)),(2.36+.29*k,.18,.039),'mint')

def build(g,key,lod):
    k,s,*idx=key[1:].split('_')
    s=int(s)
    if k=='Signature':return landmark(g,s,lod)
    i=int(idx[0])
    if lod==2:
        module=axle if k in ('Stator','Frame') else wings if k=='Street' else hull
        return module.build(g,k,s,i)
    if k in ('Stator','Frame'):return frame(g,k,s,i,lod)
    if k!='Street':return cabin(g,k,s,i,lod)
    g.box((0,0,1.24),(3.98,2.16,.56),'steel')
    for d in (-1,1):
        n=(i+d+1)%5
        h=1.55+.51*n
        x=d*1.05
        g.box((x,0,1.46+h*.5),(1.71,1.76,h),'teal' if lod else 'pearl',.28 if lod else 0)
        g.box((x,0,1.5+h),(1.65,1.75,.19),'porcelain')
        if lod:
            for j in range(n+3):
                g.box((x,0,1.56+j*.51),(1.79,1.85,.15),'pearl',.066)
            g.cyl((x,0,h+1.53),(x,0,h+1.81),.46,'brass',8,.39)
