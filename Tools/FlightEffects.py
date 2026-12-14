"""Original flight and combat cues. Run python Tools/FlightEffects.py at the project root.
Synthesis and layered CC0 sound design (Python 3.12 / numpy 2.3.5).
Source files and provenance are in Tools/AudioSources.
"""
from pathlib import Path
import wave

import numpy as np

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


def write(name, x, level):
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


# Fixed source clips from Kenney's CC0 Sci-Fi Sounds and Impact Sounds.
# The project carries mono 48 kHz PCM stems so rebuilding needs only numpy.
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


def pressure(t, f, decay):
    # Narrow pitch movement. Body is carried by low mids as well as the sub.
    q = TAU*f*(t+.003*(1-np.exp(-t/.008)))
    return (np.sin(q)+.53*np.sin(1.94*q)+.22*np.sin(3.04*q))*env(t,.00065,decay)


# Duration, metal pitch, core frequency, decay (seconds).
VOICES = {
    "RAPID": (.148, 1.64, 153, .024),
    "HEAVY": (.586, .81, 95, .054),
    "PULSE": (.515, 1.11, 124, .038),
    "FOCUS": (.438, 1.31, 102, .057),
    "WIDE":  (.286, .89, 113, .043),
    "ECHO":  (.352, 1.77, 170, .031),
    "FLUX":  (.517, .68, 75, .076),
    "SURGE": (.341, .74, 88, .050),
}


def shot(name, seed):
    length, pitch, hz, decay = VOICES[name]
    t = clock(length)
    edge = band(t,seed,1250,8900)*env(t,.00016,.0045)
    air = band(t,seed+1,475,5100)*env(t,.00043,decay*.56)
    lower = band(t,seed+2,118,885)*env(t,.0015,decay*1.37)
    plate = sample(t,"impactPlate_medium_001",pitch)*np.exp(-t/.063)
    core = .87*pressure(t,hz,decay)+.52*lower
    crack = .74*edge+.56*air+.66*plate
    if name == "RAPID":
        # Keep the last 48 ms sparse so the 10 Hz burst stays articulate.
        x = .63*core + 1.11*crack + .39*later(plate,.037) + .40*lower + .26*later(air,.018)
        x += .6*sample(t,"explosionCrunch_000",2.35)*np.exp(-t/.052)
    elif name in ("HEAVY","PULSE"):
        # Salvo / long lock. A launch accent, then a short, wide jet.
        plume = band(t,seed+3,380,3550)*env(t,.039,.117)
        plume += .96*sample(t,"thrusterFire_002",pitch,.75)*env(t,.047,.135)
        x = .6*crack+.84*core+plume
        x += .78*later(crack+core,.069 if name=="HEAVY" else .101)
        if name=="HEAVY":
            x += .59*later(core+.7*crack,.141)
    elif name == "FOCUS":
        # High voltage crack with a briefly ringing metallic tail.
        modes = sum(np.sin(TAU*f*t) for f in (644,952,1308,2023,3534))
        x = 1.24*crack+core+.11*modes*env(t,.0003,.042)+.32*band(t,seed+3,1400,7200)*env(t,.006,.059)
        x += later(.52*air+.54*edge,.024)+.23*later(lower,.089)
    elif name == "WIDE":
        x = core+crack+.56*later(air+edge,.011)+.72*later(lower+plate,.024)
        x += .48*band(t,seed+4,980,4055)*env(t,.012,.042)
    elif name == "ECHO":
        # A held beam with stable harmonics, ending with the damage window.
        hold = np.clip((.311-t)/.034,0,1)*np.clip(t/.013,0,1)
        phase = TAU*346*t+.49*np.sin(TAU*17*t)+.12*np.sin(TAU*81*t)
        arc = np.sin(phase)+.34*np.sin(3*phase)+.22*np.cos(5*phase+.9*np.sin(phase*1.5))
        x = .67*core+.47*crack+hold*(.25*arc+.23*band(t,seed+3,840,5220))
        x += .49*later(plate,.28)
    else:
        depth = sample(t,"explosionCrunch_000",1.68 if name=="FLUX" else 2.27)
        x = .94*crack+core+.86*depth*env(t,.004,.147)
        x += .89*later(sample(t,"impactPlate_heavy_002",pitch),.011)
        if name=="FLUX":
            x += .32*later(air+lower,.047)
    write("Shot"+name,x+.28*room(x,seed+9,.115), .76 if name=="RAPID" else .82)


def restart():
    t = clock(.485)
    k = 391
    rush = .40*band(t,k,190,1630)*env(t,.057,.15)
    rush += .32*band(t,k+1,910,6500)*env(t,.027,.134)
    p = TAU*(72*t + 67*t*t)
    thrust = np.sin(p)*env(t,.007,.093)
    whine = TAU*(246*t + 460*t*t)
    rotor = (np.sin(whine+.35*band(t,k+3,64,740))+.45*np.sin(whine*1.51))*env(t,.046,.164)
    write("Ignition", rush + .52*thrust + .54*rotor, .81)


def turbine(gate):
    """Pressure front, expansion, then the wake of a jet. No pitched motor layer."""
    t = clock(.963 if gate else .782)
    k = 2210 if gate else 2310
    # The gate answers with an upward harmonic sweep before the engine kicks.
    tone = np.zeros_like(t)
    if gate:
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
    dry = later(blast*.84,.061)+tone if gate else blast
    write("Gate" if gate else "Afterburn",dry+.21*later(dry,.043),.84)


def detonation():
    t = clock(1.49)
    # Ship loss has a fast impact, a rolling second break and a long falling tail.
    crush = sample(t,"explosionCrunch_000",.91)
    low = sample(t,"lowFrequency_explosion_000",1.09)
    debris = sample(t,"explosionCrunch_002",1.29)
    snap = band(t,760,910,9150)*env(t,.00031,.013)
    mid = band(t,761,112,1300)*env(t,.0029,.171)
    sub = band(t,762,53,184)*env(t,.033,.326)
    air = band(t,763,351,4830)*env(t,.021,.217)
    core = 1.02*crush+.81*low+.82*pressure(t,68,.126)+.86*snap+.48*mid
    x = core+.49*sub+.36*air+.55*later(debris,.128)+.39*later(mid,.172)
    for i, at in enumerate((.052,.113,.170,.197,.366,.514,.608)):
        fragments = band(t,764+i,1650,8260)*env(t,.00025,.012+i*.001)
        x += later(fragments*(.42-i*.049),at)
    write("Blast",x+.36*room(core,789,.71,82),.93)
    # Targets are frequent. Keep their destruction separate from the long tail.
    t = clock(.357)
    x = sample(t,"explosionCrunch_002",2.63)*env(t,.001,.122)
    x += .87*pressure(t,134,.051)+.57*band(t,816,330,5550)*env(t,.001,.045)
    x += .65*later(sample(t,"impactPlate_heavy_002",1.83),.019)
    write("Break",x+.31*room(x,817,.192),.79)


def spray():
    t=clock(.644)
    spray=band(t,177,1430,8260)*env(t,.018,.082)
    rush=band(t,178,155,1800)*env(t,.031,.11)
    foam=band(t,179,2820,10600)*env(t,.109,.14)
    write("Spray",.61*rush+.55*spray+.36*foam,.69)


def lock_on():
    """One rising three-pip cue, baked as a single clip for consistent timing."""
    t = clock(.25)

    def pip(hz, length):
        phase = TAU * (hz*t + .15*(1 - np.exp(-320*t)))
        tone = .91*np.sin(phase) + .17*np.sin(2*phase) + .055*np.sin(3*phase)
        gate = (1-np.exp(-t/.0018))*np.exp(-(t/length)**6)
        return gate*tone

    cue = pip(1568,.045) + later(pip(1760,.045),.079) + later(pip(2093,.055),.158)
    write("LockOn", cue+.07*later(cue,.009), .84)


def alert(t, hz, duration, strength=1):
    # Fixed carriers and independent rhythms, never a whistle-like pitch bend.
    p = TAU*hz*t
    envelope = np.clip(t/.004,0,1)*np.clip((duration-t)/.011,0,1)
    tone = np.sin(p)+.23*np.sin(2*p)+.13*np.sin(3*p+.2)
    return strength*envelope*(.83+.17*np.cos(TAU*19*t))*tone


def warnings():
    t = clock(.548)
    low = alert(t,449,.175,.71)+alert(t,474,.175,.49)+alert(t,897,.15,.20)
    pulse = low+.37*pressure(t,128,.046)
    write("HullLow",pulse+.87*later(pulse,.253)+.12*later(low,.296),.72)

    t = clock(.34)
    click = alert(t,1120,.066,.86)+alert(t,560,.066,.43)
    dry = click+.9*later(click,.101)+.48*band(t,892,910,5480)*env(t,.009,.092)
    write("GunHot",dry,.68)

    t = clock(.479)
    release = band(t,893,785,5100)*env(t,.014,.102)
    latch = sample(t,"impactPlate_medium_001",1.19)*env(t,.00032,.044)
    write("Vent",.68*alert(t,818,.118)+.61*alert(t,409,.137)+.55*release+.54*latch,.78)

    t = clock(.277)
    ping = alert(t,1575,.045,.84)+alert(t,1180,.045,.43)
    write("RearAlert",ping+later(ping,.073)+later(ping,.146),.72)


def cues():
    t = clock(.292)
    chime = (np.sin(TAU*740*t) + .42*np.sin(TAU*1483*t))*env(t,.002,.044)
    write("Ready",chime+.83*later(np.sin(TAU*1109*t)*env(t,.002,.062),.067),.64)
    impacts()


def impacts():
    # Keep the short hit easy to distinguish from the engine on a phone speaker.
    for name, hz, seed in [("Contact",1260,117), ("Tag",2020,341)]:
        t = clock(.096 if name == "Contact" else .081)
        tick = band(t,seed,820,5650)*env(t,.0004,.009)
        shimmer = (np.sin(TAU*hz*t)+.52*np.sin(TAU*1.47*hz*t))*env(t,.0004,.016)
        body = np.sin(TAU*(hz*.64*t+1.6*(1-np.exp(-180*t))))*env(t,.001,.036)
        snap = band(t,seed+1,1140,3980)*env(t,.0016,.022)
        write(name,.64*tick+.84*shimmer+.82*body+.43*snap+.27*later(tick,.014),.82)


def title_and_rear():
    # A single hard join, a low falling chord and a short bright tail.
    t = clock(.72)
    p = TAU * (73*t+5.8*(1-np.exp(-t/.027)))
    thump = (np.sin(p)+.52*np.sin(2*p)+.32*np.sin(3*p))*env(t,.002,.142)
    edge = band(t,891,1200,7700)*env(t,.0008,.021)
    air = band(t,892,310,2850)*env(t,.014,.117)
    ring = sum(np.sin(TAU*f*t) for f in (587,881,1179,1760))*env(t,.005,.176)
    hit = 1.03*thump+.53*edge+.36*air+.15*ring
    write("TitleHit",hit+.22*later(hit,.086)+.09*later(hit,.153),.85)


if __name__ == "__main__":
    for i, voice in enumerate(VOICES):
        shot(voice, 2744+20*i)
    restart()
    turbine(False)
    turbine(True)
    detonation()
    spray()
    lock_on()
    warnings()
    cues()
    title_and_rear()
