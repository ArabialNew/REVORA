from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import subprocess,re
import numpy as np,soundfile as sf
from scipy.signal import resample_poly,butter,sosfiltfilt

root=Path(__file__).parent
cache=root/'AudioCache'
cache.mkdir(exist_ok=True)
out=root.parent/'REVORA/Assets/Vehicles/M6F06/Resources'
out.mkdir(exist_ok=True)
sources=dict(Skid=71738,Forest=750874,Clank=151624,Crash=592388,Gravel=637162,
             Lever=461678,Click=156149,Asphalt=591079,Scrape=534853,
             Rub=71736,Slide=71737,Lock=71739,Hood=329516,Metal=798843,
             Wood=452609,Rail=494823,Shift=584892)
def get(item):
    name,id=item
    file=cache/(str(id)+'.ogg')
    if not file.exists():
        page=subprocess.check_output(['curl.exe','-fsL',f'https://freesound.org/s/{id}/']).decode()
        assert 'publicdomain/zero/1.0/' in page,name
        src=re.search('data-ogg="(.*?)"',page)[1].replace('-lq','-hq')
        subprocess.run(['curl.exe','-fsL',src,'-o',file],check=True)
    x,s=sf.read(file,frames=48000*32)
    if x.ndim>1:x=x.mean(1)
    a=np.max(abs(x[:len(x)//(s//20)*(s//20)].reshape(-1,s//20)),1)
    print(name,len(x)/s,round(a.argmax()/20,2),''.join(' .-=#'[int(i)] for i in np.clip(4+np.log10(a/a.max()+1e-8)*2,0,4)[:140]))
    return name,(x,s)
files=dict(ThreadPoolExecutor(6).map(get,sources.items()))
import struct
def sample(name,a,b,low,high,overlap=0):
    x,s=files[name]
    y=resample_poly(x[round(a*s):round(b*s)],48000,s)
    y=sosfiltfilt(butter(3,[low,high],fs=48000,output='sos',btype='bandpass'),y)
    if not overlap and name in ('Hood','Metal','Wood','Rail','Shift','Crash'):
        onset=np.argmax(abs(y)>.115*np.max(abs(y)))
        y=y[max(0,onset-190):]
    if overlap:
        n=round(overlap*48000)
        t=np.linspace(0,np.pi/2,n)
        y[:n]=y[:n]*np.sin(t)+y[-n:]*np.cos(t)
        y=y[:-n]
    else:
        y[:144]*=np.linspace(0,1,144)
        y[-1920:]*=np.linspace(1,0,1920)
    return y
def tactile(pitch,depth,second=0):
    t=np.arange(14400)/48000
    x=sample('Click',8.49,8.7,530,6800)
    i=max(0,np.argmax(abs(x))-150)
    tick=np.interp(t*pitch*48000+i,np.arange(len(x)),x,right=0)
    tick=tick/max(abs(tick))
    y=tick*np.exp(-t*83)+depth*np.sin(2*np.pi*(130*t+.95*(1-np.exp(-t*100))))*np.exp(-t*47)
    if second:y+=np.roll(y,second)*.32
    y[:40]*=np.linspace(0,1,40)
    return y
with open(out/'Road.bytes','wb') as bank:
    for x in [
        sample('Forest',.5,15.5,140,11500,1),
        sample('Asphalt',5,12,90,6800,.7),
        sample('Gravel',7,13,180,7000,.5),
        sample('Skid',6.16,7.96,460,5500,.24),
        sample('Scrape',3,5.7,140,7200,.2),
        sample('Click',8.49,8.7,350,8500),
        sample('Lever',.8,1.28,110,7600),
        sample('Clank',0,.53,55,8000),
        sample('Crash',.04,2.17,38,9200),
        tactile(1.45,.13),tactile(.95,.44,1440),tactile(.72,.24),tactile(.64,.68,2200),
        sample('Rub',5.96,6.48,240,3200,.093),
        sample('Slide',5.83,6.94,480,6800,.15),
        sample('Lock',2.77,5.42,450,7200,.31),
        sample('Lock',10.4,13.87,350,5300,.26),
        sample('Hood',.146,1.23,42,6200),
        sample('Metal',1.36,2.29,38,5200),
        sample('Metal',2.76,3.75,41,7100),
        sample('Metal',4.84,5.85,36,4700),
        sample('Wood',.008,.88,46,4200),
        sample('Wood',2.14,3.4,60,6100),
        sample('Rail',.432,1.32,156,7300),
        sample('Shift',7.01,7.39,130,3900),
        sample('Scrape',.34,2.14,180,4100,.19),
        sample('Gravel',14,17,270,5800,.43),
        sample('Lock',5.44,8.21,1150,7500,.36),
        sample('Hood',.165,.6,32,215)
    ]:
        x=x/max(np.max(abs(x))/5,np.std(x))
        bank.write(struct.pack('<i',len(x)))
        bank.write((x*5500).astype('<i2').tobytes())
