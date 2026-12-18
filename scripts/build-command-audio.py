"""Generate the command console, production, and tactical warning sounds offline."""
from pathlib import Path
import numpy as np
from scipy.io.wavfile import read, write
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "art/source"
TARGET = ART / "command-audio/packed"
REVIEW = ROOT / "game/exports/review"
RATE = 32000
rng = np.random.default_rng(120246)
bank = {}
for folder in (TARGET, REVIEW):
    folder.mkdir(parents=True, exist_ok=True)


def n(seconds):
    return round(seconds * RATE)


def time(length):
    return np.arange(n(length)) / RATE


def unit(x):
    return x / max(np.max(abs(x)), 1e-6)


def noise(length, lo, hi):
    data = rng.standard_normal(n(length))
    return unit(sosfilt(butter(2, (lo, hi), btype="bandpass", fs=RATE, output="sos"), data))


def take(name, duration, speed=1, offset=0):
    rate, data = read(ART / "battle-audio/packed" / (name + ".wav"))
    assert rate == RATE and data.ndim == 1
    out = np.interp((offset + time(duration) * speed) * rate, np.arange(len(data)), data, right=0.)
    out[-n(.016):] *= np.linspace(1, 0, n(.016))
    return unit(out)


def mix(*parts):
    out = np.zeros(max(n(t)+len(x) for t, x, gain in parts))
    for t, x, gain in parts:
        out[n(t):n(t)+len(x)] += x * gain
    return out


def save(name, x, loop=False):
    if loop:
        f = n(.18)
        ramp = np.linspace(0, 1, f)
        x[-f:] = x[-f:] * (1-ramp) + x[:f] * ramp
        x = x[f:]
    else:
        x[:20] *= np.linspace(0, 1, 20)
        x[-n(.012):] *= np.linspace(1, 0, n(.012))
    bank[name] = .76 * unit(np.tanh(1.2*unit(x)))
    write(TARGET / (name + ".wav"), RATE, np.round(bank[name]*32767).astype("<i2"))


def tone(f, sec, sweep=0., hard=False):
    t = time(sec)
    a = 2*np.pi * (f*t + .5*sweep*t*t/sec)
    edge = np.clip(t/.006, 0, 1)*np.clip((sec-t)/.019, 0, 1)
    env = edge*np.exp(-(2.25 if not hard else .86)*t/sec)
    carrier = np.tanh((1.2 if not hard else 2.45) * (np.sin(a)+.15*np.sin(2*a+.47)))
    texture = noise(sec, 900, 4600) * (.13 if hard else .06)
    return env*(carrier + .16*np.sin(2.01*a) + texture)


def tap(f, strength=1):
    t = time(.087)
    body = (.47*np.sin(2*np.pi*t*f) + .32*np.sin(2*np.pi*t*f*2.53)) * np.exp(-191*t)
    return (noise(.087, 1200, 8900)*np.exp(-170*t)*strength + body +
            .84*noise(.087, 270, 1800)*np.exp(-82*t)+.27*take("load", .087, 1.7))


# Tactile keys with a very short tuned return. Keep repeat commands unobtrusive.
key = tap(540)
lock = tap(312)
bolt = take("load", .14, 1.18)
grit = take("stone", .31, .94)
drive = take("turret", .49, .8)
steel = take("metal", .15, .81)
save("click", mix((0, key, 1), (.024, lock, .26)))
save("page", mix((0, lock, .72), (.015, noise(.13, 560, 3400)*np.exp(-time(.13)*23), .54), (.052, key, .57)))
save("select", mix((0, tap(860), 1), (.013, tone(1215, .048, 9), .14)))
save("move", mix((0, key, .9), (.019, tone(809, .066, 14), .19), (.036, lock, .34)))
save("attack", mix((0, bolt, .58), (0, tone(357, .095, -18, True), .29), (.068, key, .61)))
save("stop", mix((0, lock, .9), (0, tone(293, .098, -24), .24)))
save("deploy", mix((0, bolt, .62), (.03, take("cloth", .24), .5), (.19, lock, .81)))
save("group", mix((0, key, .81), (.025, tone(583, .10), .35), (.097, tone(874, .13), .31)))
save("reject", mix((0, tone(236, .095, -7, True), .64), (.108, tone(198, .085, -7, True), .57), (0, lock, .8)))


def signal(name, notes, seconds, interval, accent=.4, hard=False):
    parts = [(0, key, accent*1.5)]
    for i, hz in enumerate(notes):
        parts.append((i*interval, tone(hz, seconds, -hz*.006, hard), .54-i*.046))
        parts.append((i*interval+.036, tone(hz*.5, seconds*.95), .22))
    save(name, mix(*parts))


signal("pause", [523, 392], .165, .082)
signal("resume", [392, 523], .165, .082)
save("enqueue", mix((0, key, 1), (.042, tone(651, .105, 107), .40), (.035, lock, .42)))
signal("hold", [438, 438], .08, .072)
signal("cancel", [492, 329], .12, .058, .87)
signal("ready", [587, 880], .235, .112)
signal("trained", [466, 622], .23, .117)
signal("online", [370, 554, 740], .29, .127)
signal("offline", [554, 370, 277], .22, .118)
signal("satellite", [622, 932, 1244], .33, .153)
signal("captured", [392, 494, 587], .23, .106)
signal("rank", [523, 659, 784, 1046], .198, .074)
save("funds", mix((0, key, .93), (.014, tone(1275, .135), .41),
                  (.068, tone(1660, .16), .24), (.086, key, .47)))

# Actual equipment sounds, built from the same source library as the weapons.
save("place", mix((0, lock, .86), (0, grit, .83), (0, tone(117, .36, -73), .74), (.09, bolt, .4)))
save("construct", mix((0, drive, .73), (.08, steel, .69), (.21, bolt, .61), (.39, steel, .47),
                      (.45, take("erect", .59, 1.48, .5), .62), (.68, bolt, .79), (.89, lock, .7)))
save("built", mix((0, bolt, .95), (.072, tone(180, .21, -56), .67), (.095, lock, .66),
                  (.1, tone(554, .28), .41), (.209, tone(831, .29), .37)))
save("rollout", mix((0, bolt, .69), (.02, drive, .68), (.285, steel, .52),
                    (.26, take("start", .69, .87), .82), (.41, tone(329, .25), .32), (.52, tone(494, .29), .37)))
save("unload", mix((0, steel, .85), (.08, lock, .86), (.13, take("wall", .63, .92, .21), .57),
                   *[(.18+i*.067, take("stone", .33, .68+rng.random()), .35) for i in range(8)]))
save("repair", mix((0, bolt, .74), (.085, key, .81), (.15, steel, .54), (.244, key, .5),
                   (.27, take("turret", .29, 1.45), .38)))
save("sell", mix((0, drive, .65), (.11, grit, .51), (.3, bolt, .56), (.393, bank["funds"], .58)))
t = time(3.18)
cycle = np.sin(t*2*np.pi)
save("generator", .21*np.sin(2*np.pi*100*t)+.1*np.sin(2*np.pi*150*t)
     + noise(3.18, 72, 505)*(.71+.09*cycle)+.18*noise(3.18, 490, 1820), True)
save("pump", noise(3.18, 68, 447)*(.54+.37*cycle)+.19*np.sin(2*np.pi*85*t+cycle*13)
     + mix(*[(i+offset, take("load", .24, speed), .46) for i in range(3)
             for offset, speed in ((.09,.57),(.65,.74))], (0, t, 0)), True)
save("mill", noise(3.18, 80, 690)*(.59+.14*np.sin(16*np.pi*t)) +
     .48*take("tracks", 3.18, .83) + .27*noise(3.18, 780, 3310), True)
save("drill", noise(3.18, 120, 1100)*(.55+.28*np.sin(22*np.pi*t)) +
     mix(*[(i/10, grit, rng.uniform(.21,.62)) for i in range(29)], (0, t, 0)), True)

# Urgent alarms are lower and longer than confirmations. Each warning has a
# different rhythm so it can be recognized without looking at the radar.
signal("base", [385, 385, 385], .229, .281, .65, True)
signal("miner", [735, 492], .278, .296, .56, True)
signal("contact", [830, 784], .146, .095, .5)
signal("poor", [392, 330, 262], .15, .112, .58)
signal("lowpower", [440, 220], .335, .204, .52, True)
signal("armed", [330, 494, 659, 988], .31, .162)
save("warning", mix(*[(i*.48, tone(417, .438, 163, True), .79) for i in range(3)],
                    *[(i*.48, tone(299, .443, 110, True), .42) for i in range(3)],
                    (0, noise(1.41, 80, 400), .24)))
signal("salvo", [932, 932, 698], .139, .125, .57, True)
signal("objective", [659, 880], .26, .144)
signal("complete", [440, 554, 659], .32, .15)
signal("withdraw", [784, 659, 523, 392], .23, .128)
signal("next", [660, 988], .35, .164)


def outcome(name, chords):
    parts = [(0, lock, .87)]
    for i, chord in enumerate(chords):
        for j, f in enumerate(chord):
            parts.append((.34*i+.02*j, tone(f, .55 if i<2 else 1.16, -.63), .37))
            parts.append((.34*i+.08+j*.012, tone(f*1.003, .65 if i<2 else 1.16), .16))
        parts.append((.34*i, take("load", .32, .67), .59))
        parts.append((.34*i, take("grandhit", .8, .72), .41))
    save(name, mix(*parts))


outcome("victory", [(196,294,392),(247,370,494),(262,392,523,659)])
outcome("defeat", [(233,349,466),(196,294,392),(147,220,294,349)])

reel = np.zeros(n(36))
for at, name, level in [
        (.1,"click",.53),(.46,"page",.49),(.95,"select",.36),(1.28,"move",.45),(1.8,"attack",.49),
        (2.38,"stop",.46),(2.82,"group",.47),(3.46,"deploy",.58),(4.15,"reject",.51),
        (4.81,"enqueue",.42),(5.14,"enqueue",.41),(5.66,"hold",.46),(6.12,"cancel",.43),
        (6.85,"ready",.45),(7.52,"place",.84),(7.65,"construct",.49),(8.73,"built",.57),
        (9.48,"trained",.43),(10.25,"rollout",.74),(11.27,"generator",.20),(11.56,"pump",.19),
        (12.45,"drill",.26),(13.78,"mill",.17),(14.43,"unload",.62),(15.16,"funds",.3),
        (15.85,"repair",.57),(16.65,"sell",.52),(17.45,"online",.46),(18.23,"satellite",.39),
        (19.17,"contact",.42),(19.92,"base",.55),(21.21,"miner",.52),(22.4,"poor",.43),
        (23.17,"lowpower",.56),(24.09,"armed",.47),(25.16,"salvo",.45),(26.01,"warning",.5),
        (27.71,"objective",.43),(28.52,"complete",.44),(29.44,"withdraw",.46),
        (30.48,"defeat",.54),(32.97,"victory",.58),(34.95,"next",.38)]:
    x = bank[name]
    reel[n(at):n(at)+len(x)] += level*x
write(REVIEW / "command-audio.wav", RATE, np.round(.76*unit(reel)*32767).astype("<i2"))
print(len(bank), "clips,", round(sum(len(x)*2 for x in bank.values())/1048576,2), "MiB")
