"""Flight articles, in their actual attachment frames (Godot Y up).

The loft sections are editable quad strips in Blender. Each family keeps the
same stations at every LOD. A colour on a station covers the following strip.
Only fixed internals are joined here. Payloads and moving joints stay separate.
"""
from math import sin, cos, tau
from mathutils import Matrix, Vector

X, Y, Z = (1,0,0), (0,1,0), (0,0,1)
O = (0,0,0)
SIDES = (-1,1)
LIVERY = ('copper','aqua','teal','amber','brass','slate')
# Three shipyards use swept fins, forks and canted vanes respectively.
TYPES = dict(Liner=6,Freighter=6,Shuttle=6,Keel=3,Bridge=3,Drives=3,Carrier=3,
             Bus=3,Descent=3,Scanner=1,Ascent=1,Scout=3,Probe=3,Ship=3,
             Cleaner=3,Communication=3,Mapping=3,Relay=3,
             Ferry=1,Cargo=1,Habitat=1,Hub=1,Beacon=1)


def keys():
    return [f'F{name}_{s}' for name,count in TYPES.items() for s in range(count)]


def build(g,key,lod):
    name,num = key[1:].split('_')
    s = int(num)
    assert key[0]=='F' and 0 <= s < TYPES[name] and lod in (0,1,2)
    if name in ('Liner','Freighter'): civil(g,lod,s,name=='Liner')
    elif name=='Shuttle': shuttle(g,lod,s)
    elif name in ('Keel','Bridge','Drives','Carrier'): foundry(g,lod,s,name)
    elif name=='Bus': cruiser(g,lod,s)
    elif name in ('Scanner','Descent','Ascent'): lander(g,lod,s,name)
    elif name in ('Ferry','Cargo','Habitat','Hub','Beacon'): passage(g,lod,name)
    else: survey(g,lod,s,name)


def axial(axis,x,y,z):
    if axis==(0,0,-1): return (y,-z,-x)
    if axis==(0,-1,0): return (z,-x,-y)
    return (x,y,z) if axis==X else (z,x,y) if axis==Y else (y,z,x)


def loft(g,axis,o,n,rows,loop=False):
    """Meridian (axial position, radius, material[, lateral radius, rise]).
    Closed meridians form open-mouthed nozzles, annular seals and reflectors.
    """
    verts,faces,paints = [],[],[]
    for row in rows:
        x,r,paint = row[:3]
        width = row[3] if len(row)>3 else r
        rise = row[4] if len(row)>4 else 0
        for i in range(n):
            a = (i-.5)*tau/n
            verts.append(Vector(o)+Vector(axial(axis,x,r*cos(a)+rise,width*sin(a))))
    for j in range(len(rows) if loop else len(rows)-1):
        a,b = j*n,((j+1)%len(rows))*n
        for i in range(n):
            k=(i+1)%n
            faces.append((a+i,a+k,b+k,b+i))
            paints.append(rows[j][2])
    if not loop:
        faces += [tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
        paints += [rows[0][2],rows[-1][2]]
    g.mesh(verts,faces,paints[0])
    g.m[-len(paints):] = paints


def port(g,l,axis,o,end,r):
    n=(8,12,24)[l]
    p=Vector(o)+Vector(axis)*end
    g.cyl(p-Vector(axis)*(.53*r),p-Vector(axis)*(.1*r),r*.82,'ink',n)
    g.ring(p-Vector(axis)*(.18*r),axis,.64*r,r,.36*r,'brass',n)
    if l:
        g.ring(p-Vector(axis)*(.29*r),axis,.98*r,r*1.07,.085*r,'titanium',n)
    if l==2:
        for i in range(8):
            a=i*tau/8
            c=p+Vector(axial(axis,-.17*r,r*cos(a),r*sin(a)))
            g.box(c,(.19*r,)*3,'steel')


def bell(g,l,axis,o,span,r):
    # Local +axis leads into the ship. No permanent thrust emission.
    if not l:
        g.cyl(o,Vector(o)+Vector(axis)*span,r,'slate',6,r*.64)
        return
    rows=[(0,r,'copper'),(.12*span,.95*r,'titanium'),
          (.69*span,.52*r,'ink'),(span,.78*r,'slate'),
          (span,.29*r,'ink'),(.69*span,.37*r,'ink'),(0,.81*r,'brass')]
    loft(g,axis,o,10 if l==1 else 16,rows,True)
    if l==2:
        for t in (.26,.44,.81):
            w=(1.10-.78*t if t<.7 else .68)*r
            g.ring(Vector(o)+Vector(axis)*(t*span),axis,w-.14*r,w,.052*span,
                   'steel' if t<.7 else 'brass',12)


def mast(g,foot,tip,w,material='brass'):
    g.beam(foot,tip,w,'steel')
    g.box(tip,(w*2.4,)*3,material)


def tank(g,l,axis,o,a,b,r,paint):
    t=min((b-a)/5,r*.53)
    rows=[(a,.47*r,'titanium'),(a+t,r,'porcelain'),(b-t,r,paint),(b,.52*r,'slate')]
    loft(g,axis,o,(6,8,12)[l],rows)
    if l:
        for x in (a+1.32*t,b-1.32*t):
            g.ring(Vector(o)+Vector(axis)*x,axis,r*.87,r*1.064,.27*r,paint,10 if l==1 else 16)


def fins(g,l,s,x,y,root,tip,chord,paint):
    """A swept load-bearing foil, with chordwise structure and tip cap."""
    family=s%3
    sweep=(-.48,-.13,.29)[family]*chord
    rise=(.18,-.12,.36)[family]*(tip-root)
    for sign in SIDES:
        def point(u,v):
            w=chord*(1-v*(.52,.12,.34)[family])
            return (x+sweep*v+u*w,y+v*rise,sign*(root+(tip-root)*v))
        # Keep the central slot of the split radiator open, even at 2 px.
        banks=[(-.5,.5)] if family!=1 else [(-.5,-.06),(.06,.5)]
        for a,b in banks:
            p,q,r,t = point(a,0),point(b,0),point(b,1),point(a,1)
            # Extrude in Y, reversing the handedness on the opposite wing.
            v=[(i,j+k*chord*.043,z) for k in SIDES for i,j,z in (p,q,r,t)]
            faces=[(0,1,2,3),(4,7,6,5)]+[(i,i+4,(i+1)%4+4,(i+1)%4) for i in range(4)]
            g.mesh(v,[f if sign>0 else f[::-1] for f in faces],'solar')
            if l:
                for u in (a,b):
                    g.beam(point(u,0),point(u,1),.107*chord,'porcelain')
                for k in range(1,3 if l==1 else 7):
                    u=a+(b-a)*k/(3 if l==1 else 7)
                    g.beam(point(u,.03),point(u,.98),.032*chord,'titanium',.112*chord)
            if l==2:
                for h in (.32,.68):
                    g.beam(point(a,h),point(b,h),.027*chord,'brass',.104*chord)
        g.box(point(0,1),(.96*chord,.185*chord,.17*chord),paint,.052*chord if l else 0)
        if l:
            g.box(point(.46,1),(.11*chord,.104*chord,.11*chord),'ice' if sign>0 else 'red')


def civil(g,l,s,liner):
    paint=LIVERY[s]
    g.part('Pressure body')
    # Liner has a high clerestory. The freight deck is cut down to y=.595.
    h=.82 if liner else .49
    n=(8,12,20)[l]
    loft(g,X,O,n,[(-3.04,.84,'slate'),(-2.67,.94,paint),(-2.45,.91,'steel'),
            (-2.13,.79,'slate'),(-1.88,h,'porcelain',.82),(1.28,h,'steel',.88),
            (1.61,.87,paint,.97),(1.88,.97,'porcelain',1.01),(2.28,.92,'glass',.94,.04),
            (2.81,.64,'porcelain',.76,.08),(3.19,.52,'ink',.56,.02),(3.44,.32,'ink')])
    port(g,l,X,O,3.53,.39)
    g.cyl((0,-1.11,0),(0,-.32,0),.51,'slate',n,.71)
    # Belly collar bears on HavenKit.FerryFoot. No other piece extends below.
    g.ring((0,-1.12,0),Y,.31,.547,.18,'steel',n)
    if l:
        g.ring((0,-1.052,0),Y,.48,.589,.077,paint,n)
        for i in range(10):
            a=i*tau/10
            g.beam((2.23,.90*cos(a)+.04,.91*sin(a)),
                   (2.86,.625*cos(a)+.08,.743*sin(a)),.062,'pearl')
        for x,r in ((-2.69,.97),(-2.23,.86),(1.86,1.02)):
            g.ring((x,0,0),X,r-.11,r,.102,'titanium',n)
    g.part('Promenade' if liner else 'Container bed')
    for sign in SIDES:
        if liner:
            g.box((-.22,.088,.814*sign),(3.37,.65,.19),'ink',.074 if l else 0)
            g.box((-.18,-.241,.886*sign),(3.16,.081,.12),paint)
            if l:
                for i in range(9):
                    x=-1.62+.349*i
                    g.box((x,.127,.917*sign),(.253,.322,.054),
                          'glass' if i in (2+s%3,7) else 'ice' if i%4==0 else 'honey',.024 if l==2 else 0)
                    if l==2:
                        g.box((x,.327,.934*sign),(.312,.048,.086),'pearl')
                        g.box((x-.06,.121,.946*sign),(.017,.306,.018),'slate')
            else: g.box((-.19,.12,.913*sign),(2.94,.24,.05),'honey')
        else:
            tank(g,l,X,(0,-.428,sign*.65),-1.41,1.36,.29,paint)
            for y in (.12,.537):
                g.box((0,y,.762*sign),(3.154,.116,.155),paint)
            for k in range(6 if l else 2):
                d=2.94/(6 if l else 2)
                g.beam((-1.47+k*d,.12,.78*sign),(-1.47+(k+1)*d,.54,.78*sign),.082,'steel')
            g.box((0,.542,.365*sign),(2.65,.106,.174),'slate')
        if l:
            for i in range(5):
                g.box((-1.94-.097*i,.378,.762*sign),(.049,.271,.078),'slate')
    if liner:
        g.box((-.28,.774,0),(2.8,.232,.66),'pearl',.081 if l else 0)
        g.box((-.31,.882,0),(2.61,.077,.52),'aqua')
        if l:
            for j in range(8):
                g.box((-1.49+.34*j,.92,0),(.038,.051,.557),'steel')
    g.part('Propulsion')
    count=(3,2,4)[s%3]
    for j in range(count):
        a=tau*j/count+(.125*tau if count==4 else .25*tau)
        bell(g,l,X,(-3.79,.51*cos(a),.51*sin(a)),.82,(.43,.48,.346)[s%3])
    fins(g,l,s,-1.85,-.08,.61,2.38,1.33,paint)


def shuttle(g,l,s):
    g.part('Approach module')
    n=(8,12,16)[l]
    paint=LIVERY[s]
    # Station seating plane z=0, cargo starts at y=.4015.
    loft(g,Z,O,n,[(.009,.224,'steel'),(.064,.224,'ink'),(.15,.174,'porcelain'),
         (.36,.312,'glass'),(.537,.317,paint),(.68,.277,'slate'),(.74,.142,'titanium'),
         (1.74,.142,'slate'),(1.82,.309,'porcelain'),(2.05,.321,paint),(2.17,.272,'slate')])
    g.ring((0,0,.017),Z,.142,.225,.034,'brass',n)
    if l:
        for i in range(8):
            a=i*tau/8
            g.beam((.301*cos(a),.301*sin(a),.354),(.319*cos(a),.319*sin(a),.549),.022,'pearl')
    g.part('Launch rack')
    for sign in SIDES:
        g.box((sign*.206,.084,1.199),(.094,.094,1.477),'titanium')
        g.box((sign*.191,.349,1.21),(.082,.105,1.488),'brass')
        for i in range(4 if l else 2):
            z=.58+i*(.42 if l else 1.26)
            g.beam((.213*sign,.093,z),(.193*sign,.372,z),.054,'slate')
            if l and i<3:
                g.beam((.199*sign,.105,z),(.199*sign,.314,z+.42),.028,'steel')
        tank(g,l,Z,(sign*.162,-.122,0),.68,1.78,.105,paint)
        span=(.482,.393,.512)[s%3]
        for j in range(1+s%3):
            p=(sign*(.24+.5*span),-.081,1.77-(.48,.345,.271)[s%3]*j)
            g.box(p,(span,.048,.436/(1+.43*(s%3))),'solar')
            if l:
                for k in range(5):
                    g.box((p[0]+(k-2)*span/5,p[1],p[2]),(.019,.058,.411/(1+.43*(s%3))),'steel')
    for k in range(3+s%3):
        a=tau*k/(3+s%3)
        bell(g,l,(0,0,-1),(.169*cos(a),.169*sin(a),2.41),.289,.104 if s%3!=2 else .093)


def lattice(g,l,a,b,z,y,h,count,paint):
    # Keep a visible gap in the beam even on the far mesh.
    for sign in SIDES:
        g.box(((a+b)*.5,y+sign*h,z),(b-a,h*.4,h*.5),paint if sign==1 else 'steel')
    count=count if l else 3
    for j in range(count):
        x=a+(b-a)*j/count
        w=(b-a)/count
        flip=1 if j%2 else -1
        g.beam((x,y+flip*h,z),(x+w,y-flip*h,z),h*.28,'titanium')
        if l==2:
            g.beam((x,y-h,z),(x,y+h,z),h*.21,'porcelain')
            g.beam((x,y-flip*h,z),(x+w,y+flip*h,z),h*.136,'brass')


def bow(g,l,ice,paint,s):
    # One family of serviceable pressure panels for the ice and cargo lines.
    c=6.8 if ice else 4.77
    a=3.77 if ice else 2.79
    b=8.67 if ice else 6.6
    n=(8,12,20)[l]
    g.part('Navigation')
    loft(g,X,O,n,[(a,1.04,'steel'),(a+.57,1.52,'porcelain'),(c-.28,1.52,paint),
          (c+.111,1.56,'ink'),(c+.21,1.48,'aqua'),(c+.707,1.25,'porcelain'),
          (b-.53,.729,'titanium'),(b-.26,.49,'ink')])
    port(g,l,X,O,b,.607 if ice else .56)
    count=8+2*s
    for j in range(count):
        tilt=tau*j/count
        rot=Matrix.Rotation(tilt,3,'X')
        def at(x,r): return rot@Vector((x,r,0))
        if l:
            g.beam(at(c+.12,1.55),at(c+.76,1.225),.081,'pearl')
            p=at((a+c)*.5+.13,1.484)
            length=c-a-.964
            width=7.92/count
            g.box(p,(length,.148,width),'slate',.032,rot)
            g.box(p+at(0,.088),(length*.92,.075,.86*width),
                  'pearl' if (j+s)%4 else paint,.028,rot)
            if l==2:
                vent=p+at(-length*.23,.136)
                g.box(vent,(length*.292,.046,width*.68),'ink',rot=rot)
                for k in range(4):
                    g.box(vent+at(length*(k-1.5)*.069,.026),(length*.038,.057,width*.55),
                          'titanium',rot=rot)
                g.box(p+at(length*.28,.139),(.192,.031,.111),'ice' if j%3 else 'honey',rot=rot)
    if l:
        g.ring((a+.608,0,0),X,1.431,1.581,.104,'titanium',n)
        g.ring((c-.33,0,0),X,1.423,1.586,.089,'brass',n)


def foundry(g,l,s,name):
    # Carrier and the first three work orders use identical subassemblies.
    # Four feet mate the building slip, leaving the ventral path for Load.
    paint=LIVERY[s]
    n=(8,12,20)[l]
    if name in ('Keel','Carrier'):
        g.part('Cradle')
        for sign in SIDES:
            lattice(g,l,-4.49,4.13,sign*.796,.549,.337,7+s,paint)
            g.box((0,.169,sign*.913),(5.79,.196,.349),'pearl',.042 if l else 0)
            for end in SIDES:
                x,z=3.24*end,1.13*sign
                g.beam((x,.74,z),(x,-1.36,z),.283,'titanium')
                g.beam((x,.06,z),(x-.771*end,.84,.773*sign),.19,'slate')
                g.cyl((x,-1.52,z),(x,-1.27,z),.31,'ink',8,.214)
                if l:
                    g.cyl((x,-1.23,z),(x,-.95,z),.221,paint,8)
                    g.box((x,.648,z),(.39,.32,.33),'steel',.056)
        for j in range(-2,3):
            g.box((j*1.42,.319,0),(.22,.216,1.91),'slate')
            if l:
                g.box((j*1.42,.897,0),(.17,.131,1.84),'steel')
        if l==2:
            for sign in SIDES:
                g.cyl((-3,.69,.96*sign),(3,.69,.96*sign),.062,'brass',8)
    if name in ('Bridge','Carrier'):
        bow(g,l,False,paint,s)
        g.part('Dorsal spine')
        tank(g,l,X,(0,1.065,0),-3.68,3.342,.437,paint)
        for j in range(s+1):
            x=1.39-j*.58
            mast(g,(x,1.33,0),(x,2.14-.08*j,.18*(s-1)),.067,'honey')
    if name in ('Drives','Carrier'):
        g.part('Drive bank')
        loft(g,X,O,n,[(-5.067,1.28,'slate'),(-4.83,1.548,paint),(-4.447,1.548,'porcelain'),
                       (-3.69,1.42,'steel'),(-3.27,1.132,'slate')])
        for j in range(s+2):
            a=tau*j/(s+2)+(tau/8 if s==2 else 0)
            p=(-6.59,.905*sin(a),.905*cos(a))
            bell(g,l,X,p,1.625,.623 if s==2 else .688)
        fins(g,l,s,-4.112,.031,1.167,3.392,1.347,paint)
        for sign in SIDES:
            g.beam((-4.01,.36,sign*1.14),(-4.01,1.01,sign*2.46),.169,'slate')
            b=Matrix.Rotation(-sign*.52,3,'X')
            g.box((-4.01,.81,sign*1.989),(1.062,.115,1.925),'titanium',rot=b)
            if l:
                for j in range(6):
                    g.box((-4.39+j*.151,.81,sign*1.989),(.089,.127,1.94),'solar',rot=b)


def cruiser(g,l,s):
    paint=LIVERY[s]
    n=(8,12,20)[l]
    bow(g,l,True,paint,s)
    g.part('Drive bank')
    loft(g,X,O,n,[(-6.87,1.516,'porcelain'),(-5.54,1.734,paint),(-5.27,1.802,'steel'),
                  (-4.42,1.523,'ink'),(-3.81,1.284,'titanium'),(-2.77,.91,'slate')])
    for j in range(4):
        a=(j+.5)*tau/4
        bell(g,l,X,(-9,.973*cos(a),.973*sin(a)),2.197,.677)
    for sign in SIDES:
        g.cyl((-5.72,0,1.48*sign),(-5.72,0,2.246*sign),.47,'brass',n,.347)
        lattice(g,l,-3.23,4.4,.847*sign,0,.527,7,'pearl')
        tank(g,l,X,(0,0,sign*1.273),-.83,3.55,.451,paint)
        g.beam((-1.06,0,.85*sign),(-1.06,0,1.32*sign),.23,'titanium')
        for x in (-.139,2.139):
            g.beam((x,-.38,.866*sign),(1,-1.275,.315*sign),.141,'brass')
        for j in range(2+s):
            a=.397+.303*j
            b=Matrix.Rotation(-sign*a,3,'X')
            p=Vector((-1.93,.03,sign*.938))+b@Vector((0,0,sign*1.12))
            g.box(p,(1.641,.112,2.342),'solar' if j%2==0 else 'slate',rot=b)
            if l:
                for i in range(-3,4):
                    g.box(p+Vector((i*.239,0,0)),(.064,.149,2.335),'titanium',rot=b)
            if l==2:
                for i in SIDES:
                    g.box(p+b@Vector((0,0,i*1.151)),(1.67,.132,.075),'steel',rot=b)
    g.part('Release seats')
    g.cyl((-3.138,0,0),(4.139,0,0),.327,'slate',n)
    g.cyl((1,-1.37,0),(1,-.11,0),.573,'titanium',n,.329)
    g.ring((1,-1.314,0),Y,.299,.671,.172,'brass',n)
    g.cyl((1,.117,0),(1,.94,0),.451,'teal',n,.39)
    g.ring((1,.867,0),Y,.342,.572,.146,paint,n)
    g.cyl((-3.25,.538,0),(-3.25,2.18,0),.236,'brass',n,.188)
    g.cyl((6.3,-1.267,0),(6.3,-1.478,0),.312,'slate',n)
    if l:
        for x in (-6.607,-6.213,-5.865):
            g.ring((x,0,0),X,1.453,1.727,.093,'titanium',n)
        for sign in SIDES:
            g.beam((-3.222,1.972,0),(-3.903,1.01,.637*sign),.089,'steel')
            g.cyl((-1.223,.424,.711*sign),(4.36,.424,.711*sign),.076,'copper',8)


def dish(g,l,axis,o,r):
    n=(8,14,24)[l]
    bands=(1,3,5)[l]
    profile=[]
    for k in range(bands+1):
        t=.102+.898*k/bands
        profile.append((.376*t*t*r,t*r,'titanium' if k<bands else 'brass'))
    profile += [(d+.068*r,w,'porcelain') for d,w,_ in reversed(profile)]
    loft(g,axis,o,n,profile,True)
    g.cyl(o,Vector(o)+Vector(axis)*(.164*r),.14*r,'slate',n)
    p=Vector(o)+Vector(axis)*(.887*r)
    for j in range(3):
        a=tau*j/3
        g.beam(Vector(o)+Vector(axial(axis,.348*r,.904*r*cos(a),.904*r*sin(a))),p,
               .057*r,'steel')
    g.cyl(p,p+Vector(axis)*(.113*r),.122*r,'brass',n,.085*r)


def lander(g,l,s,name):
    n=(8,12,20)[l]
    if name=='Scanner':
        # Polar sounder at +X, independent arrays at ±Z, receiver on +Y.
        loft(g,Y,O,n,[(-.49,.417,'brass'),(-.324,.683,'slate'),(-.188,.713,'copper'),
             (.361,.713,'porcelain'),(.635,.432,'slate'),(.896,.233,'brass'),(1.29,.125,'steel')])
        g.beam((0,0,-.84),(0,0,.84),.166,'slate')
        for sign in SIDES:
            tip=(-1.598,.22,.541*sign)
            g.beam((-.372,.371,.278*sign),tip,.073,'steel')
            g.beam((-.42,-.137,.334*sign),tip,.049,'brass')
            g.box(tip,(.245,.212,.19),'teal',.029 if l else 0)
            g.cyl(tip,(-1.756,.22,.541*sign),.077,'ice',8)
        if l: bays(g,l,-.125,.327,.694,8,'brass')
    elif name=='Ascent':
        loft(g,Y,O,n,[(0,.589,'ink'),(.135,.739,'copper'),(.236,.75,'porcelain'),
             (.882,.547,'amber'),(1.126,.468,'steel'),(1.385,.339,'slate'),(1.498,.313,'ink')])
        port(g,l,Y,O,1.62,.387)
        if l:
            for j in range(8):
                a=tau*j/8
                b=Matrix.Rotation(a,3,'Y')@Matrix.Rotation(-.291,3,'X')
                p=Vector((.611*sin(a),.691,.611*cos(a)))
                g.box(p,(.259,.294,.062),'slate',.024,b)
                if l==2:
                    g.box(p+b@Vector((0,0,.033)),(.211,.205,.052),'aqua',.017,b)
    else:
        # The rover, hatch, samples and suspension are external to this mesh.
        paint=LIVERY[s]
        loft(g,Y,O,8,[(1.85,1.479,'ink'),(2.046,1.57,'brass'),(2.663,1.52,'porcelain'),
              (2.834,1.378,'slate'),(2.966,.746,paint),(3.129,.669,'titanium')])
        g.ring((0,3.11,0),Y,.512,.799,.14,paint,n)
        for sign in SIDES:
            tank(g,l,X,(0,2.327,sign*1.424),-.742,.742,.304,paint)
            for side in SIDES:
                x,z=sign*.99,side*.99
                g.box((x,2.28,z),(.487,.788,.479),'slate',.064 if l else 0)
                g.cyl((x,2.61,z),(x,2.927,z),.261,'pearl',n,.201)
                bell(g,l,Y,(x,1.656,z),.317,.264)
                g.box((x*1.196,2.564,z*1.193),(.154,.094,.15),'ice')
                if l:
                    for u,v in ((.47,1.24),(1.24,.47)):
                        g.beam((x,2.19,z),(sign*u,1.893,side*v),.121,'steel')
            h=3.81+s*.14 if sign>0 else 3.62
            tip=(-1.119,h,.779*sign)
            mast(g,(-1.119,2.467,.779*sign),tip,.074,'brass')
            if sign>0: dish(g,l,Y,tip,.467)
        if l:
            for sign in SIDES:
                g.box((1.439*sign,2.396,0),(.184,.51,.912),'ink')
                for k in range(-3,4):
                    g.box((1.529*sign,2.396,k*.113),(.069,.422,.063),'steel')


def bays(g,l,a,b,r,n,paint):
    if not l: return
    width=1.79*r*sin(tau/(2*n))
    for j in range(n):
        rot=Matrix.Rotation(j*tau/n,3,'Y')
        p=rot@Vector((0,(a+b)*.5,r*.963))
        g.box(p,(width,.925*(b-a),.102*r),'pearl' if j%2 else paint,.028*r,rot)
        if l==2:
            g.box(p+rot@Vector((0,0,.056*r)),(.811*width,.642*(b-a),.05*r),
                  'titanium' if j%2 else 'ink',rot=rot)
            for k in range(-2,3):
                g.box(p+rot@Vector((0,(b-a)*k*.113,.087*r)),
                      (.687*width,.045*(b-a),.021*r),'steel',rot=rot)


def survey(g,l,s,name):
    # Survey frames have an independently switched lamp node. Every surface
    # here is passive, even on night-side passes and on retired spacecraft.
    n=(8,12,20)[l]
    paint=('brass','teal','copper')[s]
    if name in ('Communication','Mapping','Probe','Relay'):
        a,b,r={'Communication':(-.086,.38,.205),'Mapping':(-.048,.438,.211),
               'Probe':(-.174,.15,.251),'Relay':(-.231,.231,.223)}[name]
        loft(g,Y,O,8,[(a,r*.934,'slate'),(a+.044,r,paint),(b-.052,r,'steel'),(b,r*.91,'steel')])
        bays(g,l,a+.029,b-.047,r,8,paint)
        if name=='Communication':
            g.cyl((0,-.155,0),(0,-.057,0),.087,'slate',n,.179)
            g.cyl((0,.36,0),(0,.488,0),.181,'teal',n,.139)
            for j in range(3+s):
                q=tau*j/(3+s)
                t=.296+.039*s
                tip=Vector((t*sin(q),.736-.053*s,t*cos(q)))
                mast(g,(.107*sin(q),.468,.107*cos(q)),tip,.024)
                g.cyl(tip-Vector((0,.036,0)),tip+Vector((0,.046,0)),.033,'porcelain',n,.057)
                if l:
                    g.cyl(tip+Vector((0,.043,0)),tip+Vector((0,.056,0)),.048,'glass',n)
        elif name=='Mapping':
            g.cyl((0,-.139,0),(0,-.04,0),.11,'slate',n,.208)
            g.cyl((0,.428,0),(0,.566,0),.177,'slate',n,.076)
            dish(g,l,Y,(0,.56,0),.169)
            for sign in SIDES:
                z=sign*(.591+s*.078)
                p=(0,.028,z)
                for d in SIDES:
                    g.beam((d*.126,.093,sign*.119),(d*.048,.029,z),.03,'steel')
                g.box(p,(.182,.143,.131),'porcelain',.022 if l else 0)
                g.cyl((0,-.102,z),(0,-.018,z),.061,'glass',n,.057)
                if l: g.beam((0,.21,sign*.197),(0,.086,z),.016,paint)
        elif name=='Probe':
            # Shoe tangent to Scout cup at .76 - .24*.5. The dish gets a
            # separate hinge in both its stowed and autonomous states.
            g.cyl((0,.127,0),(0,.184,0),.235,'steel',n,.099)
            g.cyl((0,-.287,0),(0,-.156,0),.184,'slate',n,.237)
            g.ring((0,-.388,0),Y,.104,.148,.224,'porcelain',n)
            g.cyl((0,-.446,0),(0,-.263,0),.112,'glass',n)
            if l: g.ring((0,-.472,0),Y,.111,.163,.055,'copper',n)
            for sign in SIDES:
                p=Vector((.213*sign,-.056,0))
                tip=Vector((.948*sign,-.219-.077*s,.084*sign))
                g.beam(p,tip,.028,'steel')
                g.beam((.22*sign,.087,0),p.lerp(tip,.623),.019,'slate')
                g.cyl(tip-Vector((.043,0,0)),tip+Vector((.043,0,0)),.063,'brass',n)
            for j in range(2+s):
                a=.46+tau*j/(2+s)
                x,z=.222*sin(a),.222*cos(a)
                g.cyl((x,-.347,z),(x,-.105,z),.051,'slate',n,.061)
                if l: g.ring((x,-.328,z),Y,.038,.061,.036,'teal',n)
        else:
            g.ring(O,Y,.372,.42,.084,paint,n)
            for j in range(6+2*s):
                a=tau*j/(6+2*s)
                for sign in SIDES:
                    g.beam((.183*sin(a),.142*sign,.183*cos(a)),(.401*sin(a),0,.401*cos(a)),.021,'steel')
            for sign in SIDES:
                g.cyl((0,.218*sign,0),(0,.575*sign,0),.191,'porcelain',n,.089)
                if l: g.ring((0,.314*sign,0),Y,.141,.19,.053,'copper',n)
                dish(g,l,(0,sign,0),(0,.561*sign,0),.313+.028*s)
        # Recessed bases keep the original power lamps in contact at every LOD.
        y,z={'Communication':(.117,.208),'Mapping':(.345,.216),'Probe':(.063,.255),'Relay':(.089,.226)}[name]
    else:
        rad,top,count={'Scout':(.236,-.597,3+s),'Cleaner':(.254,-.557,4),'Ship':(.207,-.673,6)}[name]
        loft(g,Y,O,n,[(-.834,.92*rad,'slate'),(-.743,1.04*rad,paint),(top,rad,'titanium')])
        for j in range(count):
            a=tau*j/count
            bell(g,l,Y,(rad*.618*sin(a),-.991,rad*.618*cos(a)),.197,rad*(.289 if count>4 else .373))
        if name=='Scout':
            loft(g,Y,O,8,[(-.619,.217,'porcelain'),(-.228,.228,'slate'),(-.18,.059,'titanium'),
                  (.135,.067,'slate'),(.174,.205,paint),(.409,.205,'steel'),(.482,.136,'slate')])
            bays(g,l,-.59,-.239,.224,8,paint)
            for k in range(3+s):
                a=.44+tau*k/(3+s)
                p=(.182*sin(a),-.219,.182*cos(a))
                g.beam(p,(p[0],.191,p[2]),.035,'steel')
                if l: g.beam(p,(.062*sin(a),.113,.062*cos(a)),.019,'copper')
            g.ring((0,.521,0),Y,.062,.139,.124,'brass',n)
            g.ring((0,.61,0),Y,.027,.069,.06,'porcelain',n)
            for sign in SIDES:
                g.cyl((0,.235,.121*sign),(0,.235,.305*sign),.073,'glass',n,.052)
            y,z=.329,.208
        elif name=='Cleaner':
            loft(g,Y,O,8,[(-.576,.257,'porcelain'),(.028,.267,paint),(.148,.136,'slate'),(.198,.096,'glass')])
            bays(g,l,-.537,-.118,.252,8,paint)
            for sign in SIDES:
                pivot=(sign*.31,.15,0)
                g.beam((sign*.179,-.17,0),pivot,.111,'steel')
                g.cyl((sign*.31,.15,-.132),(sign*.31,.15,.132),.098,'slate',n)
                if l:
                    g.cyl((sign*.31,.15,-.151),(sign*.31,.15,.151),.061,paint,n)
                    for j in SIDES:
                        g.beam((.119*sign,-.166,.19*j),(.31*sign,.15,.09*j),.034,'brass')
            y,z=-.055,.259
        else:
            loft(g,Y,O,n,[(-.69,.162,'slate'),(-.116,.158,'titanium'),(-.081,.216,'ink'),
                  (-.06,.151,'slate'),(.45,.151,paint),(.487,.238,'porcelain'),
                  (.604,.221,'glass'),(.747,.191,'porcelain'),(.864,.116,'slate'),(.959,.091,'ink')])
            port(g,l,Y,O,.995,.111)
            for k in range(6):
                a=.24+tau*k/6
                tank(g,l,Y,(.186*sin(a),0,.186*cos(a)),-.667,-.095,.052,paint)
                a=tau*(k+.5)/6
                g.beam((.223*sin(a),-.076,.223*cos(a)),(.223*sin(a),.48,.223*cos(a)),.028,'steel')
            for k in range(4):
                g.ring((0,-.085+k*.176,0),Y,.142,.231,.016,'titanium',n)
            y,z=.692,.21
    for sign in SIDES:
        g.box((0,y,(z-.028)*sign),(.112,.048,.057),'ink')


def wing(g,l,x,start,span,w,count):
    for sign in SIDES:
        g.beam((x,0,0),(x,(start+span+.043)*sign,0),.061*w,'steel')
        if not l: count=1
        pitch=span/count
        for j in range(count):
            h=(start+pitch*(j+.5))*sign
            g.box((x,h,0),(w,pitch*.97,w*.061),'solar' if j%2==0 else 'glass')
            if l:
                for edge in SIDES:
                    g.box((x+edge*w*.48,h,0),(w*.042,pitch,w*.085),'pearl')
                g.box((x,h,0),(w*.031,pitch*.991,w*.08),'brass')
            if l==2:
                for i in range(-3,4):
                    g.box((x,h+.119*pitch*i,0),(w*.943,pitch*.022,w*.068),'titanium')


def passage(g,l,name):
    """Dedicated passage camera. Its airlock rotates separately from the wheel."""
    n=(8,12,20)[l]
    if name=='Beacon':
        loft(g,X,O,n,[(-.209,.063,'slate'),(-.119,.134,'brass'),(.112,.138,'porcelain'),
                      (.213,.081,'glass'),(.265,.053,'glass')])
        wing(g,l,0,.157,.33,.194,2)
    elif name=='Habitat':
        n=(20,36,64)[l]
        g.ring(O,X,1.078,1.236,.248,'pearl',n)
        g.ring((-.084,0,0),X,1.17,1.25,.111,'teal',n)
        if l:
            g.ring((.098,0,0),X,1.184,1.249,.072,'brass',n)
            g.ring(O,X,.797,.835,.094,'slate',n)
        for j in range(12):
            b=Matrix.Rotation(j*tau/12,3,'X')
            g.beam(b@Vector((0,.263,0)),b@Vector((0,1.122,0)),.109 if j%3==0 else .047,'steel')
            g.box(b@Vector((0,1.176,0)),(.367,.244,.224),'porcelain' if j%3 else 'brass',.034 if l else 0,b)
            if l:
                for sign in SIDES:
                    g.beam(b@Vector((0,.808,sign*.103)),b@Vector((0,1.142,0)),.023,'titanium')
                for k in range(1,5):
                    t=Matrix.Rotation((j+k/5)*tau/12,3,'X')
                    g.box(t@Vector((-.146,1.184,0)),(.044,.064,.073),'honey' if k%2 else 'glass',rot=t)
    elif name=='Hub':
        loft(g,X,O,n,[(-1.217,.171,'slate'),(-1.046,.251,'porcelain'),(-.823,.226,'steel'),
          (-.473,.249,'teal'),(-.286,.341,'porcelain'),(.469,.341,'slate'),(.718,.219,'steel'),
          (1.544,.216,'copper'),(1.694,.251,'porcelain'),(1.842,.088,'steel'),(2.412,.036,'ice')])
        g.ring((-1.223,0,0),X,.131,.191,.054,'brass',n)
        for j in range(6):
            a=tau*j/6
            tank(g,l,X,(0,.303*cos(a),.303*sin(a)),.682,1.403,.112,'copper')
        for i in range(2):
            x=1.153+.732*i
            wing(g,l,x,.656,1.931,.642,5)
            for sign in SIDES: g.beam((1.453,.182*sign,0),(x,.824*sign,0),.059,'steel')
    else:
        cargo=name=='Cargo'
        paint='teal' if cargo else 'copper'
        loft(g,X,O,n,[(-1.263,.296,'slate'),(-1.148,.332,paint),(-.852,.284,'steel'),
           (-.093,.254,'slate'),(.119,.354,'titanium' if cargo else 'porcelain'),
           (.898,.354,paint),(.998,.344,'porcelain'),(1.114,.327,'glass'),
           (1.247,.261,'porcelain'),(1.38,.157,'slate'),(1.555,.128,'ink')])
        port(g,l,X,O,1.61,.153)
        for j in range(6):
            a=tau*j/6+.24
            bell(g,l,X,(-1.511,.197*cos(a),.197*sin(a)),.284,.106)
            tank(g,l,X,(0,.302*cos(a),.302*sin(a)),-.902,-.067,.068,paint)
        wing(g,l,-.601,.503,.982,.611,3)
        for sign in SIDES:
            g.box((-.601,sign*.434,0),(.131,.177,.119),paint)
            g.beam((-.29,.199*sign,0),(-.6,.479*sign,0),.031,'steel')
        count=8 if cargo else 12
        for j in range(count):
            b=Matrix.Rotation(j*tau/count,3,'X')
            if l: g.beam(b@Vector((1.099,.323,0)),b@Vector((1.272,.237,0)),.022,'steel')
            for k in range(4 if l else 1):
                p=b@Vector((.205+.199*k if l else .505,.355,0))
                width=.169 if l else .734
                if cargo:
                    g.box(p,(width,.153,.227),('teal','brass','pearl')[(j+k)%3],.027 if l==2 else 0,b)
                    if l==2:
                        g.box(p+b@Vector((0,.079,0)),(.116,.018,.172),'slate',rot=b)
                else:
                    g.box(p,(width,.044,.146),'ink',rot=b)
                    g.box(p+b@Vector((0,.024,0)),(.76*width,.026,.091),
                          'glass' if (j+k)%5==0 else 'ice' if k%2 else 'honey',rot=b)
                    if l==2:
                        g.box(p+b@Vector((0,.038,0)),(.021,.016,.099),'steel',rot=b)

