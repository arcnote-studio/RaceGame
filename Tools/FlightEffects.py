"""SKY GUN RACE effects. Run python Tools/FlightEffects.py at the project root.
Original DSP and dry CC0 layers. See AudioSources/README.md for sources.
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


def impacts():
    # Target: pitched glass tick. Rival: close pair of steel strikes.
    t = clock(.106)
    x = .37*sample(t,"clink2",1.75)*np.exp(-t/.024)+.22*click(t,1431)
    x += .53*ping(t,1320,.025,1)+.38*later(ping(t,1980,.021,1),.013)
    x += .24*band(t,1432,410,1510)*env(t,.0002,.007)
    save("Tag",tail(x,1433,.061,.12),.68,1.32)
    t = clock(.139)
    hit = .70*sample(t,"impactMetal_003",2.62)*np.exp(-t/.031)
    hit += .48*plate(t,724,.035)+.20*click(t,1441,.004)
    hit += .47*body(t,690,174,.014)
    x = hit+later(.55*plate(t,1086,.024)+.21*click(t,1442,.005),.027)
    save("Contact",tail(x,1443,.068,.10),.71,1.50)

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

    # Cockpit hit comes from the low armour modes, the scrape rattles along the hull.
    t = clock(.337)
    x = .75*sample(t,"impactPlate_heavy_002",.72)+.59*body(t,292,68,.089)
    x += .45*plate(t,218,.105)+.33*band(t,1452,490,3200)*env(t,.0004,.017)
    x += later(.39*sample(t,"clank1",1.34)+.22*plate(t,374,.052),.048)
    save("HullHit",tail(x,1453,.25,.26),.79,2.17)
    t = clock(.524)
    grit = band(t,1462,720,4850)*(.58+.36*np.tanh(band(t,1463,9,52)))
    squeal = np.sin(bend(t,1420,425,.21)+.69*band(t,1464,32,97))
    x = .9*sample(t,"impactPlate_heavy_002",1.08)+.42*body(t,387,94,.039)
    x += (.42*grit+.23*squeal+.25*band(t,1465,93,611))*env(t,.049,.184)
    x += .56*later(sample(t,"rattle1",1.33),.057)
    for i,at in enumerate((.047,.098,.171,.246)):
        x += later((.53-.09*i)*sample(t,"impactMetal_003",1.71-i*.19)*np.exp(-t/.052),at)
    save("Crash",tail(x,1466,.19,.16),.74,2.04)


def shots():
    # Rotary autocannon: combustion, barrel crack, then the return of the bolt.
    # Leave a short valley before the next round at 50 ms.
    for i,(name,hz,bolt) in enumerate([("ShotRAPID",115,.026),("RapidB",127,.029),("RapidC",107,.024)]):
        t = clock(.094)
        k = 1500+10*i
        snap = .38*click(t,k,.0035)+.56*band(t,k+1,530,3700)*env(t,.00025,.0054)
        kick = .74*body(t,472+i*29,hz,.013)+.40*band(t,k+2,120,560)*env(t,.0003,.012)
        puff = sample(t,"explosionCrunch_000",2.13+i*.12)*np.exp(-t/.024)
        rack = .33*sample(t,"mechanical1",2.05+i*.19)+.19*plate(t,849+i*61,.009)
        x = snap+later(kick+.74*puff,.001)+later(rack*np.exp(-t/.013),bolt)
        save(name,tail(x,k+4,.060,.19),.71,(2.13,2.78,1.90)[i])

    # SWARM has three separately moving jets. LANCE has a single sustained rocket.
    t = clock(.662)
    x = np.zeros_like(t)
    for i,at in enumerate((0,.093,.191)):
        h = (1.0,.87,1.19)[i]
        eject = .58*body(t,353,119*h,.033)+.50*sample(t,"mechanical1",2.35*h)*np.exp(-t/.061)
        hiss = band(t,1540+i,630,5460)*env(t,.006,.060)
        whistle = glide(t,550*h,1730*h,.041)*env(t,.013,.067)
        jet = sample(t,"thrusterFire_002",1.53,.67*i)*env(t,.034,.106)
        x += later(eject+.31*hiss+.21*whistle+.84*jet,at)
    save("ShotHEAVY",tail(x,1545,.19,.17),.74,2.03)

    t = clock(.597)
    tube = .78*body(t,238,76,.067)+.6*sample(t,"impactPlate_medium_001",.91)
    tube += .28*band(t,1551,185,1180)*env(t,.0007,.044)
    jet = .73*sample(t,"thrusterFire_002",.89,.33)+.28*band(t,1552,220,2030)
    jet += .23*band(t,1553,2380,7160)+.21*glide(t,1280,324,.162)
    jet *= env(t,.023,.191)*(.89+.11*np.sin(TAU*36*t))
    x = tube+later(jet,.027)+.21*later(jet,.13)
    save("ShotPULSE",tail(x,1554,.28,.17),.78,2.15)

    # RAIL: arc, supersonic crack, then the ringing rails.
    t = clock(.487)
    spark = glide(t,980,4180,.007)*env(t,.0004,.010)
    snap = .56*click(t,1561,.009)+.53*body(t,514,97,.049)
    snap += .57*sample(t,"explosionCrunch_002",2.42)*np.exp(-t/.039)
    ring = .29*plate(t,1045,.126)+.30*glide(t,2980,575,.027)*env(t,.001,.049)
    x = .37*spark+later(snap,.009)+later(ring,.016)
    x += .29*later(snap,.086)+.14*later(snap,.164)
    save("ShotFOCUS",tail(x,1562,.39,.34),.78,2.20)

    # SPREAD: five channels peel away at slightly different speeds and pitches.
    t = clock(.302)
    x = .75*body(t,371,87,.052)+.63*sample(t,"explosionCrunch_000",1.96)*np.exp(-t/.08)
    for i in range(5):
        pellet = .35*band(t,1570+i,480,5680)*env(t,.00028,.014)
        pellet += .18*glide(t,1327+i*247,430+i*191,.042)*env(t,.001,.034)
        x += later(pellet,(0,.004,.010,.018,.031)[i])
    x += .47*later(sample(t,"mechanical1",2.25)*np.exp(-t/.06),.104)
    save("ShotWIDE",tail(x,1579,.21,.24),.76,2.02)

    # BEAM: pull into a stable fifth at ignition. The 1.5 s sustain uses only
    # whole cycles, including the phase modulation and amplitude envelopes.
    t = clock(.142)
    x = .40*glide(t,147,880,.028)*env(t,.001,.050)+.28*click(t,1580)
    x += .43*glide(t,98,440,.022)*env(t,.00045,.037)+.47*body(t,510,147,.020)
    save("BeamStart",tail(x,1581,.13,.16),.65,1.41)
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
    # SURGE: a quick pair of resonant plasma pulses with a rising overtone.
    t = clock(.275)
    carrier = bend(t,803,126,.021)
    z = np.sin(carrier+1.18*np.sin(2*carrier))*env(t,.0004,.039)
    z += .32*band(t,1601,339,3320)*env(t,.0007,.017)
    x = .68*z+.61*later(z,.032)+.27*glide(t,380,1510,.037)*env(t,.008,.041)
    x += .66*body(t,485,88,.055)+.21*click(t,1602)
    save("ShotSURGE",tail(x,1603,.184,.24),.70,1.56)


def warnings():
    # Lock is three short ascending, cleanly separated pips.
    t = clock(.301)
    x = np.zeros_like(t)
    for i,hz in enumerate((1380,1660,2075)):
        pip = ping(t,hz,.032+.007*i,1.02)+.18*click(t,517+i,.003)
        pip *= np.exp(-(t/(.048+.004*i))**8)
        x += later(pip,.076*i)
    save("LockOn",tail(x,987,.094,.16),.67,1.29)

    # Rear: two high/low pairs, each with a short ramp to avoid hard clicks.
    def pulse(hz, span, ripple=0):
        p = TAU*hz*t+ripple*np.sin(TAU*24*t)
        return (np.sin(p)+.22*np.sin(2*p)+.11*np.sin(3*p)) * (
            (1-np.exp(-t/.003))*np.exp(-(t/span)**5))

    t = clock(.432)
    x = np.zeros_like(t)
    for i,at in enumerate((0,.072,.191,.263)):
        f = (1550,1140)[i%2]
        x += later(.45*pulse(f,.049,.17)+.14*pulse(f/2,.047)+.065*click(t,1640+i),at)
    save("RearAlert",tail(x,1645,.086,.11),.48,1.16)

    # Hull: a broad two-tone falling distress call with a low beating layer.
    t = clock(.815)
    x = np.zeros_like(t)
    for i,(at,hz) in enumerate(((0,494),(.290,370))):
        w = (.78+.22*np.cos(TAU*7*t))*pulse(hz,.216,.37)
        w += .43*pulse(hz*1.008,.184)+.22*pulse(hz*2,.167)
        x += later(.32*w+.31*body(t,158,85,.098),at)
    save("HullLow",tail(x,1651,.28,.17),.71,1.48)

    # Gun: three steps down, closed by a hard mechanical interlock.
    t = clock(.415)
    x = .63*sample(t,"mechanical1",1.82)*np.exp(-t/.097)
    for i,hz in enumerate((1245,932,622)):
        x += later(.27*pulse(hz,.049)+.14*click(t,1660+i),i*.069)
    x += .71*later(sample(t,"clank1",1.68)*np.exp(-t/.064),.198)
    save("GunHot",tail(x,1665,.135,.12),.57,1.41)

    # Shared energy: a continuous spin-down into a long pressure release.
    t = clock(.664)
    down = glide(t,755,183,.132,.43)*env(t,.005,.142)
    vent = .30*band(t,1670,1280,6800)+.21*band(t,1671,390,1900)
    vent *= env(t,.026,.14)*(.94+.06*band(t,1672,9,41))
    x = .37*down+.31*sample(t,"mechanical1",1.26)*np.exp(-t/.054)
    x += later(vent+.42*sample(t,"spaceEngineLarge_003",1.35)*env(t,.01,.151),.094)
    save("Vent",tail(x,1675,.178,.16),.70,1.64)


def interface():
    # A common glassy attack, with distinct cadences for confirmations and recovery.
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
    sign("Ready",[(0,990),(.058,1485),(.108,1980)],.431,.081,.71)
    # Empty trigger with a spring returning to rest.
    t = clock(.152)
    x = .63*sample(t,"mechanical1",2.43)*np.exp(-t/.019)+.32*plate(t,1135,.012)
    x += .37*later(sample(t,"clank1",2.14)*np.exp(-t/.027)+.42*plate(t,692,.018),.057)
    save("Dry",x,.67,2.09)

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

    # Impact with the water sheet, then many small bubbles. Vary radius, onset,
    # lifetime and pitch rise independently instead of looping a hiss.
    t = clock(.752)
    rng = np.random.default_rng(1710)
    x = .54*band(t,1711,75,542)*env(t,.004,.059)+.36*band(t,1712,560,2770)*env(t,.015,.133)
    x += .26*band(t,1713,2030,8420)*env(t,.041,.152)*(.8+.2*band(t,1714,8,56))
    bubble_time = clock(.065)
    for i in range(520):
        at = int((.012+.641*rng.uniform()**2.25)*RATE)
        hz = 10**rng.uniform(2.47,3.63)
        life = rng.uniform(.005,.014)*(670/hz)**.43
        b = glide(bubble_time,hz,hz*rng.uniform(1.16,1.69),life,.12)
        amp = rng.uniform(.048,.19)*np.exp(-at/(.47*RATE))
        x[at:at+len(b)] += amp*b*env(bubble_time,.00046,life)
    save("Spray",tail(x,1715,.36,.17),.69,2.08)


def audition(path):
    """37 menu sounds on one 42 s timeline. Full default effects / engine volumes."""
    mix = np.zeros_like(clock(42))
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
    for at in (1.6,1.89,2.18):
        play(at,"Contact",.97 if at<2 else .68)
    play(2.18,"Blast",1)
    play(4.48,"HullHit",.63)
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
    # The 12-shot burst lives only in this off-line mix.
    train = np.zeros_like(clock(.696))
    for i in range(12):
        cue = ("ShotRAPID","RapidB","RapidC")[i%3]
        with wave.open(str(OUT/(cue+".wav"))) as pcm:
            data = np.frombuffer(pcm.readframes(pcm.getnframes()),"<i2")/32768
        at = i*round(.05*RATE)
        train[at:at+len(data)] += data
    burst = np.round(32767*master(train,.73,.12))/32768
    start = round(14.1*RATE)
    mix[start:start+len(burst)] += burst*.59*.81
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
    play(29.79,"Spray",.80)
    play(30.98,"Gate",.94)
    for at,name,gain in [(32.45,"TitleHit",.85),(34,"Select",.32),(34.51,"Accept",.32),
                         (35.33,"Count",.24),(36.33,"Count",.24),(37.33,"Count",.24),
                         (38.33,"Launch",.24),(39.53,"Checkpoint",.50),(40.45,"Lap",.24)]:
        play(at,name,gain)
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
