"""Modular orbital shipyard. Y is the station spine, X the ship/berth axis.
All distances are local game units. The poses, inventory and lights live in Godot.
"""
from math import cos, sin, pi, tau, tan
from mathutils import Vector as V, Matrix

X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
O = V((0, 0, 0))
SIDES = (-1, 1)
PAINT = ('amber', 'aqua', 'leaf', 'brass', 'copper', 'solar')


def radial(i, count):
    m = Matrix.Rotation(tau*i/count, 3, 'Y')
    return m @ X, m @ Z, m


def frame(g, a, b, breadth, bays, color, lod):
    """Open Warren girder. Keep the gap between the chords even at distance."""
    a, b = V(a), V(b)
    axis = (b-a).normalized()
    x = axis.cross(Y if abs(axis.y) < .9 else Z).normalized()
    y = x.cross(axis)
    w = breadth*.116
    if not lod:
        for s in SIDES:
            d = x*(s*breadth*.42)
            g.beam(a+d, b+d, 1.7*w, color if s > 0 else 'steel', breadth*.68)
        for h in (a, b):
            g.beam(h-x*breadth*.42, h+x*breadth*.42, w*1.4, 'slate')
        return
    corners = [(x*u+y*v)*(.5*breadth) for u, v in ((1,1), (-1,1), (-1,-1), (1,-1))]
    for i, p in enumerate(corners):
        q = corners[(i+1)%4]
        g.beam(a+p, b+p, w, color if i%2 else 'steel')
        g.beam(a+p, a+q, w*.8, 'slate')
        g.beam(b+p, b+q, w*.8, 'slate')
        if lod == 1 and i%2 == 0:
            continue
        for j in range(bays):
            start = a.lerp(b, j/bays)
            end = a.lerp(b, (j+1)/bays)
            u, v = (p, q) if (j+i)%2 else (q, p)
            g.beam(start+u, end+v, w*.63, 'pearl' if j%3 else color)
            if lod == 2 and j%2 and j+1 < bays:
                g.beam(end+p, end+q, w*.73, 'titanium')


def tank(g, a, b, r, color, lod):
    """Pressure line with swaged shoulders, service hoops and bypass tubes."""
    a, b = V(a), V(b)
    axis = (b-a).normalized()
    n = (6, 10, 16)[lod]
    if not lod:
        g.cyl(a, b, r, color, n)
        return
    start, end = a+axis*(r*.51), b-axis*(r*.51)
    g.cyl(a, start, r*.49, 'pearl', n, r)
    g.cyl(start, end, r, 'porcelain', n)
    g.cyl(end, b, r, 'steel', n, r*.49)
    for i in (1, 2, 3):
        c = a.lerp(b, i/4)
        g.cyl(c-axis*(r*.09), c+axis*(r*.09), r*1.036, color if i==2 else 'slate', n)
    if lod == 2:
        side = axis.cross(X if abs(axis.x)<.9 else Y).normalized()
        for s in SIDES:
            d = side*(s*r*1.03)
            g.cyl(start+d, end+d, r*.048, 'copper', 6)
            g.beam(start+d, start+d*.79, r*.11, 'brass')
            g.beam(end+d, end+d*.79, r*.11, 'brass')


def panel(g, p, w, h, color, lod):
    """Cells lie in XZ. Conductive rails run along the back of the laminate."""
    p = V(p)
    t = min(w, h)*.052
    g.box(p, (w, t, h), color, t*.28 if lod==2 else 0)
    if not lod:
        return
    for s in SIDES:
        g.box(p+Z*(s*h*.486), (w, t*1.52, t*.74), 'steel')
        g.box(p+X*(s*w*.484), (t*.78, t*1.36, h), 'brass')
    g.box(p-Y*t*.59, (w*.09, t*.54, h*.93), 'titanium')
    if lod == 2:
        nx, nz = (4, 3) if w > h else (3, 5)
        for i in range(1, nx):
            g.box(p+X*(w*(i/nx-.5))+Y*t*.52, (t*.19, t*.1, h*.92), 'aqua')
        for j in range(1, nz):
            g.box(p+Z*(h*(j/nz-.5))+Y*t*.55, (w*.94, t*.14, t*.17), 'titanium')
        for s in SIDES:
            g.beam(p-Y*t*.66+Z*h*.42, p-Y*t*.66-X*w*.45*s-Z*h*.41, t*.4, 'slate')


def hatch(g, p, lod):
    # The contact datum is p. No lock projects above local +Y.
    n = (8, 16, 28)[lod]
    g.cyl(p-Y*.27, p-Y*.092, .235, 'titanium', n, .316)
    g.ring(p-Y*.053, Y, .201, .316, .106, 'brass', n)
    g.cyl(p-Y*.104, p-Y*.016, .223, 'glass', n)
    if lod:
        g.ring(p-Y*.026, Y, .164, .233, .044, 'ink', n)
        for i in range(8):
            _, z, m = radial(i, 8)
            g.box(p+z*.314-Y*.067, (.073,.118,.056), 'porcelain' if i%2 else 'slate', .009 if lod==2 else 0, m)
            if lod == 2:
                g.box(p+z*.342-Y*.065, (.051,.056,.017), 'ice' if i%2 else 'copper', rot=m)
        if lod == 2:
            g.box(p-Y*.014, (.015,.012,.31), 'steel')
            g.box(p-Y*.01+Z*.064, (.093,.01,.021), 'amber')


def keel(g, style, lod):
    # The seventh key is the six-armed automation variant, also style 4.
    trim = PAINT[4 if style==6 else style]
    n = (8, 12, 20)[lod]
    g.part('Pressure bus')
    for lo, hi, r, r2, mat in (
        (0,.21,.30,.465,'slate'), (.21,.85,.465,.46,'porcelain'),
        (.85,1.44,.233,.235,'ink'), (1.44,2.4,.482,.482,'pearl'),
        (2.4,2.61,.482,.42,trim), (2.61,3.1,.42,.42,'porcelain'),
        (3.1,3.25,.42,.269,'slate')):
        g.cyl(Y*lo, Y*hi, r, mat, n, r2)
    hatch(g, Y*3.5, lod)
    for i in range(6):
        x, z, m = radial(i, 6)
        g.beam(z*.366+Y*.79, z*.366+Y*1.49, .053, 'steel')
        if not lod:
            continue
        g.beam(z*.366+Y*.84, radial(i+1,6)[1]*.366+Y*1.45, .028, trim)
        g.box(z*.414+Y*2.9, (.314,.158,.054), 'ink', .018 if lod==2 else 0, m)
        g.box(z*.447+Y*2.9, (.217,.084,.022), 'ice' if i%3 else 'honey', rot=m)
        g.box(z*.454+Y*.51, (.31,.412,.054), trim if i%3==2 else 'titanium', .014, m)
        g.box(z*.475+Y*1.91, (.39,.73,.057), 'porcelain', .016 if lod==2 else 0, m)
        if lod==2:
            for j in range(4):
                g.box(z*.507+Y*(1.7+.086*j), (.24,.04,.022), 'slate', rot=m)
            g.box(z*.509+Y*2.14, (.208,.068,.019), 'glass', rot=m)
            for s in SIDES:
                g.box(z*.514+Y*2.14+x*(s*.051), (.07,.038,.019), 'ice', rot=m)
    if lod:
        for h in (.25,.781,1.46,2.364,2.69,3.07):
            r = .44 if h>2.5 else .496
            g.ring(Y*h, Y, r-.046, r, .046, 'brass' if h<1 else 'steel', n)
    g.part('Bus vanes and antenna')
    tip = V((-.82,2.77,-1.23))
    g.beam((-.18,2.77,-.24), tip, .046, 'steel')
    g.beam((-.25,2.56,-.3), tip, .026, 'copper')
    g.cyl(tip, tip-Z*.14, .092, 'pearl', n, .25)
    g.ring(tip-Z*.131, Z, .218,.263,.048,trim,n)
    for s in SIDES:
        g.beam((.37*s,2.94,0), (1.55*s,2.94,0), .074, 'brass')
        panel(g, (1.07*s,2.94,0), 1.07, .62, 'solar', lod)
    g.part('Civilization fittings')
    if style==0:  # dual pallet train
        for s in SIDES:
            for h in (.34,.71):
                g.beam((-.25,h,s*.2), (-1.76,h,s*.2), .069, 'steel')
            for i in range(3):
                x = -.68-i*.414
                g.box((x,.53,.23*s), (.35,.31,.35), trim if i==1 else 'pearl', .038 if lod else 0)
                if lod:
                    g.beam((x-.17,.34,.398*s), (x+.17,.71,.398*s), .034, 'slate')
    elif style==1:  # interferometer
        for s in SIDES:
            p = V((-.56,.5,s*1.85))
            g.beam((0,.51,.33*s), p, .064, 'steel')
            g.beam((-.3,.35,.26*s), p, .042, 'brass')
            g.cyl(p+X*.21, p-X*.21, .176, 'porcelain', n, .26)
            g.ring(p-X*.32, X, .198,.268,.25,'slate',n)
            g.cyl(p-X*.2, p-X*.23, .201,'aqua',n)
    elif style==2:  # greenhouse wheel
        p = V((-1.14,.54,0))
        g.beam((-.24,.54,0),p,.187,'slate')
        g.ring(p,Y,.61,.79,.34,'leaf',(12,24,36)[lod])
        for i in range(8):
            _, z, _ = radial(i,8)
            a = p+z*.71
            if i%2==0:
                g.beam(p,a,.071,'steel')
            g.cyl(a-Y*.24,a+Y*.24,.18,'porcelain' if i%2 else 'teal',n)
            if lod:
                g.cyl(a-Y*.09,a+Y*.09,.189,'mint' if i%3 else 'aqua',n)
    elif style==3:  # trading crossport
        p = V((-.86,.5,0))
        g.beam((-.24,.5,0),p,.28,'slate')
        for s in SIDES:
            g.cyl(p,p+Z*(1.21*s),.234,'porcelain',n)
            g.ring(p+Z*(1.24*s),Z,.181,.291,.28,trim,n)
    elif style in (4,6):  # drone maintenance forks
        for s in SIDES:
            for i in range(2 if style==4 else 3):
                p = V((-.49-.48*i,.47,.42*s))
                q = p-X*.16+Z*(s*(.43+.15*i))
                g.beam((-.18,.54,0),p,.11,'slate')
                g.beam(p,q,.078,trim)
                g.box(q,(.216,.253,.25),'porcelain',.04 if lod else 0)
                for t in SIDES:
                    g.beam(q+X*(t*.095),q+X*(t*.067)+Z*(.41*s),.039,'steel')
    else:  # layered heat exchangers
        for i in range(3):
            w, h = 1.39-.24*i, .29+i*.23
            g.beam((-.25,h,0),(-1.83,h,0),.074,trim)
            for s in SIDES:
                p = V((-1,h,.5*w*s))
                m = Matrix.Rotation(s*.26,3,'Y')
                g.box(p,(.92,.052,w),'pearl' if i!=1 else 'solar',rot=m)
                if lod==2:
                    for k in range(-3,4):
                        g.box(p+Y*.027+(m@Z)*(k*w/8),(.87,.021,.029),'titanium',rot=m)


def scaffold(g, slot, lod):
    h, r = {0:(3.5,.49), 1:(1.72,.34), 4:(1.11,.34)}[slot]
    for i in range(4):
        x, z, _ = radial(i+.5,4)
        g.beam(z*r,z*r+Y*h,.048,'steel')
        for k in range(1 if not lod else 3):
            a, b = k*h/3, (k+1)*h/3
            if not lod:
                b = h
            g.beam(z*r+Y*a,x*r+Y*b,.027,'brass' if k==0 else 'slate')
            if lod==2:
                g.beam(z*r+Y*b,x*r+Y*b,.034,'steel')
    g.ring(Y*.034,Y,.226,r+.01,.068,'slate',(8,12,20)[lod])
    g.ring(Y*(h-.034),Y,r*.71,r+.01,.068,'amber',(8,12,20)[lod])


def hull(g, slot, lod):
    # Service modules seat at y=0. Keep the docking face at y=1.8.
    n = (8,12,16)[lod]
    trim = ('','aqua','amber','brass','teal','copper','leaf')[slot]
    g.cyl(O,Y*.17,.298,'slate',n,.258)
    g.cyl(Y*.17,Y*.27,.258,'steel',n,.369)
    if slot in (3,4):
        h = 1.36 if slot==3 else 1.05
        g.cyl(Y*.27,Y*.54,.378,'porcelain',n,.315)
        g.cyl(Y*.54,Y*(h-.14),.116,'slate',n)
        g.cyl(Y*(h-.151),Y*(h-.04),.24,trim,n)
        g.cyl(Y*(h-.04),Y*h,.25,'steel',n,.213)
        for i in range(4):
            x, z, m = radial(i+.5,4)
            g.beam(z*.26+Y*.49,z*.213+Y*(h-.02),.052,'steel')
            if lod:
                g.beam(z*.259+Y*.49,z*.073+Y*(h-.05),.03,'copper')
                g.box(z*.324+Y*.41,(.31,.108,.053),'glass',.009 if lod==2 else 0,m)
            if lod==2:
                for s in SIDES:
                    g.box(z*.355+Y*.41+x*(s*.086),(.078,.048,.018),'ice',rot=m)
        return
    end = 1.44 if slot==5 else 1.59
    skin = {1:'porcelain',2:'pearl',5:'slate',6:'leaf'}[slot]
    sides = {1:10,2:8,5:8,6:12}[slot]
    g.cyl(Y*.27,Y*end,.367,skin,sides)
    g.cyl(Y*end,Y*(1.58 if slot==5 else 1.73),.372,'steel',n,.253)
    if slot==5:
        hatch(g,Y*1.8,lod)
        for s in SIDES:
            g.beam(X*(s*.24)+Y*.84,X*(s*1.1)+Y*.84,.211,'slate')
            for j in range(3):
                p = X*(.755*s)+Y*(.454+j*.392)
                g.box(p,(.711,.326,.51),trim if j==0 else 'porcelain',.035 if lod else 0)
                if lod:
                    g.box(p+X*(.355*s),(.034,.256,.418),'glass')
                if lod==2:
                    for k in range(-1,2):
                        g.box(p+X*(.377*s)+Z*(k*.11),(.021,.201,.063),'titanium')
    else:
        g.cyl(Y*1.73,Y*1.799,.251,trim,n,.22)
    for h in (.29,end-.035):
        g.ring(Y*h,Y,.336,.401,.077,trim if h<.4 else 'titanium',n)
    if not lod:
        return
    g.part('Bay windows')
    w = .681*sin(pi/sides)
    for i in range(sides):
        x, z, m = radial(i, sides)
        if slot==5 and i in (2,6):
            continue
        p = z*.361+Y*((.26+end)*.5)
        g.box(p,(w,end-.398,.041),'glass' if slot==6 else skin,.011 if lod==2 else 0,m)
        if slot==2 and i%2:
            g.box(p+z*.048,(w*.84,.86,.069),'slate',rot=m)
            for j in range(-3,4):
                g.box(p+z*.092+Y*(j*.116),(w*.81,.062,.029),trim if j==-2 else 'steel',rot=m)
        else:
            for j in range(-1,2):
                q = p+Y*(j*(.404 if slot==6 else .286))
                light = ('mint' if (i+j)%3 else 'aqua') if slot==6 else ('ice' if i%2 else 'honey')
                if slot!=6:
                    g.box(q+z*.027,(w*.8,.157,.022),'ink',rot=m)
                g.box(q+z*.04,(w*.66,.317 if slot==6 else .093,.018),light if (i+j)%5 else 'glass',rot=m)
                if lod==2 and slot==6:
                    for k in range(-1,2):
                        g.box(q+z*.051+Y*(k*.087),(w*.83,.019,.012),'leaf',rot=m)
        if lod==2:
            g.box(p+x*(w*.52)+z*.022,(.022,end-.32,.029),'steel',rot=m)
            g.box(p+z*.045-Y*.455,(w*.54,.062,.022),'brass' if i==slot else trim,rot=m)
    if slot==6:
        for h in (.714,1.133):
            g.ring(Y*h,Y,.362,.417,.045,'porcelain',n)


def wing(g, index, lod):
    style, mark = divmod(index,4)
    reach = 2.91+.057*mark
    leaves = 3 if style==1 else 5 if style==4 else 4
    step = reach/leaves
    g.cyl(-X*.03,X*.227,.177,PAINT[style],(6,10,16)[lod],.123)
    g.beam(O,X*(reach+.12),.088,'steel')
    for i in range(leaves):
        x = .11+step*(i+.5)
        width = (1.51, .41 if i==0 else 1.03, 1.74-.31*abs(i-1.5),
                 1.36 if i%2==0 else 1.81, .59 if i==4 else 1.06, 2.05-.227*i)[style]
        mat = 'solar' if i%2==0 else 'glass'
        if style in (0,3,4):
            for s in SIDES:
                panel(g,(x,0,s*(width*.298+.079)),step-.05,width*.55,mat,lod)
            g.beam((x,0,-.23),(x,0,.23),.049,'brass')
        else:
            panel(g,(x,0,0),step-.041,width,mat,lod)
        if lod:
            g.box((x,-.053,0),(.18,.05,.156),PAINT[style],.018 if lod==2 else 0)


def instrument(g, scope, lod):
    n = (8,16,28)[lod]
    if scope:
        g.cyl(-Y*.134,Y*.17,.182,'slate',n,.39)
        g.cyl(Y*.17,Y*.734,.39,'porcelain',n)
        g.ring(Y*.267,Y,.355,.408,.116,'teal',n)
        g.ring(Y*.938,Y,.318,.397,.447,'ink',n)
        g.ring(Y*1.145,Y,.322,.427,.073,'brass',n)
        g.cyl(Y*.724,Y*.91,.345,'glass',n,.302)
        g.cyl(Y*.96,Y*1.058,.096,'slate',n)
        for i in range(3):
            g.beam(Y*1.01,Y*1.04+radial(i,3)[1]*.351,.024,'steel')
        if lod:
            for i in range(10):
                _, z, _ = radial(i,10)
                g.beam(z*.391+Y*.323,z*.391+Y*.756,.024,'titanium')
        if lod==2:
            for i in range(4):
                g.ring(Y*(.922+.054*i),Y,.304,.334,.015,'slate',n)
        return
    # Closed annular bands with a stepped inner skin and a framed focus.
    g.cyl(-Y*.055,Y*.076,.139,'titanium',n,.113)
    steps = (2,4,7)[lod]
    for j in range(steps):
        a, b = j/steps, (j+1)/steps
        u, v = .091+.675*a, .091+.675*b
        y, h = .279*a*a, .279*b*b
        verts = [radial(i,n)[1]*r+Y*t for r,t in ((u,y),(v,h),(v,h+.043),(u,y+.043)) for i in range(n)]
        faces = [[k*n+i,k*n+(i+1)%n,(k+1)%4*n+(i+1)%n,(k+1)%4*n+i] for k in range(4) for i in range(n)]
        g.mesh(verts,faces,'porcelain' if j%2 else 'pearl')
    g.ring(Y*.307,Y,.733,.79,.078,'brass',n)
    for i in range(3):
        _, z, _ = radial(i,3)
        g.beam(z*.729+Y*.293,Y*.7,.038,'steel')
        if lod:
            for s in SIDES:
                g.beam(-Y*.035,z*(.72*s)+Y*.262,.044,'slate')
    g.cyl(Y*.634,Y*.762,.1,'amber',n,.072)


def wheel(g, tier, lod):
    r, count = {4:(4.72,12),5:(6.01,24),6:(7.1,36)}[tier]
    g.ring(O,Y,1.231,1.421,.48,'titanium',(16,32,48)[lod])
    g.ring(O,Y,r-.19,r+.17,.182,'slate',count*2)
    for i in range(count):
        x, z, m = radial(i,count)
        p = z*r
        if i%(count//6)==0:
            g.beam(z*1.35,p,.166,'porcelain')
            if lod:
                for s in SIDES:
                    g.beam(z*1.31+x*(.32*s),p,.078,'brass')
        length = 1.88*(r-.29)*tan(pi/count)
        g.box(p,(length,.65,.59),'teal' if i%4==0 else 'porcelain',.066 if lod else 0,m)
        if lod:
            g.box(p+Y*.326,(length*.84,.067,.46),'slate' if i%2 else 'leaf',rot=m)
            g.box(p+z*.305,(length*.76,.239,.059),'glass',rot=m)
        if lod==2:
            for j in range(-2,3):
                g.box(p+z*.34+x*(length*.142*j),(length*.084,.107,.027),'aqua' if j!=1 else 'amber',rot=m)
            for s in SIDES:
                g.box(p+x*(s*length*.442),(.062,.694,.616),'titanium',rot=m)


def bearing(g, front, lod):
    g.ring(O,Y,1.16,1.226,.392,'slate',(16,32,48)[lod])
    if front:
        g.cyl(-Y*.4,Y*.164,.267,'porcelain',(8,12,16)[lod],.31)
        hatch(g,Y*.42,lod)
    for i in range(4):
        _, z, m = radial(i+.5,4)
        g.beam(z*.272,z*1.184,.146,'steel')
        if lod:
            for s in SIDES:
                g.beam(z*.373+Y*(s*.156),z*1.178,.057,'porcelain')
        if lod==2:
            g.box(z*1.182,(.26,.414,.087),'brass',.02,m)


def yard(g,lod):
    for j in range(6):
        x,z,m = radial(j,6)
        p = z*6.91
        g.beam(z*6.1,p,.204,'steel')
        for s in SIDES:
            a = p+x*(s*.48)
            g.beam(p,a,.161,'slate')
            g.beam(a,a+Y*1.95,.135,'brass')
            if lod:
                for i in range(4):
                    q = a+Y*(i*.47)
                    g.box(q,(.23,.361,.58),'porcelain',.039 if lod==2 else 0,m)
                    if lod==2:
                        g.box(q+z*.3,(.175,.251,.054),'teal',rot=m)
            else:
                g.box(a+Y*.705,(.23,1.77,.58),'porcelain',rot=m)


def cargo(g,p,size,style,lod):
    p = V(p)
    w,h,d = size
    color = ('amber','teal','copper')[style]
    g.box(p,(w*.972,h*.955,d*.95),color,.07 if lod==2 else 0)
    for s in SIDES:
        g.box(p+X*(s*w*.434),(w*.084,h,d),'porcelain' if s>0 else 'slate')
        if lod:
            g.box(p+Z*(d*.478*s),(w*.4,h*.51,.043),'porcelain')
            g.box(p+Z*(d*.501*s),(w*.24,h*.27,.031),'solar')
        if lod==2:
            for i in range(3+style):
                x = (.245+.036*i)*w
                for t in SIDES:
                    g.box(p+X*(x*t)+Z*(d*.475*s),(.038,h*.89,.054),'brass')


def slip(g,style,lod):
    # Keep the entire +X launch corridor clear. The studs meet the feet
    # of the independent ship mesh at y=-1.52, even when the gate moves.
    trim = ('amber','teal','brass')[style]
    g.part('Launch rails')
    for s in SIDES:
        frame(g,(-11.54,-2.32,4.24*s),(11.54,-2.32,4.24*s),.93,12,trim,lod)
        g.beam((-11.77,-1.72,4.24*s),(11.84,-1.72,4.24*s),.183,'steel')
        for j in range(-2,3):
            x = j*4.32
            v = V((x,-2.27,4.24*s))
            if j%2==0 and (s<0 or j!=0):
                q = V((x,3.89,4.78*s))
                frame(g,v,q,.618,5,'porcelain' if j==0 else trim,lod)
                g.box(q,(1.14,.72,.93),'slate',.094 if lod else 0)
                g.box(q+Y*.39,(.89,.15,.49),'honey')
                if s<0:
                    p = V((x,2.04,-6.92))
                    g.beam(v+Y*3,p,.24,'brass')
                    for k in range(-1,2):
                        panel(g,p+X*(k*1.34),1.264,4.29,'solar',lod)
                    g.beam(p-X*1.98,p+X*1.98,.14,'titanium')
            elif j%2:
                cargo(g,v-Y*1.32+Z*(s*.42),(3.22,1.53,1.66),style,lod)
            if s>0:
                frame(g,v,v-Z*8.48,.66,7,'slate',lod)
        for j in SIDES:
            v = V((j*3.24,-2.14,s*1.13))
            g.beam(v,(j*3.24,-2.14,s*4.31),.37,'steel')
            g.cyl(v,v+Y*.62,.29,trim,(6,10,16)[lod],.34)
            if lod:
                g.ring(v+Y*.56,Y,.245,.366,.116,'slate',12)
        if lod:
            for i in range(-8,9):
                g.box((i*1.29,-2.14,4.82*s),(.36,.16,.21),'ice' if i%2 else 'honey')
        if lod==2:
            for h in (-2.89,-2.66):
                g.cyl((-11.5,h,4.68*s),(11.5,h,4.68*s),.088,'copper',8)
    g.part('Belly feed lines')
    tank(g,(-10.33,-3.45,0),(10.34,-3.45,0),1.09,trim,lod)
    for k in range(1+style):
        z = (k-1)*1.35
        tank(g,(-4.83,-4.44,z),(4.83,-4.44,z),.56,'copper',lod)
        for s in SIDES:
            g.beam((4*s,-4.44,z),(4*s,-3.42,0),.24,'titanium')


def gantry(g,lod):
    frame(g,(0,3.84,-4.79),(0,3.84,4.79),.684,8,'amber',lod)
    for s in SIDES:
        v = V((0,3.89,4.78*s))
        if s<0:
            g.beam(v,(0,-1.67,-4.24),.43,'slate')
        g.box(v,(.91,.94,.91),'amber',.096 if lod else 0)
        if lod:
            for t in SIDES:
                g.box(v+X*(.49*t),(.11,.54,.54),'porcelain')
    g.box((0,3.26,0),(1.32,.61,1.54),'steel',.094 if lod==2 else 0)
    for j in range(-2,3):
        g.box((j*.22,2.93,0),(.094,.17,1.27),'ice' if j%2==0 else 'ink')
    if lod==2:
        for s in SIDES:
            g.cyl((.33*s,4.24,-4.78),(.33*s,4.24,4.78),.062,'copper',8)


def hub(g,lod):
    # 8 radial routes. Each berth, rack and received container is a
    # separate game object. The drum rotates above these two fixed decks.
    tank(g,-Y*10.62,Y*10.62,2.86,'amber',lod)
    n = (24,48,80)[lod]
    for s in SIDES:
        p = Y*(6.22*s)
        g.ring(p,Y,10.51,13.46,1.04,'titanium',n)
        g.ring(p,Y,13.37,13.57,.68,'teal',n)
        for j in range(8):
            x,z,m = radial(j,8)
            if s>0:
                frame(g,x*2.13,x*21.52,1.78,9,'brass',lod)
            frame(g,p+x*2.1,p+x*12.17,.852,6,'teal',lod)
            g.beam(p+x*12.17,x*15.32,.54,'steel')
            if lod:
                q = p+x*13.52
                g.box(q,(.266,.941,2.66),'porcelain',.076 if lod==2 else 0,m)
                g.box(q+x*.147,(.09,.446,2.36),'ink',rot=m)
                if lod==2:
                    for i in range(-2,3):
                        g.box(q+x*.202+z*(i*.402),(.061,.229,.298),'honey' if i==0 else 'ice',rot=m)
                    for t in SIDES:
                        g.cyl(x*3+z*(.72*t)+Y*(s*.901),x*20.74+z*(.72*t)+Y*(s*.901),.107,'copper',8)


def rotor(g,lod):
    n = (16,32,48)[lod]
    g.ring(O,Y,4.43,6.71,1.24,'porcelain',n)
    g.ring(O,Y,6.58,6.79,.5,'solar',n)
    for j in range(12):
        x,z,m = radial(j,12)
        g.beam(z*1.22,z*4.98,.31,'brass')
        g.box(z*6.775,(1.81,.27,.15),'honey' if j%2 else 'ice',rot=m)
        if lod:
            g.box(z*5.61+Y*.636,(1.88,.19,1.54),'teal' if j%3 else 'slate',.08 if lod==2 else 0,m)
        if lod==2:
            for s in SIDES:
                g.box(z*5.61+Y*.757+x*(s*.72),(.094,.076,1.24),'steel',rot=m)


def bay(g,style,lod):
    # Reused up to 128 times. Keep this pressure vessel inexpensive.
    trim = ('amber','teal','copper')[style]
    if not lod:
        g.box(O,(2.24,1.94,1.94),'porcelain')
        g.box(X*.92,(.32,2.04,2.04),trim)
        return
    g.cyl(-X*1.12,X*1.11,1.036,'porcelain',8)
    g.cyl(X*.52,X*.89,1.069,trim,8)
    g.cyl(-X*.98,-X*.83,1.061,'slate',8)
    g.box(X*1.134,(.117,.75,.96),'glass')
    g.box(X*1.217+Y*.18,(.091,.18,.73),'ice')
    if lod==2:
        for j in range(2+style):
            g.box(-X*.31+Y*.982+Z*((j-.5*(1+style))*.211),(.73,.158,.163),'solar')
        for s in SIDES:
            g.box(Z*(1.021*s)-X*.22,(.928,.21,.132),'slate')
            g.box(Z*(1.093*s)-X*.22,(.63,.129,.03),'honey')


def dock(g,lod):
    n = (8,12,24)[lod]
    for a,b,r,t,c in ((-3.71,-2.09,1.23,1.85,'porcelain'),(-2.09,-1.31,1.85,1.57,'amber'),
                      (-1.31,-.42,1.57,.81,'slate'),(-.42,-.09,.81,.7,'copper')):
        g.cyl(X*a,X*b,r,c,n,t)
    g.ring(-X*.07,X,.37,.574,.14,'brass',n)
    for i in range(6):
        m = Matrix.Rotation(tau*i/6,3,'X')
        z = m@Z
        g.box(z*1.52-X*1.06,(.58,.38,.34),'titanium',.046 if lod else 0,m)
        g.box(z*1.52-X*.73,(.11,.26,.19),'ice' if i%2 else 'honey',rot=m)
        if lod:
            g.beam(z*.63-X*.22,z*1.49-X*1.43,.089,'steel')
        if lod==2:
            g.box(z*.563-X*.088,(.145,.123,.128),'porcelain',.021,m)
            g.box(z*1.833-X*1.849,(.304,.66,.134),'ink',.039,m)
            g.box(z*1.909-X*1.849,(.142,.511,.054),'ice',rot=m)


def refinery(g,style,lod):
    n = (8,16,24)[lod]
    trim = ('amber','aqua','brass')[style]
    g.cyl(-Y*3.92,Y*3.47,2.22,'slate',n)
    g.cyl(Y*3.47,Y*4.23,2.22,'steel',n,1.31)
    g.cyl(-Y*5.11,-Y*3.92,1.23,trim,n,2.22)
    for i in range(6):
        x,z,m = radial(i,6)
        g.beam(z*2.29-Y*3.56,z*2.29+Y*3.63,.18,trim)
        tank(g,z*1.36+Y*3.81,z*1.36+Y*6.31,.38,'copper',lod)
        g.beam(z*1.36+Y*4.52,z*2.21+Y*2.81,.19,'steel')
        if i%3==1:
            continue
        for j in range(3+style):
            p = z*5.33+Y*(-2.75+j*1.48)
            g.box(p,(1.96,.21,5.68),'copper' if j==1 else 'solar',.071 if lod==2 else 0,m)
            g.beam(p-z*3.22,p+z*2.94,.193,'brass')
            if lod:
                for s in SIDES:
                    g.beam(p-z*2.88+x*(s*.923),p+z*2.88+x*(s*.923),.151,'titanium')
            if lod==2:
                for k in range(-6,7):
                    g.box(p+z*(k*.41)+Y*.119,(1.83,.068,.16),'brass' if j==1 else 'slate',rot=m)


def heat(g,lod):
    n = (8,16,28)[lod]
    for i in range(-2,3):
        p = Y*(i*1.29)
        g.ring(p,Y,2.16,2.47,.5,'copper',n)
        g.ring(p,Y,2.43,2.53,.269,'red',n)
        if lod==2:
            for j in range(12):
                _,z,m = radial(j+.5,12)
                g.box(p+z*2.526,(.154,.514,.091),'titanium',rot=m)


def farm(g,lod):
    frame(g,-X*9.22,X*9.22,1.13,12,'amber',lod)
    for j in range(-1,2):
        p = X*(2.19*j)
        tank(g,p-Y*2.14,p+Y*2.14,1.04,'teal',lod)
        for s in SIDES:
            q = p+Z*(s*1.16)
            g.cyl(q-Y*1.54,q+Y*1.41,.39,'steel',(6,10,16)[lod])
    for s in SIDES:
        p = X*(7.72*s)
        g.cyl(p-Z*1.91,p+Z*1.91,.58,'slate',(6,10,16)[lod])
        g.ring(p,Z,.49,.76,.51,'brass',(8,12,18)[lod])
        if lod==2:
            for t in SIDES:
                g.ring(p+Z*(1.32*t),Z,.51,.672,.128,'teal',16)


def blade(g,style,lod):
    frame(g,O,Z*11.84,.32,10,'titanium',lod)
    for j in range(6):
        p = Z*(1.58+j*1.86)
        w = (4.63,4.93-j*.39,3.56 if j%2==0 else 5.2)[style]
        g.beam(p-X*w,p+X*w,.101,'brass')
        for s in SIDES:
            panel(g,p+X*((w*.5+.24)*s),w,1.712,'solar' if j%2 else 'glass',lod)


def pump(g,style,lod):
    n = (12,24,36)[lod]
    tank(g,-Y*4.92,Y*4.94,1.22,'amber',lod)
    for j in range(5+style):
        x,z,m = radial(j,5+style)
        p = z*2.67
        tank(g,p-Y*3.97,p+Y*3.76,1.07,'teal' if j%2==0 else 'brass',lod)
        for s in SIDES:
            g.beam(p+Y*(3.62*s),Y*(4.57*s),.23,'copper')
            if lod==2:
                g.box(p+z*1.021+Y*(1.12*s),(.43,.724,.189),'slate',.041,m)
                g.box(p+z*1.122+Y*(1.12*s),(.273,.435,.053),'mint',rot=m)
    g.ring(O,Y,3.32,3.88,.98,'titanium',n)
    g.ring(O,Y,3.82,3.91,.34,'ice',n)
    g.cyl(Z*3.78,Z*4.29,.61,'steel',n,.52)


def depot(g,lod):
    tank(g,-X*4.94,X*5.34,2.03,'amber',lod)
    for s in SIDES:
        p = Z*(3.3*s)
        frame(g,p-X*4.74,p+X*4.74,.94,6,'amber',lod)
        for j in SIDES:
            q = X*(3.22*j)+Z*(4.73*s)
            frame(g,X*(3.22*j),q,.84,4,'brass',lod)
            tank(g,q-Y*2.46,q+Y*2.11,.66,'teal',lod)
    tank(g,X*4.84-Y*3.72,X*4.84+Y*3.46,1.16,'copper',lod)


def quarry(g,style,lod):
    color = ('amber','aqua','brass')[style]
    n = (8,12,20)[lod]
    g.box(O,(5.58,.37,5.27),'slate',.088 if lod else 0)
    for s in SIDES:
        frame(g,(-2.68,.01,2.57*s),(2.63,.01,2.57*s),.41,5,'brass',lod)
        g.box((-2.54,.61,1.39*s),(.23,.89,1.75),color,.057 if lod else 0)
        g.box((1.93,.36,2.48*s),(.78,.16,.27),'honey')
    p = V((-.83,.19,.17))
    g.cyl(p,p+Y*.72,.51,'slate',n,1.12)
    g.ring(p+Y*1.55,Y,1.08,1.21,1.75,color,n)
    g.ring(p+Y*2.49,Y,1.09,1.34,.26,'steel',n)
    for i in range(6 if lod else 2):
        _,z,_ = radial(i,6 if lod else 2)
        g.beam(p+z*1.22,p+z*1.22+Y*2.56,.165,'ink')
    cab = V((.03,1,-1.82))
    g.box(cab,(2.36,1.42,1.28),'porcelain',.119 if lod else 0)
    g.box(cab+Y*.31,(2.39,.46,1.306),'glass',.066 if lod else 0)
    g.box(cab+Y*.71,(2.49,.14,1.34),color)
    if lod:
        for j in range(-2,3):
            g.box(cab+Y*.31+X*(.421*j)-Z*.663,(.067,.49,.066),'steel')
    for j in range(style+1):
        p = V((-2.13,.11,-1.83+j*.74))
        g.cyl(p,p+Y*2.61,.22,'steel',n,.19)
        g.cyl(p+Y*2.53,p+Y*2.72,.2,'honey',n,.23)
    p = V((1.54,0,.72))
    g.cyl(p+Y*.17,p+Y*1,.84,'ink',n,.79)
    g.cyl(p+Y*.87,p+Y*1.21,.8,color,n,.68)
    if lod==2:
        for j in range(12):
            g.box((-2.29+j*.375,.212,2.08),(.065,.062,.42),'brass')


def pad(g,lod):
    g.box(O,(8.88,.51,5.84),'slate',.174 if lod else 0)
    for s in SIDES:
        frame(g,(-4.42,0,2.82*s),(4.42,0,2.82*s),.58,8,'amber',lod)
        g.box((0,.28,1.35*s),(8.65,.09,.37),'steel')
        for j in SIDES:
            p = X*(3.24*j)+Z*(1.13*s)
            g.cyl(p+Y*.265,p+Y*1.89,.21,'slate',(6,10,16)[lod],.133)
            g.cyl(p+Y*1.84,p+Y*2.1,.21,'brass',(6,10,16)[lod],.22)
        if lod:
            for k in range(-3,4):
                g.box((k*1.27,.35,2.73*s),(.76,.087,.16),'ice' if k==0 else 'porcelain')
                if lod==2:
                    g.box((k*1.27,.28,.81*s),(.064,.08,.94),'titanium')
    g.ring(Y*.302,Y,1.42,1.63,.081,'amber',(12,20,32)[lod])


def lift(g,terminal,lod):
    n = (12,20,32)[lod]
    if terminal:
        g.ring(Y*.242,Y,1.72,3.69,1.1,'slate',n)
        g.ring(Y*.64,Y,1.64,3.72,.56,'amber',n)
        for s in SIDES:
            p = X*(s*2.63)
            g.beam(p,X*(s*.88),.21,'steel')
            tank(g,p-Y*2.34,p+Y*3.28,.94,'teal',lod)
            frame(g,p,p+Z*7,.82,5,'brass',lod)
            for j in range(3):
                q = p+Z*(6.04+j*.89)+X*(s*2.51)
                panel(g,q,5.25,.849,'solar' if j%2 else 'glass',lod)
        g.beam((-2.64,0,-2.31),(2.64,0,-2.31),.45,'slate')
    else:
        g.box(O,(6.4,.56,5.6),'slate',.146 if lod else 0)
        g.ring(Y*.49,Y,1.52,2.46,.58,'porcelain',n)
        for s in SIDES:
            p = X*(2.44*s)
            q = X*(1.51*s)+Y*6.4
            frame(g,p,q,.876,5,'amber',lod)
            tank(g,p+Z*1.42+Y*.25,p+Z*1.42+Y*3.74,.56,'copper',lod)
            g.box(q,(.83,.57,1.36),'teal',.091 if lod else 0)
            g.beam(q,X*(.88*s)+Y*6.4,.21,'titanium')


def climber(g,lod):
    g.box(-Z*.53,(2.4,2.19,.79),'porcelain',.116 if lod else 0)
    g.box(Y*.44-Z*.54,(2.51,.47,.83),'glass',.073 if lod else 0)
    for s in SIDES:
        p = X*(.88*s)
        g.ring(p,Y,.22,.34,2.67,'amber',(6,10,16)[lod])
        for j in SIDES:
            g.ring(p+Y*(j*1.22),Y,.21,.42,.28,'slate',(6,10,16)[lod])
            if lod:
                g.box(p+Y*(j*1.01)+Z*.29,(.44,.21,.18),'ice')
    if lod==2:
        for j in range(-1,2):
            g.box((j*.611,.44,-.958),(.074,.553,.076),'steel')


SINGLE = {
    'DHatch':lambda g,d:hatch(g,O,d), 'DScope':lambda g,d:instrument(g,True,d),
    'DDish':lambda g,d:instrument(g,False,d), 'DYard':yard, 'DPad':pad,
    'DTower':lambda g,d:lift(g,False,d), 'DTerminal':lambda g,d:lift(g,True,d),
    'DClimber':climber, 'DDepot':depot, 'DHotRing':heat, 'DFarm':farm,
    'DGantry':gantry, 'DHub':hub, 'DDock':dock, 'DRotor':rotor,
}
FAMILIES = {
    'DKeel':(keel,range(7)), 'DHull':(hull,range(1,7)), 'DRails':(scaffold,(0,1,4)),
    'DWing':(wing,range(24)), 'DBearing':(bearing,range(2)), 'DWheel':(wheel,range(4,7)),
    'DQuarry':(quarry,range(3)), 'DFurnace':(refinery,range(3)), 'DPump':(pump,range(3)),
    'DSlip':(slip,range(3)), 'DBlade':(blade,range(3)), 'DBay':(bay,range(3)),
    'DCrate':(lambda g,s,d:cargo(g,O,(2.31,1.25,1.49),s,d),range(3)),
}


def keys():
    yield from SINGLE
    for name, (_, variants) in FAMILIES.items():
        for i in variants:
            yield f'{name}_{i}'


def build(g,key,lod):
    if key in SINGLE:
        SINGLE[key](g,lod)
    else:
        name, index = key.split('_')
        FAMILIES[name][0](g,int(index),lod)
