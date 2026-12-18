"""Offline source for the spatial mix. Uses only the existing local engine recordings and synthesis."""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parents[1] / 'art/source'
RATE = 32000
rng = np.random.default_rng(61038)


def axis(seconds):
    return np.arange(round(seconds * RATE)) / RATE


def normalize(x):
    return x / max(1e-8, np.abs(x).max())


def band(x, lo, hi):
    return normalize(sosfilt(butter(2, [lo, hi], fs=RATE, btype='bandpass', output='sos'), x))


def air(t, lo, hi):
    return band(rng.normal(size=t.size), lo, hi)


def write(key, x, loop=False, group='scene'):
    if loop:
        n = round(.45 * RATE)
        a = np.linspace(0, np.pi / 2, n)
        x[-n:] = x[-n:] * np.cos(a) + x[:n] * np.sin(a)
        x = x[n:]
    else:
        x[:64] *= np.linspace(0, 1, 64)
        x[-500:] *= np.linspace(1, 0, 500)
    x = np.tanh(normalize(x) * 1.38) * .91
    assert np.isfinite(x).all() and np.std(x) > .012
    wavfile.write(ROOT / (group + '-audio') / 'packed' / (key + '.wav'), RATE, np.int16(x * 32767))
    print(key, round(len(x)/RATE, 3), 's')


def engines():
    # Unrelated engine phases and slight load changes keep a convoy from
    # sounding like a single, louder track. Separate close and distant layers.
    t = axis(7.85)
    rumble = np.zeros_like(t)
    for name, speed in [('tracks', .82), ('tracks', .94), ('idle', .91), ('wheels', .87), ('tracks', 1.07)]:
        rate, samples = wavfile.read(ROOT / 'battle-audio' / 'packed' / (name + '.wav'))
        travel = t * speed + rng.uniform(0, 4) + .017 * np.sin(t * rng.uniform(1.5, 3.1))
        rumble += np.interp(travel * rate, np.arange(len(samples)), samples, period=len(samples))
    motor = band(rumble, 40, 195) + .36 * band(rumble, 172, 535)
    write('convoybass', motor + .44 * air(t, 47, 91), True, 'battle')
    t = axis(5.85)
    tread = .14 * air(t, 410, 2850)
    hit = axis(.086)
    for pitch in [11.4, 13.6, 16.3]:
        for start in np.arange(rng.random()/pitch, t[-1]-.09, 1/pitch):
            offset = int((start + rng.uniform(0,.011)) * RATE)
            links = (air(hit, 240, 1600) + .17 * np.sin(2*np.pi*hit*rng.uniform(805, 1120)))
            tread[offset:offset+len(hit)] += rng.uniform(.33,.88) * links * np.exp(-hit*47)
    write('convoyclank', tread + .21 * air(t, 142, 306), True, 'battle')


def squelch(name, length, points):
    t = axis(length)
    # Brief receiver hiss behind the relay click. No oscillator beep or voice.
    envelope = np.interp(t, *zip(*points))
    burst = air(t, 510, 3590) + .24 * air(t, 3150, 5150)
    contact = np.exp(-t*155) * (air(t, 262, 2010) + .38 * np.sin(2*np.pi*764*t))
    write(name, envelope * burst + contact * .82)


def grove():
    t = axis(9.05)
    x = air(t, 435, 1850) * (.48 + .15*np.sin(t*2.3) + .17*np.sin(t*1.7+.84))
    x += air(t, 1740, 6080) * (.23 + .085*np.cos(2.1*t-.7))
    for _ in range(230):
        offset = round(rng.uniform(0, t[-1]-.23) * RATE)
        leaf = axis(rng.uniform(.03, .22))
        x[offset:offset+len(leaf)] += air(leaf, 950, 4680) * np.hanning(len(leaf)) * rng.uniform(.04, .32)
    write('leaves', x, True)
    t = axis(1.47)
    song = np.zeros_like(t)
    for start, length, low, high in [(0, .24, 1910, 3240), (.26,.12,2120,2790), (.68,.32,2780,1570),
                                     (1.06,.13,2340,3080), (1.22,.18,2580,2180)]:
        part = axis(length)
        hz = np.interp(part, [0, length*.57, length], [low, high, high*.81]) + 95*np.sin(148*part)
        phase = np.cumsum(hz) * 2*np.pi/RATE
        note = (np.sin(phase) + .115*np.sin(2*phase)) * np.hanning(len(part))**1.8
        i = round(start*RATE)
        song[i:i+len(note)] += note * rng.uniform(.5, 1)
    write('songbird', song + .018 * air(t, 835, 2600))


if __name__ == '__main__':
    engines()
    squelch('radioon', .225, [(0,0),(.009,.41),(.032,.84),(.063,.42),(.094,.6),(.15,.12),(.224,0)])
    squelch('radiooff', .168, [(0,.12),(.028,.35),(.061,.8),(.098,.58),(.115,.13),(.167,0)])
    squelch('radioswitch', .098, [(0,.15),(.009,.47),(.031,.1),(.05,.39),(.096,0)])
    grove()
