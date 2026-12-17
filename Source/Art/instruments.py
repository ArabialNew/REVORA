"""Rebuild both G90 displays and their distance-field lettering at native UV aspect."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
from scipy.ndimage import binary_closing, binary_fill_holes, distance_transform_edt, label as connected

art = Path(__file__).parent
project = art.parent/'REVORA'
out = project/'Assets/Vehicles/G90/Resources/G90'
white = '#f0f8ff'
silver = '#b7cde4'
stripes = ['#36c1ff', '#264bde', '#f32c4a']

def font(size, weight=650, italic=False):
    f = ImageFont.truetype(art/('Exo2-Italic.ttf' if italic else 'Exo2.ttf'), size)
    f.set_variation_by_axes([weight])
    return f

def label(d, xy, text, size, color=white, italic=False, weight=650, anchor='mm'):
    f = font(size, weight, italic)
    box = f.getbbox(text, anchor=anchor)
    d.text((xy[0], xy[1]-(box[1]+box[3])/2), text, color, f, anchor=anchor)

def badge(d, x, y, text, size):
    h = round(size*.69)
    for i, color in enumerate(stripes):
        x0 = x+i*h*.35
        d.polygon([(x0, y+h/2), (x0+h*.45, y-h/2),
                   (x0+h*.75, y-h/2), (x0+h*.30, y+h/2)], color)
    label(d, (x+h*1.35, y), text, size, white, True, 900, 'lm')

def glyphs():
    # 4 x 4, top to bottom. Sample in linear space at LOD 0; +/-16 texels
    # cover a pixel even for the small percentage readouts at driving distance.
    atlas = Image.new('L', (512, 512))
    for i, ch in enumerate('0123456789DRM%'):
        mask = Image.new('L', (512, 512))
        f = font(128*4, 715, True)
        a,b,c,d = f.getbbox(ch)
        ImageDraw.Draw(mask).text((256-(a+c)/2, 256-(b+d)/2), ch, 255, f)
        inside = np.asarray(mask) >= 128
        sdf = distance_transform_edt(inside)-distance_transform_edt(~inside)
        sdf = sdf.reshape(128, 4, 128, 4).mean(axis=(1,3))
        tile = Image.fromarray(np.uint8(np.clip(127.5+sdf*2, 0, 255)))
        atlas.paste(tile, (128*(i%4), 128*(i//4)))
    atlas.save(out/'Characters.png')

def cluster():
    y,x = np.ogrid[:768,:2048]
    side = np.minimum(x,2048-x)
    ramp = side-216-np.maximum(402-y,0)*1.42-np.maximum(y-402,0)*.51
    edge = np.exp(-abs(ramp)/119)*np.clip((355-abs(y-384))/90,0,1)
    center = np.exp(-((x-1024)/645)**2-((y-384)/315)**2)
    tint = np.where((x<1024)[...,None], [0,55,112], [98,10,31])
    bg = [2,5,11]+center[...,None]*[5,14,24]+edge[...,None]*tint
    im = Image.fromarray(np.uint8(bg))
    d = ImageDraw.Draw(im)
    for right in [False,True]:
        def wing(y, off=0):
            x = 216+max(402-y,0)*1.42+max(y-402,0)*.51+off
            return (2048-x if right else x,y)
        tint = stripes[2 if right else 0]
        # Matched chevrons, with space for the moving bands on the inner edge.
        for offset, width, color in [(-9,7,tint),(24,43,'#27354a'),(56,4,'#6282a4')]:
            d.polygon([wing(y,offset-width/2) for y in (206,402,656)] +
                      [wing(y,offset+width/2) for y in (656,402,206)],color)
        for y in (206,656):
            d.line([wing(y,-9),(1380 if right else 668,y)],tint,6)
        n = 16 if right else 18
        for i in range(n+1):
            y = 656-450*i/n
            major = i%4==0
            color = '#ff4656' if right and i>=14 else white if major else silver
            d.line([wing(y,-12),wing(y,-52 if major else -32)],color,8 if major else 4)
            if major:
                label(d,wing(y,-101 if right else -127),str(i//2 if right else i*25),62 if right else 58,color,True)
        if right:
            for y in range(210,261,13):
                d.line([wing(y,4),wing(y+6,44)],'#bb273d',7)
    badge(d, 892, 120, 'M5', 106)
    label(d,(1024,595),'km/h',88,white,True)
    label(d,(509,495),'HYBRID',53,silver,True)
    label(d,(1533,495),'GEAR',53,silver,True)
    label(d,(1514,709),'RPM × 1000',46,silver,True)
    d.rounded_rectangle((410,322,600,422),14,outline=white,width=11)
    d.rounded_rectangle((604,351,621,393),4,white)
    im.save(out/'T45.png')

def sport():
    # The car is rendered by the road test with just the G90 layers visible.
    render = Image.open(project/'Library/NightTest/DisplayCar.png').convert('RGB')
    bbox = render.convert('L').point(lambda k:255 if k>24 else 0).getbbox()
    car = render.crop(bbox)
    car.thumbnail((900,372), Image.Resampling.LANCZOS)
    parts,_ = connected(np.asarray(car.convert('L'))>6)
    mask = parts==np.bincount(parts.ravel())[1:].argmax()+1
    car = ImageOps.autocontrast(car, cutoff=(0,1)).filter(ImageFilter.UnsharpMask(2,75,3))
    y,x = np.ogrid[:672,:2048]
    glow = np.exp(-((x-1520)/527)**2-((y-404)/229)**2)
    bg = [4,10,20]+glow[...,None]*[21,64,100]
    for j,c in enumerate([[0,28,58],[11,19,49],[42,4,19]]):
        band = (x+y*.52-1585-143*j)/134
        bg += ((band>0)&(band<1))[...,None]*c
    im = Image.fromarray(np.uint8(bg))
    # Fill dark details inside the silhouette before compositing.
    closed = binary_closing(np.pad(mask, 6), iterations=5)
    mask = Image.fromarray(np.uint8(binary_fill_holes(closed)[6:-6,6:-6])*255).filter(ImageFilter.GaussianBlur(1))
    left = 1520-car.width//2
    bottom = 558
    im.paste(car,(left,bottom-car.height),mask)
    reflection = ImageOps.flip(car).resize((car.width,car.height//2))
    fade = np.exp(-np.arange(reflection.height)[:,None]/38)
    alpha = np.asarray(ImageOps.flip(mask).resize(reflection.size))*fade*.32
    im.paste(reflection.filter(ImageFilter.GaussianBlur(2)),(left,bottom),Image.fromarray(np.uint8(alpha)))
    d = ImageDraw.Draw(im)
    d.rectangle((0,0,2048,145),'#081322')
    badge(d,78,79,'M HYBRID',86)
    label(d,(1970,81),'SPORT DISPLAYS',64,silver,True,650,'rm')
    d.line((72,144,1974,144),'#365476',5)
    d.line((72,144,553,144),'#48adff',7)
    for i, name in enumerate(['THROTTLE','BRAKE','BATTERY']):
        y = 230+i*151
        label(d,(155,y),name,66,white,False,610,'lm')
        d.polygon([(152,y+78),(168,y+44),(953,y+44),(937,y+78)],'#273c55')
    im.save(out/'T46.png')

if __name__ == '__main__':
    glyphs()
    cluster()
    sport()
