"""Rebuild the pilot concepts using Pillow and resvg-py."""
from pathlib import Path
from io import BytesIO
from PIL import Image,ImageDraw,ImageFont
import resvg_py

root=Path(__file__).parent
font=root.parents[1]/'Launcher'/'Fonts'/'GoogleSans-700.ttf'
board=Image.new('RGB',(1080,472),'#F3F5FA')
pen=ImageDraw.Draw(board)
pen.rectangle((0,352,1080,472),'#161C29')
for index,(name,label) in enumerate([('Pilot','01   Пилот'),('Apex','02   Апекс'),('Night','03   Полночь')]):
    center=index*360+180
    src=resvg_py.svg_to_bytes(svg_path=str(root/(name+'.svg')),width=1024,height=1024)
    original=Image.open(BytesIO(src)).convert('RGBA')
    original.save(root/(name+'.png'))
    for x,y,size in [(center,153,252),(center-73,412,76),(center+9,412,44),(center+64,412,28),(center+103,412,16)]:
        sample=original.resize((size,size),Image.Resampling.LANCZOS)
        board.paste(sample,(x-size//2,y-size//2),sample)
    pen.text((center,306),label,font=ImageFont.truetype(str(font),23),anchor='mm',fill='#202839')
board.save(root/'Helmets.png')
