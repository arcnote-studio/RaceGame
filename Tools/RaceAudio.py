"""Build the race calls, original finish cue and optional arrangement guides.
Run from the repository root. Use CourseMusic.py for the released course loops.
Python 3.12, numpy 2.3.5. Voice rendering also needs onnxruntime 1.32.0.
python Tools/RaceAudio.py --voice-dir <directory> --music --race --stages
Voice directory contents: tokenizer.json, onnx/model.onnx and voices/af_heart.bin.
Use --announcer Male (am_michael.bin) or Pop (af_sky.bin and af_bella.bin)
to render the unlockable calls separately. All voices are in voices/
(also accepts a flat directory) from https://huggingface.co/onnx-community/Kokoro-82M-v1.0-ONNX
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


def calls(root, announcer=""):
    import onnxruntime as ort
    def asset(folder, name):
        path = root / folder / name
        return path if path.is_file() else root / name
    engine = ort.InferenceSession(str(asset("onnx", "model.onnx")), providers=["CPUExecutionProvider"])
    vocab = json.loads((root / "tokenizer.json").read_text(encoding="utf-8"))["model"]["vocab"]
    def style(name):
        return np.fromfile(asset("voices", name+".bin"), np.float32).reshape(-1, 256)
    if announcer == "Male":
        voice = style("am_michael")
    elif announcer == "Pop":
        voice = .62*style("af_sky") + .38*style("af_bella")
    else:
        voice = style("af_heart")
    # Broad American pronunciation, one event per file. No intervening silence.
    cues = [
        ("Three", "θɹˈi!", 1.0), ("Two", "tˈu!", 1.0), ("One", "wˈʌn!", 1.0),
        ("Go", "ɡˈOː!", 1.02), ("SecondLap", "sˈɛkənd lˈæp!", .99),
        ("FinalLap", "fˈInəl lˈæp!", .93), ("Finish", "ɹˈAs kəmplˈit!", 1.0),
        ("EnemyDown", "ˈɛnəmi dˈWn!", 1.06),
    ]
    for name, phones, speed in cues:
        speed *= {"Male": .99, "Pop": 1.02}.get(announcer, 1.)
        tokens = [vocab[c] for c in phones]
        sound = engine.run(None, {"input_ids": np.array([[0, *tokens, 0]], np.int64),
                                  "style": voice[len(tokens):len(tokens)+1],
                                  "speed": np.array([speed], np.float32)})[0].ravel()
        active = np.where(abs(sound) > .003 * np.max(abs(sound)))[0]
        sound = sound[max(0, active[0]-290):active[-1]+600].astype(float)
        if announcer == "Pop":
            # A light upward inflection on the last stressed vowel.
            t = np.linspace(0, 1, len(sound))
            steps = 1.35 + .8*np.cos(2*np.pi*(t-.13)) + 1.7*np.exp(-((t-.80)/.16)**2)
            positions = np.cumsum(2**(steps/12)) - 1
            sound = np.interp(positions[positions < len(sound)-1], np.arange(len(sound)), sound)
        # Light high shelf, a soft limiter and a quiet double for the ship's comms.
        sound = sound + .45 * np.diff(sound, prepend=0)
        # Keep the first syllable intelligible over the tail of a rival explosion.
        drive = 2.65 if name == "EnemyDown" else 1.75
        if announcer == "Male" and name != "EnemyDown":
            drive = 3.15 if name == "FinalLap" else 2.4
        sound = np.tanh(drive * sound / np.max(abs(sound)))
        mixed = np.pad(sound, (0, int(.19 * RATE)))
        for delay, gain in [(.021, .115), (.085, .095), (.161, .052)]:
            start = round(delay * RATE)
            mixed[start:start+len(sound)] += gain * sound
        save(announcer + name, mixed, .86)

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


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--voice-dir", type=Path)
    parser.add_argument("--announcer", choices=["Male", "Pop"], default=None)
    parser.add_argument("--music", action="store_true")
    parser.add_argument("--race", action="store_true", help="Write the SKYLINE guide in Library/CourseGuides")
    parser.add_argument("--stages", action="store_true", help="Write remaining guides in Library/CourseGuides")
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if args.voice_dir:
        calls(args.voice_dir, args.announcer or "")
    if args.music:
        finish_cue()
    if args.race or args.stages:
        from FlightMusic import render
        from RaceScore import THEMES
        guides = Path("Library/CourseGuides")
        guides.mkdir(parents=True, exist_ok=True)
        for index, theme in enumerate(THEMES):
            if (index == 0 and args.race) or (index > 0 and args.stages):
                render(theme, guides)
