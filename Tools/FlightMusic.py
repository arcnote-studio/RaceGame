"""Offline, sample-free music renderer for RaceGame (Python 3.12 and NumPy).

Use RaceAudio.py --race --stages to rebuild all arrangement guides. CourseMusic.py
produces the game loops. Positions here are in sixteenths, including delay taps.
"""
from functools import lru_cache
import math
import wave

import numpy as np


RATE = 24000
TAU = 2 * np.pi
BARS = 40
CHORDS = {
    "": (0, 4, 7), "m": (0, 3, 7), "7": (0, 4, 7, 10),
    "maj7": (0, 4, 7, 11), "m7": (0, 3, 7, 10), "m7b5": (0, 3, 6, 10),
    "9": (4, 7, 10, 14), "m9": (3, 7, 10, 14),
}


def spelling(name):
    i = 2 if name[1:2] in ("#", "b") else 1
    pc = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)[name[0]]
    return pc + {"#": 1, "b": -1, "": 0}[name[1:i]], name[i:]


def score(theme):
    bars = []
    for line in theme.bars.strip().splitlines():
        if not line.strip():
            continue
        chord, *tokens = line.split()
        root, quality = spelling(chord)
        bass = 29 + (root - 5) % 12
        tones = [root + p for p in CHORDS[quality]]
        # Invert high chords to keep the middle clear of the melody.
        keys = sorted(51 + (p - 3) % 12 for p in tones)
        if len(keys) == 3:
            keys.append(keys[0] + 12)
        notes, tick = [], 0
        for token in tokens:
            name, _, count = token.partition(":")
            span = int(count or 2)
            if name != "-":
                pitch, octave = spelling(name)
                notes.append((tick, pitch + 12 * (1 + int(octave)), span))
            tick += span
        if tick != 16:
            raise ValueError(f"{theme.name}: {tick} ticks in {line}")
        bars.append((bass, keys, notes))
    if len(bars) != 24:
        raise ValueError(f"{theme.name}: expected three eight-bar phrases")
    return bars


def clock(seconds):
    return np.arange(round(seconds * RATE)) / RATE


def tuned(phase, weights, freq):
    # Limit the oscillators' partials at this pitch, before adding stereo spread.
    return sum(w * np.sin(k*phase) for k, w in enumerate(weights, 1)
               if w and k*freq < .44*RATE)


@lru_cache(maxsize=768)
def synth(voice, pitch, duration):
    """Play one articulated note. Cache repeated voicings during a render."""
    freq = 440 * 2**((pitch-69)/12)
    attack, tail = {
        "bass": (.002, .06), "pick": (.002, .05), "sub": (.007, .09),
        "pad": (.066, .38), "pluck": (.002, .14), "keys": (.003, .28),
        "chop": (.003, .10), "fifth": (.005, .09), "horn": (.021, .13),
        "guitar": (.005, .125), "flute": (.018, .17), "tide": (.025, .23),
        "crystal": (.002, .42), "pan": (.003, .23), "prism": (.004, .24)
    }.get(voice, (.006, .11))
    t = clock(duration + tail)
    envelope = np.minimum(1, t/attack) * np.exp(-6*np.maximum(0, t-duration)/tail)
    p = TAU*freq*t
    vib = np.sin(TAU*5.55*t) * (1-np.exp(-7*t)) * freq/500
    fall = np.exp(-11*t)
    if voice in ("bass", "pick", "sub"):
        q = p + (1.6 if voice == "pick" else .46)*(1-np.exp(-85*t))
        bite = {"bass": .58, "pick": 1.04, "sub": .23}[voice]
        x = np.sin(q) + bite*(.75*np.sin(2*q)+.39*np.sin(3*q)+.46*fall*np.sin(5*q))
        if voice == "sub":
            x += .19*np.sin(q*1.011)*np.cos(9*t)
        x = np.tanh(x*1.45)
        envelope *= .71 + .29*fall
    elif voice == "pad":
        x = np.sin(p*.996) + .75*np.sin(p*1.004+.8) + .42*np.sin(2*p) + .23*np.sin(3.006*p)
    elif voice in ("keys", "chop", "pluck"):
        x = np.sin(p + (2 if voice == "chop" else 1.36)*np.sin(2*p)*np.exp(-13*t))
        x += .43*np.sin(2.006*p) + .24*np.sin(4.003*p)*fall
        envelope *= np.exp(-{"keys": 2.55, "chop": 6.7, "pluck": 9.4}[voice]*t)
    elif voice == "fifth":
        x = np.tanh(1.6*(np.sin(p)+.86*np.sin(1.499*p)+.52*np.sin(2*p)+.4*np.sin(3*p)))
    elif voice == "stack":
        q = p + .27*vib
        x = tuned(q, [1,.58,.37,.23,.17,.13,.08,.06],freq)
        x += .48*np.sin(.995*q+.51)+.44*np.sin(1.005*q-.42)+.26*np.sin(q*.5)
        x += .19*np.sin(2.008*q)+.15*np.sin(2.985*q)
    elif voice == "horn":
        q = p - freq*.014*(1-np.exp(-51*t)) + .23*vib
        x = tuned(q, [1,.76,.45,.33,.15,.09],freq) + .52*np.sin(.997*q+.53)
        envelope *= .66+.34*np.exp(-18*t)
    elif voice == "prism":
        x = np.sin(p+.92*np.exp(-14*t)*np.sin(2*p))+.36*np.sin(2.008*p)+.3*np.sin(.996*p)
        x += .18*np.sin(3.99*p)*np.exp(-6*t)
        envelope *= .5+.5*np.exp(-8*t)
    elif voice == "reed":
        q = p + .38*vib
        x = tuned(q, [1,.28,.63,.21,.31,.09,.12],freq)
        x += .25*np.sin(1.004*q)
        envelope *= .59+.41*np.exp(-8*t)
    elif voice == "guitar":
        q = p - freq*.022*(1-np.exp(-43*t)) + .43*vib
        pick = tuned(q,[1,.63,.29,.2,.16,.23,.09,.18],freq)
        x = np.tanh((1.6+1.2*fall)*pick)
        x += .27*np.sin(.996*q) + .15*np.sin(1.997*q)*fall
        x += .30*fall*np.sin(5*q+1.4*np.sin(3*q))
    elif voice == "bamboo":
        # Small pitch scoop, membrane buzz on the attack and delayed vibrato.
        q = p - freq*.019*(1-np.exp(-38*t)) + .64*vib
        x = tuned(q, [1,.42,.21,.09,.075,.04],freq)
        x += .18*np.sin(2*q + 1.8*np.exp(-23*t)*np.sin(q*3.02))
        envelope *= (.77+.16*np.sin(TAU*5.55*t)) * (1-np.exp(-133*t))
    elif voice == "silk":
        # Bright plucked double string. The tremolo replies are written into the score.
        q = p + .94*(1-np.exp(-138*t))
        x = np.sin(q) + .54*np.sin(2.006*q) + .40*np.sin(3.019*q)*fall
        x += .30*np.sin(1.005*q) + .25*np.sin(4.09*q)*np.exp(-24*t)
        envelope *= np.exp(-5.1*t)
    elif voice == "flute":
        q = p+.37*vib
        x = np.sin(q)+.32*np.sin(2*q+.27)+.14*np.sin(3*q)+.14*np.sin(q*1.004)
        envelope *= .81+.19*np.sin(TAU*5.55*t)
    elif voice == "pulse":
        q = p + .21*vib
        x = tuned(q, [1,.08,.46,0,.22,0,.14,0,.08],freq)
        x += .5*np.sin(1.004*p)+.27*np.sin(.5*p)+.26*np.sin(1.995*p)
    elif voice == "pan":
        q = p + 1.4*(1-np.exp(-84*t))
        x = np.sin(q+.88*fall*np.sin(q))+.57*np.sin(2.012*q)+.38*np.sin(3.004*q)*fall
        envelope *= .46+.54*np.exp(-9*t)
    elif voice == "crystal":
        x = np.sin(p)+.46*np.sin(p*2.001)+.31*np.sin(p*3.017)*np.exp(-6*t)
        x += .23*np.sin(p*5.43)*np.exp(-13*t)+.21*np.sin(p*1.006+.3)
        envelope *= np.exp(-3.32*t)
    elif voice == "tide":
        q = p+.32*vib
        x = np.sin(q)+.56*np.sin(.997*q+.4)+.24*np.sin(2.002*q)+.25*np.sin(q*.5)
        x += .19*np.sin(3*q)*(.5+.5*np.cos(13*t))
    else:
        raise ValueError(voice)
    return (x*envelope).astype(np.float32)


def kit(rng, groove):
    """Construct the kit once per cue, including noise bursts and transitions."""
    t = clock(1.5)
    white = rng.standard_normal(len(t))
    bright = np.diff(white, prepend=0)/1.414
    body = np.convolve(white, np.hanning(7)/1.5, mode="same")
    breaks = groove in ("ice", "deep", "cave")
    base = 60 if breaks else 49 if groove in ("rock", "summit") else 54
    kick = np.sin(TAU*(base*t+3.5*(1-np.exp(-48*t))))*np.exp(-(14 if breaks else 11)*t)
    kick += .22*bright*np.exp(-201*t)
    pitch, decay, tone = {
        "sky": (204,22,.24), "summit": (163,15,.2), "ice": (244,30,.29),
        "city": (224,25,.16), "rock": (171,16,.27), "orbit": (187,23,.22),
        "island": (258,35,.11), "cave": (151,16,.16), "deep": (196,25,.21)
    }[groove]
    snap = np.sin(TAU*(pitch*t+.83*(1-np.exp(-82*t))))
    snare = .82*snap*np.exp(-27*t)+(.22*body+tone*white)*np.exp(-decay*t)
    snare += tone*.56*bright*np.exp(-.72*decay*t)
    if groove in ("island","city","ice"):
        snare += .56*np.sin(TAU*634*t)*np.exp(-59*t)
    if groove == "cave":
        snare = .74*snare + .41*np.roll(snare, int(.105*RATE))
    clap = sum(.29*np.roll(white, i*263)*np.exp(-48*np.abs(t-.011*i)) for i in range(3))
    hat = .48*bright+.15*sum(np.sin(TAU*f*t) for f in (5312,6821,7139,8217))
    cymbal = .42*bright*np.exp(-5*t)+.14*white*np.exp(-7*t)
    kit = {"kick": np.tanh(kick*1.35), "snare": snare, "clap": clap,
           "hat": hat*np.exp(-67*t), "open": hat*np.exp(-21*t),
           "crash": cymbal, "sweep": cymbal[::-1].copy()}
    for name, hz in (("high",205),("low",113),("wood",379)):
        kit[name] = (np.sin(TAU*(hz*t+.82*(1-np.exp(-47*t))))+.17*body)*np.exp(-17*t)
    for name, signal in kit.items():
        signal[:12] *= np.linspace(0,1,12)
        signal[-12:] *= np.linspace(1,0,12)
        kit[name] = signal[:np.flatnonzero(abs(signal)>.00005)[-1]+1]
    return kit


# Two-bar accents. Bass events are (sixteenth, semitones above root, duration).
GROOVES = {
    "sky": ((0,4,8,12), (0,4,8,12),
            [(2,0,2),(5,12,1),(6,0,2),(10,0,2),(13,7,1),(14,0,2)]),
    "summit": ((0,3,6,8,12), (0,4,7,8,14),
               [(0,0,3),(3,7,2),(6,12,2),(8,0,3),(11,7,2),(14,12,2)]),
    "ice": ((0,10), (0,7,10,15),
            [(0,0,6),(7,12,2),(10,0,4),(14,7,1)]),
    "city": ((0,3,8,11), (0,3,7,10,14),
             [(0,0,2),(3,12,2),(6,0,1),(7,7,1),(9,12,2),(11,0,2),(14,10,1)]),
    "rock": ((0,2,7,8,10), (0,3,6,8,14),
             [(0,0,2),(2,0,2),(4,12,2),(6,0,2),(8,0,2),(10,7,2),(12,12,2),(14,7,2)]),
    "orbit": ((0,4,8,12), (0,4,8,12),
              [(0,0,1),(2,0,2),(5,12,1),(6,0,2),(9,7,1),(10,0,2),(13,12,1),(14,0,2)]),
    "island": ((0,4,8,12), (0,4,8,11,14),
               [(0,0,3),(3,12,2),(6,7,2),(8,0,2),(11,12,2),(14,7,2)]),
    "cave": ((0,6,10,14), (0,3,6,10),
             [(0,0,4),(6,0,2),(8,7,2),(10,0,3),(14,12,2)]),
    "deep": ((0,7,10), (0,6,10,13),
             [(0,0,5),(6,7,2),(8,12,2),(10,0,5)]),
}


class Mix:
    def __init__(self, theme):
        self.theme = theme
        self.tick = 15/theme.bpm
        self.size = round(self.tick*16*BARS*RATE)
        self.rng = np.random.default_rng(9347+theme.bpm)
        self.kit = kit(self.rng, theme.groove)
        self.drums, self.bass, self.chords, self.lead = [
            np.zeros((self.size, 2), np.float32) for _ in range(4)]
        self.duck = np.zeros(self.size, np.float32)

    def put(self, bus, at, signal, gain, pan):
        pos = round(at*self.tick*RATE) % self.size
        sound = signal[:,None]*np.array([1-pan,1+pan], np.float32)**.5*gain
        split = min(len(sound), self.size-pos)
        bus[pos:pos+split] += sound[:split]
        bus[:len(sound)-split] += sound[split:]

    def drum(self, at, drum, gain, pan=0):
        self.put(self.drums, at, self.kit[drum], gain, pan)
        if drum == "kick":
            p = round(at*self.tick*RATE) % self.size
            self.duck[p] = 1

    def play(self, bus, at, voice, pitch, span, gain, pan=0):
        self.put(bus, at, synth(voice, pitch, round(span*self.tick, 5)), gain, pan)

    def rhythm(self, bar, root, next_root):
        style = self.theme.groove
        at = bar*16
        bridge = 16 <= bar < 20
        fill = bar % 8 == 7
        buildup = 20 <= bar < 24
        # Change the backbeat for the answering phrase, and leave the last
        # beat of each eighth bar open for a fill.
        kicks = GROOVES[style][bar%2]
        if 8 <= bar < 16:
            kicks = {
                "sky": (0,6,8,14), "summit": (0,4,8,12), "ice": (0,3,10),
                "city": (0,4,8,12), "rock": (0,3,8,11), "orbit": (0,4,8,12),
                "island": (0,3,6,10,12), "cave": (0,4,8,12), "deep": (0,10)
            }[style]
        if bridge:
            kicks = (0,10) if bar%2 == 0 else (0,)
        if buildup and style in ("rock","city","summit","ice"):
            kicks = (0,4,8,12)
        for k in kicks:
            if not fill or k < 12:
                self.drum(at+k, "kick", .76 if k%4 == 0 else .65)
        if bar in (0,8,16,24,32):
            self.drum(at, "crash", .23 if not bridge else .13, -.23)
        if bar in (7,23,39):
            self.drum(at+16-1.50/self.tick, "sweep", .17, .45)
        for k in ((8,) if bridge else (4,12)):
            if fill and k == 12:
                continue
            self.drum(at+k, "snare", .43 if style != "island" else .34)
            if style in ("sky","city","orbit","island","summit"):
                self.drum(at+k+.091, "clap", .28 if style=="city" else .185, -.17)
        if style in ("ice","deep","city") and not bridge:
            for k in (3,9,11 if bar%2 else 15):
                self.drum(at+k+.065, "snare", .105, .24)
        if fill and bar==15:
            for k in (10,12):
                self.drum(at+k, "low", .37)
        elif fill:
            rolls = ("high","high","low","low") if style in ("cave","rock","summit") else ("snare",)*4
            for i, drum in enumerate(rolls):
                self.drum(at+12+i, drum, .158+.062*i, -.32+.18*i)
        for k in range(0,16,2):
            if bridge and k%4 != 2:
                continue
            off = k%4 == 2
            self.drum(at+k, "open" if off else "hat", .106 if off else .072, .36)
            if (style in ("ice","deep","city","island") or buildup) and not bridge:
                self.drum(at+k+1.07, "hat", .076 if off else .052, -.55)
        if style == "rock" and bar >= 24:
            self.drum(at+8, "crash", .096, .61)
        if style in ("island","cave","summit"):
            for k in (3,6,11,14):
                self.drum(at+k, ("wood" if style=="island" else "low") if k%2 else "high",
                          .125 if k%2 else .096, .47 if k%2 else -.49)
        bass = "pick" if style in ("city","rock","island") else (
            "sub" if style in ("ice","deep","cave") else "bass")
        steps = [(0,0,7),(8,7,4)] if bridge else GROOVES[style][2]
        for k, semitones, span in steps:
            if fill and k >= 12:
                continue
            pitch = root+semitones
            if k == 14 and bar%2:
                pitch = next_root-1 if root<next_root else next_root+1
            if semitones == 10 and not bar%2:
                pitch = root+12
            self.play(self.bass, at+k, bass, pitch, .89*span, .383 if pitch<=41 else .273)

    def harmony(self, bar, root, keys):
        style, at = self.theme.groove, bar*16
        breakdown = 16 <= bar < 24
        if style in ("city","island"):
            rhythm = (1,6,10,14) if style=="city" else (0,3,6,11)
            for i, k in enumerate(rhythm):
                for j, pitch in enumerate(keys):
                    self.play(self.chords, at+k+.046*j, "chop" if i%2 else "keys",
                              pitch, 1.48 if i%2 else 2.7, .092, (-.55,.45,-.34,.67)[j])
        if style == "rock" and not breakdown:
            for k in (0,3,6,8,10,12,14):
                for delay, pan in ((0,-.74),(.15,.74)):
                    self.play(self.chords, at+k+delay, "fifth", root+12, 1.45 if k%4 else 2.5,
                              .115 if k%4 else .15, pan)
        for j, pitch in enumerate(keys):
            if style in ("city","island","rock") and not breakdown:
                continue
            self.play(self.chords, at, "pad", pitch, 15.58, .072, (-.57,.65,.43,-.48)[j])
            if style == "summit" and not breakdown:
                for k in (0,6,11):
                    self.play(self.chords, at+k, "horn", pitch, 1.48, .045, (-1)**j*.4)
        if style in ("city","island","rock","summit") and not breakdown:
            return
        pattern = {
            "orbit": (0,1,2,3,1,2,3,4), "ice": (3,1,2,0,4,2,3,1),
            "deep": (0,2,3,4,5,3,1,3), "sky": (1,2,3,2,0,1,3,2),
            "cave": (3,0,2,1,0,3,4,2)
        }.get(style, (0,2,1,3,2,4,3,1))
        for k in range(16):
            if style != "orbit" and not breakdown and k%2 == 0:
                continue
            index = pattern[(k if style=="orbit" or breakdown else k//2) % 8]
            pitch = keys[index%4] + 12*(index//4)
            if breakdown and bar >= 20:
                pitch += 12
            part = "crystal" if style == "cave" else "pluck"
            self.play(self.chords, at+k, part, pitch, 1.32,
                      .145 if breakdown else .089, math.sin(k*1.02)*.68)

    def tune(self, bar, keys, notes):
        theme = self.theme
        # The middle eight lets the arpeggios take over. Bring back fragments
        # of the hook on alternate bars before the full harmonised return.
        bridge = 16 <= bar < 24
        if bridge and bar%2 == 0:
            return
        voice = theme.reply if 8 <= bar < 16 or bridge else theme.lead
        gain = {"keys": .37, "pan": .259, "guitar": .185, "stack": .148, "crystal": .284,
                "flute": .21, "prism": .206, "pulse": .161, "horn": .187, "reed": .186,
                "tide": .149, "bamboo": .236, "silk": .27}[voice]
        for k, pitch, ticks in notes:
            if bridge and k >= 10:
                continue
            at = bar*16+k
            hold = ticks*(.84 if ticks<=2 else .94)
            self.play(self.lead, at, voice, pitch, hold, gain*(.85 if bridge else 1))
            if voice=="silk" and ticks>=4:
                for j in range(1,ticks):
                    self.play(self.lead, at+j, voice, pitch, .76, .138, .24*(-1)**j)
            if voice=="bamboo" and ticks>=3:
                self.play(self.chords, at+.02, "silk", pitch-12, ticks*.92, .197, -.33)
            if bar >= 24 and (ticks>=3 or (bar%2 and k%4==0)):
                lower = max(n for n in keys+[n+12 for n in keys] if n<=pitch-3)
                self.play(self.lead, at+.064, "flute" if voice!="flute" else "keys",
                          lower, .95*hold, .093, -.32)
            if theme.groove in ("summit","rock","orbit") and ticks>=4:
                self.play(self.lead, at+.09, "horn", pitch-12, hold*.96, .061, .36)
            if voice=="guitar" and ticks>=3:
                self.play(self.lead, at+.038, "fifth", pitch-12, hold*.92, .079, -.27)
            if theme.groove == "cave" and ticks>=3:
                self.play(self.chords, at+4, "crystal", pitch-12, hold, .128, .55)


def arrange(theme):
    parts = score(theme)
    # A, B, instrumental (A harmony), harmonised A, closing phrase.
    bars = parts[:16]+parts[:8]+parts[:8]+parts[16:]
    mix = Mix(theme)
    for i, (root, keys, melody) in enumerate(bars):
        mix.rhythm(i,root,bars[(i+1)%len(bars)][0])
        mix.harmony(i,root,keys)
        mix.tune(i,keys,melody)
    synth.cache_clear()
    return mix


def finish(mix):
    """Stereo sends wrap onto the first bar. Keep the centre free for calls."""
    style = mix.theme.groove
    dry = mix.lead
    echoed = dry.copy()
    send = {"cave": .316, "deep": .24, "rock": .119, "city": .09}.get(style,.165)
    for n, pan in enumerate((.72,-.72,.46),1):
        shifted = np.roll(dry[:,::-1], round(n*3*mix.tick*RATE), axis=0)
        echoed += shifted * (send*.54**(n-1)) * np.sqrt([1-pan,1+pan])
    # Separate the doubles without cancelling the dry centre on mono phones.
    width = {"rock": .31, "sky": .28, "deep": .32, "summit": .24, "cave": .22}.get(style,.145)
    for c, lag in enumerate((.0157,.0243)):
        echoed[:,c] += width*np.roll(dry[:,c],round(lag*RATE))
    # Release against the kick, including the last pickup before the loop.
    env = np.zeros(mix.size, np.float32)
    t = clock(.23)
    release = (1-np.exp(-t*750))*np.exp(-15*t)
    for beat in np.flatnonzero(mix.duck):
        ix = (beat+np.arange(len(t))) % mix.size
        env[ix] = np.maximum(env[ix],release)
    pump = env[:,None]
    wet = echoed+mix.chords*(1-.38*pump)
    tail = {"cave": 1.62, "deep": 1.1, "ice": .85}.get(style,.62)
    for c in (0,1):
        t = clock(tail)
        space = mix.rng.normal(0,1,len(t))*np.exp(-5*t/tail)*(t>.023)
        space = np.convolve(space, np.hanning(6), mode="same")
        space *= (.29 if style in ("cave","deep") else .168)/np.linalg.norm(space)
        ir = np.zeros(mix.size, np.float32)
        ir[:len(space)] = space
        wet[:,c] += np.fft.irfft(np.fft.rfft(ir)*np.fft.rfft(dry[:,c]), n=mix.size)
    data = wet*(1-.085*pump)+mix.bass*(1-.61*pump)+mix.drums
    # Gentle high pass, open up the high mids and reserve headroom for the effects.
    hz = np.fft.rfftfreq(mix.size,1/RATE)
    eq = (1-np.exp(-(hz/32)**4))*(1+.16*hz/(hz+1600))
    for c in (0,1):
        data[:,c] = np.fft.irfft(np.fft.rfft(data[:,c])*eq,n=mix.size)
    data *= .335 / np.sqrt(np.mean(data**2))
    audio = .705*np.tanh(data)
    # Roll off the very top after saturation to reduce inter-sample peaks.
    limit = 1 / np.sqrt(1 + (hz/8830)**18)
    for c in (0,1):
        audio[:,c] = np.fft.irfft(np.fft.rfft(audio[:,c])*limit,n=mix.size)
    edge = round(.005*RATE)
    fade = np.sin(np.linspace(0,np.pi/2,edge))[:,None]**2
    audio[:edge] *= fade
    audio[-edge:] *= fade[::-1]
    return audio


def render(theme, out):
    music = finish(arrange(theme))
    path = out / (theme.name+".wav")
    with wave.open(str(path),"wb") as wav:
        wav.setparams((2,2,RATE,0,"NONE",""))
        wav.writeframes(np.round(32767*music).astype("<i2").tobytes())
    print(f"{theme.name} {theme.bpm} BPM  {len(music)/RATE:.3f}s  "
          f"peak {abs(music).max():.3f}  RMS {np.mean(music**2)**.5:.3f}", flush=True)
