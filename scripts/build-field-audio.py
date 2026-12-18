"""Build battle detail and mechanical Foley from local sources, without network access."""
from pathlib import Path
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parents[1]
RATE = 32000
ART = ROOT / 'art/source'
OUT = ROOT / 'game/exports/review'
rng = np.random.default_rng(641125)
bank = {}
sources = {}


def n(seconds):
    return round(RATE*seconds)


def time(seconds):
    return np.arange(n(seconds))/RATE


def unit(x):
    return x/max(1e-8, np.abs(x).max())


def band(x, low, high):
    return sosfilt(butter(2, [low, high], btype='bandpass', fs=RATE, output='sos'), x)


def noise(length, low, high, decay=0):
    t = time(length)
    return unit(band(rng.normal(size=len(t)), low, high))*np.exp(-t*decay)


def ring(length, hz, decay, shift=0):
    t = time(length)
    return np.sin(2*np.pi*t*(hz+t*shift/2))*np.exp(-t*decay)


def take(name, length, speed=1, start=0):
    if name not in sources:
        rate, data = wavfile.read(ART/'battle-audio/packed'/f'{name}.wav')
        assert rate == RATE and data.ndim == 1
        sources[name] = data.astype('float64')
    data = sources[name]
    x = unit(np.interp((start+speed*time(length))*RATE, np.arange(len(data)), data, right=0))
    x[-n(.012):] *= np.linspace(1, 0, n(.012))
    return x


def mix(*layers):
    x = np.zeros(max(n(delay)+len(sound) for delay, sound, level in layers))
    for delay, sound, level in layers:
        x[n(delay):n(delay)+len(sound)] += sound*level
    return x


def scatter(length, freq, count, low, high, decay=0):
    # Independent grit / embers with varied attacks and pitch.
    x = np.zeros(n(length))
    for delay in sorted(rng.uniform(0, length-.045, count)):
        pitch = freq*rng.uniform(.6, 1.5)
        damp = rng.uniform(70, 198)
        y = ring(.044, pitch, damp)+1.4*noise(.044, low, high, damp)
        x[n(delay):n(delay)+len(y)] += y*rng.uniform(.1, 1)*np.exp(-delay*decay)
    return unit(x)


def save(name, x, loop=False, group='battle'):
    if loop:
        # Overlap ends, then rotate the splice into the middle of the file.
        f = n(.24)
        theta = np.linspace(0, np.pi/2, f)
        x[-f:] = x[-f:]*np.cos(theta)+x[:f]*np.sin(theta)
        x = x[f:]
    else:
        x[:n(.002)] *= np.linspace(0, 1, n(.002))
        x[-n(.023):] *= np.linspace(1, 0, n(.023))
    x = np.tanh(unit(x)*1.33)*.94
    assert np.isfinite(x).all() and np.std(x) > .012
    bank[name] = x
    wavfile.write(ART/f'{group}-audio/packed'/f'{name}.wav', RATE, np.int16(x*32767))


def command(name, *layers):
    save(name, mix(*layers), group='command')


def boot(surface, k):
    # Heel, sole flex and toe release are different on each surface.
    pitch = (112, 91, 154)[surface] + rng.uniform(-12, 12)
    heel = noise(.18, 58, 234, 32)+.26*ring(.18, pitch, 40, -300)
    release = [.074, .088, .043][surface]+k*.006
    grit = [scatter(.18, 620, 103, 340, 2950, 8), noise(.22, 990, 5080, 8),
            noise(.105, 540, 1850, 48)][surface]
    grit *= np.minimum(1,time(len(grit)/RATE)*55)
    toe = noise(.148,140,672,22)*np.minimum(1,time(.148)*84)
    sole = mix((0,heel,1),(.006,noise(.12,201,740,35),.45),
               (release,toe,.48),(release*.6,grit,(.17,.48,.46)[surface]),
               (release+.045,noise(.171,324,1400,14),.17))
    return sole*np.minimum(1,time(len(sole)/RATE)*(120 if surface==2 else 68))


for surface, key in enumerate(['soil', 'grass', 'road']):
    for k in range(3):
        save('step'+key+str(k), boot(surface,k))
    tread = [(200, 3200, 1600), (850, 6200, 900), (160, 1730, 190)][surface]
    t = time(2.64)
    grain = noise(2.64, *tread[:2])*(.8+.18*np.sin(17*t)+.12*np.sin(41*t))
    save('roll'+key, .87*grain+.42*scatter(2.64, 660, tread[2], 350, 4500)
         +.36*noise(2.64, 56, 344), True)

# The formation layer sits under the individual, terrain-dependent steps.
march = [(i*.34+rng.uniform(0,.09), boot((i+j)%3,j), rng.uniform(.34,.65))
         for i in range(7) for j in range(3)]
save('march', mix(*march, (0, noise(2.62, 170, 1700), .13)), True)
save('webbing',mix((0,noise(.21,590,2420,11)*np.sin(np.pi*time(.21)/.21),.63),
                    (.078,ring(.135,1970,73),.038),(.096,noise(.115,2200,5380,65),.15),
                    (.12,ring(.17,1430,57),.032),(.141,noise(.14,700,3900,21),.14)))
t = time(3.24)
rpm = 2*np.pi*34*t+.39*np.sin(4.3*t)+.14*np.sin(8.7*t)
save('idle', (.23*np.sin(2*rpm)+.18*np.sin(3*rpm+.5)+.07*np.sin(6*rpm)+noise(3.24, 59, 420))
     *(.76+.23*np.cos(rpm))+.07*noise(3.24, 535, 2000), True)
save('pivot',mix((0,take('tracks',.47,.82,.28),.68),(.02,noise(.38,260,1500,3),.4),
                 (.066,ring(.24,832,12,-692),.12),(.09,scatter(.37,1390,20,440,4740,3),.36),
                 (.28,take('metal',.133, .64),.23)))
save('tyre',mix((0,noise(.42,167,1960,5),1),(.04,ring(.21,520,11,-780),.062),
                (.028,noise(.35,1210,4570,6),.45),(.13,noise(.23,51,245,10),.42)))

# A short high-speed air crack. The mixer moves the source along the tracer.
for size, key in enumerate(['flyby', 'heavyfly']):
    t = time(.19+size*.07)
    p = t/t[-1]
    env = (1-np.exp(-t*168))*np.exp(-t*12)
    freq = (1920-420*size)*(1-.56*p**.48)
    phase = np.cumsum(freq)*2*np.pi/RATE
    y = .15*np.sin(phase)+.07*np.sin(phase*1.52)+.77*noise(t[-1]+1/RATE,650,5370)
    save(key,env*(y+noise(t[-1]+1/RATE,110,680)*.52))
t = time(1.74)
motor = np.sin(2*np.pi*133*t+.36*np.sin(18*t))+.29*np.sin(2*np.pi*419*t)
save('slew',.19*motor+noise(1.74,83,525)*(.75+.2*np.sin(t*98))
     +.14*scatter(1.74,607,69,400,1930),True)
bolt = take('load', .31)
ratchet = take('turret', .39, .84, .012)
steel = take('metal',.19,.68)
save('breech',mix((0,ratchet,.55),(.022,take('load',.48,.64),.45),
                  (.154,noise(.53,69,330,3),.56),(.313,noise(.33,555,2600,7),.33),
                  (.429,steel,.58),(.451,ring(.32,82,14,-39),.27),(.548,bolt,.47)))
save('ifvgun',mix((0,take('burst1',.34,.88),1),(.014,steel,.37),(.093,noise(.19,130,720,22),.34)))
save('ifvat',mix((0,take('missile',.58,1.1),1),(.009,bolt,.4),(.042,noise(.27,116,926,7),.53)))

# Actual low-health flame bed, damage thresholds and after-effects.
t = time(3.44)
save('blaze',noise(3.44,80,625)*(.68+.25*np.sin(16*t)+.11*np.sin(6.7*t))
     +.52*scatter(3.44,805,204,520,8430)+.12*noise(3.44,850,4712),True)
save('fracture',mix((0,take('wall',.87,.65),.56),(.043,noise(.65,45,261,4),.89),
                     (.132,ring(.56,274,8,-154),.12),(.205,steel,.38),(.226,scatter(.7,918,75,200,5170,3),.41)))
save('short',mix((0,noise(.13,1245,9280,25),1),(.071,ring(.24,104,18),.24),
                  (.136,scatter(.31,2560,27,1490,8320,6),.69),(.313,noise(.19,802,5440,26),.45)))
save('cookoff',mix((0,take('shell2',.61,1.4),.91),(.05,noise(.43,64,547,6),.6),
                    (.14,take('metal',.2,1.43),.42),(.194,take('direct',.54,1.26),.5)))
save('debris',mix((0,scatter(.91,508,52,205,3100,3),.63),(.09,steel,.37),
                   (.259,take('stone',.25,.87),.4),(.45,scatter(.75,1092,28,420,7410,3),.28)))

# Distinct mechanical operations replace the generic deployment sound at the site.
hydraulics = mix((0,ratchet,.42),(.08,noise(.93,157,923,1.4),.53),
                 (.118,ring(.83,186,2.5,89),.09),(.24,noise(.75,924,4511,2),.24))
command('extend',(0,bolt,.47),(.103,hydraulics,.89),(.75,take('wall',.53,.84),.41),
        (.826,steel,.47),(.94,ring(.44,78,11),.21),(1.06,bolt,.61))
command('retract',(0,steel,.7),(.108,bolt,.61),(.24,hydraulics[::-1],.87),
        (1.17,take('load',.35,.76),.75),(1.22,noise(.25,91,370,10),.35))
command('sandbag',(0,take('cloth',.3,.67),.9),(.13,noise(.24,58,341,16),.72),
        (.15,scatter(.33,510,118,460,5220,7),.39),(.25,bolt,.48))
command('stow',(0,bolt,.45),(.125,take('cloth',.26,1.13),.65),(.198,noise(.33,293,2080,9),.55))
command('board',(0,boot(2,1),.55),(.12,steel,.58),(.19,noise(.3,80,498,12),.67),(.225,bolt,.57))
command('disembark',(0,bolt,.63),(.048,ratchet,.48),(.209,boot(0,2),.84))
command('enter',(0,noise(.28,110,1220,9),.74),(.12,boot(2,2),.87),(.218,take('wall',.24,1.22),.4))
command('leave',(0,take('stone',.22,.69),.5),
        (.052,boot(2,0),.55),(.252,boot(0,2),.75))
command('weld',(0,scatter(.57,1740,189,1030,9480),.9),(.04,ring(.39,110,5),.12),
        (.029,noise(.34,670,4480,3),.68),(.37,noise(.3,171,3226,11),.56))
command('tools',(0,steel,.55),(.07,ratchet,.35),(.26,take('load',.185,1.14),.52),
        (.42,take('metal',.18,.88),.72),(.44,ring(.24,605,17),.094))

# Audition reel, stereo 32 kHz. No runtime dependencies or playback on the desktop.
demo = np.zeros((n(42),2))


def place(at, key, level, pan=0, duration=None):
    s = bank.get(key)
    if s is None:
        s = take(key, duration or .8)
    if duration:
        s = np.resize(s,n(duration))
        fade = min(n(.18),len(s)//3)
        s[:fade] *= np.linspace(0,1,fade)
        s[-fade:] *= np.linspace(1,0,fade)
    if isinstance(pan,tuple):
        pan = np.linspace(*pan,len(s))
    balance = (1+np.array(pan))*np.pi/4
    demo[n(at):n(at)+len(s)] += level*np.column_stack([s*np.cos(balance),s*np.sin(balance)])


for i in range(16):
    place(i*.35,'step'+('grass','soil','road')[min(i//5,2)]+str(i%3),.36,-.62+.075*i)
    if i%3==1:place(i*.35+.112,'webbing',.105,-.62+.075*i)
place(2.2,'march',.26,(-.4,.69),3.36)
for at, key in [(5.85,'sandbag'),(6.78,'stow'),(7.69,'enter'),(8.48,'leave'),(9.31,'board'),(10.08,'disembark')]:
    place(at,key,.57)
place(11,'extend',.68,-.22)
place(12.94,'retract',.63,.25)
place(14.74,'idle',.39,-.36,2.8)
place(16.92,'tracks',.43,(-.5,.5),3.5)
for i,key in enumerate(['rollgrass','rollsoil','rollroad']):
    place(16.92+i*1.12,key,.34,-.5+.46*i,1.25)
place(18.17,'pivot',.53)
place(20.6,'tyre',.43,.48)
place(21.6,'ifvgun',.51,-.37)
place(22.39,'ifvat',.6,-.37)
place(23.5,'slew',.48,.46,1.55)
place(25.2,'grand',.66,.48,2.3)
place(25.25,'heavyfly',.63,(.48,-.52))
place(25.33,'grandhit',.61,-.52,1.65)
place(25.93,'breech',.71,.48)
place(28.18,'flyby',.57,(-.61,.6))
place(28.32,'shell0',.51,.6,.95)
place(29.8,'fracture',.63,.24)
place(30.5,'short',.48,.25)
place(30.8,'blaze',.58,.21,5.33)
place(32.19,'cookoff',.67,-.27)
place(32.46,'debris',.63,-.26)
place(36.48,'weld',.58,.22)
place(37.23,'tools',.66,.24)
place(38.46,'march',.36,(-.7,.65),3.24)
place(38.56,'rollroad',.22,(-.48,.62),3.08)
place(38.61,'tracks',.42,(-.6,.6),3.08)
place(40.12,'pivot',.44,.26)
OUT.mkdir(parents=True, exist_ok=True)
wavfile.write(OUT/'field-audio.wav', RATE, np.int16(np.tanh(demo*1.54)*30200))
print(len(bank),'clips',round(sum(len(x)*2 for x in bank.values())/1048576,2),'MiB')
