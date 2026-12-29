"""SKY GUN RACE effects. Run python Tools/FlightEffects.py at the project root.
Requires numpy, scipy and soundfile. See AudioSources/README.md for recording credits.
"""
from pathlib import Path
import wave

import numpy as np
import soundfile as sf
from scipy.signal import butter, resample_poly, sosfilt

RATE = 48000
OUT = Path("Assets/Resources/RaceAudio")
TAU = 2 * np.pi


def clock(seconds):
    return np.arange(round(RATE * seconds)) / RATE


def band(t, seed, low, high):
    """A different noise field for every layer, with soft spectral edges."""
    bins = np.fft.rfftfreq(t.size, 1 / RATE)
    wind = np.fft.rfft(np.random.default_rng(seed).standard_normal(t.shape))
    curve = np.exp(-(bins / high)**4) * (1 - np.exp(-(bins / low)**4))
    x = np.fft.irfft(wind * curve, n=len(t))
    return x / x.std()


def later(x, seconds):
    n = round(RATE * seconds)
    return np.pad(x, (n, 0))[:len(x)]


def env(t, attack, release):
    return (1 - np.exp(-t / attack)) * np.exp(-t / release)


def write_gate(name, x, level):
    # Remove subsonics and tame high fizz before the file goes through Unity.
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    filt = np.exp(-(f / 11700)**6) * (1 - np.exp(-(f / 42)**4))
    x = np.fft.irfft(np.fft.rfft(x) * filt, n=len(x))
    x = np.tanh(x) * level
    x[:16] *= np.linspace(0, 1, 16)
    x[-800:] *= np.linspace(1, 0, 800)**2
    with wave.open(str(OUT / (name + ".wav")), "wb") as dst:
        dst.setparams((1, 2, RATE, 0, "NONE", "NONE"))
        dst.writeframes(np.round(32767 * x).astype("<i2").tobytes())
    print(name, len(x), "peak %.2f   RMS %.1f dB" %
          (np.max(np.abs(x)), 10 * np.log10(np.mean(x*x))))


SOURCES = Path(__file__).with_name("AudioSources")


def sample(t, name, rate=1.0, offset=0.0):
    with wave.open(str(SOURCES / (name + ".wav")), "rb") as f:
        assert f.getnchannels() == 1 and f.getframerate() == RATE
        x = np.frombuffer(f.readframes(f.getnframes()), "<i2").astype(float)
    x /= np.max(np.abs(x))
    start = max(0, np.argmax(np.abs(x) > .035)-24)
    return np.interp(start + (offset + t * rate) * RATE, np.arange(len(x)), x, left=0, right=0)


def room(x, seed, duration, low=260):
    # A short, irregular field of reflections, darkening towards the release.
    t = clock(duration)
    impulse = band(t, seed, low, 3900) * env(t, .007, duration*.24)
    impulse /= np.linalg.norm(impulse)
    size = len(t)+len(x)
    blurred = np.fft.irfft(np.fft.rfft(x, size)*np.fft.rfft(impulse, size), size)
    return blurred[:len(x)]


# The approved ring is kept sample-for-sample, including the original limiter.
def ring():
    """Pressure front, expansion, then the wake of a jet. No pitched motor layer."""
    t = clock(.963)
    k = 2210
    # The gate answers with an upward harmonic sweep before the engine kicks.
    tone = np.zeros_like(t)
    for i, f in enumerate([523.25, 784, 1046.5, 1568]):
        phase = TAU*f*(t-.0019*(1-np.exp(-t/.016)))
        bell = np.sin(phase) + .27*np.sin(phase*2.008)
        tone += later(.43*bell*env(t,.002,.108+.017*i),.042*i)
    tone += .36*later(tone,.167)
    # Broadband front with a close double impulse rather than a repeating pitch.
    pulse = TAU*(66*t + 1.85*(1-np.exp(-t/.011)))
    pressure = (np.sin(pulse)+.53*np.sin(2.07*pulse))*env(t,.0014,.058)
    front = band(t,k,1360,7200)*env(t,.001,.022)
    body = band(t,k+1,72,335)*env(t,.012,.193)
    air = band(t,k+2,315,2050)*env(t,.03,.194)
    spray = band(t,k+3,1700,7900)*env(t,.081,.235)
    sweep = np.exp(-((t-.091)/.085)**2)
    diffuse = 1+.133*band(t,k+5,4,24)
    blast = (.78*body+(.81+.29*sweep)*air+.38*spray)*diffuse
    blast += .69*pressure+.55*front+.27*later(front,.019)
    blast += .36*band(t,k+4,80,720)*env(t,.19,.32)
    blast *= 1-np.clip((t-.47)/.28,0,1)
    dry = later(blast*.84,.061)+tone
    write_gate("Gate",dry+.21*later(dry,.043),.84)


def master(x, peak, drive, loop=False):
    """Smooth band limits, preserve the leading edge, then control additive peaks."""
    f = np.fft.rfftfreq(len(x), 1/RATE)
    filt = np.exp(-(f/13400)**8) * (1 - np.exp(-(f/43)**4))
    if not loop:
        x[:12] *= np.linspace(0, 1, 12)
        tail = min(len(x)//5, 1440)
        x[-tail:] *= np.linspace(1, 0, tail)**2
    x = np.fft.irfft(np.fft.rfft(x) * filt, n=len(x))
    x = np.tanh(x * drive/np.max(np.abs(x)))
    if not loop:
        x[:10] *= np.linspace(0, 1, 10)
        x[-144:] *= np.linspace(1, 0, 144)
    x *= peak/np.max(np.abs(x))
    return x


def save(name, x, peak=.8, drive=1.55, loop=False):
    x = master(x,peak,drive,loop)
    pcm = np.round(32767*x).astype('<i2')
    with wave.open(str(OUT / (name+'.wav')), 'wb') as dst:
        dst.setparams((1, 2, RATE, 0, 'NONE', 'NONE'))
        dst.writeframes(pcm.tobytes())
    print('%-14s %4d ms   peak %.2f  RMS %5.1f dB' %
          (name, round(len(x)/48), peak, 10*np.log10(np.mean(x*x))))


def use_recording(cue, source, duration_ms, peak, trim_ms=0):
    """Keep one source recording at its native pitch. Leave room for WebGL AAC."""
    raw, sr = sf.read(SOURCES / source, always_2d=True)
    start = round(sr * trim_ms / 1000)
    mono = raw[start:].mean(axis=1)
    wave48 = resample_poly(mono, RATE, sr)
    lead = round(RATE * .014)
    pcm = np.zeros(round(RATE * duration_ms / 1000))
    sample_count = min(len(wave48), len(pcm) - lead)
    clip = wave48[:sample_count].copy()
    fade = min(round(.010 * RATE), len(clip))
    clip[-fade:] *= np.linspace(1, 0, fade)
    pcm[lead:lead+sample_count] = clip * (peak / np.max(np.abs(clip)))
    sf.write(OUT / (cue + ".wav"), pcm, RATE, subtype="PCM_16")
    print(f"{cue:14} {duration_ms:4d} ms   {source}.ogg")


def save_attack(name, x, peak, drive):
    # In Unity WebGL the decoded clip is attenuated for about 12 ms at
    # the start. Keep the transient after that window. The existing release
    # fade absorbs the shifted tail without lengthening the clip.
    save(name, later(x, .014), peak, drive)


def bend(t, start, end, speed):
    return TAU*(end*t + (start-end)*speed*(1-np.exp(-t/speed)))


def body(t, high, low, decay):
    p = bend(t, high, low, decay*.16)
    return (np.sin(p)+.52*np.sin(2*p)+.25*np.sin(3.04*p))*env(t,.00068,decay)


def tail(x, seed, size=.22, wet=.24):
    return x + wet*room(x,seed,size,194)


def click(t, seed, decay=.006):
    return band(t,seed,1750,10500)*env(t,.00021,decay)


def ping(t, hz, decay, bend_ratio=1.04):
    p = bend(t,hz*bend_ratio,hz,.008)
    return (np.sin(p)+.28*np.sin(2.01*p)+.09*np.sin(3.97*p))*env(t,.0007,decay)


def glide(t, a, b, seconds, colour=.24):
    # A short curved frequency ramp, with the second harmonic receding faster.
    p = bend(t, a, b, seconds)
    return np.sin(p) + colour*np.sin(2*p)*np.exp(-t/(seconds*3))


def plate(t, pitch, decay):
    # Inharmonic shell modes, with high partials damped most quickly.
    return sum(g*np.sin(TAU*pitch*r*t)*env(t,.00035,decay/r**.6)
               for r,g in ((1,.68),(1.51,.43),(2.32,.32),(3.82,.25),(5.43,.12)))


def metal_impact(cue, duration_ms, peak, strikes, attack_ms=0, fade_ms=25):
    """Mix recorded hits with a 14 ms WebGL attack guard."""
    samples = np.zeros(round(duration_ms * RATE / 1000))
    for source, trim_ms, delay_ms, gain, speed_pct in strikes:
        raw, sr = sf.read(SOURCES / source, always_2d=True)
        start = round((14 + delay_ms) * RATE / 1000)
        trim = round(trim_ms * sr / 1000)
        mono = resample_poly(raw[trim:].mean(axis=1), RATE * 100, sr * speed_pct)
        layer = mono[:len(samples) - start]
        if len(layer) != len(samples) - start:
            raise ValueError(f"Recording too short for {cue}: {source}")
        if attack_ms:
            ramp = round(attack_ms * RATE / 1000)
            layer[:ramp] *= np.linspace(0, 1, ramp)
        samples[start:] += layer * (gain / np.max(np.abs(layer)))
    fade = round(fade_ms * RATE / 1000)
    samples[-fade:] *= np.linspace(1, 0, fade)
    samples *= peak / np.max(np.abs(samples))
    return samples


def save_rival_impact(source_dir):
    """Render S27 locally from the six Sound Effect Lab robot hits (see AudioSources)."""
    from itertools import combinations
    layers = []
    t = clock(.536)
    # Let the metal ring between rounds. Rein in the sub-bass that accumulates
    # when ten or more rounds overlap, keeping the audible rattle on phones.
    envelope = np.interp(t, [0, .117, .218, .31, .395, .48, .536],
                         [1, 1, .84, .62, .39, .12, 0])
    rolloff = butter(2, 94, fs=RATE, btype="highpass", output="sos")
    metal = butter(2, [580, 4200], fs=RATE, btype="bandpass", output="sos")
    for stem in ("machine-hit", "machine-hard-hit"):
        for number in (1, 2, 3):
            raw, sr = sf.read(Path(source_dir) / f"{stem}{number}.mp3", always_2d=True)
            mono = resample_poly(raw.mean(axis=1), RATE, sr)
            onset = np.flatnonzero(np.abs(mono) > .03)[0]
            # Keep the strike past WebGL's leading AAC attenuation.
            lead = round(.014 * RATE)
            x = np.pad(mono, (lead, 0))[onset:onset+len(t)].copy()
            x[:lead] *= np.linspace(0, 1, lead)
            x = sosfilt(rolloff, x)
            ring = sosfilt(metal, x)
            x += ring * np.interp(t, [0, .055, .132, .31], [.15, .15, .63, .83])
            x *= envelope
            x[-1] = 0
            layers.append(x / np.sqrt(np.mean(x[:round(.08*RATE)]**2)))

    folder = OUT / "RivalHits"
    folder.mkdir(exist_ok=True)
    for i, j in combinations(range(6), 2):
        # Keep the metal edge just behind the first strike. One voice also feeds both echoes.
        pair = layers[i] + .84 * later(layers[j], .020)
        # Fade the delayed layer too, so every rendered mix ends at zero.
        pair[-round(.008 * RATE):] *= np.linspace(1, 0, round(.008 * RATE))
        rms = np.sqrt(np.mean(pair[:round(.08*RATE)]**2))
        # Keep the metal attack clear beside the lighter target sound.
        pair = .83 * np.tanh(pair * (.281 / rms))
        name = f"Pair{i+1}{j+1}.wav"
        sf.write(folder / name, np.rint(pair * 32768).astype("<i2"), RATE, subtype="PCM_16")


def save_flak_report():
    """Night Raid uses the former ContactBurst clip as a distant flak report."""
    previous_gain = .20
    t = clock(.305)
    burst = .96*sample(t, "explosionCrunch_000", 1.20) + .36*sample(t, "mechanical_explosion", 1.30)
    burst = sosfilt(butter(2, 42, "highpass", fs=RATE, output="sos"), burst)
    burst *= np.minimum(1, t/.001) * np.minimum(1, (.305-t)/.140)
    burst[-1] = 0
    burst *= .315 / np.max(np.abs(burst))
    burst = np.pad(previous_gain * burst, (round((.014+.108)*RATE), 0))
    sf.write(OUT / "ContactBurst.wav", np.rint(burst * 32768).astype("<i2"),
             RATE, subtype="PCM_16")


def weapon_impacts():
    """Short, one-voice weapon hits. Inbound impacts resonate in the cockpit."""
    # Hull panel and a loose fitting. Two close taps, no debris trail.
    t = clock(.248)
    panel = sample(t, "impactPlate_medium_001", 1.35)
    edge = sample(t, "impactMetal_003", 1.47)
    x = panel*1.32 + .74*body(t, 340, 104, .042) + .51*plate(t, 423, .064)
    x += later(.75*edge + .35*plate(t, 241, .053), .031)
    x += .22*later(sample(t, "rattle1", 1.9), .047)
    save_attack("HullHit", tail(x, 4010, .09, .18), .71, 1.68)

    # Cut both impacts from the approved knockout. Preserve its pressure wave
    # but let it decay before the next launch, leaving the long debris to Blast.
    blast, rate = sf.read(OUT / "Blast.wav")
    assert rate == RATE and blast.ndim == 1
    source = np.arange(len(blast)) / RATE
    for inside, name, duration in [(False, "MissileHit", .676), (True, "HullMissile", .748)]:
        t = clock(duration)
        speed = .91 if inside else 1.08
        x = np.interp(.023 + t*speed, source, blast)
        x += .34*sosfilt(butter(2, [116, 530], fs=RATE, btype="bandpass", output="sos"), x)
        x += .25*body(t, 285 if inside else 365, 79 if inside else 103, .12)
        if inside:
            x += later(.39*sample(t, "impactPlate_heavy_002", 1.07) + .28*plate(t, 187, .096), .048)
            x += later(.24*sample(t, "rattle1", 1.5), .095)
        else:
            x += .21*sample(t, "explosionCrunch_002", 1.54)*np.exp(-t/.114)
        x *= np.interp(t/duration, [0, .27, .46, .73, .95, 1], [1, 1, .83, .31, .022, 0])
        save_attack(name, x, .86, 1.56)

    # Arc discharge on contact. Repeated ticks sit under the sustained weapon.
    for inside, name, duration in [(False, "BeamHit", .146), (True, "HullBeam", .191)]:
        t = clock(duration)
        seed = 4040 if inside else 4050
        phase = bend(t, 1760 if inside else 2950, 248 if inside else 630, .020)
        mod = 2.6*np.sin(phase*.47) + .48*band(t,seed,50,390)
        arc = np.sin(phase + mod) + .42*np.sin(phase*1.984 + .67*mod)
        pulse = .56+.44*np.sin(bend(t,159,66,.018))
        x = arc*(.61+.39*pulse)*env(t,.0005,.050 if inside else .034)
        x += .46*band(t,seed+1,1150,5950)*pulse*env(t,.0007,.041)
        x += .27*click(t,seed+2,.009)
        # Leave a thin electrical hiss between beam contacts.
        x += .27*band(t,seed+3,1760,6800)*env(t,.008,.065)*pulse
        x += .34*np.sin(bend(t,330 if inside else 740,1770 if inside else 2680,.073)
                         + .6*mod)*env(t,.012,.056)
        if inside:
            x += .68*plate(t,212,.061) + .47*body(t,330,124,.046)
        save_attack(name,x,.67,1.56)


def impacts():
    # Recording, trim (ms), delay (ms), relative peak, playback speed (%).
    tag = metal_impact("Tag", 229, .79, [
        ("OpenGameArt/clang03.wav", 0, 0, .74, 100),
        ("OpenGameArt/iron11.wav", 0, 0, 1.0, 100),
        ("OpenGameArt/iron15.wav", 0, 68, .64, 100),
    ])
    sf.write(OUT / "Tag.wav", tag, RATE, subtype="PCM_16")
    save_flak_report()

    # Destruction: the initial hit is played by the game. Leave room for it.
    t = clock(.635)
    x = 1.12*sample(t,"mechanical_explosion",2.24)*np.exp(-t/.198)
    x += .62*body(t,395,91,.071)+.31*band(t,417,110,1305)*env(t,.002,.069)
    x += .72*later(sample(t,"glass_breaking",1.67)*np.exp(-t/.26),.025)
    x += .18*later(ping(t,1238,.066),.043)+.14*later(ping(t,1860,.078),.088)
    save("Break",later(tail(x,418,.37,.30),.018),.86,2.5)

    t = clock(2.135)
    core = 1.21*sample(t,"mechanical_explosion",.87)
    core += .54*sample(t,"explosionCrunch_000",.98)*np.exp(-t/.26)
    core += .77*body(t,322,57,.129)+.37*band(t,700,120,1290)*env(t,.005,.163)
    boom = .89*sample(t,"lowFrequency_explosion_000",.78)
    boom += .51*band(t,701,58,225)*env(t,.096,.47)
    debris = sample(t,"glass_breaking",.88)+.52*sample(t,"rattle1",.72)
    wake = band(t,702,148,897)*env(t,.098,.385)
    x = core+later(boom,.036)+.34*later(debris,.18)+.35*wake
    x += .56*later(sample(t,"mechanical_explosion",1.41),.171)
    x += .15*later(sample(t,"clank1",1.83),.445)
    x += .41*room(core,705,1.3,72)
    save("Blast",later(x,.024),.87,2.43)

    weapon_impacts()

    t = clock(.524)
    grit = band(t,1462,720,4850)*(.58+.36*np.tanh(band(t,1463,9,52)))
    squeal = np.sin(bend(t,1420,425,.21)+.69*band(t,1464,32,97))
    x = .9*sample(t,"impactPlate_heavy_002",1.08)+.42*body(t,387,94,.039)
    x += (.42*grit+.23*squeal+.25*band(t,1465,93,611))*env(t,.049,.184)
    x += .56*later(sample(t,"rattle1",1.33),.057)
    for i,at in enumerate((.047,.098,.171,.246)):
        x += later((.53-.09*i)*sample(t,"impactMetal_003",1.71-i*.19)*np.exp(-t/.052),at)
    save("Crash",tail(x,1466,.19,.16),.74,2.04)


def rapid_fire():
    """Keep the original MK-46 recording at its native pitch and cadence."""
    raw, sr = sf.read(SOURCES / "DVIDS" / "MK46_480034.wav")
    if sr != RATE or raw.ndim != 1 or len(raw) != 2456 * 48:
        raise ValueError("Expected the 7.324–9.780 s excerpt of the MK-46 recording")
    # First report, six uninterrupted reports for a hold, then natural release.
    # Preserve the recorded lead-in before each attack for WebGL's AAC decoder.
    for name, begin, end, fade_ms in [
        ("ShotRAPID", 0, 320, 6),
        ("RapidB", 320, 2146, 6),
        ("RapidC", 2146, 2456, 125),
    ]:
        x = raw[begin*48:end*48].copy()
        x[:144] *= np.linspace(0, 1, 144)
        tail = fade_ms*48
        x[-tail:] *= np.linspace(1, 0, tail)
        sf.write(OUT / (name + ".wav"), x, RATE, subtype="PCM_16")
        print(f"{name:14} {end-begin:4d} ms   NOVA-A")


def rapid_preview(seconds, folder=None):
    """Repeat the recorded volley only while firing, independently of projectile count."""
    folder = OUT if folder is None else folder
    first, loop, end = (sf.read(folder / (s + ".wav"))[0]
                        for s in ("ShotRAPID", "RapidB", "RapidC"))
    remaining = round(seconds * RATE) - len(first)
    if remaining <= 0:
        return first
    return np.concatenate((first, np.resize(loop, remaining), end))


def shots():
    rapid_fire()

    # SWARM: pod doors and two banks of missiles, panning in pitch rather
    # than stereo so their separation survives a mono phone speaker.
    t = clock(.662)
    x = .58*sample(t,"mechanical1",2.37)*np.exp(-t/.066)
    x += .62*body(t,233,78,.055)
    for i,at in enumerate((.015,.073,.141,.191)):
        vent = .25*band(t,2040+i,532,5500)*env(t,.00053,.033)
        exhaust = .65*sample(t,"thrusterFire_002",1.04+.13*i,.43*i)
        exhaust += .22*band(t,2050+i,118,934)
        flyby = glide(t,1690+i*137,277+i*79,.075+i*.007,.14)
        rush = (exhaust+.20*flyby)*env(t,.009,.096)
        x += later(vent+rush+.33*body(t,342,95,.021),at)
    save("ShotHEAVY",tail(x,2058,.215,.16),.76,2.09)

    # LANCE has a single sustained rocket.
    t = clock(.597)
    tube = .78*body(t,238,76,.067)+.6*sample(t,"impactPlate_medium_001",.91)
    tube += .28*band(t,1551,185,1180)*env(t,.0007,.044)
    jet = .73*sample(t,"thrusterFire_002",.89,.33)+.28*band(t,1552,220,2030)
    jet += .23*band(t,1553,2380,7160)+.21*glide(t,1280,324,.162)
    jet *= env(t,.023,.191)*(.89+.11*np.sin(TAU*36*t))
    x = tube+later(jet,.027)+.21*later(jet,.13)
    save("ShotPULSE",tail(x,1554,.28,.17),.78,2.15)

    # RAIL: collapsing magnetic field and short sonic boom.
    t = clock(.487)
    charge = .33*glide(t,401,2740,.009)*env(t,.0005,.010)
    arc = .48*glide(t,4270,524,.018)*env(t,.00023,.043)
    crack = .69*sample(t,"mechanical_explosion",3.23)*np.exp(-t/.053)
    crack += .47*click(t,2061,.005)+.85*body(t,387,89,.077)
    spark = .16*band(t,2062,2689,6560)*env(t,.003,.037)
    boom = .30*band(t,2063,116,827)*env(t,.013,.096)
    x = charge+later(arc+crack+spark,.013)+later(boom,.031)
    x += .23*later(arc+crack,.091)+.11*later(arc,.155)
    save("ShotFOCUS",tail(x,2064,.30,.27),.80,2.19)

    use_recording("ShotWIDE", "Kenney/laserSmall_003.ogg", 302, 0.78)
    use_recording("BeamStart", "Kenney/laserRetro_002.ogg", 269, 0.59)

    # Hold the original loop for the remainder of the trigger press.
    t = clock(1.5)
    vibrato = .88*np.sin(TAU*30*t)+.55*np.sin(TAU*4*t)
    p = TAU*220*t+vibrato
    beam = .34*np.sin(p)+.18*np.sin(2*p+.3*np.sin(3*p))+.081*np.sin(3*p)
    corona = band(t,1582,910,2760)+.43*band(t,1583,3200,6600)
    x = beam*(.82+.18*np.cos(TAU*20*t))+.105*corona*(.74+.26*np.sin(TAU*8*t))
    save("ShotECHO",np.roll(x, -20),.48,1.15,loop=True)

    # CANNON: heavy muzzle blast with a late mechanical recoil.
    t = clock(.619)
    x = .89*sample(t,"explosionCrunch_002",1.17)*np.exp(-t/.159)
    x += .87*body(t,263,54,.108)+.35*band(t,1590,86,638)*env(t,.001,.090)
    x += .59*later(sample(t,"lowFrequency_explosion_000",1.54)*np.exp(-t/.18),.021)
    x += .31*click(t,1592,.019)+.68*later(sample(t,"clank1",1.08)*np.exp(-t/.13),.128)
    save("ShotFLUX",tail(x,1593,.48,.29),.82,2.17)
    use_recording("ShotSURGE", "Kenney/laserLarge_001.ogg", 310, 0.75)


def warnings():
    # Lock is three short ascending, cleanly separated pips.
    t = clock(.301)
    x = np.zeros_like(t)
    for i,hz in enumerate((1380,1660,2075)):
        pip = ping(t,hz,.032+.007*i,1.02)+.18*click(t,517+i,.003)
        pip *= np.exp(-(t/(.048+.004*i))**8)
        x += later(pip,.076*i)
    save("LockOn",tail(x,987,.094,.16),.67,1.29)
    save_cockpit()


def filt(x, lo, hi):
    return sosfilt(butter(3, [lo, hi], fs=RATE, btype="bandpass", output="sos"), x)


def fade(t, start, length):
    return np.cos(.5*np.pi*np.clip((t-start)/length, 0, 1))**2


def gate(t, attack, hold, release):
    return (1-fade(t, 0, attack))*fade(t, hold, release)


def finish(x, peak=.81, drive=2.0, ceiling=11300, decay=.022):
    # Match the existing WebGL onset guard. Preserve fast snap, round stray peaks.
    y = filt(x, 49, ceiling)
    y = np.tanh(y * (drive / np.max(np.abs(y))))
    y = filt(y, 48, min(ceiling*1.15, 14000))
    y[:16] *= np.linspace(0,1,16)
    n = int(decay*RATE)
    y[-n:] *= np.linspace(1,0,n)**2
    y = np.pad(y, (672,0))
    return y * peak/np.max(np.abs(resample_poly(y,4,1)))


def servo(t, start, end, seconds, roughness):
    # Blend two moving harmonic series, saturate before adding the air path.
    phase = bend(t,start,end,seconds)
    p = phase + roughness * np.sin(TAU*32*t)
    return np.tanh(1.31*np.sin(p)+.48*np.sin(2*p+.21)+.34*np.sin(3.014*p)
                   +.21*np.sin(4.02*p)+.14*np.sin(5*p)+.11*np.sin(7*p))


def latch(t, rate, delay, width):
    raw = sample(t,"mechanical1",rate,.266)
    return later(raw*gate(t,.0004,.016,width),delay)


def buzzer(t,hz,flutter):
    p = bend(t,hz*1.037,hz,.024)+.11*np.sin(30*TAU*t)
    upper = np.tanh(np.sin(p*3.02)*1.78+np.sin(p*2.03)*.83)
    lower = np.tanh(2.6*np.sin(p)+1.3*np.sin(p*1.94+.19)+.55)
    wheel = .86+np.clip(np.sin(t*TAU*flutter),-.30,.30)
    return (.75*lower+.47*upper+.105*band(t,312,337,2360))*wheel


def cockpit_clips():
    """Six approved cockpit cues, with 14 ms of WebGL headroom at the start."""
    # Cockpit caution, soft leading edges and a clear break between calls.
    t = clock(.731)
    def horn(f):
        rev = buzzer(t,f,51)+.24*np.sin(t*TAU*f)
        return rev*gate(t,.010,.182,.04)
    hp = horn(159) + later(.97*horn(159),.306)
    hp += .18*room(hp,311,.119,180)

    # Capacitor cutoff: clipped dual chirp, lock, then the cooling valve.
    t = clock(.432)
    chirp = buzzer(t,483,72)*gate(t,.003,.057,.009)
    gun = .83*chirp + later(.79*chirp,.091)
    gun += later(.63*sample(t,"mechanical1",1.42)*gate(t,.001,.158,.034),.128)
    gun += 1.20*latch(t,.86,.203,.084) + later(.59*body(t,395,129,.032),.224)
    gun += later(.32*band(t,320,1710,7010)*env(t,.0035,.071),.212)
    gun += .12*room(gun,321,.064)

    # Turbine spool-down and a pressure release, not a third buzzer.
    t = clock(.765)
    p = TAU*(191*t-172*t*t)
    motor = .35*servo(t,197,69,.263,.14) + .15*np.sin(4.98*p)+.24*np.sin(1.95*p)
    jet = .86*sample(t,"thrusterFire_002",.93,.591)+.22*band(t,330,120,900)
    vent = (motor+jet)*gate(t,.01,.17,.234)
    hiss = band(t,331,2140,7500)*.29 + band(t,332,640,2380)*.24
    vent += later(hiss*gate(t,.006,.047,.269),.323)
    vent += .31*latch(t,.89,.29,.057) + later(.33*body(t,237,79,.063),.315)
    vent += .10*room(vent,333,.12)

    # Two independent short trigger movements with a quieter spring return.
    t = clock(.272)
    dry = .85*latch(t,1.36,0,.04) + .67*latch(t,1.54,.139,.039)
    dry += .35*body(t,785,223,.011) + later(.26*body(t,879,276,.012),.14)
    dry += .25*click(t,340,.004) + later(.21*click(t,341,.004),.141)
    dry += .58*sample(t,"rattle1",1.42,.20)*gate(t,.0005,.022,.043)
    dry += .09*room(dry,342,.052)

    # Recovery: rising filtered intake, then a clean positive motor lock.
    t = clock(.331)
    p = TAU*(325*t+2890*t*t+2510*t**3)
    ready = (.32*np.sin(p)+.17*np.sin(2.01*p)+.09*np.sin(3.04*p))*gate(t,.091,.117,.058)
    ready += (.23*band(t,350,1430,5790)+.2*band(t,351,410,1540))*gate(t,.069,.089,.117)
    ready += .27*latch(t,1.86,.142,.035) + .10*room(ready,352,.088)
    ready += later(.16*servo(t,1101,831,.024,.02)*env(t,.003,.029),.157)

    # Rapid priority radar packet. Leave the gap before the next alert empty.
    t = clock(.406)
    rear = np.zeros_like(t)
    for i,hz in enumerate([1330,1450,1330,1450]):
        p = bend(t,hz*.78,hz,.004)
        radar = np.tanh(1.21*np.sin(p)+.27*np.sin(2*p)+.11*np.sin(3*p))
        rear += later(radar*gate(t,.0038,.04,.016),.086*i)
    rear += .08*room(rear,360,.06)
    return dict(HullLow=finish(hp,.63,1.64,4300),GunHot=finish(gun,.68,1.74),
                Vent=finish(vent,.67,1.72),Dry=finish(dry,.77,2.48),
                Ready=finish(ready,.65,1.8),RearAlert=finish(rear,.40,1.21,4800))


def save_cockpit():
    for cue, x in cockpit_clips().items():
        with wave.open(str(OUT / (cue + ".wav")), "wb") as dst:
            dst.setparams((1, 2, RATE, 0, "NONE", "NONE"))
            dst.writeframes(np.rint(x * 32767).astype("<i2").tobytes())
        print(f"{cue:14} {len(x)//48:4d} ms")


def interface():
    # A common glassy attack, with distinct cadences for interface and race cues.
    def sign(name, notes, length, decay, peak):
        t = clock(length)
        x = .39*click(t,89,.004)+.55*sample(t,"mechanical1",2.78)*np.exp(-t/.026)
        for at,hz in notes:
            z = ping(t,hz,decay)+.28*ping(t,hz*2.995,decay*.57)
            x += later(z,at)
        save(name,tail(x,502,length*.65,.23),peak,1.32)
    sign("Select",[(0,1230)],.104,.019,.66)
    sign("Accept",[(0,831),(.047,1246)],.219,.042,.71)
    sign("Count",[(0,830),(.007,1660)],.245,.064,.71)
    sign("Launch",[(0,1245),(.033,1660),(.08,2490)],.523,.124,.78)
    sign("Checkpoint",[(0,1319),(.039,1976)],.325,.056,.64)
    sign("Lap",[(0,740),(.091,1109),(.167,1480),(.256,2217)],.864,.136,.75)
    sign("Repair",[(0,660),(.045,831),(.091,989),(.139,1319)],.651,.105,.70)

    # The two halves of the wordmark meet at 460 ms. Keep the music's
    # downbeat clear of long tuned notes; follow it with a wing passing by.
    t = clock(1.035)
    hit = .75*body(t,217,61,.104)+.64*sample(t,"impactPlate_heavy_002",.83)
    hit += .53*sample(t,"explosionCrunch_000",1.48)*np.exp(-t/.118)
    flash = .18*plate(t,1090,.108)+.12*click(t,1681,.026)
    air = .28*band(t,1682,198,1350)+.17*band(t,1683,1460,7790)
    fly = air+.37*sample(t,"thrusterFire_002",1.74,.52)+.12*glide(t,1390,340,.182)
    x = hit+later(flash,.021)+later(fly*env(t,.088,.206),.024)
    save("TitleHit",tail(x,1685,.58,.32),.73,2.01)


def waterfall():
    """JADE RIFT. One continuous splash, retaining the pitch and rate of the recording."""
    raw, sr = sf.read(SOURCES / "BigSoundBank/1521.flac")
    assert sr == RATE and raw.ndim == 1
    # Skip the stone's initial thud. Ride the quieter rush up to the second crest.
    t = clock(1.066)
    start = round(.407 * RATE)
    water = sosfilt(butter(2, 155, btype="highpass", fs=RATE, output="sos"), raw[start:start+len(t)])
    water *= np.interp(t, [0, .005, .09, .21, .31, .38, .48, .61, .79, 1.066],
                          [0, 1.1, 1.4, 2.35, 2.65, 2.4, 1.30, 1.14, .84, 0])
    save_attack("Spray", water, .76, 1.86)


def flight():
    # A soft jet bed. All noise fields and their modulations wrap at the same length.
    for i, (name, duration, low, mid, top, peak) in enumerate([
            ("Cruise",2.5,1,.58,.09,.64), ("Wind",2.75,.21,.60,.32,.59),
            ("Burn",2.25,.89,.95,.26,.77), ("Brake",1.75,.48,.6,.72,.65)]):
        t = clock(duration)
        k = 1020+i*9
        slow = np.tanh(band(t,k,1.4,5.1))
        air = band(t,k+1,132,950)*(1+.08*slow)
        air += .43*band(t,k+2,743,2700)*(1-.11*slow)
        hiss = band(t,k+3,1700,6500)*(1+.21*slow)
        roar = band(t,k+4,60,258)+.34*band(t,k+5,203,465)
        x = low*roar+mid*air+top*hiss
        if name=="Burn":
            x += .46*band(t,k+6,247,467)*(1+.20*band(t,k+7,8,36))
        if name=="Brake":
            x += .28*band(t,k+6,786,1321)
        save(name,x,peak,1.32,loop=True)

    # Accelerator: quick low-pressure hit with a turbine spinning UP into Burn.
    t = clock(.918)
    rotor = glide(t,112,620,.185,.38)+.38*glide(t,164,933,.185)
    jet = sample(t,"thrusterFire_002",.88,1.51)
    jet += .42*band(t,1691,114,805)+.19*band(t,1692,1610,5300)
    purge = .25*band(t,1693,740,6700)*env(t,.002,.031)
    x = .72*body(t,281,72,.118)+purge+.27*rotor*env(t,.044,.201)
    x += later(jet*env(t,.041,.243),.016)
    save("Afterburn",tail(x,1694,.26,.19),.74,2.24)

    # Drift release: sweep of air, pitched double accent, short wake.
    t = clock(.512)
    slip = .40*band(t,1701,305,2190)+.19*band(t,1702,1960,6800)
    x = slip*np.exp(-((t-.074)/.047)**2)*np.minimum(1,t/.01)
    x += .51*later(body(t,347,99,.070),.067)
    x += .38*glide(t,385,1175,.043)*env(t,.003,.072)
    x += .34*later(glide(t,935,1760,.023)*env(t,.001,.058),.077)
    x += .23*later(band(t,1703,161,1270)*env(t,.022,.091),.083)
    save("Ignition",tail(x,1704,.22,.21),.78,2.75)

    waterfall()


def audition(path):
    """Race sounds, followed by weapon pairs (rival, player). Full default effects / engine volumes."""
    mix = np.zeros_like(clock(48.5))
    def play(at, name, gain, seconds=None, ambient=False):
        with wave.open(str(OUT/(name+".wav"))) as pcm:
            x = np.frombuffer(pcm.readframes(pcm.getnframes()),"<i2")/32768
        if seconds:
            x = x[:round(seconds*RATE)]
            x[:960] *= np.linspace(0,1,960)
            x[-4800:] *= np.linspace(1,0,4800)
        start = round(at*RATE)
        mix[start:start+len(x)] += x*gain*(.85 if ambient else .81)

    # Hit then destruction. Use the relative levels of the in-race mix.
    for at in (.13,.34,.55):
        play(at,"Tag",.86 if at<.55 else .6)
    play(.55,"Break",.82)
    for at,cue in ((1.6,"RivalHits/Pair12"),(1.89,"RivalHits/Pair25"),(2.18,"RivalHits/Pair46")):
        play(at,cue,.97 if at<2 else .68)
    # Match the in-game metal channel, including any earlier hits still ringing.
    at = round(2.18*RATE)
    mix[at:] *= np.interp(np.arange(len(mix)-at)/RATE, [.26, .38], [.30, 1])
    play(2.18,"Blast",1)
    play(4.48,"HullHit",.76)
    play(5.08,"Crash",.78)
    play(6.12,"RearAlert",.68)
    play(6.88,"RearAlert",.68)
    play(7.72,"HullLow",.68)
    play(8.9,"GunHot",.68)
    play(9.68,"Vent",.68)
    play(10.72,"LockOn",.84)
    play(11.36,"Dry",.30)
    play(12,"Repair",.4)
    play(12.98,"Ready",.56)
    # Hangar order, NOVA-A to TITAN-B.
    # Three audible reports from the same recording used in the race.
    burst = rapid_preview(.84)
    start = round(14.1*RATE)
    mix[start:start+len(burst)] += burst*.32*.81
    for at,key in [(15.3,"HEAVY"),(16.48,"PULSE"),(17.61,"FOCUS"),(18.6,"WIDE"),
                   (18.94,"WIDE"),(19.8,"ECHO"),(21.73,"FLUX"),(22.86,"SURGE"),(23.18,"SURGE")]:
        play(at,"Shot"+key,.59)
    play(19.8,"BeamStart",.49)
    play(24,"Cruise",.32,1.55,True)
    play(24.64,"Wind",.26,1.27,True)
    play(25.80,"Afterburn",.84)
    play(26.03,"Burn",.42,1.56,True)
    play(27.63,"Brake",.26,1.07,True)
    play(28.76,"Ignition",.60)
    play(29.79,"Spray",.66)
    play(30.98,"Gate",.94)
    for at,name,gain in [(32.45,"TitleHit",.85),(34,"Select",.32),(34.51,"Accept",.32),
                         (35.33,"Count",.24),(36.33,"Count",.24),(37.33,"Count",.24),
                         (38.33,"Launch",.24),(39.53,"Checkpoint",.50),(40.45,"Lap",.24)]:
        play(at,name,gain)
    for at, name, gain in ((42,"RivalHits/Pair25",.97),(42.65,"HullHit",.76),
                           (43.4,"MissileHit",1),(44.1,"HullMissile",1),
                           (45,"BeamHit",.97),(45.48,"HullBeam",.86)):
        play(at,name,gain)
    play(46,"Blast",1)
    assert np.max(np.abs(mix)) < .98
    with wave.open(str(path),"wb") as dst:
        dst.setparams((1,2,RATE,0,"NONE","NONE"))
        dst.writeframes(np.round(32767*mix).astype("<i2").tobytes())

if __name__ == "__main__":
    ring()
    impacts()
    shots()
    warnings()
    interface()
    flight()
