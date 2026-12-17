"""Bake selected unencrypted KN5 meshes into the REVORA traffic bank."""
from pathlib import Path
import io, struct, zipfile
from functools import cache
from PIL import Image
import numpy as np

cars=['audi_a4','cadillac_escalade','dodge_challenger_srt','alfa_159','toyota_camry','toyota_rav4','volvo_v70']
@cache
def archive():
    return zipfile.ZipFile(Path.home()/'Downloads/traffic-pack.zip')
out=Path(__file__).parent.parent/'REVORA/Assets/Traffic/Resources/Flow'

def decode(path,folder=None):
    source=io.BytesIO((folder/path).read_bytes() if folder else archive().read(path))
    def integer():return struct.unpack('<I',source.read(4))[0]
    def text():return source.read(integer()).decode('utf8','replace')
    assert source.read(6)==b'sc6969'
    if integer()==6:integer()
    maps={};mats=[];meshes=[]
    for _ in range(integer()):
        integer();name=text()
        maps[name.lower()]=source.read(integer())
    for _ in range(integer()):
        name,shader=text(),text()
        source.read(6)
        for _ in range(integer()):text();source.read(40)
        bindings={}
        for _ in range(integer()):
            key=text();integer();bindings[key]=text().lower()
        mats.append((name,bindings.get('txDiffuse','')))
    def node(parent,pivot=None):
        kind,name,count=integer(),text(),integer()
        active=source.read(1)[0]
        if kind==1:
            matrix=np.frombuffer(source.read(64),'<f4').reshape(4,4)@parent
            if name.startswith('WHEEL_'):pivot=matrix[3,:3]
        else:
            assert kind==2
            matrix=parent
            cast,visible,transparent=source.read(3)
            v=np.frombuffer(source.read(integer()*44),'<f4').reshape(-1,11)
            faces=np.frombuffer(source.read(integer()*2),'<u2').reshape(-1,3)
            mat=integer();source.read(28);render=source.read(1)[0]
            pos=v[:,:3]@matrix[:3,:3]+matrix[3,:3]
            norm=v[:,3:6]@matrix[:3,:3]
            if len(faces) and visible and render:
                meshes.append((name,mats[mat],pos,norm,v[:,6:8],faces,pivot))
        for _ in range(count):node(matrix,pivot)
    node(np.eye(4))
    return maps,meshes

def paths(car):
    return sorted(f for f in archive().namelist() if f.startswith('cars/traffic_'+car+'/') and f.endswith('.kn5') and not f.endswith('collider.kn5'))

def bake(car):
    # LOD D has no lamps or separate wheels; retain the three complete levels.
    models=paths(car)[:3]
    maps,base=decode(models[0])
    points=np.vstack([m[2] for m in base])
    low,high=points.min(0),points.max(0)
    origin=(low+high)*.5
    origin[1]=low[1]
    tiles=sorted(set(m[1][1] for m in base))
    assert len(tiles)<=8
    sheet=Image.new('RGB',(2048,1024))
    for i,key in enumerate(tiles):
        data=maps[key]
        # DXGI sRGB BC1/2/3 carry the same blocks as their UNORM counterparts.
        if data[84:88]==b'DX10' and data[128] in (72,75,78):
            data=data[:128]+bytes([data[128]-1])+data[129:]
        tex=Image.open(io.BytesIO(data)).convert('RGB').resize((504,504),Image.Resampling.LANCZOS)
        sheet.paste(Image.fromarray(np.pad(np.array(tex),((4,4),(4,4),(0,0)),mode='edge')),(512*(i%4),512*(i//4)))
    sheet.save(out/(car+'.png'))
    with (out/(car+'.bytes')).open('wb') as bank:
        bank.write((high-low).astype('<f4').tobytes())
        for model in models:
            vertices=[];indices=[];count=0
            for name,(mat,key),p,n,uv,faces,pivot in decode(model)[1]:
                if name=='glass_tl':continue
                mode={'body':1,'glass':2,'headlights':3,'lights_f':3,'lights_r':4,'brake_top':5,
                      'plate_f':6,'plate_r':6}.get(name.lower(),7 if 'chrome' in mat.lower() else 0)
                if mat=='body':mode=1
                if mat in ('glass','black_glass') and not name.startswith('glassRTL'):mode=2
                if pivot is not None and name.startswith(('wheel_tyre','wheel_tire')):mode=8
                props=np.zeros((len(p),4))
                if pivot is not None:props[:,:2]=(pivot-origin)[1:]
                props[:,2:]=[mode,tiles.index(key)]
                vertices.append(np.hstack(((p-origin)*[-1,1,1],n*[-1,1,1],uv,props)))
                indices.append(faces.astype(int)+count)
                count+=len(p)
            v=np.vstack(vertices).astype('<f4')
            idx=np.vstack(indices)
            assert count<65536 and idx.max()<count and np.isfinite(v).all()
            bank.write(struct.pack('<II',count,idx.size))
            bank.write(v.tobytes());bank.write(idx.astype('<u2').tobytes())
            print(model,count,len(idx),'triangles')

if __name__=='__main__':
    out.mkdir(parents=True,exist_ok=True)
    for car in cars:bake(car)
