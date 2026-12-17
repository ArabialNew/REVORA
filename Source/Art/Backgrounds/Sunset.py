"""Bayside Sunset. Draw at the same pixel pitch as Bayside Night, then enlarge 5×."""
from math import cos, exp, pi, sin
from pathlib import Path
from random import Random
from PIL import Image, ImageChops, ImageColor, ImageDraw, ImageFilter

root = Path(__file__).parent
w, h = 464, 282
r = Random(5019)
art = Image.new('RGB', (w, h))
glow = Image.new('RGB', art.size)
draw, lights = ImageDraw.Draw(art), ImageDraw.Draw(glow)

def rgb(c):
    return ImageColor.getrgb('#' + c) if isinstance(c, str) else c

def mix(a, b, amount):
    t = min(1, max(0, amount))
    return tuple(round(i + (j-i)*t) for i, j in zip(rgb(a), rgb(b)))

def ramp(stops, value):
    for (a, c), (b, d) in zip(stops, stops[1:]):
        if value <= b:
            return mix(c, d, (value-a)/(b-a))
    return rgb(stops[-1][1])

def rect(x, y, width, height, c):
    if width > 0 and height > 0:
        draw.rectangle((x, y, x+width-1, y+height-1), rgb(c))

def led(x, y, c, width=1, height=1):
    rect(x, y, width, height, c)
    lights.rectangle((x, y, x+width-1, y+height-1), rgb(c))

def disk(x, y, radius, c):
    draw.ellipse((x-radius, y-radius, x+radius, y+radius), rgb(c))

def line(a, b, c):
    draw.line((a, b), rgb(c))

# Cool cobalt sky, warm scattering at the waterline and a shaft of sunlight.
sx, sy = 304, 110
sky = [(0,'081338'), (30,'182d69'), (62,'504c95'), (91,'ac689f'),
       (121,'f9858a'), (148,'ffb471'), (177,'f48d79')]
for y in range(178):
    for x in range(w):
        d = (x-sx)**2 + (y-sy)**2
        shade = ramp(sky, y + ((y+x) % 2)*.7)
        shade = mix(shade, '473972', .45 * min(1, abs(x-sx)/180))
        shade = mix(shade, 'ffb174', .70*exp(-d/4060))
        art.putpixel((x,y), mix(shade, 'fff7ae', .88*exp(-d/990)))

for i in range(172):
    x, y = r.randrange(w), r.randrange(74)
    c = r.choice(['778ec9','a19dd2','bfd0ef','f1d8da'])
    if i % 23 == 0:
        rect(x-1,y,3,1,c)
        rect(x,y-1,1,3,c)
        led(x,y,'ffedd7')
    else:
        rect(x,y,1,1,c)

# Cloud banks built from clusters with a shaded base, lit edges and wind streaks.
def cloud(x, y, lobes, colors):
    shadow, body, light, gold = colors.split()
    for dx, dy, c in [(2,-1,gold),(0,-1,light),(-1,1,body)]:
        for u, v, radius in lobes:
            disk(x+u+dx,y-v+dy,radius,c)
            rect(x+u-radius+dx,y-v+dy,radius*2+1,v+1,c)
    for u,v,radius in lobes:
        disk(x+u-2,y-v+4,max(1,radius-3),shadow)
    left = x + min(u-a for u,v,a in lobes)-2
    right = x + max(u+a for u,v,a in lobes)+3
    rect(left,y+2,right-left,3,shadow)
    for i in range((right-left)//2):
        j = r.randint(-2,8)
        a = r.randint(left-10,right)
        rect(a,y+j,r.randint(3,19),1,r.choice([shadow,body,shadow,light] if j < 5 else [body,light]))

cloud(-30,77,[(0,24,23),(26,16,19),(45,32,28),(69,23,17),(90,13,16),
              (113,6,9),(130,4,6)], '282f66 414181 805d9d bd6e9f')
cloud(136,91,[(0,6,7),(14,12,10),(28,15,12),(45,24,19),(58,29,25),
              (81,14,16),(98,11,12),(115,6,7),(124,3,4)], '594583 89538b d87290 ffab91')
cloud(339,90,[(0,4,5),(12,9,10),(24,17,14),(39,18,16),(59,26,23),
              (79,31,26),(106,24,23),(130,24,20)], '49417a 665393 b36c9f ff958e')
for x,y,width in [(239,54,24),(233,56,19),(214,58,24),(203,61,23),
                  (355,62,18),(367,60,21),(372,55,18),(171,69,32),(198,71,16)]:
    rect(x,y,width,1,'936199')
for x,y,width in [(193,30,17),(203,32,31),(217,33,12),(319,49,32),(327,47,19),
                  (292,68,31),(311,66,8),(68,95,71),(279,93,13),(264,95,32)]:
    rect(x,y,width,1,mix('7575b6','ffbb96',y/113))
for i in range(52):
    x, y = r.randrange(w), r.randrange(94,147)
    rect(x,y,r.randint(4,38),1,r.choice(['fda382','ffb383','ff9587','f58393']))

# A low sun with thin horizontal breaks and a flock between the city and the span.
for y in range(-21,22):
    a = round((21**2-y*y)**.5)
    c = ramp([(-21,'fffed6'),(-4,'fffbb2'),(11,'ffdf83'),(21,'ff9c6c')],y)
    rect(sx-a,sy+y,2*a+1,1,c)
for x,y,width,c in [(275,122,23,'ffc16f'),(287,123,7,'ffaa73'),(313,127,37,'ffbd71'),
                    (274,131,39,'ffab65'),(287,134,45,'ff936d'),(302,135,49,'ff9d67'),
                    (329,117,20,'ffc981'),(297,138,26,'ff926a')]:
    rect(x-3,y-6,width,1,c)
for x,y,size in [(273,69,2),(284,64,3),(292,69,2),(267,74,1),(307,73,2),(299,77,1)]:
    line((x-size,y-1),(x,y),'49325e')
    line((x,y),(x+size,y-1),'49325e')

for level, c in [(0,'b4597b'),(1,'704374'),(2,'43366a')]:
    for x in range(w):
        y = round(138+level*9 + 4*sin(x*.057+level) + 2*sin(x*.13)+r.random()*2)
        y += round(8*exp(-((x-sx)/57)**2))
        rect(x,y,1,178-y,c)
for x in range(-2,w,4):
    top = r.randrange(142,168) if abs(x-sx)>36 else r.randrange(156,170)
    size = r.randint(3,9)
    rect(x,top,size,177-top,'4b366a')
    rect(x,top,2,172-top,'764579')
    if r.random()<.6:
        rect(x+1,top-2,2,2,'533867')
    for j in range(top+2,170,3):
        if r.random()<.48:
            led(x+1,j,r.choice(['ffa786','ee7778','948edb']))

# Suspension bridge. The far tower sits in the quiet area under the title.
for i in range(0,345,24):
    rect(i,154,3,22,'32285c')
    rect(i+3,154,1,22,'b45d81')
for x, top in [(91,91),(243,85)]:
    rect(x-4,171,19,6,'282549')
    for a in [x,x+7]:
        rect(a,top,4,173-top,'231f4a')
        rect(a+3,top,1,173-top,'e47679')
        rect(a+1,top+3,1,147-top,'665085')
        led(a+1,top-1,'ff4968',2)
    for j in (top+6,top+18,125,144,157,166):
        rect(x+2,j,7,2,'352959')
        rect(x+3,j,5,1,'85507c')
for x in range(330):
    t = (x-94)/152
    y = round(94-6*t+4*t*(1-t)*46) if 0<t<1 else round(94+min(53,abs(x-94)*.78) if t<=0 else 88+min(62,(x-246)*1.14))
    if x%4==0:
        rect(x,y,1,150-y,'4c3267')
    rect(x,y,1,2,'30254f')
    if x%3==0:
        led(x,y,'ffbd87')
rect(0,150,351,6,'261f48')
rect(0,151,350,1,'894677')
rect(0,155,350,1,'c25276')
for x in range(0,351,6):
    led(x,150,'ffba7b',2)
    if x%18==0:
        rect(x,146,1,4,'412a4e')
        led(x,146,'fff2b0',2)

# The towers pick up different amounts of the last sunlight on the glass.
def tower(x, y, width, style, pattern, end=176):
    edge, front, shade, side, rim = [
        'f4888a 633e71 342b5c 1a1d45 ffbc90',
        'af91cd 41457f 222c5c 111938 89bbfa',
        'ffad84 9c5270 4d305e 231d44 ffd38e',
        '8a74ac 333163 1c234e 101431 ea8dbb'
    ][style].split()
    mid=x+round(width*.63)
    rect(x,y,width,end-y,side)
    rect(x,y,mid-x,end-y,front)
    rect(x+1,y+1,mid-x-2,end-y-1,shade)
    rect(x,y,1,end-y,edge)
    rect(mid-1,y,1,end-y,edge)
    if pattern==1:
        for a in range(x+2,mid-2):
            rect(a,y+1,1,min(end-y-1,4+(a-x)*2),front)
        for a in range(x+3,mid-1,4):
            rect(a,y+1,1,end-y-1,edge)
    if pattern==2:
        for a in range(x+2,mid-1,4):
            rect(a,y+1,2,end-y-1,front)
    for j in range(y+3,end-1,4):
        if pattern!=2:
            rect(x+1,j,mid-x-2,1,front)
        rect(mid,j,x+width-mid-1,1,shade)
        for i in range(x+2,x+width-2,4):
            if i<mid<=i+3:
                continue
            if r.random() < (.24 if i>mid else .35):
                tint=r.choice(['ffc478','ffa67f','ff7791','ffd399','b9affc','7aa5fc'])
                led(i,j+1,tint,2,r.choice([1,1,2]))
    rect(x,y,width,1,edge)
    led(x,y,rim,mid-x)
    rect(mid,y+1,1,end-y-1,shade)
    rect(x+width-2,y+2,1,end-y-2,front)

for x,y,width,style in [(0,90,21,0),(22,74,29,3),(43,101,15,1),(55,68,25,1),(77,116,22,0),
                        (103,121,22,3),(123,110,15,0),(135,134,27,1),(165,139,17,3),
                        (333,129,24,2),(341,100,14,1),(357,143,18,0),(390,155,15,3),
                        (399,134,30,1),(455,85,13,2)]:
    tower(x,y,width,style,r.randrange(3))
for x, y in [(440,27),(446,29)]:
    rect(x,y,1,18,'312450')
    led(x,y,'ff4c74')
tower(431,34,21,3,2)
tower(424,41,33,1,1)
led(425,43,'ffa484',1,72)
led(452,43,'849afe',1,39)
for y in (57,93,112):
    rect(425,y,31,2,'18183f')
    led(425,y,'e899bd',18)
tower(409,74,19,2,2)
tower(442,115,25,0,0)
tower(429,138,26,3,1)
tower(323,149,23,0,0)
tower(62,129,20,2,1)

# Harbour wheel, radial cables, light bulbs and suspended cabins.
cx,cy,radius=385,122,40
def wheel(angle, distance):
    return round(cx+cos(angle)*distance),round(cy+sin(angle)*distance)

for i in range(32):
    angle=i*pi/16
    line((cx,cy),wheel(angle,radius),'372352')
    line(wheel(angle,13),wheel(angle+.098,33),'814677')
    if i%2==0:
        for j in range(15,35,3):
            led(*wheel(angle,j),'ff8cb4' if i%4 else 'ffe38e')
for distance, c in [(41,'271d47'),(40,'ff7396'),(39,'ffb794'),(38,'3a204c'),(35,'bd5394'),
                    (14,'fe9499'),(11,'682d65')]:
    draw.ellipse((cx-distance,cy-distance,cx+distance,cy+distance),outline=rgb(c))
for i in range(112):
    led(*wheel(i*pi/56,39),'ffefaa' if i%2 else 'ff688a')
for i in range(28):
    x,y=wheel(i*pi/14,43)
    rect(x-2,y-1,5,4,'241936')
    rect(x-1,y-2,3,1,'4c2450')
    led(x-1,y,'ffdd98' if i%3 else '88cfff',3)
    rect(x-1,y+1,3,1,'c34b72')
for dx in (-18,18):
    draw.polygon(((cx-1,cy),(cx+1,cy),(cx+dx+3,174),(cx+dx-3,174)),fill=rgb('1e193b'))
    line((cx,cy),(cx+dx,174),'ed718c')
disk(cx,cy,6,'301d4a')
disk(cx,cy,4,'ff7890')
disk(cx,cy,2,'ffce85')
led(cx,cy,'fff9da')
rect(0,172,w,5,'1b1a3e')
for x in range(0,w,5):
    led(x,172,r.choice(['f5956b','ffcd82','8b7ee0','ff7587']),r.randint(1,3))

# Broken reflections in the sheltered water, traced from the actual shoreline.
for y in range(177,216):
    depth=y-177
    for x in range(w):
        ref=art.getpixel((min(w-1,max(0,x+r.randint(-2,2))),max(0,172-depth*2)))
        c=mix('3d3979','151e4e',depth/32)
        c=mix(c,ref,.2+r.random()*.20)
        c=mix(c,'f47380',.62*exp(-((x-sx)/45)**2)*(1-depth/65))
        art.putpixel((x,y),c)
for i in range(900):
    x,y=r.randrange(w),r.randrange(177,216)
    c=r.choice(['544681','262456','443779','86528c','232150','232150'])
    if abs(x-sx)<25:
        c=r.choice(['ff8b79','ab547e','ffb77a','ef7376'])
    rect(x,y,r.randint(1,9),1,c)
for x in [57,88,102,151,239,250,341,359,379,391,411,432,441,457]:
    for y in range(177,213,2):
        if r.random()<.65:
            led(x+r.randint(-4,3),y,r.choice(['bd608f','eb7e8d','f19a81','7666b4','818dc3']),r.randint(1,4))
for y in range(177,216,2):
    for i in range(3):
        x=sx+r.randint(-8,8)
        led(x-3,y,r.choice(['ff9b67','ffb568','ffdb7b']),r.randint(2,8))

# Near shore silhouettes frame the same expressway as the night view.
for x in list(range(0,224,4))+list(range(364,w+7,4)):
    y=round(184 + 40*(x/220 if x<240 else (w-x)/96))+r.randrange(-5,5)
    disk(x,y,10,'161736')
    rect(x-6,y,13,216-y,'101431')
    for i in range(19):
        u,v=x+r.randint(-7,7),y-r.randint(2,10)
        disk(u,v,r.randint(1,4),r.choice(['221c42','151b41','292048']))
        if i%3==0:
            rect(u-1,v-3,3,1,'49305b')
night=Image.open(root/'BaysideNight.png').convert('RGB').resize((w,h),Image.Resampling.NEAREST)
for y in range(215,h):
    for x in range(w):
        c=night.getpixel((x,y))
        art.putpixel((x,y),mix(c,'ec6079',.045+max(0,(c[1]-25)/560)))
rect(0,215,w,1,'bd6e89')
rect(0,218,w,1,'916288')
rect(0,242,w,1,'ee735d')
for x in range(17,w,34):
    led(x,227,'ff7848',4,2)
for radius,k in [(1,.27),(3,.31),(8,.37)]:
    blurred=glow.filter(ImageFilter.GaussianBlur(radius))
    art=ImageChops.add(art,Image.blend(Image.new('RGB',art.size),blurred,k))
art.resize((w*5,h*5),Image.Resampling.NEAREST).save(root/'BaysideSunset.png')
