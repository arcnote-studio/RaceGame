"""Original flight and combat cues. Run python Tools/FlightEffects.py at the project root.
All sources are synthesized here (Python 3.12 / numpy 2.3.5). No external recordings.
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


# Length, resonant body, overtone at release, frequency fall time, air band, punch, level.
VOICES = {
    "RAPID": (.188, 133,  315, .019, 4210, .65, .72),
    "HEAVY": (.391,  78,  211, .036, 2350, 1.1, .80),
    "PULSE": (.155, 157,  630, .014, 4970, .59, .68),
    "FOCUS": (.279, 123,  885, .026, 5300, .73, .76),
    "WIDE":  (.217, 107,  229, .018, 3170, .82, .71),
    "ECHO":  (.296, 148,  539, .023, 3910, .64, .68),
    "FLUX":  (.319, 105,  450, .039, 3270, .75, .73),
    "SURGE": (.456,  66,  173, .049, 1860, 1.2, .83),
}


def shot(name, seed):
    duration, bass, core, fall, air, weight, level = VOICES[name]
    t = clock(duration)
    # First a short pressure wave. Harmonic layers carry its weight on small speakers.
    p = TAU * bass * (t + .012*(1-np.exp(-t/.006)) + .013*(1-np.exp(-t/.039)))
    body = np.sin(p) + .54*np.sin(2.05*p) + .27*np.sin(3.07*p)
    impact = .50 * weight * body * env(t, .0011, duration*.115)
    # A hot broadband crack, then turbulent, increasingly dark air.
    crack = band(t, seed, 1800, 9600)*env(t,.0003,.0043)
    jet = band(t, seed+1, 670, air)*env(t,.0009, .047*duration)
    wake = band(t, seed+2, 135, 1250)*env(t,.004, .176*duration)
    dry = .57*crack + .55*jet + .22*wake + impact
    # Dispersive electric arc. Phase jitter keeps the top end from becoming a steady note.
    bend = TAU * (core * (t + .017*(1-np.exp(-t/.008))) +
                  1880 * fall * (1 - np.exp(-t/fall)))
    jitter = band(t,seed+3,90,1280)
    arc = np.sin(bend + .22*jitter + .73*np.sin(1.51*bend))
    arc += .52*np.sin(1.023*bend+.68*jitter)
    arc *= env(t,.0011,fall*1.3)
    # Swept plasma trail with three unstable resonances. Each moves independently.
    u = t / duration
    freq = (core*.35 + 1740*np.exp(-u*7.8)) * (1+.054*jitter)
    phase = TAU * np.cumsum(freq) / RATE
    trail = np.sin(phase) + .62*np.sin(phase*1.498+.28*jitter)
    trail += .41*np.sin(phase*2.027+1.0)
    glow = env(t,.009,duration*.212)
    dry += (.41*trail+.14*band(t,seed+8,1200,6900))*glow
    # A faster, more pitched discharge for the light and precision craft.
    if name in ("RAPID", "PULSE", "FOCUS", "FLUX"):
        sweep = TAU*(.39*core*t + (18+core*.025)*(1-np.exp(-t/(fall*1.36))))
        beam = np.sin(sweep+.21*jitter+.7*np.sin(sweep*2.003))
        beam += .45*np.sin(sweep*1.5+.15) + .21*np.sin(sweep*3.006)
        dry = dry*.72 + .87*beam*env(t,.001,duration*.255)
    if name == "RAPID":
        dry += .56*arc + .29*later(jet, .011)
    elif name == "HEAVY":
        dry += .67*arc + .37*later(jet+impact,.018) + .48*later(trail*glow,.045)
    elif name == "PULSE":
        dry += .61*arc + .41*later(arc,.008)
    elif name == "FOCUS":
        dry += .86*arc + .23*later(arc,.029)
    elif name == "WIDE":
        dry += .54*arc + .67*later(jet+.49*crack,.014) + .46*later(wake,.019)
    elif name == "ECHO":
        dry += .74*arc + .56*later(arc+jet,.056) + .29*later(arc,.094)
    elif name == "FLUX":
        dry += .76*arc*np.cos(231*t) + .44*later(impact,.019)
    elif name == "SURGE":
        dry += .83*arc + .67*later(impact+jet,.033) + .33*later(trail*glow,.063)
    # Diffuse reflections, short enough for the next shot to read clearly.
    impulse = band(t,seed+4,420,4300)*env(t,.009,.025)
    impulse /= np.linalg.norm(impulse)
    room = np.fft.irfft(np.fft.rfft(dry,2*len(t))*np.fft.rfft(impulse,2*len(t)))[:len(t)]
    write("Shot"+name, dry + .25*later(room,.011), level)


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
    """Fast intake, pressure pulse, rising compressor and fading thrust."""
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
    whump = TAU*(63*t + 2.42*(1-np.exp(-t/.017)))
    thump = (np.sin(whump)+.52*np.sin(2.04*whump)+.24*np.sin(3.15*whump))*env(t,.0025,.099)
    # Correlated air turbulence shifts through three overlapping frequency bands.
    flutter = 1+.19*band(t,k,7,48)
    high = band(t,k+1,900,6700)*env(t,.017,.107)
    mid = band(t,k+2,240,1660)*env(t,.066,.177)
    low = band(t,k+3,82,650)*env(t,.085,.23)
    thrust = flutter*(.34*high+.57*mid+.60*low)+.41*thump
    freq = 113+590*(1-np.exp(-t/.26))
    phase = TAU*np.cumsum(freq*(1+.009*band(t,k+4,14,96)))/RATE
    rasp = np.sin(phase)+.5*np.sin(1.021*phase)+.35*np.sin(1.974*phase)
    thrust += (.78 if not gate else .61)*rasp*env(t,.063,.225)
    thrust *= 1-np.clip((t-.53)/.25,0,1)
    intake = .26*band(t,k+5,1800,9200)*env(t,.006,.061)
    dry = intake+later(thrust,.083 if gate else .009)+tone
    write("Gate" if gate else "Afterburn",dry+.25*later(dry,.033),.84)


def detonation():
    """Hull breakup. A short transient, expanding air, lower secondary hits, then grit."""
    t = clock(1.43)
    def pressure(seed):
        p = TAU*(48*t+2.6*(1-np.exp(-t/.038))+.72*(1-np.exp(-t/.006)))
        p += .24*band(t,seed,15,140)
        boom = (np.sin(p)+.61*np.sin(p*2.21)+.39*np.sin(p*3.7))*env(t,.004,.14)
        bark = band(t,seed+1,206,1660)*env(t,.002,.065)
        rumble = band(t,seed+2,48,339)*env(t,.022,.248)
        return .64*boom+.86*bark+.85*rumble
    shock = band(t,92,1050,9200)*env(t,.0012,.023)
    mass = pressure(93)+.71*later(pressure(99),.094)+.43*later(pressure(105),.208)
    dust = band(t,112,190,820)*env(t,.075,.302)*(1+.18*band(t,113,4,38))
    grit = np.zeros_like(t)
    rng = np.random.default_rng(329)
    for j in range(19):
        noise = band(t,1100+j,1340,7710)
        note = np.sin(TAU*rng.uniform(1260,4650)*t+.63*noise)
        chip = (.57*noise+.29*note)*env(t,.0005,rng.uniform(.004,.023))
        grit += later(chip,rng.uniform(.04,.59))
    # Let the preceding impact ring for a few milliseconds.
    write("Blast", later(.65*shock+mass+.48*dust+.39*grit,.032),.85)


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


def cues():
    t = clock(.563)
    vent = band(t,714,1400,6860)*env(t,.003,.137)
    drop = np.sin(TAU*(172*t + 26*(1-np.exp(-12*t))))*env(t,.003,.082)
    write("Vent", .51*vent + .35*drop + .24*later(drop,.113), .69)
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


if __name__ == "__main__":
    for i, voice in enumerate(VOICES):
        shot(voice, 2744+20*i)
    restart()
    turbine(False)
    turbine(True)
    detonation()
    spray()
    lock_on()
    cues()
