"""Small, mipmapped road-sign and city facade sheets for the Bayside expressway."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont,ImageEnhance,ImageFilter
import sys
import numpy as np
art=Path(__file__).parent
out=art.parent/'REVORA/Assets/ForestRide/Resources/Ridge'
if '--cover' in sys.argv:
    src=art.parent/'REVORA/Library/NightTest'
    menu=art.parent/'REVORA/Assets/Cockpit/Resources/Cluster'
    im=Image.open(src/'CoverA.png').convert('RGB')
    im=ImageEnhance.Contrast(im).enhance(1.09)
    im=ImageEnhance.Color(im).enhance(1.16)
    im=im.filter(ImageFilter.UnsharpMask(2,66,2))
    im.thumbnail((2048,1152),Image.Resampling.LANCZOS)
    y,x=np.ogrid[0:1:complex(0,im.height),0:1:complex(0,im.width)]
    focus=np.exp(-(((x-.729)*3.9)**2+((y-.703)*4.8)**2))
    dark=.15+.79/(1+np.exp(-13*(x-.43)))
    k=(dark+.35*focus)*(.77+.21*np.sin(y*np.pi))
    data=np.asarray(im)*k[:,:,None]+(1-k[:,:,None])*[4,8,17]
    Image.fromarray(np.uint8(np.clip(data,0,255))).save(menu/'Bayside.jpg',quality=97,subsampling=0)
    im=Image.open(src/'Bay0.png').convert('RGB').crop((100,0,1108,567))
    im.resize((680,384),Image.Resampling.LANCZOS).save(menu/'BayCard.jpg',quality=96)
    sys.exit(0)
neon=Image.new('RGB',(1024,512))
d=ImageDraw.Draw(neon)
font=ImageFont.truetype('C:/Windows/Fonts/YuGothB.ttc',80)
for i,(txt,tone) in enumerate([('新港電気','#155ab0'),('湾岸市場','#b12841'),('中央交通','#c45424'),('ホテル空','#137470'),('海浜百貨','#246bae'),('東洋銀行','#394273'),('大空商事','#b34928'),('緑茶本舗','#297953')]):
    x=i*128
    d.rectangle((x,0,x+127,511),tone)
    d.rectangle((x+7,7,x+120,504),outline='#ebf3ff',width=4)
    for j,ch in enumerate(txt):
        d.text((x+64,75+j*118),ch,font=font,fill='#f2f7ff',anchor='mm')
if '--signs' not in sys.argv:neon.save(out/'BaysideNeon.png')
rng=np.random.default_rng(1160)
signs=Image.new('RGB',(2048,1024))
d=ImageDraw.Draw(signs)
def label(x,y,text,size,jp=False):
    font=ImageFont.truetype('C:/Windows/Fonts/'+('YuGothB.ttc' if jp else 'arialbd.ttf'),size)
    d.text((x,y),text,fill='#effff9',font=font,anchor='mm')
for i,(jp,en) in enumerate([('湾岸中央','Bayside Central'),('海浜公園','Seaside Park'),('新港大橋','Shinko Bridge'),('都心環状','Central Loop'),
        ('空港方面','Airport'),('北埠頭','North Pier'),('臨海副都心','Waterfront'),('海底トンネル','Bay Tunnel')]):
    x,y=i%2*1024,i//2*256
    d.rectangle((x,y,x+1023,y+255),'#006c50')
    d.rounded_rectangle((x+10,y+10,x+1013,y+245),14,outline='white',width=6)
    d.ellipse((x+47,y+47,x+210,y+210),outline='white',width=6)
    label(x+129,y+126,'B'+str(1+i//2),70)
    label(x+530,y+85,jp,83,True)
    label(x+530,y+183,en,51)
    # Each gantry carries two consecutive tiles: two lanes and one lane.
    for k in ((853,945) if i%2==0 else (899,)):
        d.line((x+k,y+190,x+k,y+70),'white',14)
        d.line((x+k-34,y+100,x+k,y+60,x+k+34,y+100),'white',14)
signs.save(out/'BaysideSigns.png')
if '--signs' in sys.argv:sys.exit(0)
im=Image.new('RGB',(1024,1024),'#172437')
d=ImageDraw.Draw(im)
for row in range(32):
    for col in range(32):
        x,y=col*32,row*32
        lit=rng.random()>.64
        scale=rng.uniform(.36,1) if lit else rng.uniform(.06,.14)
        tint=np.array([(166,211,255),(255,220,165),(207,230,240),(255,191,125)][(row//4+col//9)%4])
        def color(m):return tuple(np.minimum(tint*scale*m,255).astype(int))
        d.rectangle((x,y,x+31,y+31),'#0a111c')
        d.rectangle((x+2,y+2,x+29,y+23),color(1))
        d.rectangle((x+2,y+4,x+29,y+6),color(1.46))
        d.rectangle((x+2,y+15,x+29,y+23),color(.52))
        d.line((x+16,y,x+16,y+25),'#101824',2)
        for j in range(4):
            a=int(rng.integers(3,25))
            d.rectangle((x+a,y+int(rng.integers(12,21)),x+a+4,y+23),color(.18))
        d.line((x,y+27,x+31,y+27),'#263042',2)
im.save(out/'BaysideWindows.png')
# Packed concrete / expansion joint / aggregate texture. Filtered rather than screen noise.
from scipy.ndimage import gaussian_filter
v=rng.normal(size=(1024,1024))
mix=sum(gaussian_filter(v,s,mode='wrap')*s*13 for s in (1,5,21,64))
stone=Image.fromarray(np.uint8(np.clip(147+mix+v*5,60,205))).convert('RGB')
d=ImageDraw.Draw(stone)
for x in range(0,1024,256):
    for y in range(0,1024,128):
        d.line((x,y,x+255,y),fill='#55575b',width=2)
        d.line((x,y,x,y+127),fill='#696a6d',width=2)
        for a in (26,229):
            for b in (26,102):d.ellipse((x+a,y+b,x+a+4,y+b+4),fill='#696769')
stone.save(out/'BaysideCast.jpg',quality=93)
