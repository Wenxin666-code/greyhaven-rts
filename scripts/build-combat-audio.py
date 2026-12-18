"""Rebuild battle WAVs and the audition reel. Requires Python, numpy, scipy and ffmpeg."""
from pathlib import Path
from hashlib import sha256
from urllib.request import urlopen
from subprocess import check_output
import os
import numpy as np
from scipy.io.wavfile import write
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / ".cache/first-audio"
OUTPUT = ROOT / "art/source/battle-audio/packed"
DEMO = ROOT / "game/exports/review"
RATE = 32000
for folder in [CACHE, OUTPUT, DEMO]:
    folder.mkdir(parents=True, exist_ok=True)

# See art/source/battle-audio/README.md. The game never downloads anything.
def source(name, url, checksum):
    path = CACHE / name
    if not path.exists():
        if not url.startswith("https://"):
            url = "https://opengameart.org/sites/default/files/" + url
        with urlopen(url, timeout=35) as response:
            path.write_bytes(response.read())
    if sha256(path.read_bytes()).hexdigest() != checksum.lower():
        raise ValueError(f"Changed source: {path}. Re-check license and content before replacing.")
    data = check_output([os.getenv("GREYHAVEN_FFMPEG", "ffmpeg"), "-v", "error", "-i", str(path),
                         "-ar", str(RATE), "-ac", "1", "-f", "f32le", "-"])
    return np.frombuffer(data, "<f4").astype(float)


light = source("22.wav", "22%20Magnum.wav", "132A491A1E52C30042CAC867FF461FC895C1A31B5420DFFF24F5AF0F2185D5CC")
heavy = source("black.wav", "Black%20Powder.wav", "495EADF1C1E41A1264FF75F08A58DE9004B3F9792391A174D70FC5C796C41744")
armor = source("tank.mp3", "https://cdn.freesound.org/previews/187/187676_71257-hq.mp3", "0C5F0CA99703FA78FF6E56FE3F180B9CAAB932EC9C22D9247789E0C90DF39E00")
engine = source("engine.wav", "loop_0.wav", "69D74B106509037CE547429E4C3F9AE906B0FFFE88D0BB8B3B5A8B0CFC239048")
click = source("clink2.wav", "clink2.wav", "ECBF5A221F2AFF32376B8584EEA875D0B7D9963D22F6C16E237F5E7B63F51DC2")
clang = source("bong1.wav", "bong1.wav", "A6558D186F2843AEFA212D567963B0AD79A6F78614BCF650F519620FC1549A6D")
thud = source("thud2.wav", "thud2.wav", "5FB5C1B37A95CB6716D0BB529A0B9FE1AE9F3E2228B8F30C5C3DCBB1B570A3AF")
rattle = source("mechanical_explosion.wav", "mechanical_explosion.wav", "13E9F713BD0D5921B223B01D29D68BB7625A1A1FBF1894AF35EBFD5EF72C8632")
rubble = source("cannon.ogg", "cannon_hit_0.ogg", "FD116464DDA58E5C94436D17F0E76437B475B5F773603D4AAF8FA21C5F2D3B9E")

rng = np.random.default_rng(241206)
bank = {}


def frames(seconds):
    return int(round(seconds * RATE))


def filt(x, low, high):
    return sosfilt(butter(2, (low, high), "bandpass", fs=RATE, output="sos"), x)


def peak(x):
    return x / max(.00001, abs(x).max())


def sample(x, start=0, length=2, rate=1, low=42, high=12400):
    y = x[frames(start):frames(start+length)]
    y = np.interp(np.arange(0, len(y), rate), np.arange(len(y)), y)
    return peak(filt(y, low, high))


def put(y, at, x, gain):
    a = frames(at)
    n = min(len(y) - a, len(x))
    if n > 0:
        y[a:a+n] += gain * x[:n]


def layer(length, *parts):
    y = np.zeros(frames(length))
    for p in parts:
        put(y, *p)
    return y


def timeline(length):
    return np.arange(frames(length)) / RATE


def rush(length, low, high, decay=0, attack=.002):
    t = timeline(length)
    x = filt(rng.normal(size=len(t)), low, high)
    return peak(x * np.minimum(1, t/attack) * np.exp(-t*decay) * np.minimum(1, (length-t)/.03))


def resonance(length, base, sweep, decay):
    t = timeline(length)
    phase = 2*np.pi*(base*t + sweep*.039*(1-np.exp(-t/.039)))
    return (np.sin(phase) + .19*np.sin(2.03*phase)) * np.exp(-t*decay) * np.minimum(1,t/.004)


def save(key, x, tail=.06, loop=False):
    x = filt(x, 32, 13900)
    if loop:
        cross = frames(.27)
        fade = np.linspace(0, np.pi/2, cross)
        x[-cross:] = x[-cross:]*np.cos(fade) + x[:cross]*np.sin(fade)
        x = x[cross:]
    else:
        x[:12] *= np.linspace(0,1,12)
        n = min(frames(tail), len(x)//2)
        x[-n:] *= np.linspace(1,0,n)**2
    # Leave headroom, even for destructive transients.
    x = .84 * peak(np.tanh(1.6*peak(x)))
    bank[key] = x
    write(OUTPUT / (key+".wav"), RATE, np.round(x*32767).astype("<i2"))


def dirt(length, density, rate):
    y = np.zeros(frames(length))
    for _ in range(density):
        start = rng.uniform(.01, length)
        put(y, start, sample(thud, .032, .095, rate*rng.uniform(.5,1.8), 110, 4500),
            rng.uniform(.13,.9) * (1-start/length))
    return peak(y)


def rumble(length, bass):
    return layer(length, (0, resonance(.84, bass, 84, 7), .57),
                 (.008, rush(length, 38, 168, 5/length), 1.05),
                 (0, rush(length, 110, 1260, 9/length), .63),
                 (.029, rush(length, 75, 420, 4.5/length, .115), .58))


# Separate takes from each recording. Bursts are one sample so acceleration
# never turns automatic fire into a single clipped transient.
snaps = [sample(light, s-.002, .435, 1.02) for s in (.236, .938, 1.660)]
booms = [sample(heavy, s-.002, .49, .94) for s in (.148, .840, 1.555, 2.263, 2.945)]
latch = sample(click, .038, .2, .73)
bolt = sample(thud, .03, .5, .79)
for i in range(3):
    save("rifle"+str(i), layer(.47, (0, snaps[i], 1), (.006, booms[i], .57),
                              (.01, resonance(.16, 145, 160, 33), .24), (.055, latch, .09)))
    burst = layer(.57, *[(t, sample(snaps[(i+j)%3], 0, .264, .91+.05*j), 1-j*.105)
                          for j,t in enumerate([0, .076, .15])])
    save("burst"+str(i), burst + layer(.57, (0, booms[i], .56), (.08, booms[i+1], .43)))
save("bunker", layer(.68, (0, sample(bank["burst2"], rate=.9, high=4600), .98),
                     (.022, sample(bank["burst0"], rate=.87, high=1800), .39)))
save("sniper", layer(1.09, (0, snaps[2], 1.33), (.006, sample(booms[3],rate=.67), .89),
                    (.123, sample(booms[1], rate=.83, high=2700), .32), (.51, bolt, .115), (.63, latch, .08)))

for name, speed, seconds, hz in (("tank", .73, 1.01, 79), ("arty", .54, 1.46, 62), ("grand", .36, 2.34, 48)):
    y = layer(seconds, (0, sample(booms[0], rate=speed), 1.15), (.004, snaps[0], .56),
              (.012, rumble(seconds, hz), 1.12), (.044, sample(rattle,0,.34,speed), .22),
              (.123, sample(booms[3],rate=speed*.86,high=2350), .46))
    if name != "tank":
        put(y, .19, rush(.34, 420, 2500, 5, .033), .17)
        put(y, .282, sample(booms[1], rate=.49, high=950), .32)
    if name == "grand":
        put(y, .48, rumble(1.8, 42), .63)
        put(y, 1.04, sample(thud,.03,.55,.51), .26)
        put(y, 1.21, latch, .14)
    save(name, y, .21)
save("load", layer(.33, (0,bolt,.75),(.115,latch,.48),(.14,bolt,.6)))
save("turret", layer(.48, (0,rush(.42, 85, 630, 2, .058),.62),
                    (.013,sample(armor,.9,.28,.82,120,1600),.74),(.313,bolt,.36)))
save("rocket", layer(.55,(0,snaps[0],.48),(.003,rumble(.38,117),.51),
                    (.012,rush(.49,400,5400,6,.024),1),(.046,rush(.45,90,900,7),.63)))
save("missile", layer(.87,(0,booms[2],.73),(.02,rush(.75,125,1830,4,.059),1),
                     (.017,rush(.69,900,6500,5,.062),.63),(.03,resonance(.5,97,47,8),.32)))
save("flame", layer(.81,(0,bolt,.37),(.015,rush(.77,70,560,3,.028),1.0),
                   (.018,rush(.76,880,9400,2,.035),.39),(.12,rush(.58,120,950,1,.085),.75)),.16)

# Impacts are heard at the target, independently of the sound of the muzzle.
save("metal",layer(.25,(0,bolt,.95),(.002,sample(clang,.03,.35,1.6),.24),
                   (.005,rush(.16,1200,8900,28),.55),(.011,latch,.29)),.12)
save("ricochet",layer(.41,(0,bank["metal"],.9),(.014,resonance(.36,1260,2230,15),.24)))
save("dirt",layer(.28,(0,rush(.21,160,1320,23),1),(.004,rush(.18,1230,4800,21),.35),(.03,dirt(.22,11,1.92),.49)))
save("stone",layer(.42,(0,sample(thud,.03,.29,1.37),.9),(.012,dirt(.32,9,1.7),.78),(.01,rush(.22,380,3100,16),.41)))
save("cloth",layer(.23,(0,rush(.2,60,700,24),.91),(.016,rush(.17,370,4200,21),.35)))
save("fall",layer(.65,(0,bank["cloth"],.77),(.14,bolt,.7),(.16,rush(.4,160,2600,7),.69),(.213,latch,.26)))
save("crush",layer(.59,(0,bank["cloth"],1),(.063,bolt,.54),(.09,dirt(.38,14,.99),.64),(.116,rush(.44,60,310,7),.82)))
for i in range(3):
    save("shell"+str(i),layer(1.18,(0,sample(booms[i+1],rate=.65),.85),
          (.011,rumble(1.13, 69+4*i),1.2),(.065,dirt(.77,15,1.23),.36),
          (.08,sample(rubble,.25,.66,.79,55,2800),.4)),.24)
save("direct",layer(.87,(0,bank["shell1"],1),(.006,bank["metal"],.72),(.017,bolt,.4)),.25)
save("wall",layer(1.0,(0,sample(rubble,.012,.62,1.13),.81),(.016,dirt(.85,23,1.11),.85),
                  (.01,rumble(.68,102),.86)))
save("grandhit",layer(1.78,(0,bank["shell0"],.9),(.027,rumble(1.67,51),1.35),
                     (.094,bank["wall"],.58),(.17,bank["shell1"],.48)),.23)
save("wreck",layer(2.05,(0,bank["direct"],1),(.04,rattle,.82),(.129,rumble(1.73,62),1.04),
                  (.29,bank["shell2"],.49),(.42,dirt(1.53,16,.9),.48)),.21)
save("ruin",layer(2.38,(0,bank["wall"],.96),(.087,rumble(2.12,48),1.04),
                 (.23,sample(rubble,1.49,1.78,.86),.8),(.48,dirt(1.75,55,.81),.74)),.39)
save("gunfall",layer(2.64,(0,bank["wreck"],1),(.23,sample(rattle,0,1.28,.69),.74),
                    (.41,sample(clang,.028,1.27,.42),.46),(.65,rumble(1.85,41),.65)),.31)
save("fire",layer(1.65,(0,rush(1.64,112,815,1,.05),.93),(.04,dirt(1.44,45,2.41),.4),
                  (.03,rush(1.4,930,6500,1.5,.04),.31)),.42)

# Tactical launch sequence. The three cue points follow animation time,
# including the in-flight cut from the launcher to the target.
save("erect",layer(2.5,(0,bolt,.81),(.028,sample(armor,.83,2.01,1.07,130,1520),.62),
                  (.13,rush(1.94,370,1100,.3,.32),.23),(1.91,bank["load"],.62),(2.17,bolt,.46)),.21)
save("ignition",layer(1.74,(0,bank["missile"],.54),(.12,rumble(1.52,46),1),
                     (.07,rush(1.57,120,2500,.64,.37),1.12),
                     (.16,rush(1.29,640,7300,1.8,.29),.47)),.59)
save("incoming",layer(.81,(0,rush(.8,170,1740,.0,.77),1),
                     (0,rush(.8,700,5600,.0,.8),.45),
                     (0,resonance(.77,433,410,1)*np.linspace(0,.22,frames(.77)),1)))
save("blast",layer(4.43,(0,bank["grandhit"],1.35),(.065,rumble(3.65,42),1.59),
                  (.123,sample(rubble,.02,1.17,.58),.75),(.32,bank["wreck"],.68),
                  (.54,rumble(3.67,47),.92),(.84,dirt(3.12,75,.69),.76),
                  (1.11,bank["ruin"],.42),(1.73,bank["fire"],.41)),.75)

# Crossfade at the sample level. Only two continuous beds are needed, even
# when several companies are on screen. The tread rhythm follows the engine.
tracks = sample(armor, .12, 4.28, .91, 52, 6600)
for i,t in enumerate(np.arange(.07, 4.61, .118)):
    put(tracks,t, sample(thud,.028,.13,1.18+.1*(i%3)), .18)
    put(tracks,t+.03,latch,.043)
save("tracks",tracks,loop=True)
motor=sample(np.tile(engine,6),0,5,.87,48,1430)
motor += .24*rush(len(motor)/RATE,70,1140)
motor += .14*rush(len(motor)/RATE,2100,4800)
save("wheels",motor,loop=True)
save("start",layer(.7,(0,bolt,.62),(.04,sample(armor,1.03,.58,1.01,55,1190),.81),(.08,resonance(.58,82,-42,3),.3)),.21)
save("brake",layer(.56,(0,rush(.52,590,3930,5,.014),.83),(.08,bolt,.65),(.19,latch,.26),(.2,bank["cloth"],.47)),.17)

# Quiet offline preview, not an in-game track. No sound device is opened.
reel = np.zeros((frames(32), 2))
def cue(start, name, gain, pan=0):
    for ch, side in enumerate([-1,1]):
        put(reel[:,ch],start,bank[name],gain*np.sqrt((1+pan*side)/2))

for row in [
    (.12,"rifle0",.47,-.53),(.24,"metal",.26,.57),(.61,"rifle1",.45,-.47),(.71,"dirt",.25,.54),
    (1.42,"burst1",.46,-.32),(1.59,"ricochet",.21,.46),(2.18,"bunker",.41,.3),(2.91,"sniper",.56,-.52),
    (4.18,"start",.3), (4.31,"tracks",.25,-.19),(5.11,"turret",.27), (5.7,"tank",.69,-.31),
    (5.82,"direct",.51,.4),(6.37,"load",.24,-.23),(7.24,"arty",.72,.45),(7.47,"shell0",.58,-.5),
    (8.63,"brake",.26),(9.26,"missile",.5,-.4),(9.48,"shell2",.46,.44),
    (10.64,"flame",.47,.35),(11.03,"fire",.16,.2),
    (12.48,"rocket",.41,-.54),(12.61,"rocket",.43,-.5),(12.75,"rocket",.39,-.46),
    (12.87,"shell1",.38,.58),(13.06,"shell0",.41,.5),(13.24,"wreck",.54,.44),
    (15.76,"grand",.81,-.29),(15.92,"grandhit",.63,.53),(16.41,"ruin",.45,.47),
    (18.87,"wheels",.17,-.3),(20.96,"erect",.39),(23.91,"ignition",.59),
    (26.25,"incoming",.51),(27.05,"blast",.92),(27.32,"gunfall",.4,.21)
]:
    cue(*row)
write(DEMO / "combat-audio.wav", RATE, np.round(.82*peak(reel)*32767).astype("<i2"))
print(len(bank), "clips,", round(sum(len(x)*2 for x in bank.values())/1048576, 2), "MiB")
