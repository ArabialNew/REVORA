"""Standalone palette artwork. Run with Pillow; no launcher files are written."""
from pathlib import Path
from random import Random
from PIL import Image,ImageDraw,ImageColor,ImageFilter,ImageChops
from math import sin,pi

root=Path(__file__).parent
W,H=464,282
r=Random(513)
im=Image.new('RGB',(W,H))
p=ImageDraw.Draw(im)
def color(c):return ImageColor.getrgb('#'+c) if isinstance(c,str) else c
def box(x,y,w,h,c):
    if w>0 and h>0:p.rectangle((x,y,x+w-1,y+h-1),color(c))
def line(a,b,c):p.line((a,b),color(c))
def poly(points,c):p.polygon(points,color(c))
def dot(x,y,c):p.point((x,y),color(c))
def oval(x,y,w,h,c):p.ellipse((x-w,y-h,x+w,y+h),color(c))
def blend(a,b,t):return tuple(int(i*(1-t)+j*t) for i,j in zip(color(a),color(b)))

# Color steps and half-tone transitions in the sea air.
for y in range(188):
    f=min(1,(y/174)**.92)*16
    c=blend('469bdd','d5f7ed',int(f)/16)
    box(0,y,W,1,c)
    if f%1>.5:
        for x in range(y%2,W,2):dot(x,y,blend('469bdd','d5f7ed',(int(f)+1)/16))
for i in range(40):
    x,y=r.randrange(W),r.randrange(50,148)
    box(x,y,r.randrange(2,34),1,'b2e8ef')

def cloud(x,y,clumps):
    # A lit crown, flat wind-sheared base and shaded lavender underside.
    for dx,dy,c in [(4,9,'a8ceed'),(2,5,'d6e8f7'),(0,0,'fffef0')]:
        for a,b,w in clumps:
            oval(x+a+dx,y-b+dy,w,w,c)
            box(x+a-w+dx,y-b+dy,2*w+1,b+1,c)
    for a,b,w in clumps:
        for i in range(5):
            u=x+a+r.randint(-w,w)
            v=y+r.randint(-4,12)
            box(u,v,r.randint(4,20),r.choice([1,1,2]),r.choice(['d6e8f7','fffef0','a8ceed']))

cloud(-30,107,[(0,24,24),(24,38,28),(42,28,21),(56,21,17),(68,11,14),(83,8,7),(99,5,8)])
cloud(136,128,[(0,4,6),(15,5,13),(26,16,12),(39,15,16),(49,28,13),(65,32,20),
               (84,47,24),(99,51,21),(113,43,20),(134,29,25),(151,20,17),(172,13,16)])
cloud(332,105,[(0,10,26),(30,24,17),(55,39,22),(68,32,18),(83,21,21),(103,19,14),(120,30,18),(134,38,21)])
cloud(30,151,[(2,4,15),(16,8,13),(41,13,14),(57,10,14),(73,8,10),(98,1,14)])
for x,y,n in [(94,61,23),(104,59,17),(121,61,10),(146,83,24),(152,81,8),(68,108,27),(180,42,19),(30,115,22)]:
    box(x,y,n,1,'ebfbf7')
for x,y in [(143,55),(152,51),(157,58),(170,64),(84,91)]:
    for a,b in [(-3,-1),(2,-1),(-1,0),(0,0),(1,0)]:dot(x+a,y+b,'4c81b6')

def hills(nodes,c):
    for (a,b),(x,y) in zip(nodes,nodes[1:]):
        for i in range(a,x):
            h=round(b+(y-b)*(i-a)/(x-a)+sin(i*.28)*1.25+r.random()*1.5)
            box(i,h,1,189-h,c)
hills([(0,141),(38,156),(77,149),(112,165),(162,148),(190,157),(213,143),(294,170)],'94bddc')
hills([(0,161),(26,151),(58,166),(82,159),(123,173),(165,164),(206,156),(292,164)],'77a7cd')
box(0,184,W,40,'52a4c5')
for i in range(590):
    box(r.randrange(230),r.randrange(184,216),r.randint(1,11),1,r.choice(['86ccdc','b7e7e5','62b6d2','338bb7']))
for x in range(0,464,5):
    top=r.randint(167 if x<140 else 146,181)
    w=r.randint(4,11)
    box(x,top,w,184-top,'6495bf')
    box(x,top,w//2,182-top,'aad5e3')
    for j in range(top+2,180,4):box(x,j,w//2,1,'7cb9d1')

# Suspension span crossing the inlet.
for x in [46,132]:
    box(x-3,181,13,6,'4b709c')
    box(x-3,181,8,3,'b8d7e1')
    for a in [x,x+5]:
        box(a,123,3,59,'42628e')
        box(a,123,1,59,'fff2db')
        box(a,122,2,2,'db705a')
    for j in [127,136,157,174]:box(x,j,7,2,'6691b4')
for x in range(209):
    t=((x-46)%86)/86
    j=round(126+4*t*(1-t)*35) if 46<=x<=132 else round(126+min(39,abs(x-(46 if x<46 else 132))*.8))
    if x%4==0:box(x,j,1,171-j,'688fb7')
    dot(x,j,'fef9dd')
    dot(x,j+1,'537ea7')
box(0,170,213,4,'385c89')
box(0,169,213,1,'ecdfdb')
box(0,172,212,1,'7695b8')

# Sunlit front, reflection, mullion, shaded side, side glass, edge and rim.
palettes={
 'blue':'7db3dc e1fafb 376899 254576 122f5c 142e59 bceaff',
 'ice':'c3e6ef ffffe9 6397be 3b6594 234471 1b355e fffff2',
 'rose':'edaf96 ffe5bd b8726d 824f61 4e3b58 302c51 fff3d4',
 'navy':'4676ac 98e3ed 214376 213766 152a52 112446 75bade',
 'lilac':'b1bddb fff8ed 717ba7 4b527a 2d3864 1f3052 ffe9d2'}
def block(x,y,w,style,kind=0,ratio=.61,end=213):
    a,b,c,d,e,k,rim=palettes[style].split()
    front=round(w*ratio)
    mid=x+front
    box(x,y,w,end-y,k)
    box(x,y,front,end-y,a)
    box(mid,y,w-front-1,end-y,d)
    if kind==0:
        for j in range(y+3,end-2,5):
            for u in range(x+2,mid-2,4):
                box(u,j,2,3,c)
                if r.random()<.25:box(u,j,2,1,b)
            for u in range(mid+1,x+w-2,4):
                box(u,j,2,3,e)
    if kind==1:
        for j in range(y+3,end,4):
            box(x,j,front,2,c)
            box(mid,j,w-front-1,2,e)
            box(x,j+2,front,1,b)
            for u in range(x+3,mid,6):box(u,j,1,2,a)
        box(mid-2,y+2,1,end-y-2,rim)
    if kind==2:
        for u in range(x+1,mid-1):
            top=y+9+(u-x)*2
            box(u,y+1,1,min(top,end)-y-1,b)
            box(u,top+6,1,3,b)
        for j in range(y+2,end-1,5):
            box(x,j,front,1,c)
            box(mid,j,w-front-1,1,e)
        for u in range(x+2,mid-1,5):
            box(u,y+1,1,end-y-1,c)
            box(u+1,y+1,1,end-y-1,rim)
        for u in range(mid+1,x+w-2,4):
            box(u,y+1,2,end-y-1,e)
    if kind==3:
        for u in range(x+1,mid-1,4):
            box(u,y+2,2,end-y-2,c)
            box(u+2,y+2,1,end-y-2,b)
        for u in range(mid+1,x+w-1,4):box(u,y+2,1,end-y-2,e)
    box(x,y,w,1,k)
    box(x,y,front,1,rim)
    box(x,y,1,end-y,rim)
    box(mid,y,1,end-y,k)
    box(mid-1,y,1,end-y,b)

for i in range(28):
    x=r.randrange(157,457)
    block(x,r.randrange(90 if x>215 else 135,169),r.randrange(11,26),r.choice(['ice','blue','lilac']),r.randrange(3))

# The broadcasting mast and observation deck.
for i in range(120):
    j=24+i
    span=round(1+(i/29)**2)
    c='d8503d' if (i//10)%2==0 else 'c0d0e0'
    for side in (-1,1):
        dot(246+side*(span+1),j,'a64445' if c=='d8503d' else '7487ad')
        box(245+side*span,j,2,1,c)
        if i>34:dot(245+round(span*sin(i*.36)),j,c)
    if i%10==0:box(245-span,j,span*2+2,1,c)
box(245,13,1,17,'914662')
box(245,16,1,5,'d6f1ff')
for j,w in [(64,10),(86,17)]:
    box(246-w//2,j,w,6,'3b4164')
    box(246-w//2,j,w,2,'fff7d9')
    box(246-w//2,j+4,w,1,'ff8160')
block(155,160,20,'ice',1)
block(181,131,23,'lilac',0)
block(193,104,28,'blue',2)
block(198,100,16,'blue',3)
block(225,126,25,'rose',0)
block(257,78,27,'ice',1)
block(262,68,16,'ice',3)
box(269,56,1,12,'587897')
block(361,94,29,'navy',3)
block(375,71,22,'ice',2)
block(449,78,26,'lilac',1)

# Offset pair of linked towers, bright vertical reveals on the bay side.
for x,y,w in [(286,23,37),(338,47,30)]:
    block(x+4,y-4,w-10,'navy',3)
    block(x,y,w,'blue',2)
    box(x+2,y+1,3,178-y,'f5ffff')
    box(x+7,y+1,2,178-y,'76c2de')
    box(x+w-4,y+1,1,177-y,'4f86af')
    box(x+w-8,y+1,1,177-y,'568fbc')
    box(x,y,w,2,'c7f5fa')
    for j in [y+8,y+46,y+85]:
        box(x+4,j,w-4,2,'243e6c')
        box(x+4,j,w//2,1,'6da3c6')
box(311,75,31,9,'1a3459')
box(311,75,31,1,'e8fcff')
box(311,77,31,3,'6ea9ca')
for i in range(313,342,4):box(i,77,1,3,'c6f5f8')
for i in [290,295]:box(i,7,1,13,'446991')
block(277,105,22,'navy',3)
block(306,137,19,'lilac',1)
block(324,119,30,'ice',0)
block(327,114,17,'ice',1)
block(382,139,28,'lilac',0)
box(415,29,2,36,'674461')
box(415,29,1,36,'fff0bf')
for j,w in [(49,7),(54,13),(60,19),(67,27),(81,35)]:
    block(416-w//2,j,w,'rose',3)
block(433,102,35,'blue',2)
block(351,130,38,'blue',1)
block(368,155,27,'navy',0)
block(260,143,32,'ice',1)
block(211,148,19,'navy',3)
block(401,157,31,'rose',0)
block(439,166,28,'ice',1)

# Interlocking tree crowns and cool shadows.
def foliage(x,y,w,palette):
    dark,base,lit,tip=palette.split()
    oval(x,y,w,w-2,dark)
    for i in range(30):
        dx=r.randint(-w,w)
        dy=r.randint(-w,2)
        if dx*dx+dy*dy>w*w:continue
        z=r.randint(3,6)
        oval(x+dx,y+dy,z,z,dark if dy>0 else base)
        if dy<-w*.38 and dx<w*.75:
            oval(x+dx-1,y+dy-2,z-1,z-2,lit)
            for j in range(5):
                box(x+dx+r.randint(-4,2),y+dy+r.randint(-z-2,-2),r.randint(1,3),1,r.choice([tip,lit,base]))
for x in range(128,490,10):
    foliage(x,r.randint(187,203),r.randint(9,19),'264771 316a85 508fa3 99d1cb')
box(0,209,W,16,'18365b')
for x in range(-10,490,9):
    peak=round(14*sin(x*.043)) if x>146 else 0
    foliage(x,r.randint(205,216)-max(0,peak),r.randint(7,15),'132c50 205070 307584 6ab6ad')
for i in range(460):
    x=r.randrange(W)
    y=r.randint(200,218)
    if x>129 or y>209:box(x,y,r.randint(1,4),1,r.choice(['255675','32677e','152e50']))

# Guard rail and expansion joints, side-on to the highway.
for y,h,c in [(216,2,'193251'),(215,1,'b8d7df'),(218,2,'9eb4c9'),(220,2,'536982'),
              (222,10,'75849b'),(232,3,'1f2c4c'),(235,47,'40486a')]:
    box(0,y,W,h,c)
for x in range(-10,470,34):
    box(x,222,2,10,'404b68')
    box(x+2,222,1,10,'a3aab4')
    box(x+3,223,31,1,'909db0')
    box(x+26,222,7,10,'606c87')
    box(x+27,227,4,2,'ffce89')
    box(x+25,218,3,2,'d7d2c8')
box(0,231,W,1,'303d59')
box(0,235,W,4,'343955')
box(0,241,W,1,'a2a3ae')
box(0,242,W,1,'e7c499')
box(0,265,W,17,'494e6f')
for i in range(400):
    x,y=r.randrange(W),r.randrange(245,282)
    box(x,y,r.randint(1,10),1,r.choice(['454d6d','505571','41496a']))
for x in range(-29,490,109):
    box(x,262,70,3,'d2d7da')
    box(x,265,70,1,'9196a9')
def export(name):
    im.resize((W*5,H*5),Image.Resampling.NEAREST).save(root/(name+'.png'))
export('BaysideMorning')

# Paint the night edition from material masks, before nearest-neighbor enlargement.
day=im.copy()
def ramp(stops,t):
    for (a,c),(b,d) in zip(stops,stops[1:]):
        if t<=b:return blend(c,d,max(0,(t-a)/(b-a)))
    return color(stops[-1][1])
sky=[(0,'070f30'),(58,'142967'),(113,'394990'),(154,'9360a9'),(189,'f68e9e')]
glass=[(0,'060c20'),(48,'0b1536'),(95,'182451'),(152,'263e76'),(201,'426499'),(255,'7999ca')]
green=[(0,'050c20'),(54,'08142b'),(90,'102651'),(141,'224175'),(255,'618dc2')]
clouds={'fffef0':'394d95','d6e8f7':'283a7b','a8ceed':'233264','b2e8ef':'3b5194','ebfbf7':'6477ba'}
colors={color(a):color(b) for a,b in clouds.items()}
colors.update({color(a):color(b) for a,b in zip(
    '94bddc 77a7cd 6495bf aad5e3 7cb9d1 52a4c5 86ccdc b7e7e5 62b6d2 338bb7'.split(),
    '343666 222f5c 1a2853 374373 495289 142a56 2b447a 5573a8 1f3267 111d40'.split())})
canopy={color(a) for a in '264771 316a85 508fa3 99d1cb 132c50 205070 307584 6ab6ad 255675 32677e 152e50 18365b'.split()}
for j in range(H):
    for i in range(W):
        rgb=day.getpixel((i,j))
        red,g,b=rgb
        brightness=(red*2+g*5+b)/8
        if j<179 and rgb in colors:
            c=colors[rgb]
            if rgb in (color('fffef0'),color('d6e8f7'),color('a8ceed')):
                c=blend(c,'9c528c',max(0,(j-93)/118))
        elif j<188 and rgb==blend('469bdd','d5f7ed',min(16,int(min(1,(j/174)**.92)*16)+1)/16):
            c=ramp(sky,j+2)
        elif j<188 and rgb==blend('469bdd','d5f7ed',int(min(1,(j/174)**.92)*16)/16):
            c=ramp(sky,j)
        elif rgb in colors:c=colors[rgb]
        elif rgb in canopy:c=ramp(green,brightness)
        elif red>g*1.14 and j<216:
            c=ramp([(0,'0b1232'),(72,'25204b'),(158,'563766'),(237,'a86784'),(255,'ffaa92')],brightness)
        elif j>=215:c=ramp([(0,'050b1a'),(75,'131b37'),(151,'2f4063'),(222,'6686aa'),(255,'9bbde2')],brightness)
        else:c=ramp(glass,brightness)
        dot(i,j,c)

night=Random(1703)
glow=Image.new('RGB',(W,H))
g=ImageDraw.Draw(glow)
def light(x,y,w,h,tint):
    box(x,y,w,h,tint)
    g.rectangle((x,y,x+w-1,y+h-1),color(tint))
for _ in range(330):
    i,j=night.randrange(W),night.randrange(120)
    if im.getpixel((i,j)) not in (ramp(sky,j),ramp(sky,j+2)):continue
    c=night.choice(['5275ab','4767a5','9bb8e8','5b6eb0','b3d9fc'])
    dot(i,j,c)
    if night.random()<.03:
        line((i-1,j),(i+1,j),c)
        line((i,j-1),(i,j+1),c)
        dot(i,j,'fdfaf0')
mx,my=152,57
for j in range(128):
    for i in range(76,229):
        t=((i-mx)**2+(j-my)**2)**.5
        dot(i,j,blend(im.getpixel((i,j)),'8abffe',.66*2.71828**(-t*t/950)))
oval(mx,my,17,17,'b1dffc')
oval(mx,my-1,16,16,'effaff')
for a,b,w in [(7,-5,4),(10,-1,3),(5,5,2),(-9,6,3),(-7,9,2),(-4,-10,2)]:
    oval(mx+a,my+b,w,w-1,'d9f3ff')
for i,j,w in [(136,68,35),(158,66,21),(163,65,11),(171,69,20),(112,73,28),(124,72,17)]:
    box(i,j,w,1,'81a8de')

warm=['ffa27a','ffca86','ffdc9c','fcc7aa']
cool=['6dadf2','80cbf4','aff8ff','579ae4']
for i in range(0,186):
    if i%3==0:
        for j in range(166,184,3):
            if day.getpixel((i,j)) in [color(c) for c in ('6495bf','aad5e3','7cb9d1')] and night.random()<.35:
                light(i,j,1,1,night.choice(warm+cool))
    if i%5==0:light(i,169,1,1,'ffce91')
for i in range(148):
    t=((i-46)%86)/86
    j=round(126+4*t*(1-t)*35) if 46<=i<=132 else round(126+min(39,abs(i-(46 if i<46 else 132))*.8))
    if i%4==0:light(i,j,1,1,'9eeeff')
for i in (46,51,132,137):
    light(i,122,2,1,'ff455f')
    light(i,125,1,44,'689fdd')
for i in (18,44,55,86,111):
    for j in range(185,203,2):
        light(i+night.randint(-4,3),j,night.randint(1,5),1,night.choice(['b57785','6898d1','5c5897','ffbb86']))

# Follow the original window grid, allowing dark office floors and lit clusters.
window={}
for style,values in palettes.items():
    a,b,c,d,e,k,rim=values.split()
    for shade in [c,e]:window[color(shade)]=style
for j in range(26,202):
    for i in range(154,W-2):
        rgb=day.getpixel((i,j))
        if rgb not in window or rgb!=day.getpixel((i+1,j)):continue
        if day.getpixel((i,j+1))!=rgb:continue
        if i%4 and day.getpixel((i-1,j))==rgb:continue
        if j%5 and day.getpixel((i,j-1))==rgb:continue
        style=window[rgb]
        if night.random()>.4+.18*sin(j*1.1+i*.047):continue
        tint=night.choice(warm if style in ('rose','lilac') or night.random()<.33 else cool)
        light(i,j,2,night.choice([1,2]),tint)
for i,j,w in [(286,23,37),(338,47,30)]:
    light(i,j,w,1,'a2f5ff')
    light(i+2,j,1,78,'66cfff')
    light(i+w-2,j,1,43,'4988ef')
    for k in range(j+5,j+76,5):
        if night.random()<.6:light(i+8,k,night.randint(3,8),1,night.choice(cool))
for i in (290,295,415,245):light(i,{290:7,295:7,415:29,245:13}[i],1,1,'ff3b60')
light(314,75,27,1,'72f2ff')
for i in range(315,341,3):light(i,78,2,2,'ffd78a')
for j,w in [(64,10),(86,17)]:light(246-w//2,j,w,2,'ff8555')
for j in range(34,123):
    span=round(1+((j-24)/29)**2)
    for side in (-1,1):light(245+side*span,j,1,1,'ff724b' if j%17<11 else 'ffe7a9')
for j,w in [(49,7),(54,13),(60,19),(67,27),(81,35)]:
    light(416-w//2,j,w,1,'ffad70')
for i in range(-10,470,34):light(i+27,227,4,2,'ff8557')
box(0,242,W,1,'c77b62')
for radius,t in [(1,.31),(3,.43),(9,.52)]:
    im=ImageChops.add(im,Image.blend(Image.new('RGB',im.size),glow.filter(ImageFilter.GaussianBlur(radius)),t))
export('BaysideNight')
