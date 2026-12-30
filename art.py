from PIL import Image,ImageDraw
from math import *
from pathlib import Path
import sys
out=Path('src/Assets')
styles={
 'supernova':((24,6,20),(255,77,27),(255,202,70),(255,250,227)),
 'cyberpunk':((9,6,25),(252,32,118),(50,255,225),(235,255,252)),
 'blackhole':((6,4,19),(136,76,254),(243,151,255),(251,243,255)),
 'neon':((11,8,31),(27,241,255),(254,52,206),(249,242,255)),
 'solar':((28,13,10),(255,145,30),(255,217,101),(255,244,218)),
 'monochrome':((13,14,16),(220,221,223),(148,152,156),(248,248,249)),
 'cosmic':((15,10,38),(161,99,255),(121,202,255),(245,233,255)),
 'minimal':((12,23,29),(100,207,181),(100,207,181),(216,240,235))}
def frame(t,col,mode,style='original'):
    bg,col,accent,ink=styles.get(style,((12,19,32),col,col,(224,243,250)))
    s=3
    im=Image.new('RGB',(192*s,192*s),bg)
    d=ImageDraw.Draw(im)
    def mix(c,q): return tuple(int(b+(a-b)*q) for a,b in zip(c,bg))
    def ball(x,y,r,c):
        d.ellipse(tuple(round(z*s) for z in (x-r,y-r,x+r,y+r)),fill=c)
    for x in range(120,1,-1): ball(96,96,x,mix(col,.22*(1-x/120)**2))
    def ring(a,phase):
        pts=[]
        for i in range(129):
            p=2*pi*i/128
            x,y=73*cos(p),42*sin(p)
            pts.append(((96+cos(a)*x-sin(a)*y)*s,(96+sin(a)*x+cos(a)*y)*s))
        d.line(pts,fill=mix(col,.32),width=2*s)
        for i in range(46):
            j=(int(phase*128)-46+i)%128
            d.line(pts[j:j+2],fill=mix(col,.26+.74*i/45),width=4*s)
        x,y=pts[int(phase*128)%128]
        for r in range(12,5,-1):ball(x/s,y/s,r,mix(col,.06+(12-r)*.045))
        ball(x/s,y/s,5.2,col)
        ball(x/s,y/s,2.1,(240,255,255))
    a=2*pi*t
    def polar(theta,r): return 96+r*cos(theta),96+r*sin(theta)
    def arc(radius,theta,sweep,color,width,segments=72):
        pts=[polar(theta+sweep*i/segments,radius) for i in range(segments+1)]
        d.line([(x*s,y*s) for x,y in pts],fill=color,width=round(width*s),joint="curve")
    if style=='supernova':
        for j in range(3):
            q=(t+j/3)%1
            arc(40+44*q,0,2*pi,mix(col,.4*(1-q)**2),12-9*q)
        for i in range(86):
            phase=(t+(i*.367)%1)%1
            theta=i*2.39996+.12*sin(a+i)
            r=41+phase**1.5*(37+8*cos(i*67))
            k=sin(pi*phase)**.6
            p=[polar(theta,l) for l in (r-min(r-39,15*k),r)]
            d.line([(x*s,y*s) for x,y in p],fill=mix(col,k),width=round(1+7*k))
            ball(*p[-1],1.85*k,mix(ink if i%4==0 else accent,k))
        for w,k in [(13,.18),(7,.5),(3,1)]:arc(43+1.6*sin(a*2),0,2*pi,mix(accent,k),w)
        for j in range(4):
            q=j*pi/2+a
            ball(*polar(q,43),4,ink)
    elif style=='cyberpunk':
        for j in range(6):
            q=pi*j/3
            c=col if j%2 else accent
            for r in [54,68]:
                p=[polar(q+theta,r) for theta in (.05,.96)]
                for w,k in [(10,.11),(5,.33),(2,1)]:
                    d.line([(x*s,y*s) for x,y in p],fill=mix(c,k),width=w*s)
                pos=(t*2+j/3)%1
                x,y=[b*pos+u*(1-pos) for u,b in zip(*p)]
                ball(x,y,3.8,c);ball(x,y,1.8,ink)
        for i in range(30):
            c=[col,accent][i%2]
            x=96+(-1)**i*(55+9*sin(a*3+i*112))
            y=96+((i*37+96*t)%96)-48
            d.rectangle((x*s,y*s,(x+4+i%15)*s,(y+1+i%3)*s),fill=mix(c,.48+.4*cos(a*5+i)))
    elif style=='blackhole':
        for i in range(48):
            ball(*polar(i*2.4,52+i*31%39),.8+.4*sin(i+a),mix(ink,.55+.4*sin(a+i)))
        for front in (False,True):
            if front:
                for w,k in [(18,.14),(11,.28),(5,.68),(2,1)]:arc(44,0,2*pi,mix(col,k),w)
                ball(96,96,42,bg)
                arc(43,a,2.1,accent,2)
            for j in range(10):
                for i in range(115):
                    q=pi*(i/115+(0 if front else 1))
                    x=(60+j*2.7)*cos(q)
                    y=(15+j*1.35)*sin(q)
                    y+=(-31+j*.6 if not front else 18-j*.4)*sin(q)**6
                    c=ink if j==2 else accent if j<5 else col
                    k=(.61+.28*cos(q*3-a*2+j*.4)+.09*cos(q*9-a*3))*(1-.055*j)
                    ball(96+.93*x+.37*y,96+.93*y-.37*x,1.65,mix(c,k))
    elif style=='original':
        ring(-.64,t)
        ring(.64,t+.5)
    elif style=='neon':
        for j in range(2):
            c=[col,accent][j]
            r=[68,55][j]
            for i in range(3):
                b=(-1)**j*a+i*2*pi/3+j*.3
                for w,k in [(12,.1),(7,.26),(4,1),(1.2,1)]:
                    arc(r,b,1.56,ink if w<2 else mix(c,k),w)
                ball(*polar(b+1.56,r),3.7,ink)
                arc(r,b+1.72,.13,c,3)
    elif style=='solar':
        for i in range(36):
            q=2*pi*i/36
            l=8+6*sin(3*q+a)+3*sin(7*q-2*a)
            pts=[polar(q,r) for r in (60,66+l)]
            d.line([(x*s,y*s) for x,y in pts],fill=mix(accent,.68+.31*cos(a-q)),width=3*s)
        for w,k in [(15,.1),(9,.23),(4,.94)]:arc(52,0,2*pi,mix(col,k),w)
        for i in range(2):ball(*polar(a+pi*i,52),5,accent)
    elif style=='monochrome':
        for i in range(12):
            b=pi*i/6
            arc(69,b,.44,mix(col,.3+.69*(1+cos(a-b))/2),4)
        for j in range(2):
            arc(55,-a+pi*j,2.4,ink,2)
            ball(*polar(-a+pi*j,55),4,ink)
    elif style=='cosmic':
        for i in range(45):
            q=i*2.39996
            x,y=polar(q,42+((i*37)%47))
            r=1.2+.65*cos(a+q)
            ball(x,y,r,mix(ink,.55+.42*sin(a+q)))
        for j in range(3):
            c=[col,accent,(240,132,236)][j]
            for i in range(84):
                r=42+i*.42
                q=2*pi*j/3+a+1.92*i/84
                x,y=polar(q,r)
                ball(x,y,1+i*.028,mix(c,.2+.8*i/83))
            ball(x,y,5,c);ball(x,y,2.8,ink)
    elif style=='minimal':
        arc(58,0,2*pi,mix(col,.35),1.6)
        arc(58,a-1.1,1.1,col,2.6)
        ball(*polar(a,58),4,col)
        ball(*polar(a+pi,58),2.5,accent)
    def ln(path,w=5):
        d.line([(x*s,y*s) for x,y in path],fill=ink,width=w*s,joint='curve')
        for x,y in path:ball(x,y,w/2,ink)
    if mode=='codex':
        ln([(84,85),(73,96),(84,107)]);ln([(108,85),(119,96),(108,107)]);ln([(100,80),(92,112)],4)
    if mode=='chat':
        d.rounded_rectangle((74*s,80*s,118*s,110*s),radius=10*s,fill=ink)
        d.polygon([(81*s,104*s),(81*s,116*s),(95*s,108*s)],fill=ink)
        for i in range(3):ball(85+11*i,95,3,(14,33,49))
    if mode=='working':
        for i in range(5):
            h=5+11*(.5+.5*sin(2*pi*t-i*1.1))
            ln([(76+10*i,96-h),(76+10*i,96+h)],5)
    if mode=='idle':
        ball(95,96,19,ink);ball(104,89,17,(18,29,44))
    if mode=='waiting':
        ln([(89,84),(89,108)],7);ln([(103,84),(103,108)],7)

    # Activity glyphs use the same timeline and orbital lighting as the original icons.
    u=2*pi*t
    pulse=(1-cos(u))/2
    def box(a,b,x,y,r,color=ink,w=3):
        d.rounded_rectangle((a*s,b*s,x*s,y*s),radius=s*r,outline=color,width=w*s)
    def line(path,color=ink,w=3):
        d.line([(x*s,y*s) for x,y in path],fill=color,width=w*s,joint='curve')
        for x,y in path:ball(x,y,w/2,color)
    def poly(pts,color=ink):
        d.polygon([(x*s,y*s) for x,y in pts],fill=color)
    def star(cx,cy,r,color):
        poly([(cx+cos(i*pi/4)*r*(.32 if i%2 else 1),cy+sin(i*pi/4)*r*(.32 if i%2 else 1)) for i in range(8)],color)
    if mode=='thinking':
        for i in range(4):
            q=(t+i*.25)%1
            r=10+q*13
            d.ellipse(((96-r)*s,(96-r)*s,(96+r)*s,(96+r)*s),outline=mix(col,.14+.55*(1-q)),width=4)
        star(96,96,11+pulse*5,ink)
        star(111,81,3+pulse*2,col)
    if mode=='editing':
        x,y=81+pulse*10,105-3*sin(u*2)
        line([(75,115),(111,115)],col,3)
        line([(76,105),(x,105)],mix(col,.7),2)
        poly([(x,y),(x+2,y-9),(x+23,y-30),(x+30,y-23),(x+9,y-2)])
        line([(x+20,y-25),(x+25,y-20)],(16,25,40),2)
    if mode=='searching':
        d.ellipse((76*s,76*s,116*s,116*s),outline=ink,width=3*s)
        line([(76,96),(116,96)],ink,2)
        for j in range(3):
            off=cos(u+j*2*pi/3)*18
            path=[(96+off*cos(i*pi/32),96+19*sin(i*pi/32)) for i in range(-16,17)]
            line(path,col,2)
        ball(96+17*cos(u),96+8*sin(u),3.6,ink)
    if mode=='terminal':
        box(71,77,121,115,6,ink,3)
        ln([(80,88),(89,96),(80,104)],4)
        line([(96,104),(109,104)],mix(col,.38+.62*pulse),4)
    if mode=='testing':
        for i in range(3):
            y=83+13*i
            q=3.45*((t+.47)%1)-i
            line([(93,y),(111-4*(i%2),y)],col if q>0 else mix(col,.48),3)
            if q>=0:line([(77,y),(80,y+3),(87,y-4)],ink,3)
            else:ball(82,y,2.4,mix(col,.65))
    if mode=='debugging':
        for dx in [-1,1]:
            for y in [88,97,106]:line([(96+dx*10,y),(96+dx*17,y+(y-97)*.45)],ink,3)
            line([(96+dx*4,84),(96+dx*9,77)],ink,3)
        box(84,82,108,113,11,ink,3)
        line([(86,93),(106,93)],ink,3)
        line([(96,94),(96,110)],ink,3)
        y=78+pulse*36
        line([(75,y),(117,y)],col,3);ball(75,y,2,ink)
    if mode=='image':
        box(73,78,118,114,6)
        for i in range(3):
            q=u+2*pi*i/3
            color=tuple(int(159+91*sin(q+j*2*pi/3)) for j in range(3))
            ball(86+4*i,91,5-i,color)
        line([(78,108),(88,98),(96,104),(105,94),(114,104)],ink,3)
        star(113,81,6+4*pulse,col)
    if mode=='completed':
        d.ellipse((74*s,74*s,118*s,118*s),outline=mix(col,.65),width=3*s)
        a0=(t+.42)%1
        q=min(1,a0*3.5,(1-a0)*7)
        a=min(q*3,1);b=max(0,(q*3-1)/2)
        line([(84,96),(84+8*a,96+8*a)],ink,5)
        if b>0:line([(92,104),(92+b*17,104-b*17)],ink,5)
        star(113,79,pulse*6,col)
    if mode=='agents':
        for i in range(3):
            q=-pi/2+i*2*pi/3+.26*sin(u)
            x,y=96+19*cos(q),96+19*sin(q)
            line([(96,96),(x,y)],mix(col,.85),3)
            ball(x,y,5.4,col);ball(x,y,2.6,ink)
        ball(96,96,6.6,ink)
    if mode=='compact':
        for sign in (-1,1):
            y=96+sign*(19-8*pulse)
            line([(82,y+sign*2),(96,y-sign*5),(110,y+sign*2)],ink,4)
        line([(79,96),(113,96)],col,3)
    if mode in awards:
        # A small inset dial keeps the silhouette readable at Discord avatar sizes.
        gold=(255,191,62) if style=="original" else accent
        hot=(255,89,37) if style=="original" else col
        ball(96,96,33,mix(col,.38));ball(96,96,31,mix(col,.07))
        if mode=="trophy":
            y=76-3*pulse
            for sign in (-1,1):
                line([(96+sign*13,y+4),(96+sign*22,y+4),(96+sign*20,y+14),(96+sign*11,y+19)],gold,4)
            line([(96,y+23),(96,y+37)],gold,6)
            line([(86,y+40),(106,y+40)],gold,5)
            poly([(80,y),(112,y),(110,y+16),(106,y+23),(96,y+28),(86,y+23),(82,y+16)],gold)
            poly([(80,y),(90,y),(92,y+24),(86,y+22),(82,y+16)],mix(ink,.85))
            line([(80,y),(112,y)],ink,3)
            star(98,y+12,8+2*pulse,ink)
            star(116,79,6*pulse,ink)
        if mode=="flame":
            poly([(73,101),(79,84+3*sin(u)),(85,92),(96+4*sin(u),69),(107,87),(112,80+4*cos(u)),(119,100),(113,113),(103,120),(89,120),(78,112)],hot)
            ball(96,102,18,hot)
            poly([(81,104),(89,90),(92,99),(101+4*sin(u),82),(111,104),(107,114),(96,120),(84,114)],gold)
            ball(96,111,8,ink)
            poly([(88,111),(96+3*sin(u),96),(104,111)],ink)
            for i in range(3):
                q=(t+i/3)%1
                ball(82+i*13+2*cos(q*2*pi),90-21*q,2.4*sin(q*pi),gold)
        if mode=="rocket":
            def ship(x,y):
                return (96+(x-y)*.707+3*pulse,96+(x+y)*.707-3*pulse)
            def hull(pts,c):poly([ship(x,y) for x,y in pts],c)
            hull([(-7,12),(0,23+5*cos(3*u)),(7,12)],gold)
            hull([(-4,12),(0,21+3*sin(3*u)),(4,12)],ink)
            for k in (-1,1):hull([(k*8,-2),(k*16,6),(k*17,17),(k*6,10)],col)
            hull([(-8,12),(-11,-1),(-9,-12),(-5,-19),(0,-24),(5,-19),(9,-12),(11,-1),(8,12)],ink)
            hull([(-9,-12),(-5,-19),(0,-24),(5,-19),(9,-12)],col)
            ball(*ship(0,-3),6.2,bg);ball(*ship(0,-3),4.3,col);ball(*ship(-1,-4),1.6,ink)
            star(78,81,3+4*pulse,ink)
        if mode=="diamond":
            z=4*sin(u);y=92-3*pulse
            poly([(70,y),(81,y-13),(111,y-13),(122,y),(96,y+26)],col)
            poly([(70,y),(86+z,y),(96,y+26)],mix(col,.58))
            poly([(122,y),(106+z,y),(96,y+26)],accent)
            poly([(86+z,y),(96,y-13),(106+z,y)],ink)
            poly([(70,y),(81,y-13),(86+z,y)],mix(ink,.83))
            line([(70,y),(122,y)],ink,2)
            line([(86+z,y),(96,y+26),(106+z,y)],mix(ink,.75),2)
            star(113,81,4+6*pulse,ink)
        if mode=="star":
            for j in range(3):
                r=(26+2*j)*(1-.18*pulse)
                poly([(96+cos(q)*r*(.5 if i%2 else 1),96+sin(q)*r*(.5 if i%2 else 1))
                       for i in range(10) for q in [i*pi/5-pi/2+.18*sin(u)]],mix(col,.34+.21*j))
            star(96,96,10+6*pulse,ink)
            star(115,79,6*(1-pulse),ink)
        if mode=="confetti":
            for i in range(19):
                v=(t+i*.618)%1
                angle=-1.42+(i*1.7%1.56)
                x=84+v*42*cos(angle);y=105+v*46*sin(angle)+13*v*v
                r=3*sin(pi*v)
                line([(x-r*cos(3*u+i),y-r*sin(3*u+i)),(x+r*cos(3*u+i),y+r*sin(3*u+i))],[col,ink,gold,(248,100,172)][i%4],2)
            poly([(76,116),(84,89),(103,108)],col)
            line([(85,91),(101,107)],ink,4)
            line([(81,101),(91,111)],gold,4)
            star(100,89,5+5*pulse,ink)
    if style=="monochrome":im=im.convert("L").convert("RGB")
    return im.resize((192,192),Image.Resampling.LANCZOS)
extra=[('thinking', (179, 139, 255)), ('editing', (65, 230, 191)), ('searching', (78, 191, 255)), ('terminal', (118, 249, 159)), ('testing', (161, 222, 87)), ('debugging', (255, 97, 111)), ('image', (251, 118, 204)), ('completed', (59, 231, 124)), ('agents', (255, 157, 86)), ('compact', (116, 150, 253))]
modes=[('chat',(73,232,192)),('codex',(118,163,255)),('working',(90,222,247)),('waiting',(255,192,103)),('idle',(176,152,248))]+extra
awards={"trophy":(255,191,62),"flame":(255,103,54),"rocket":(93,201,255),"diamond":(109,235,247),"star":(185,142,255),"confetti":(95,239,183)}
modes+=list(awards.items())
if sys.argv[1:]==["--awards"]:
    for style in ["original",*styles]:
        for name,col in awards.items():
            f=[frame(i/32,col,name,style) for i in range(32)]
            if style=="original":f[0].save(out/(name+".png"))
            prefix="" if style=="original" else style+"-"
            f[0].save(out/(prefix+name+".gif"),save_all=True,append_images=f[1:],loop=0,duration=80,optimize=False,disposal=2)
        print(style,flush=True)
    raise SystemExit
if sys.argv[1:] in (["--packs"],["--new"]):
    for style in list(styles)[:3] if sys.argv[1:]==["--new"] else styles:
        for name,col in modes:
            frames=[frame(i/32,col,name,style) for i in range(32)]
            frames[0].save(out/(style+"-"+name+".gif"),save_all=True,append_images=frames[1:],loop=0,duration=80,optimize=False,disposal=2)
        print(style,flush=True)
    raise SystemExit
for name,col in modes:
    if sys.argv[1:]==['--extra'] and (name,col) not in extra:continue
    f=[frame(i/32,col,name) for i in range(32)]
    f[0].save(out/(name+'.png'))
    f[0].save(out/(name+'.gif'),save_all=True,append_images=f[1:],loop=0,duration=80,optimize=False,disposal=2)
if sys.argv[1:]==['--extra']:raise SystemExit
icon=Image.new('RGBA',(192,192))
d=ImageDraw.Draw(icon)
d.rounded_rectangle((4,4,187,187),radius=46,fill=(16,25,40))
d.ellipse((26,26,166,166),outline=(80,229,199),width=18)
d.ellipse((66,66,126,126),fill=(226,247,255))
d.ellipse((121,21,173,73),fill=(125,155,255),outline=(16,25,40),width=8)
icon.save(out/'orbit.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128)])
