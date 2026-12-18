"""Offline sound design for the six campaign maps. No outside sample downloads."""
from pathlib import Path
from functools import lru_cache
import numpy as np
from scipy import signal
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / 'art/source'
OUT = ART / 'scene-audio/packed'
REVIEW = ROOT / 'game/exports/review'
SR = 32000
rng = np.random.default_rng(17036)
bank = {}
loops = set()


def times(sec):
    return np.arange(round(sec*SR)) / SR


def peak(x):
    return x / max(np.max(np.abs(x)), 1e-10)


def band(x, lo, hi):
    return signal.sosfilt(signal.butter(3, [lo, hi], fs=SR, btype='band', output='sos'), x)


def noise(t, lo, hi):
    x = band(rng.standard_normal(len(t)+2048), lo, hi)[2048:]
    return x / (3*np.std(x))


def osc(t, hz):
    phase = t*hz if np.isscalar(hz) else np.cumsum(hz)/SR
    return np.sin(2*np.pi*phase)


def envelope(t, attack, release):
    def smooth(u):
        u = np.clip(u, 0, 1)
        return u*u*(3-2*u)
    return smooth(t/attack)*smooth((t[-1]-t)/release)


def mix(x, at, y, gain=1):
    i = round(at*SR)
    n = min(len(y), len(x)-i)
    if n > 0:
        x[i:i+n] += gain*y[:n]


@lru_cache(None)
def sample(name, speed=1.0):
    for folder in ('battle-audio', 'command-audio'):
        path = ART/folder/'packed'/(name+'.wav')
        if path.is_file():
            sr, y = wavfile.read(path)
            assert sr == SR and y.ndim == 1
            return peak(signal.resample_poly(y.astype(float), 100, round(speed*100)))
    raise FileNotFoundError(name)


def save(name, y, loop=False):
    y = band(y, 36, 14100)
    if loop:
        # Keep both waveform and slope continuous through the wrap point.
        n = round(.75*SR)
        u = np.linspace(0, np.pi/2, n)
        y[:n] = y[-n:]*np.cos(u) + y[:n]*np.sin(u)
        y = y[:-n]
        loops.add(name)
        y *= min(.83/np.max(abs(y)), .135/np.std(y))
    else:
        y = .79*peak(y*envelope(np.arange(len(y))/SR, .003, .04))
    bank[name] = y
    wavfile.write(OUT/(name+'.wav'), SR, np.rint(y*32767).astype('<i2'))


def ring(sec, modes, decay):
    t = times(sec)
    return sum(g*osc(t, f)*np.exp(-t*(1+i*.18)/decay)
               for i, (f, g) in enumerate(modes)) * envelope(t, .003, .05)


def landscape():
    t = times(13.75)
    water = noise(t, 62, 340)*.42 + noise(t, 390, 2200)*.18
    foam = noise(t, 1750, 7300)
    for start, size in [(-1, .63), (3.6, 1), (8.25, .8), (12.7, .58)]:
        d = t-start
        swell = np.exp(-((d-.8)/np.where(d < .8, .86, 1.65))**2)
        water += size*(swell*(1.8*noise(t, 68, 600)+noise(t, 580, 2600))
                       + .83*foam*np.exp(-((d-1.55)/1.52)**2))
    save('surf', water, True)
    current = noise(t, 90, 610) + .77*noise(t, 550, 3100) + .34*foam
    for _ in range(630):
        a = times(rng.uniform(.018, .115))
        hz = rng.uniform(330, 2800)
        mix(current, rng.uniform(0, 13.7), osc(a, hz*(1+.5*a/a[-1]))*np.exp(-a*65)*
            envelope(a, .003, .005), rng.uniform(.08, .48))
    save('river', current*(.85+.1*osc(t,.42)+.06*osc(t,.78)), True)
    gust = .51+.22*osc(t,.139)+.17*osc(t,.26)+.095*osc(t,.523)
    air = noise(t, 64, 320)*(.53+gust) + noise(t, 370, 1360)*gust**2
    air += .12*noise(t, 1600, 4200)*gust + .18*noise(t, 480, 542)*gust
    air += .04*osc(t, 265+34*gust+2*osc(t, 1.6))*gust**3
    save('wind', air, True)


def horn(name, notes, pulses):
    y = np.zeros_like(times(pulses[-1][0]+pulses[-1][1]+1.48))
    for start, duration in pulses:
        for hz in notes:
            t = times(duration)
            pitch = hz*(1-.041*np.exp(-t*19)+.002*osc(t, 4.5)-.018*np.exp(18*(t-duration)))
            tone = sum(osc(t, pitch*n)*v for n, v in enumerate([0,1,.67,.35,.22,.14,.065,.04]))
            tone += .11*noise(t, 400, 3800)
            mix(y, start+rng.uniform(0,.042), tone*envelope(t, .103, .134))
    dry = y.copy()
    for i in range(20):
        mix(y, .106+i*.064+rng.uniform(0,.016), band(dry, 80, 1650), .16*np.exp(-i/6.1))
    save(name, y)


def machinery():
    t = times(8.75)
    def rpm(hz):
        return sum(g*osc(t, hz*k) for k,g in [(2,.3),(3,.44),(4,.22),(7,.084),(11,.034)])
    prop = 27+1.15*osc(t,.242)+.67*osc(t,.39)
    save('vessel', rpm(prop)+noise(t, 70, 490)+
         noise(t, 600, 3700)*(.38+.125*osc(t, 4.4)), True)
    engine = rpm(32+1.8*osc(t,.294)+3*osc(t,.13))*.45 + .43*noise(t, 65, 550)
    for i, speed in enumerate([.84, .92, 1.02, .77]):
        mix(engine, 2*i, sample('wheels', speed), .51)
    save('column', engine, True)
    crane = noise(t, 88, 430)*.41+noise(t, 820, 2700)*.13
    for at, hz in [(0, 74), (3.2, 83), (6.6, 66)]:
        s = times(2.45)
        motion = envelope(s, .65, .5)
        lift = (hz-9)+motion*(hz*.57)
        mix(crane, at, motion*(.47*osc(s,lift)+.13*osc(s,3*lift)+
            .085*osc(s,7*lift)+noise(s,260,980)*.5))
        for j in range(16):
            mix(crane, at+.21+j*.12, sample('metal', rng.uniform(.7,1.3)), rng.uniform(.08,.26))
    save('hoist', crane, True)
    yard = noise(t, 70, 400)*.51+noise(t, 450, 2500)*.2+rpm(29+.18*osc(t,.48))*.33
    for i in range(21):
        mix(yard, rng.uniform(0,8.6), sample(rng.choice(['load','turret','metal']), rng.uniform(.48,.98)), .34)
    save('yard', yard, True)
    build = noise(t, 104, 490)*.3
    for i, speed in [(0,.91),(3,1.16),(6,1.03)]:
        mix(build, i, sample('drill', speed), .28)
        a = times(1.41)
        mix(build, i+.34, noise(a, 1300, 7200)*envelope(a,.07,.28)*
            (.5+.35*osc(a, 96)+.23*osc(a,13)), .48)
        for j in range(3):
            mix(build, i+1.5+j*.36, sample('metal', rng.uniform(.6,1.17)), .73-j*.12)
    save('construction', build, True)
    wheels = noise(t, 50, 315) + noise(t, 720, 2300)*.25 + rpm(23.88)*.6
    for i in range(8):
        for j in (0,.176,.62,.79):
            strength = rng.uniform(.7,1.3)
            at = .04+i*1.07+j
            mix(wheels, at, ring(.38, [(68,.76),(176,.5),(809,.18)], .083), strength)
            mix(wheels, at, sample('load', rng.uniform(.48,.76)), strength*.54)
    save('rail', wheels, True)
    clock = .28*osc(t,100)+.052*osc(t,200)+noise(t,110,650)+.26*noise(t,1200,3900)
    for i in range(19):
        at = rng.uniform(.18,8.7)
        mix(clock, at, sample('click',rng.uniform(.6,1.06)), .47)
    save('rack', clock, True)
    save('jamming', (noise(t, 550, 3300)+.05*osc(t,960+98*osc(t,.81))) *
         (.57+.22*osc(t,6)+.16*osc(t,17))*(.42+.31*osc(t,.46)+.25*osc(t,1.38)), True)

def impacts():
    def layer(name, duration, parts):
        t = times(duration)
        y = np.zeros_like(t)
        for at, sound, level in parts:
            mix(y, at, sound, level)
        save(name, y)

    def air(sec, lo, hi):
        t = times(sec)
        return noise(t,lo,hi)*envelope(t,.045,sec*.92)

    box = ring(.84, [(74,.82),(132,.48),(272,.3),(414,.14)], .158)
    steel = ring(1.3, [(93,.63),(204,.42),(503,.24),(1011,.08)], .26)
    bell = ring(1.84, [(662,.46),(1013,.71),(1425,.23),(2480,.14)], .52)
    layer('cargo', 1.04, [(0, sample('cloth',.62),.54),(.143,box,1),(.146,sample('stone',.72),.58),
                         (.196,sample('metal',.61),.58),(.348,sample('load',.8),.41)])
    layer('ramp', 1.53, [(0,sample('turret',.5),.34),(.13, air(.87,350,4800),.43),
                         (.43,sample('load',.47),.82),(.49,steel,1),(.55,box,.82),(.76,sample('metal',.8),.58)])
    layer('berth', 1.86, [(0,air(1.76,240,5200),.84),(.155,box,1.2),(.219,sample('turret',.56),.41),
                          (.36,sample('metal',.46),.38),(.641,sample('metal',.68),.31),(.86,box,.38)])
    layer('deck', .89, [(0,box,1),(.035,sample('load',.62),.38),
                        (.234,box,.85),(.265,sample('metal',.65),.32),(.281,steel,.3)])
    layer('points', 1.16, [(0,sample('turret',.83),.63),(.24,sample('load',.63),.8),
                           (.29,steel,.83),(.381,sample('metal',.69),.68),(.46,steel,.38)])
    layer('crossing', 2.81, [(at,bell,.88**i) for i,at in enumerate([0,.56,1.12,1.68])])
    t = times(2.04)
    squeal = osc(t, 1220-158*t+23*osc(t,7))+.5*osc(t, 1655-245*t+16*osc(t,11))
    layer('braking', 2.54, [(0, squeal*envelope(t,.41,1.3)*(.76+.21*osc(t,14)),.144),
                           (.06,air(2.05,190,1100),.82),(.61,air(1.36,1800,6800),.86),
                           (1.32,steel,.64),(1.46,sample('load',.48),.79),(1.62,box,.65)])
    layer('dispatch', 1.77, [(0,sample('start',.76),.71),(.43,air(.57,650,5800),.58),
                            (.57,box,.54),(.76,sample('start',.92),.63),(.94,sample('load',.58),.42)])
    layer('outrigger', 1.84, [(0,sample('load',.72),.67),(.19,air(1.2,440,3200),.57),
                              (.26,sample('turret',.54),.6),(.94,steel,.93),
                              (.96,sample('metal',.5),.92),(1.24,box,.74)])
    layer('bolts', 1.1, [(0,sample('load',.71),.65),(.14,steel,.65),
                         (.27,sample('metal',.5),.75),(.38,steel,.43),(.51,sample('load',1.3),.37)])
    t = times(.85)
    crinkle = (noise(t,1050,4600)+.56*noise(t,3300,8100))*(.57+.3*osc(t,42)+.15*osc(t,118))
    rustle = sum(g*np.exp(-((t-at)/width)**2) for at,width,g in
                 [(.13,.09,.78),(.265,.038,.62),(.42,.086,1),(.61,.062,.48)])
    save('papers', crinkle*rustle+.42*noise(t,330,960)*envelope(t,.18,.59))
    # Distant bridge crossfire, stripped of the close dry muzzle transients.
    layer('farfire', 2.66, [(at,band(sample(src, rate),85,1210),gain) for at,src,rate,gain in
        [(0,'burst0',.9,.7),(.28,'rifle1',.74,.59),(.62,'tank',.89,.76),(.96,'burst1',.98,.46),
         (1.3,'shell0',.86,.92),(1.77,'burst2',.79,.31)]])
    layer('aftershock', 3.53, [(0,air(3.5,42,138),1),(.39,air(2.86,125,570),.56),
          (.98,sample('metal',.37),.34),(1.39,sample('stone',.39),.58),(2.06,sample('load',.6),.34)])
    horn('foggy', [102,152.5], [(0, 1.93)])
    horn('whistle', [248,311,370,443], [(0,.37),(.65,1.36)])


def radio():
    t = times(1.33)
    x = noise(t,520,3800)
    buzz = x*(.76+.24*osc(t,38))
    y = buzz*np.interp(t, [0,.25,.27,.31,.34,.59,.77,.8,1.33],[.75,.6,0,.04,1,.5,.44,0,0])
    y += .45*osc(t,910-520*t)*envelope(t,.028,1.1)*(t<.52)*np.clip((.52-t)*70,0,1)
    mix(y,.794,sample('load',.88),.44)
    save('cutout', y)
    for name, notes in [('patch',[1140,1430]),('unlock',[740,988,1480]),
                        ('broken',[930,621]),('standdown',[825,621,415])]:
        y = buzz*envelope(t,.031,1.26)*.62
        mix(y,0,sample('click',.83),.92)
        for i,hz in enumerate(notes):
            a = times(.3 if name!='standdown' else .51)
            mix(y, .092+i*(.103 if name!='standdown' else .24),
                (osc(a,hz)+.12*osc(a,hz*2))*envelope(a,.016,a[-1]*.89), .42)
        if name=='broken':
            mix(y,.26,buzz*envelope(t,.04,1.2),.72)
        save(name, y[:round(SR*({'patch':.52,'unlock':.86,'broken':.76}.get(name,1.31)))])
    y = np.zeros_like(times(2.59))
    for at in (0, .82):
        a = times(.64)
        mix(y,at, (osc(a,450+205*envelope(a,.22,.38))+.22*osc(a,769))*envelope(a,.09,.31), .57)
    mix(y,.46,band(sample('tracks',.82),65,600),.35)
    save('reinforce', y*envelope(times(2.59),.012,.79))


def demo():
    # Ten seconds per chapter, deliberately condensed for review.
    score = [
        [('surf',0,10,.52),('foggy',.24,.32),('hoist',1.2,3.5,.29),('cargo',2.72,.6),
         ('cutout',3.9,.31),('vessel',4.8,8.47,.49),('berth',7.41,.68),('ramp',8.39,.59)],
        [('river',0,10,.48),('farfire',.85,.36),('column',3.1,9.95,.51),
         ('deck',4.01,.52),('deck',4.97,.39),('deck',6.46,.48),('deck',7.72,.34)],
        [('crossing',.08,.24),('papers',2.09,.56),('dispatch',2.8,.53),('outrigger',3.93,.54),
         ('whistle',5.4,.36),('rail',5.9,10,.57)],
        [('wind',0,10,.41),('rack',.4,8.54,.26),('unlock',1.05,.36),('broken',3.38,.29),
         ('patch',4.88,.43),('reinforce',6.11,.32),('unlock',8.86,.41)],
        [('yard',0,10,.35),('braking',.08,.49),('points',2.21,.47),('hoist',3.05,6.24,.38),
         ('cargo',4.3,.57),('cargo',5.53,.42),('dispatch',6.46,.51),('column',6.91,10,.56)],
        [('wind',0,10,.27),('column',0,1.73,.43),('cargo',1.26,.51),('construction',1.88,4,.36),
         ('bolts',3.22,.54),('aftershock',4.1,.58),('jamming',4.8,6.13,.31),('patch',5.97,.44),
         ('standdown',6.72,.31),('surf',7.08,10,.47),('foggy',7.52,.31)]
    ]
    out = np.zeros((60*SR,2))
    for scene, cues in enumerate(score):
        for i,(name, at, *args) in enumerate(cues):
            level = args[-1]
            clip = bank[name]
            if name in loops:
                size = round((args[0]-at)*SR)
                clip = np.resize(clip, size)*envelope(np.arange(size)/SR,.32,.58)
            pan = .5 if name in loops else .5+(-1)**i*.12
            for ch, weight in enumerate([1-pan,pan]):
                mix(out[:,ch], scene*10+at, clip, np.sqrt(weight)*level)
    REVIEW.mkdir(parents=True, exist_ok=True)
    wavfile.write(REVIEW/'scene-audio.wav',SR,np.rint(peak(out)*29600).astype('<i2'))


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    landscape()
    machinery()
    impacts()
    radio()
    demo()
    print(len(bank), 'clips including', len(loops), 'loops')
    print(' '.join(sorted(bank)))
