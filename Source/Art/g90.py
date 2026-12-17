"""Bake the supplied Extremor G90 v1 into Unity resources (offline)."""
from pathlib import Path
import io, struct, subprocess, sys
import numpy as np
from PIL import Image
import soundfile as sf
from scipy.signal import resample
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import Delaunay
from scipy.spatial.transform import Rotation
import traffic

root=Path(sys.argv[1])
out=Path(__file__).parent.parent/'REVORA/Assets/Vehicles/G90/Resources/G90'
out.mkdir(parents=True,exist_ok=True)

def physics():
    data=io.BytesIO((root/'data.acd').read_bytes())
    key=b'67-209-145-162-150-30-25-115'
    files={}
    while raw:=data.read(4):
        name=data.read(int.from_bytes(raw,'little')).decode()
        n=int.from_bytes(data.read(4),'little')
        files[name]=bytes((v-key[i%len(key)])%256 for i,v in enumerate(data.read(n*4)[::4])).decode('latin1')
    with (out/'Drive.bytes').open('wb') as bank:
        for name in ['power.lut','kers_torque.lut','kers_torque_rwd.lut','kers_torque_coast.lut']:
            rows=[list(map(float,x.split(';')[0].split('|'))) for x in files[name].splitlines() if '|' in x and not x.startswith(';')]
            print(name,rows[:2],rows[-3:])
            bank.write(struct.pack('<i',len(rows)))
            bank.write(np.asarray(rows,'<f4').tobytes())
    for k in ['drivetrain.ini','suspensions.ini','aero.ini','tyres.ini']:
        print(k,' '.join(l.split(';')[0].strip() for l in files[k].splitlines() if l.startswith(('CHANGE_','SPRING_RATE','DAMP_','RADIUS','WIDTH','CHORD','SPAN','CD_GAIN','NAME='))))

def wheel_frames(meshes,pivots):
    frames=[]
    for j,(rim,tyre) in enumerate([(28,19),(17,15),(33,31),(50,48)]):
        def local(i):
            return meshes[i][2]*[-1,1,1]-[0,.04374,0]-pivots[j+2]
        p=local(rim)
        # Re-select the bead after taking out camber. The initial radial cut
        # otherwise captures only part of the front rim, biasing its fitted axis.
        q=p
        for _ in range(2):
            r=np.linalg.norm(q[:,1:],axis=1)
            ring=p[r>r.max()-.009]
            axis=np.linalg.eigh(np.cov(ring.T))[1][:,0]
            if axis[0]<0:axis=-axis
            rotate=Rotation.align_vectors([[1,0,0]],axis[None])[0].as_matrix().T
            yz=(ring@rotate)[:,1:]
            center=np.linalg.lstsq(np.c_[2*yz,np.ones(len(yz))],(yz**2).sum(1),rcond=None)[0][:2]
            offset=np.r_[0,center]
            q=p@rotate-offset
        assert len(ring)==240
        rubber=(local(tyre)@rotate-offset)[:,1:]
        radius=np.percentile(np.linalg.norm(rubber,axis=1),99.8)
        assert .34<radius<.4 and np.linalg.norm(center)<.008
        frames.append((rotate,offset,.37995/radius))
        print('Hub',j,'offset mm',center*1000,'radius',radius)
    return frames

def pedal_groups(i,p,f):
    # Metal faces, rubber inserts and hinges share three interior materials.
    # Keep whole connected components, including UV seams.
    if i not in (182,184,187):return
    _,ids=np.unique(p.round(4),axis=0,return_inverse=True)
    ids=ids.ravel()
    edges=ids[f]
    graph=coo_matrix((np.ones(edges.size),(edges.ravel(),np.roll(edges,1,1).ravel())),shape=(ids.max()+1,)*2)
    count,labels=connected_components(graph,directed=False)
    labels=labels[ids]
    assignment=np.zeros(count,dtype=int)
    for idx in np.unique(labels[np.all((p>[-.7,.2,.55])&(p<[-.21,.495,1.08]),1)]):
        pts=p[labels==idx]
        if np.ptp(pts,0).max()>.4:continue
        x,y,z=(pts.max(0)+pts.min(0))/2
        if .79<z<1.04 and .27<y<.59:assignment[idx]=15 if x<-.55 else 14 if x<-.345 else 13
    groups=assignment[labels[f[:,0]]]
    for part in np.unique(groups):yield part,f[groups==part]

def model():
    maps,meshes=traffic.decode(root.name+'.kn5',root)
    if '--body-only' not in sys.argv:
        for i,skin in enumerate(sorted((root/'skins').iterdir())):
            Image.open(skin/'Plate_D.dds').convert('RGB').save(out/f'Plate{i}.png')
    assert len(meshes)==266 and sum(len(m[5]) for m in meshes)==383931
    groups={}; textures={}
    channels={157:'DRL',161:'Stop',162:'Stop',164:'Light guide',165:'Reverse',168:'xenon',215:'DRL',
              260:'xenon',261:'xenon',262:'xenon',159:'Turn R',160:'Turn L',163:'Turn L',211:'Turn R',
              158:'Turn L',263:'Turn L',264:'Turn R',265:'Turn R'}
    pivots=[[0,0,0],[-.395,.899,.395],[-.842,.37,1.613],[.842,.37,1.613],[-.810,.37,-1.393],[.810,.37,-1.393]]
    pivots+=pivots[2:6]+[[-.63495,.87216,1.13965],[-.0863,.91297,1.15032],[0,.36,-2.28]]
    pivots+=[[-.266,.313,.873],[-.437,.669,1.006],[-.621,.38,.922]]
    frames=wheel_frames(meshes,pivots)
    for i,(name,(mat,tex),p,n,uv,f,w) in enumerate(meshes):
        if 199<=i<=209 or i in (216,217,219,220) or mat in ('glass_int','win_int'):continue
        p=p*[-1,1,1]-[0,.04374,0]
        part=1 if 103<=i<=115 else 10 if i==166 else 11 if i==167 else 12 if i<8 else 0
        if w is not None or 54<=i<=69:
            x,_,z=p.mean(0)
            part=(2 if w is not None else 6)+int(x>0)+2*int(z<0)
        mode=channels.get(i,mat)
        if name in ('DoorLF_Light','DoorRF_Light'):mode='Turn '+name[4]
        if mat=='glass_red':
            mode='Light guide' if i in (247,249,251,253,254,255,257,258,259) else 'Stop' if i!=171 else 'Reflector'
        if mat in ('window','sgd_glass__env_6_spec_trans_'):mode='Windows'
        if i in (83,226):mode='Tinted'
        if mat in ('HUD1','HUD2'):mode='Screen'
        if i in (107,176,181,198,210):mode='Switches'
        if mode in ('Windows','Tinted','mirrors'):tex=''
        if tex and tex not in textures:
            textures[tex]='T%02d'%len(textures)
            path=out/(textures[tex]+'.png')
            if mode=='Screen':
                # Keep the instrument faces generated by instruments.py.
                assert textures[tex]=={'HUD1':'T45','HUD2':'T46'}[mat]
            elif '--body-only' not in sys.argv or not path.exists():
                im=Image.open(io.BytesIO(maps[tex])).convert('RGB')
                size=2048 if mat=='CarPaint' else 1024
                im.thumbnail((size,size),Image.Resampling.LANCZOS)
                im.save(path)
        for node,faces in list(pedal_groups(i,p,f)) or [(part,f)]:
            ids,tri=np.unique(faces.ravel(),return_inverse=True)
            if mat=='HUD1':
                # The stock face has two open slots for separate gauge inserts.
                # Retain its curved surface and cover the full display with UVs.
                tri=Delaunay(uv[ids]*[2.85,1]).simplices
            pos=p[ids]-pivots[node]
            norm=n[ids]*[-1,1,1]
            if 2<=node<=5:
                matrix,offset,scale=frames[node-2]
                pos=(pos@matrix-offset)*[1,scale,scale]
                norm=norm@matrix
            g=groups.setdefault((node,mode,textures.get(tex,'')),[[],[],0])
            g[0].append(np.hstack((pos,norm,uv[ids]*[1,-1])))
            g[1].append(tri.reshape(-1,3).astype('i4')+g[2]);g[2]+=len(pos)
    assert all(any(k[0]==part for k in groups) for part in (13,14,15))
    with (out/'Body.bytes').open('wb') as b:
        b.write(np.array(pivots,'<f4').tobytes())
        b.write(struct.pack('<i',len(groups)))
        for (part,mode,tex),(verts,faces,count) in groups.items():
            idx=np.vstack(faces).astype('<i4')
            b.write(struct.pack('<BBB',part,len(mode),len(tex))+mode.encode()+tex.encode())
            b.write(struct.pack('<ii',count,idx.size))
            b.write(np.vstack(verts).astype('<f4').tobytes());b.write(idx.tobytes())
    print(len(groups),'draw groups',len(textures),'textures')

def audio():
    bank=next((root/'sfx').glob('*.bank'))
    cli=Path(__file__).resolve().parents[2]/'Tools/vgm5/vgmstream-cli.exe'
    def sample(i):
        f=root.parent/f'{i}.wav'
        subprocess.run([cli,'-i','-s',str(i),'-o',f,bank],stdout=subprocess.DEVNULL,check=True)
        a,r=sf.read(f,always_2d=True)
        assert r==48000
        return a.mean(1)
    # Each loop is 64 revolutions, phase-indexed by crank angle at runtime.
    with (out/'V8.bytes').open('wb') as b:
        def write(a):
            b.write(struct.pack('<i',len(a)))
            b.write((np.clip(a,-1,1)*32767).astype('<i2').tobytes())
        for i,rpm in [(10,790),(77,2340),(17,3975),(22,5085),(55,6870),
                      (98,790),(39,2085),(70,2805),(34,3200),(112,6780),
                      (89,2010),(18,5430),(52,6780),(8,2550),(74,4260),(101,6480)]:
            a=sample(i);n=round(64*48000*60/rpm);x=a[len(a)//4:len(a)//4+n+4096].copy()
            fade=np.linspace(0,1,4096)
            x[:4096]=x[:4096]*fade+x[n:]*(1-fade)
            x=resample(x[:n],64*2048);x-=x.mean()
            write(x*.21/x.std())
        for i in [28,105,72,4,9,47,68,37,29,108]:
            a=sample(i)[:48000*5]
            if i in (47,68,37):
                fade=np.linspace(0,1,2048)
                a[:2048]=a[:2048]*fade+a[-2048:]*(1-fade)
                a=a[:-2048]
            write(a/np.max(abs(a)))
        for name in ['on','off']:
            a,r=sf.read(root/'extension/sounds'/(name+'.mp3'),always_2d=True)
            a=resample(a.mean(1),round(len(a)*48000/r))
            write(a/np.max(abs(a)))

if '--body-only' not in sys.argv:physics()
model()
if '--body-only' not in sys.argv:audio()
