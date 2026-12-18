"""Render the original Greyhaven campaign score and the listening reel."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
from functools import lru_cache
from hashlib import sha1
from urllib.parse import quote
from urllib.request import urlopen
import os
import re
import shutil
import subprocess
import time
import numpy as np
from scipy import signal
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT/'art/source/music'
OUT = ART/'packed'
REVIEW = ROOT/'game/exports/review'
CACHE = ROOT/'.cache/fourth-audio/samples'
REV = '440300901dfe9275fd84e0b7763af1f8443ae62e'
SOURCES = [line.split('\t') for line in (ART/'sources.tsv').read_text(encoding='utf-8').splitlines()]
SR = 32000


def fetch(row):
    _, digest, path = row
    file = CACHE/(digest+'.wav')

    def checked(data):
        return sha1(b'blob %d\0' % len(data)+data).hexdigest() == digest

    if file.exists() and checked(file.read_bytes()):
        return
    for attempt in range(4):
        base = (f'https://raw.githubusercontent.com/sgossner/VSCO-2-CE/{REV}/',
                f'https://cdn.jsdelivr.net/gh/sgossner/VSCO-2-CE@{REV}/')
        try:
            with urlopen(base[attempt%2]+quote(path), timeout=32) as f:
                data = f.read()
            if not checked(data):
                raise ValueError('Sample hash mismatch for '+path)
            file.write_bytes(data)
            return
        except (OSError, ValueError):
            if attempt == 3:
                raise
            time.sleep(1+attempt)


def prepare():
    CACHE.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(5) as pool:
        list(pool.map(fetch, SOURCES))
    print('Checked', len(SOURCES), 'VSCO 2 CE samples', flush=True)

# MIDI note numbers. In the string and brass sets middle C is labelled C3.
FILES = {}
for part, digest, path in SOURCES:
    key = re.search(r'_([A-G])(#?)(\d)_', path)
    if key:
        letter, sharp, octave = key.groups()
        number = 12*(int(octave)+(1 if part in ['piano','harp'] else 2))
        number += dict(C=0,D=2,E=4,F=5,G=7,A=9,B=11)[letter]+bool(sharp)
    else:
        number = len(FILES.get(part, {}))
    FILES.setdefault(part, {})[number] = digest

SUSTAIN = ('horn', 'celli', 'strings', 'pad')
PAN = dict(horn=-.24, brass=.19, bow=.29, celli=.21, spic=-.39, strings=-.27,
           piano=-.07, harp=.32, drum=.27, snare=-.11, metal=.49, crash=-.28)
LP = dict(celli=5500, strings=6500, horn=4300, piano=7400, brass=4800, bass=2300)
HP = dict(snare=128, piano=63, harp=92, crash=370, strings=125, spic=128, metal=500)


def filtered(x, lo, hi):
    return signal.sosfilt(signal.butter(2,[lo,hi],btype='band',fs=SR,output='sos'), x, axis=0).astype('f')


def db(amount):
    return 10**(amount/20)


@lru_cache(None)
def recording(part, source):
    sr, raw = wavfile.read(CACHE/(FILES[part][source]+'.wav'))
    x = raw.astype('f')
    if x.ndim == 1:
        x = np.stack([x,x], axis=1)
    if sr != SR:
        x = signal.resample_poly(x, SR, sr, axis=0)
    x = filtered(x, HP.get(part,34), LP.get(part,12300))
    onset = np.argmax(abs(x).max(axis=1) > abs(x).max()*.06)
    x = x[max(0,onset-int(SR*(.085 if part in SUSTAIN else .012))):]
    # Match perceived attack level rather than the noise after a long decay.
    blocks = x[:len(x)//1280*1280].reshape(-1,2560)
    rms = np.sqrt(np.mean(blocks**2,axis=1))
    x = x / max(np.percentile(rms, 93) if part in SUSTAIN else rms.max(), abs(x).max()/7)
    return x


def tone(part, note):
    hz = 440*2**((note-69)/12)
    t = np.arange(int(SR*(7.6 if part=='pad' else 2.2)))/SR
    phase = t*hz*(2*np.pi)
    if part=='pad':
        return np.stack([sum((np.sin(phase*r)+.3*np.sin(phase*2*r)+.128*np.sin(phase*3*r))
                         for r in [1,.997+.001*i,1.0018+.0018*i])*.34 for i in [0,1]],axis=1)
    if part=='sub':
        a = np.tanh(1.5*np.sin(phase)+.53*np.sin(phase*2)+.32*np.sin(phase*3))
        a *= np.exp(-.84*t)
    elif part=='motor':
        a = np.tanh(2.8*np.sin(phase)+1.63*np.sin(phase*2+.42)+.81*np.sin(phase*3)-.48*np.sin(phase*5))
        a = filtered(a,40,1320)*np.exp(-t*3.8)
    elif part=='tick':
        noise = np.random.default_rng(795+note).standard_normal(len(t))
        a = filtered(noise, 5100, 12500)*np.exp(-t*43)
    elif part=='kick':
        a = np.sin(2*np.pi*(48*t+2.44*(1-np.exp(-t*51))))*np.exp(-t*9)*1.65
    else:
        a = (.81*np.sin(phase)+.24*np.sin(phase*2.001)+.11*np.sin(phase*4.01))*np.exp(-t*2.4)
    return np.stack([a,a],axis=1)


@lru_cache(196)
def pitched(part, note):
    if part not in FILES:
        return tone(part,note).astype('f')
    source = min(FILES[part], key=lambda k:abs(k-note))
    x = recording(part,source)
    if note == source:
        return x
    # Sources are band-limited before transposition.
    return signal.resample_poly(x, 1000, round(1000*2**((note-source)/12)),axis=0)


def fade(x, fade_in, fade_out):
    for side, duration in [(x,fade_in),(x[::-1],fade_out)]:
        n = min(len(x), max(1,round(duration*SR)))
        side[:n] *= (.5-.5*np.cos(np.linspace(0,np.pi,n)))[:,None]
    return x


def hall(audio, seed, level=.34):
    n = round(2.65*SR)
    rng = np.random.default_rng(seed)
    t = np.arange(n)/SR
    out = audio.copy()
    for channel in range(2):
        ir = filtered(rng.normal(size=n), 180, 5500)
        ir *= np.exp(-t*3.13)*(1-np.exp(-t*26))
        ir[:int(.021*SR)] = 0
        ir /= np.linalg.norm(ir)
        for ms, gain in [(33,.22),(59,.16),(106,.13),(208,.11),(420,.074)]:
            ir[int((ms+channel*7)*SR/1000)] += gain
        source = audio[:,channel]*.68+audio[:,1-channel]*.32
        out[:,channel] += level*signal.oaconvolve(source,ir)[:len(source)]
    return out


class Score:
    def __init__(self, bpm, bars, seed, loop=False):
        self.beat = 60/bpm
        self.rng = np.random.default_rng(seed)
        self.n = round(bars*4*self.beat*SR)
        self.y = np.zeros((self.n+8*SR,2),'f')
        self.loop = loop

    def add(self, part, beat, pitch, length, level, pan=None, attack=None, tail=None):
        """Length is in quarter notes. Attack and tail are measured in seconds."""
        sustain = part in SUSTAIN
        rng = self.rng
        if attack is None:
            attack = dict(pad=.38, strings=.24, horn=.073, celli=.157, sub=.014).get(part,.002)
        if tail is None:
            tail = dict(pad=.76,strings=.45,celli=.36,horn=.24,piano=.5,harp=.46).get(part,.068)
        start = beat*self.beat + rng.uniform(-.009,.009) - (.054 if sustain else .006)
        i = round(start*SR)
        if i<0:
            i = i+self.n if self.loop else 0
        source = pitched(part,pitch)
        n = min(len(source), round((length*self.beat+tail)*SR),len(self.y)-i)
        if n<=0:
            return
        x = source[:n].copy()
        fade(x, min(n/SR*.55,attack), min(n/SR*.58,tail))
        if sustain:
            u = np.linspace(0,1,n,dtype='f')
            x *= (.84+.26*np.sin(np.pi*u))[:,None]
        p = np.clip((PAN.get(part,0) if pan is None else pan)+rng.uniform(-.045,.045),-.94,.94)
        x *= level*rng.uniform(.945,1.055)*np.sqrt([1-p,1+p])
        self.y[i:i+n] += x

    def hit(self, part, beat, gain, index=0, pan=None):
        self.add(part,beat,index, 8 if part in ('crash','roll') else 2.4,gain,pan)

    def melody(self, part, bar, notes, gain, shift=0):
        for note in notes:
            offset, key, length, *volume = note
            self.add(part, bar*4+offset, key+shift, length, gain*(volume or [1])[0])

    def render(self, name, target=-18.5, wet=.34, end=1.4):
        x = hall(filtered(self.y,32,14000), 11, wet)
        if self.loop:
            x[:8*SR] += x[self.n:]
            x = x[:self.n]
        else:
            x = fade(x[:self.n], .012, end)
        # One gain per stem; avoid pumping between notes. Retain drum transients.
        x *= db(target)/np.sqrt(np.mean(x**2))
        x = (.94*np.tanh(x/.94)).astype('f')
        save(name, x)
        self.y = None


def ffmpeg():
    program = os.getenv('GREYHAVEN_FFMPEG')
    if program:
        return program
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError:
        return shutil.which('ffmpeg') or 'ffmpeg'


def save(name,x):
    print('%-12s %6.2fs  peak %.3f  rms %.1f dB'%(name,len(x)/SR,abs(x).max(),20*np.log10(x.std())),flush=True)
    subprocess.run([ffmpeg(),'-v','error','-y','-f','f32le','-ar',str(SR),'-ac','2','-i','pipe:0',
                    '-map_metadata','-1','-c:a','libvorbis','-q:a','4.6','-fflags','+bitexact',
                    str(OUT/(name+'.ogg'))],input=x.astype('<f4').tobytes(),check=True)


# Root, fifth, and two upper voices. The descending bass is shared by the
# opening signature, the menu, and the return to the port.
H = dict(d=(38,45,53,64), b=(34,41,50,57), f=(41,48,57,64), c=(36,43,52,62),
         g=(31,38,53,58), a=(33,40,55,60), A=(33,40,55,61), D=(38,45,54,64),
         e=(40,46,55,62), s=(38,45,55,62), B=(34,41,53,62), F=(33,41,48,57),
         C=(40,43,48,60), G=(43,50,55,58), m=(36,43,51,62), h=(39,46,55,62))
THEME = [
    (.0,62,1.42), (1.5,69,.47,.78),(2,72,1.49),(3.5,70,.44,.83),
    (4,69,2.34), (6.5,65,.46,.83),(7,62,.93,.71),
    (8,60,1.34),(9.5,65,.41,.85),(10,69,1.7),(12,67,2.55),
    (15,64,.89,.69),(16,65,1.46),(17.5,64,.4,.75),(18,62,1.6),
    (20,58,1.42),(21.5,60,.47,.77),(22,62,1.55),(24,64,2.32),
    (26.5,67,.43,.72),(27,65,.96,.75),(28,64,1.6),(30,61,1.38,.81)]
ANSWER = [
    (0,69,2.6),(3,72,.85,.68),(4,74,1.5),(5.5,76,.43,.65),(6,77,1.96),
    (8,76,1.32),(9.5,72,.4),(10,67,1.76),(12,69,3.1),
    (16,70,1.42),(17.5,69,.39),(18,67,1.57),(20,65,1.4),(21.5,62,.4),
    (22,60,1.9),(24,58,1.44),(25.5,60,.4,.85),(26,62,1.7),(28,64,2.25),(31,61,.78,.8)]
HOME = 'dbfcdgbA'
RISE = 'fbcdgFBA'


def cushion(s,bar,code,level,lit=False):
    lo,fifth,mid,hi = H[code]
    t=4*bar
    s.add('pad',t,lo,3.88,level*.54)
    s.add('celli',t,lo+12,3.8,level*.86)
    s.add('celli',t+.085,fifth+12,3.7,level*.45,pan=.48)
    s.add('pad',t+.1,mid,3.9,level*.32,pan=-.49)
    if lit:
        s.add('strings',t,hi,3.86,level*.49)
        s.add('strings',t+.23,mid+12,3.65,level*.31,pan=-.54)


def arpeggio(s,bar,code,level,part='piano',skip=False):
    lo,fi,mi,hi = H[code]
    shape=[lo,fi,mi,fi+12,hi,mi,fi+12,mi]
    if bar%4==3:
        shape=[lo,fi,mi,hi,fi+12,mi,lo+12,fi]
    for i,k in enumerate(shape):
        if skip and i in (1,3,5,6):
            continue
        s.add(part,bar*4+i/2,k,1.85,level*[1,.64,.74,.57,.8,.57,.61,.48][i])


def titles():
    j = Score(100,1.02,11)
    for at, pitch, gain in [(0,62,.75),(.37,69,.64),(.72,76,.42),(1.22,74,.82)]:
        j.add('chime',at,pitch,2,gain)
        j.add('piano',at,pitch+12,2,gain*.48)
    j.add('celli',.8,50,1.82,.39)
    j.hit('bass',1.16,.54,1)
    j.hit('metal',1.18,.075)
    j.render('j1',-19,.48,.85)

    s = Score(84,32,2,True)
    for i,c in enumerate(HOME+HOME+RISE+'dbfcdgsA'):
        cushion(s,i,c, .41 if i<8 else .57,8<=i<28)
        if i<28:
            arpeggio(s,i,c,.49 if i<16 else .32, 'harp' if 16<=i<24 else 'piano', i<4 or i>=24)
        if 8<=i<28:
            t=i*4
            s.hit('bass',t,.63 if i%4==0 else .38,1)
            for off,vol in [(0,.61),(1.5,.39),(2.5,.31),(3,.48)]:
                s.add('bow',t+off,H[c][0]+12,.75,vol)
            if 16<=i<24:
                marching(s,i,.63)
    s.melody('piano',0,THEME,.94)
    s.melody('horn',8,THEME,.88,-12)
    s.melody('strings',16,ANSWER,.87)
    s.melody('horn',16,ANSWER,.73,-12)
    s.melody('piano',24,THEME[:-5],.76)
    s.melody('harp',28,[(2,69,2),(4,67,2.8),(7,65,1.7),(9,62,2.5),(12,64,3)],.46)
    s.hit('crash',32,.16,1)
    s.hit('crash',64,.31)
    s.render('menu',-18,.46)

    s = Score(100,24,5,True)
    for i,c in enumerate('dsbgdgsA'+'dbfcgbeA'+'dscbgbaA'):
        t=4*i
        lo,fi,mi,hi = H[c]
        cushion(s,i,c,.34,8<=i<16)
        for k in (0,1.5,3):
            s.add('sub',t+k,lo,.66,.61 if not k else .32)
            s.add('bow',t+k,lo+12,.72,.49 if not k else .33)
        for k in (0,.75,1.5,2.5,3.5):
            s.hit('tick',t+k,.22)
        if i%2==0:
            s.hit('drum',t,.37,1)
            s.add('chime',t+2.5,fi+24,1.8,.36,pan=.37)
        if 5 <= i < 20:
            s.add('harp',t+.5,mi+12,1.88,.32)
            s.add('harp',t+1.75,hi,1.5,.26)
            s.hit('snare',t+3,.19,2)
    s.melody('celli',8,THEME,.66,-12)
    s.render('briefing',-19,.27)

def marching(s, i, level):
    t=4*i
    for off,gain in [(1,.72),(2.75,.26),(3,.84),(3.75,.19)]:
        s.hit('snare',t+off,gain*level, (i+int(off))%2+(2 if gain<.5 else 0))
    if i%4==3:
        for off in (2,2.25,2.5,3.25,3.5):
            s.hit('snare',t+off,.38*level,int(off*4)%2+2)
    for k in range(8):
        s.hit('tick',t+k*.5,level*(.37 if k%2 else .17))


# All four adaptive stems use the same 96 bars. Absence of combat changes
# orchestration, not transport. A new chapter can enter on any 16-bar boundary.
FIELD = ('dsbgdsca' + HOME + 'gcdbgbcA' + 'fbcdgFBA' +
         'dmBhdmgA' + 'dbsgbcaA' + 'bbcfggda' + 'gacdbgeA' +
         'ddbbffcc' + RISE + 'gdbcdssc' + HOME)
assert len(FIELD)==96


def campaign():
    base = Score(100,96,13,True)
    for i,c in enumerate(FIELD):
        lo,fi,mi,hi=H[c]
        t=i*4
        j=i%16
        sect=i//16
        cushion(base,i,c,.43 if j in (7,15) else .55, sect in (1,3,5) and j<12)
        if sect in (0,2,4):
            base.add('harp',t+1.5,mi+12,1.8,.295)
            if i%4==0:
                base.add('piano',t+.08,lo,3.4,.63)
                base.add('chime',t+2.5,hi+12,2,.25,pan=-.4)
            if i%4==2:
                base.add('piano',t+3,fi+12,1.8,.37)
        elif j < 8:
            arpeggio(base,i,c,.362, 'harp' if sect==3 else 'piano',j%4==3)
        else:
            base.add('piano',t+.1,lo+12,2.77,.4)
            base.add('harp',t+2.5,mi,1.8,.34)
        if j<14:
            for k in (0,1.5,3):
                base.add('sub',t+k,lo,.81,.37 if k==0 else .175)
        if j%4==0:
            base.hit('bass',t,.35,1)
        if sect in (0,3) and j<12:
            for k in (0,2.5,3):
                base.hit('tick',t+k,.124)
    base.melody('piano',8,THEME,.64)
    base.melody('horn',24,ANSWER,.51,-12)
    base.melody('celli',32,[(0,50,4.9),(6,51,1.32),(8,53,2.63),(12,55,3.68),
                                  (16,57,2.75),(19,55,1.65),(22,51,1.64),(24,50,4),(28,49,3)],.62)
    base.melody('piano',64,[(0,74,1),(1.5,69,2.5),(5,65,2),(8,62,3.4),
                              (14,60,3),(17,57,2),(20,65,4),(24,64,3),(27,60,3)],.57)
    base.melody('harp',72,ANSWER,.46)
    base.melody('piano',88,THEME,.65)
    base.render('watch',-19.6,.42)

    line = Score(100,96,123,True)
    for i,c in enumerate(FIELD):
        t=i*4
        lo,fi,mi,hi=H[c]
        j=i%8
        pat=i//8%3
        # Off-beat engine, string downbeats and variations at the end of each phrase.
        pattern = [[0,.5,1.5,2.5,3,3.5],[0,.75,1.5,2,2.5,3.5],[0,1,1.5,2.5,3,3.75]][pat]
        notes=[lo,lo+12,fi,lo,lo+12,fi] if i%2==0 else [lo,fi,lo,lo+12,fi,lo]
        for k,pitch in enumerate(notes):
            if j==7 and k>=3:
                break
            off=pattern[k]
            level=[1,.54,.84,.74,.67,.51][k]
            line.add('bow',t+off,pitch,.58,.64*level)
            line.add('motor',t+off,lo if k!=4 else fi,.28,.46*level)
        for at in ([0,2.5] if j<6 else [0,1.5,2,3.25]):
            line.hit('kick',t+at,.69)
            line.hit('drum',t+at,.68,(i+int(at))%2)
        for at in (1,3):
            line.hit('snare',t+at,.41 if j!=7 else .27,2+i%2)
        for k in range(8):
            line.hit('tick',t+k*.5,.33 if k%2 else .14,pan=.32 if k<4 else -.34)
        if j in (2,6):
            line.hit('metal',t+2.49,.089)
        if j==7:
            for k in range(4):
                line.hit('snare',t+3+k*.25,.22+.08*k,2+k%2)
        if i%4==0:
            line.hit('bass',t,.62)
        if i%16==0:
            line.hit('crash',t,.23,1)
    line.render('engage',-19,.235)

    heavy = Score(100,96,46,True)
    for i,c in enumerate(FIELD):
        t=i*4
        lo,fi,mi,hi=H[c]
        j=i%8
        section=i//8%3
        marching(heavy,i,.78 if j<6 else .95)
        for at in [[0,1.5,3],[0,.75,2,2.5],[0,2.5,3.5]][section]:
            heavy.hit('bass',t+at,.72 if at==0 else .44,0 if at==0 else 1)
            heavy.hit('drum',t+at,.72)
            heavy.add('brass',t+at,lo,1.29,.86 if at==0 else .52)
            heavy.add('brass',t+at+.02,fi,1,.48 if at==0 else .36,pan=-.17)
        for k in range(8):
            if j==7 and 3<=k<=5:
                continue
            pitch=[lo+24,fi+24,mi+12,fi+24,hi,fi+24,mi+12,fi+24][k]
            if section==2 and k%2==1:
                pitch-=12
            heavy.add('spic',t+k*.5,pitch,.72,.64 if k in (0,3,6) else .38)
        if j==0:
            heavy.hit('crash',t,.38)
        if j in (3,7):
            for at,lev in [(2,.55),(3,.8),(3.5,.63)]:
                heavy.hit('drum',t+at,lev,1)
    heavy.render('assault',-19,.31)

    summit = Score(100,96,55,True)
    for i,c in enumerate(FIELD):
        lo,fi,mi,hi=H[c]
        t=i*4
        j=i%8
        summit.add('strings',t,hi+12 if hi<61 else hi,3.7,.44)
        if i//8 not in (1,3,4,8,9,11):
            summit.add('horn',t,lo+12,2.55,.78)
            summit.add('horn',t+2.55,fi+12,1.36,.64)
            summit.add('strings',t+1,mi+12,2.68,.79)
        for at,vol in [(0,.68),(1.5,.31),(3,.52)]:
            summit.add('brass',t+at,lo+12,.72,vol)
            summit.hit('drum',t+at,vol)
        if j==0:
            summit.hit('crash',t,.36)
        if j==6 and i%16==14:
            summit.hit('roll',t,.18)
    for i,phrase in [(8,THEME),(24,ANSWER),(72,ANSWER),(88,THEME)]:
        summit.melody('horn',i,phrase,.94,-12)
        summit.melody('strings',i,phrase,.68)
    for i in [32,64]:
        summit.melody('strings',i,[(0,74,3.65),(4,72,2),(6,69,1.74),(8,70,3.56),
                                   (12,67,3.72),(16,69,3.73),(20,65,3.5),(24,64,2.8),(27,62,.8),(28,64,3)],.83)
        for j in range(8):
            summit.add('horn',i*4+j*4,H[FIELD[i+j]][0]+12,3.64,.93)
    summit.render('summit',-19.3,.38)


def resolutions():
    won=Score(96,5,19)
    for i,c in enumerate('bfcsD'):
        cushion(won,i,c,.56,True)
        if i in (0,2,4):
            won.hit('bass',4*i,.67)
            won.hit('crash',4*i,.28,i%2)
        if i<4:
            marching(won,i,.57)
    won.melody('horn',0,[(0,50,1.35),(1.5,57,.46),(2,60,1.56),(4,57,1.54),
                         (6,60,1.91),(8,64,2.56),(11,60,.78),(12,55,3.02),(16,54,3.22)],.81)
    won.melody('strings',0,[(0,62,3.45),(4,65,3.68),(8,67,2.51),(11,72,1),(12,69,6.1)],.66)
    won.render('victory',-17.9,.49,2.2)

    lost=Score(72,4,20)
    for i,c in enumerate('bgsd'):
        cushion(lost,i,c,.44,False)
    lost.hit('bass',0,.61,1)
    lost.melody('piano',0,[(0,69,1.18),(1.5,65,.49,.62),(2,62,3.75),(5,58,2.13),
                           (7,55,1.45),(9,57,2.47),(12,50,3.68)],.72)
    lost.melody('celli',0,[(0,53,3.7),(4,50,3.73),(8,43,3.83),(12,38,3)],.6)
    lost.render('defeat',-19,.52,2.7)

    # 80 BPM = one bar every three seconds. The last port reply is left dry.
    s=Score(80,48,21)
    for i,c in enumerate('dsbgdsca'+'dmbghdsA'+'dbgcdbsA'+HOME+RISE+'bgcD'):
        if i==0:
            continue
        t=i*4
        lo,fi,mi,hi=H[c]
        strength=.42 if i<17 else .52 if i<34 else .64
        cushion(s,i,c,strength, 10<=i<17 or 24<=i<44)
        if i<17:
            if i%2==0:
                s.add('piano',t,lo+12,2.3,.49)
                s.add('piano',t+2.5,hi,1.48,.31)
            if 6<=i<15:
                s.hit('bass',t,.44,1)
                s.add('motor',t+1.5,lo,1.23,.26)
                s.add('bow',t+2.5,lo+12,1.3,.39)
        else:
            arpeggio(s,i,c,.4,'piano' if i<32 else 'harp', i<22 or i>=40)
            if 32<=i<41:
                for k in (0,1.5,2.5):
                    s.add('bow',t+k,lo+12,.73,.48)
                s.hit('drum',t,.46,1)
        if i in (18,32,36):
            s.hit('crash',t,.22,1)
    s.melody('piano',3,[(0,62,2.4),(3,69,1.5),(6,65,2.2),(9,62,2.4)],.62)
    s.melody('celli',17,[(0,50,3),(4,53,1.5),(6,50,1.8),(8,46,2.9),
                         (12,48,3),(16,50,2.3),(19,53,.96),(20,57,3.44)],.67)
    s.melody('piano',24,THEME,.75)
    s.melody('strings',32,ANSWER,.68)
    s.melody('horn',32,ANSWER,.55,-12)
    s.melody('piano',40,[(0,62,1.64),(2,65,1.83),(4,67,2.74),(8,64,3.53),
                         (12,62,3.78),(12.17,66,3.8),(12.39,69,3.7)],.74)
    fade(s.y[:SR*135],.1,5)
    s.y[SR*135:]=0
    s.render('epilogue',-19.2,.42)

    s=Score(88,5,22)
    for i,c in enumerate('dbgcD'):
        cushion(s,i,c,.53,i<4)
        s.add('piano',i*4,H[c][0],3.46,.46)
    s.melody('piano',0,THEME[:8],.78)
    s.melody('horn',0,[(0,50,3.2),(4,53,2.6),(7,50,2.75),(11,55,2.12),(14,52,1.8),(16,50,2.71)],.67)
    for offset,note in enumerate([62,69,76,74]):
        s.add('chime',14.6+offset*.37,note,2,.44)
    s.melody('piano',0,[(10,70,1.6),(12,67,2.81),(15,64,.89),(16,62,3.88)],.74)
    s.render('credits',-18.5,.5,2)


def preview():
    def read(name, length, start=0):
        result = subprocess.check_output([ffmpeg(),'-v','error','-i',str(OUT/(name+'.ogg')),
            '-ss',str(start),'-t',str(length),'-ar',str(SR),'-ac','2','-f','f32le','pipe:1'])
        out = np.zeros((round(length*SR),2),'f')
        decoded=np.frombuffer(result,dtype='<f4').reshape(-1,2)
        out[:len(decoded)]=decoded[:len(out)]
        return out
    mix = np.zeros((132*SR,2),'f')
    for name, at, start, length in [
            ('j1',0,0,2.45),('menu',2.5,0,17.5),('briefing',20,12,10),
            ('victory',78,0,12),('defeat',90,0,11),('epilogue',101,101,17),('credits',118,0,14)]:
        piece=fade(read(name,length,start),.02 if start==0 else .61,.69)
        mix[int(at*SR):int(at*SR)+len(piece)] = piece
    t=np.arange(48*SR)[:,None]/SR
    def ramp(at, duration=2):
        return (.5-.5*np.cos(np.pi*np.clip((t-at)/duration,0,1))).astype('f')
    battle=read('watch',48,4.8)*(.99-.42*ramp(9))
    battle+=read('engage',48,4.8)*.83*ramp(8)
    battle+=read('assault',48,4.8)*.74*ramp(19)
    battle+=read('summit',48,4.8)*.77*ramp(30)
    mix[30*SR:78*SR]=fade(battle,.7,2)
    REVIEW.mkdir(parents=True,exist_ok=True)
    wavfile.write(REVIEW/'music.wav', SR, np.rint(30100*np.tanh(mix*1.41)).astype('<i2'))


if __name__ == '__main__':
    import warnings
    warnings.simplefilter('ignore',wavfile.WavFileWarning)
    prepare()
    OUT.mkdir(parents=True,exist_ok=True)
    titles()
    campaign()
    resolutions()
    preview()
