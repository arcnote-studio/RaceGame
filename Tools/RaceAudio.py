"""Rebuild the race calls, original finish cue and flight loop. Run from the repository root.
Python 3.12, numpy 2.3.5. Voice rendering also needs onnxruntime 1.32.0.
python Tools/RaceAudio.py --voice-dir <directory> --music --race --stages
Voice directory contents: tokenizer.json, onnx/model.onnx and voices/af_heart.bin
(saved by basename) from https://huggingface.co/onnx-community/Kokoro-82M-v1.0-ONNX
revision 1939ad2a8e416c0acfeecc08a694d14ef25f2231. No TTS runtime in the player.
"""
import argparse
import json
from pathlib import Path
import wave

import numpy as np

RATE = 24000
OUT = Path("Assets/Resources/RaceAudio")
TAU = 2 * np.pi


def save(name, data, peak):
    # Fade at both boundaries. Store interleaved signed little-endian PCM.
    size = len(data)
    data -= data.mean(axis=0)
    edge = round(.005 * RATE)
    ramp = np.linspace(0, 1, edge) ** 2
    if data.ndim == 2:
        ramp = ramp[:, None]
    data[:edge] *= ramp
    data[-edge:] *= ramp[::-1]
    data *= peak / np.max(abs(data))
    with wave.open(str(OUT / (name + ".wav")), "wb") as file:
        file.setparams((1 if data.ndim == 1 else 2, 2, RATE, 0, "NONE", ""))
        file.writeframes(np.round(data * 32767).astype("<i2").tobytes())
    print(name, round(size / RATE, 3), "s, RMS", round(np.mean(data**2)**.5, 3))


def calls(root):
    import onnxruntime as ort
    engine = ort.InferenceSession(str(root / "model.onnx"), providers=["CPUExecutionProvider"])
    vocab = json.loads((root / "tokenizer.json").read_text(encoding="utf-8"))["model"]["vocab"]
    voice = np.fromfile(root / "af_heart.bin", np.float32).reshape(-1, 256)
    # Broad American pronunciation, one event per file. No intervening silence.
    cues = [
        ("Three", "θɹˈi!", 1.0), ("Two", "tˈu!", 1.0), ("One", "wˈʌn!", 1.0),
        ("Go", "ɡˈOː!", 1.02), ("SecondLap", "sˈɛkənd lˈæp!", .99),
        ("FinalLap", "fˈInəl lˈæp!", .93), ("Finish", "ɹˈAs kəmplˈit!", 1.0),
    ]
    for name, phones, speed in cues:
        tokens = [vocab[c] for c in phones]
        sound = engine.run(None, {"input_ids": np.array([[0, *tokens, 0]], np.int64),
                                  "style": voice[len(tokens):len(tokens)+1],
                                  "speed": np.array([speed], np.float32)})[0].ravel()
        active = np.where(abs(sound) > .003 * np.max(abs(sound)))[0]
        sound = sound[max(0, active[0]-290):active[-1]+600].astype(float)
        # Light high shelf, a soft limiter and a quiet double for the ship's comms.
        sound = sound + .45 * np.diff(sound, prepend=0)
        sound = np.tanh(1.75 * sound / np.max(abs(sound)))
        mixed = np.pad(sound, (0, int(.19 * RATE)))
        for delay, gain in [(.021, .115), (.085, .095), (.161, .052)]:
            start = round(delay * RATE)
            mixed[start:start+len(sound)] += gain * sound
        save(name, mixed, .86)

def finish_cue():
    # "Afterglow" — 150 BPM, A major. The downbeat at 5.6s welcomes the results.
    rng = np.random.default_rng(2718)
    beat = .4
    mix = np.zeros((int(9.2 * RATE), 2))

    def add(at, wave, level, pan=0):
        n = round(at * beat * RATE)
        data = wave[:len(mix)-n]
        mix[n:n+len(data)] += data[:, None] * level * np.sqrt([1-pan, 1+pan])

    def note(at, midi, length, kind, level, pan=0):
        release = dict(pad=.85, bass=.08, lead=.24, bell=.48)[kind]
        hold = length * beat
        t = np.arange(int((hold+release)*RATE)) / RATE
        f = 440 * 2**((midi-69)/12)
        p = TAU*f*t
        env = np.minimum(1, t/(.046 if kind == "pad" else .006))
        env *= np.exp(-5 * np.maximum(t-hold, 0) / release)
        if kind == "pad":
            x = np.sin(p) + .6*np.sin(p*1.003) + .35*np.sin(p*1.997) + .26*np.sin(p*3.006)
            x *= .75+.25*np.cos(TAU*t*2.5)
        elif kind == "bass":
            x = np.tanh(1.15*np.sin(p)+.33*np.sin(2*p)+.19*np.sin(3*p)*np.exp(-8*t))
        elif kind == "bell":
            x = np.sin(p+1.15*np.sin(2.01*p)*np.exp(-14*t))*np.exp(-7*t)
        else:
            q = p + .16*np.sin(35*t)*np.minimum(1,t*5)
            x = np.sin(q)+.59*np.sin(q*.996)+.43*np.sin(q*2.005)+.22*np.sin(q*3)
            x *= (.46+.54*np.exp(-8*t))
        add(at, x*env, level, pan)

    # Brass-like pads, glinting arpeggio and syncopated octave bass.
    for at, span, bass, chord in [
        (0,4,38,[54,57,61,64]), (4,4,40,[56,59,62,66]),
        (8,2,37,[52,56,59,64]), (10,2,42,[57,61,64,68]),
        (12,2,38,[54,57,61,64]), (14,2,40,[56,59,64,68]), (16,4,33,[52,57,61,71])
    ]:
        for index, pitch in enumerate(chord):
            note(at, pitch, span*.9, "pad", .088 if at else .052, [-.56,.38,-.27,.71][index])
        for step in range(span*2):
            t = at + .5*step
            if t >= 19:
                break
            note(t, chord[[0,2,1,3][step%4]]+12, .30, "bell", .13 if t < 16 else .085, .56*(-1)**step)
            if t >= 2:
                note(t, bass+(12 if step%4 == 3 else 0), .39, "bass", .24 if not step%2 else .155)

    for at, pitch, length in [
        (2,69,.4), (2.5,73,.4), (3,76,.8), (4,78,1.25), (5.5,76,.38),
        (6,71,.8), (7,68,.44), (7.5,71,.4), (8,73,1.25), (9.5,71,.35),
        (10,69,.5), (10.75,73,.6), (11.5,76,.34), (12,78,.75),
        (13,81,.75), (14,83,1), (15,80,.72), (16,81,1.72)
    ]:
        note(at, pitch, length, "lead", .16)
        note(at+.75, pitch, length, "lead", .041, .48)
        note(at+1.5, pitch, length, "lead", .019, -.55)
    for n, pitch in enumerate([69,73,76,81,83,88]):
        note(16+n*.24, pitch, .85, "bell", .18, -.55+.19*n)

    # Kick, snare, syncopated hats and crash. No sampled instruments.
    t = np.arange(int(1.45*RATE)) / RATE
    noise = np.diff(rng.normal(0,.37,len(t)), prepend=0)
    kick = np.sin(TAU*(54*t+2.65*(1-np.exp(-44*t))))*np.exp(-10*t)
    snare = (.53*np.sin(TAU*192*t)*np.exp(-32*t)+noise)*np.exp(-16*t)
    for k in range(2,17):
        if k%2 == 0 or k in (7,15):
            add(k, kick, .57)
        if k%2:
            add(k, snare, .39)
        if k < 16:
            add(k+.5, noise*np.exp(-28*t), .155, (-1)**k*.42)
    for k in (0,4,10,16):
        add(k, noise*np.exp(-4*t), .12, -.12)
    dry = mix.copy()
    for lag, weight in [(.031,.075),(.052,.061),(.099,.052),(.14,.048),(.235,.037),(.303,.032)]:
        i = round(lag * RATE)
        mix[i:] += weight*dry[:-i,::-1]
    mix[-RATE:] *= np.linspace(1, 0, RATE)[:, None]**2
    save("Afterglow", np.tanh(mix*1.45), .85)


def race_loop():
    """Updraft — 24 bars in F# minor at 150 BPM. Wrap every release into bar one."""
    beat = .4
    mix = np.zeros((round(96 * beat * RATE), 2))
    rng = np.random.default_rng(187)
    def add(at, signal, gain, pan=0):
        start = round(at*beat*RATE) % len(mix)
        audio = signal[:, None]*gain*np.sqrt([1-pan, 1+pan])
        n = min(len(audio), len(mix)-start)
        mix[start:start+n] += audio[:n]
        mix[:len(audio)-n] += audio[n:]

    def play(at, pitch, span, part, level, pan=0):
        release = (.08, .46, .24, .28)[part]
        hold = span*beat
        t = np.arange(round((hold+release)*RATE))/RATE
        p = TAU*440*2**((pitch-69)/12)*t
        env = np.minimum(1, t/(.05 if part == 1 else .005))
        env *= np.exp(-6*np.maximum(0, t-hold)/release)
        if part == 0:
            x = np.tanh(1.1*np.sin(p)+.54*np.sin(2*p)+.37*np.sin(3*p)*np.exp(-14*t))
        elif part == 1:
            x = np.sin(p)+.7*np.sin(.996*p)+.4*np.sin(2.006*p)
            env *= .65-.35*np.cos(TAU*t/beat)
        elif part == 2:
            x = np.sin(p+1.65*np.sin(2*p)*np.exp(-16*t))*np.exp(-9*t)
        else:
            q = p+.13*np.sin(32*t)
            x = (np.sin(q)+.48*np.sin(1.004*q)+.35*np.sin(2*q)+.14*np.sin(3*q))
            env *= .59+.41*np.exp(-14*t)
        add(at, env*x, level, pan)

    chords = [(30,[57,61,64,68]), (26,[54,57,61,64]), (33,[57,59,61,64]),
              (28,[56,59,64,66]), (35,[54,57,59,62]), (37,[56,59,61,65])]
    t = np.arange(RATE)/RATE
    hiss = np.diff(rng.normal(0,.33,len(t)), prepend=0)
    kick = np.sin(TAU*(53*t+2.9*(1-np.exp(-48*t))))*np.exp(-12*t)
    clap = (.53*np.sin(TAU*187*t)*np.exp(-34*t)+hiss)*np.exp(-17*t)
    for bar, change in enumerate([0,1,2,3,0,1,4,5, 1,3,0,0,1,3,4,5, 0,3,2,1,4,1,3,5]):
        at = bar*4
        bass, chord = chords[change]
        for k, pitch in enumerate(chord):
            play(at, pitch, 3.8, 1, .078, (.5,-.6,.32,-.3)[k])
        build = 16 <= bar < 20
        for k in range(4):
            if not build or k == 0:
                add(at+k, kick, .59)
            if k%2:
                add(at+k, clap, .36 if not build else .15)
            if not build:
                add(at+k+.5, hiss*np.exp(-29*t), .15, .23)
                add(at+k+.75, hiss*np.exp(-72*t), .053, -.48)
            play(at+k+.5, bass, .43, 0, .34)
            if k in (0, 2) and not build:
                play(at+k+.25, bass+12, .19, 0, .14)
            pitch = chord[(0,2,1,3)[(k+bar)%4]]+12
            play(at+k+.25, pitch, .21, 2, .112, (-1)**k*.57)
            play(at+k+1, pitch, .21, 2, .035, -(-1)**k*.52)
        if bar in (0,8,16,20):
            add(at, hiss*np.exp(-4*t), .13)
        if bar in (7,15,23):
            for k in range(4):
                add(at+3+k*.25, clap, .1+k*.041, -.4+k*.2)

    phrase = [(0,73,1.2),(1.5,76,.6),(2.5,78,1.2),(4,76,.68),(5,71,.6),
              (6,68,1.55),(8,69,.8),(9.5,73,.36),(10,76,1.4),(12,71,1.4),
              (13.5,69,.4),(14,68,.7),(15,64,.57)]
    for start in (32,48,80):
        for offset, pitch, span in phrase:
            if start != 32 and offset >= 12:
                pitch = {71:73,69:71,68:68,64:65}[pitch]
            play(start+offset, pitch, span, 3, .136)
            play(start+offset+.75, pitch, span, 3, .049, .54)
            play(start+offset+1.5, pitch, span, 3, .022, -.52)
    mix += .076*np.roll(mix[:,::-1], round(.057*RATE), axis=0)
    save("Updraft", np.tanh(1.36*mix), .81)


def stage_loop(coast):
    """Surfline: 132 BPM syncopated keys. Apogee: 164 BPM rising broken chords."""
    beat = 60 / (132 if coast else 164)
    mix = np.zeros((round(96*beat*RATE), 2))
    rng = np.random.default_rng(2205 if coast else 930)

    def add(at, signal, gain, pan=0):
        start = round(at*beat*RATE) % len(mix)
        audio = signal[:, None]*gain*np.sqrt([1-pan, 1+pan])
        n = min(len(audio), len(mix)-start)
        mix[start:start+n] += audio[:n]
        mix[:len(audio)-n] += audio[n:]

    def note(at, pitch, span, layer, level, pan=0):
        hold = span*beat
        release = (.095, .34, .28, .38)[layer]
        t = np.arange(round((hold+release)*RATE))/RATE
        p = TAU*440*2**((pitch-69)/12)*t
        attack = (.003, .006 if coast else .054, .002, .014)[layer]
        env = (1-np.exp(-t/attack))*np.exp(-6*np.maximum(0, t-hold)/release)
        if layer == 0:
            # Plucked bass with a short falling attack on the coast.
            p += (1.7 if coast else .45)*(1-np.exp(-72*t))
            x = np.sin(p)+.52*np.sin(2*p)+.26*np.sin(3*p)*np.exp(-9*t)
            x = np.tanh(x*(1.21 if coast else 1.72))
        elif layer == 1:
            if coast:
                x = np.sin(p+.75*np.sin(2*p)*np.exp(-11*t))+.49*np.sin(2.008*p)
                env *= np.exp(-2.1*t)
            else:
                x = np.sin(.997*p)+np.sin(p)*.61+np.sin(2.004*p)*.22
                env *= .66-.34*np.cos(TAU*t/beat)
        elif layer == 2:
            x = np.sin(p+.85*np.sin(p*2)*np.exp(-25*t))
            x += .39*np.sin((3.98 if coast else 2.006)*p)*np.exp(-18*t)
            env *= np.exp(-(7.6 if coast else 13)*t)
        else:
            q = p+.14*np.sin(32*t)*(1-np.exp(-7*t))
            x = np.sin(q)+.52*np.sin(1.004*q)+.37*np.sin(2*q+.33)
            if not coast:
                x += .26*np.sin(3.004*q)+.18*np.sin(4*q)
            env *= .71+.29*np.exp(-22*t)
        add(at, x*env, level, pan)

    t = np.arange(RATE)/RATE
    noise = rng.normal(0, .29, len(t))
    hiss = np.diff(noise, prepend=0)
    kick = (np.sin(TAU*(54*t+2.12*(1-np.exp(-52*t))))+.35*hiss*np.exp(-173*t))*np.exp(-11*t)
    snap = .63*np.sin(TAU*(191*t+.42*(1-np.exp(-96*t))))*np.exp(-38*t)
    snare = snap+(noise+.45*hiss)*np.exp(-18*t)
    hat = hiss*np.exp(-45*t)
    conga = np.sin(TAU*(348*t+.81*(1-np.exp(-103*t))))*np.exp(-25*t)
    if coast:  # A major, F#m7, Dmaj9, E6, Bm7, C#m
        chords = [(33,[56,59,61,64]), (30,[57,61,64,68]), (38,[54,57,61,64]),
                  (28,[56,59,61,64]), (35,[54,57,62,66]), (37,[56,59,61,64])]
        changes = [0,3,1,2,0,5,4,3, 2,3,5,1,2,5,4,3, 1,3,2,0,4,5,2,3]
        melody = [(0,76,.7),(.75,73,.31),(1.5,71,.35),(2,69,1.2),(3.5,71,.41),
                  (4,68,.45),(4.75,71,.41),(5.5,73,.7),(7,76,.44),
                  (8,78,.82),(9.5,76,.42),(10,73,.51),(10.75,69,.93),
                  (12.5,71,.39),(13,69,.52),(13.75,66,.42),(14.5,64,1.05)]
    else:  # D minor, Bbmaj7, Fadd9, C, Gm9, A7
        chords = [(38,[53,57,62,65]), (34,[53,57,62,65]), (29,[53,57,60,67]),
                  (36,[52,55,60,64]), (31,[53,57,58,62]), (33,[52,55,61,64])]
        changes = [0,1,2,3,0,1,4,5, 1,3,0,2,1,3,4,5, 0,1,2,3,4,1,3,5]
        melody = [(0,69,1.12),(1.5,72,.42),(2,74,1.65),(4,77,.8),(5,76,.54),
                  (6,74,1.36),(7.5,72,.44),(8,69,.42),(8.75,72,.48),
                  (9.5,77,.75),(11,79,.72),(12,81,1.45),(13.5,79,.75),(15,76,.62)]

    for bar, idx in enumerate(changes):
        at = bar*4
        bass, voicing = chords[idx]
        breakaway = 8 <= bar < 12
        if coast:
            for offset in (0, 1.5, 2.75):
                for k, pitch in enumerate(voicing):
                    note(at+offset, pitch, .83, 1, .079, (.43,-.45,.29,-.31)[k])
            steps = [(0,0,.62),(.75,12,.38),(1.5,0,.71),(2.5,7,.45),(3.25,12,.49)]
            kicks = [0,1,2,3]
        else:
            for k, pitch in enumerate(voicing):
                note(at, pitch, 3.79, 1, .071, (.58,-.66,.37,-.42)[k])
            steps = [(0,0,.68),(1,0,.32),(1.5,12,.34),(2,0,.36),(2.75,0,.46),(3.5,12,.36)]
            kicks = [0,1.5,2.5] if bar%2 else [0,.75,2,2.75]
        for pos, octaves, span in steps:
            note(at+pos, bass+octaves, span, 0, .28 if octaves==0 else .177)
        for offset in ([0] if breakaway else kicks):
            add(at+offset, kick, .64)
        for k in range(4):
            if k%2 and not breakaway:
                add(at+k, snare, .34 if coast else .49)
                add(at+k+.057, hiss*np.exp(-26*t), .13, -.31)
            add(at+k+.5, hiss*np.exp(-27*t), .131, .43)
            add(at+k+.764, hat, .062, -.42)
            if coast:
                add(at+k+.25, conga, .066 if k%2 else .12, -.46)
                arps = [(.5, voicing[(k+bar)%4]+12)]
            else:
                arps = [(.0,voicing[k]+12),(.25,voicing[(k+2)%4]+12),(.5,voicing[k]+24)]
            for offset, pitch in arps:
                pos = at+k+offset
                note(pos,pitch,.37,2,.166 if coast else .092,(-1)**k*.55)
                note(pos+.75,pitch,.32,2,.034,-(-1)**k*.58)
        if bar%8 == 7:
            for k in range(4):
                add(at+3+k*.25,snare,.11+k*.065,-.47+.31*k)
        if bar in (0,8,12,16):
            add(at,hiss*np.exp(-4.5*t),.15)

    for start in (0,16,48,64,80):
        for offset,pitch,span in melody:
            if start in (16,48,80) and offset>=12:
                pitch = ({71:76,69:73,66:71,64:68} if coast else {81:76,79:73,76:69})[pitch]
            if start==48 and offset<8:
                continue
            note(start+offset,pitch,span,3,.131)
            note(start+offset+.75,pitch,span,3,.034,.48)
            note(start+offset+1.5,pitch,span,3,.017,-.53)
    mix += .089*np.roll(mix[:,::-1], round(.052*RATE), axis=0)
    save("Surfline" if coast else "Apogee", np.tanh(1.29*mix), .78)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--voice-dir", type=Path)
    parser.add_argument("--music", action="store_true")
    parser.add_argument("--race", action="store_true")
    parser.add_argument("--stages", action="store_true")
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if args.voice_dir:
        calls(args.voice_dir)
    if args.music:
        finish_cue()
    if args.race:
        race_loop()
    if args.stages:
        stage_loop(False)
        stage_loop(True)
