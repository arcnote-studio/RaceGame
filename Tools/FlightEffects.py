"""SKY GUN RACE effects. Run python Tools/FlightEffects.py at the project root.
Original DSP, CC0 layers and single rounds from Blind Front. See AudioSources/README.md.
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
    # A single ceramic pop on a target. Put the body below the menu pings.
    t = clock(.106)
    chip = .49*sample(t,"glass_breaking",2.7)*np.exp(-t/.014)
    x = .40*glide(t,1920,1050,.004)*env(t,.00035,.021)
    x += .50*body(t,580,280,.018)+.21*click(t,2020,.0033)+chip
    x += .14*later(ping(t,2740,.012,1),.008)
    save("Tag",tail(x,2021,.054,.13),.69,1.46)

    # A rival's shield breaks up electronically, with a lower steel return.
    t = clock(.139)
    steel = sample(t,"impactPlate_medium_001",1.89)*np.exp(-t/.032)
    snap = .24*band(t,2022,1320,5540)*env(t,.0003,.010)
    carrier = bend(t,2120,665,.008)
    bite = np.sin(carrier+.67*np.sin(1.42*carrier))*env(t,.00054,.022)
    x = .71*steel+snap+.38*bite+.45*body(t,387,116,.021)
    x += .18*later(plate(t,613,.026),.018)
    save("Contact",tail(x,2023,.082,.16),.73,1.75)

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

    # Close pilot perspective: bass pressure, armour cracking, cockpit rattle.
    t = clock(.337)
    thump = .86*sample(t,"lowFrequency_explosion_000",2.43)*np.exp(-t/.104)
    thump += .7*body(t,312,81,.053)+.44*sample(t,"thud3",.95)
    shear = sample(t,"mechanical_explosion",2.5)*np.exp(-t/.064)
    glass = sample(t,"glass_breaking",1.37)*np.exp(-t/.060)
    x = thump+.55*shear+.40*later(glass,.012)
    x += .32*later(sample(t,"rattle1",2.16)*np.exp(-t/.083),.053)
    x += .17*plate(t,316,.061)
    save("HullHit",tail(x,2027,.188,.20),.8,2.16)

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
    # Fire exactly one report for each NOVA-A round. The three mono crops
    # come from the approved Blind Front SMG takes, without their later rounds.
    for i,(name,take,rate) in enumerate([("ShotRAPID","01",1.08),
                                        ("RapidB","02",1.0),("RapidC","04",1.05)]):
        t = clock(.094)
        report = sample(t,"SmgSingle"+take,rate)
        # Leave the first 13 ms dry, release into a gap before the next round.
        report *= np.exp(-np.maximum(0,t-.013)/.017)*np.clip((.051-t)/.009,0,1)
        x = report+.16*body(t,298,99+i*11,.018)
        x += .105*later(report,.017)
        save(name,tail(x,2030+i,.054,.13),.65,1.17)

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

    # SPREAD: short full-band blast, separating pellets, then shell ejection.
    t = clock(.302)
    x = .89*sample(t,"explosionCrunch_002",1.87)*np.exp(-t/.057)
    x += .84*body(t,397,91,.041)+.29*click(t,2070,.007)
    for i,at in enumerate((0,.003,.008,.016,.023)):
        grain = band(t,2071+i,345+182*i,2570+880*i)*env(t,.00022,.018)
        x += .32*later(grain,at)
    eject = .50*sample(t,"mechanical1",2.24)+.21*sample(t,"rattle1",2.63)
    x += later(eject*np.exp(-t/.054),.082)
    save("ShotWIDE",tail(x,2078,.162,.21),.76,2.02)

    # BEAM: electrical ignition sweeps down to the 440 Hz sustain harmonic.
    t = clock(.142)
    spark = .24*band(t,2080,1700,7900)*env(t,.0002,.005)
    p = bend(t,2380,440,.015)
    ion = np.sin(p+.85*np.sin(2*p)*np.exp(-t/.019))
    x = spark+.40*ion*env(t,.00047,.033)+.24*body(t,532,220,.026)
    x += .17*glide(t,1380,660,.023)*env(t,.003,.041)
    save("BeamStart",tail(x,2081,.061,.10),.63,1.36)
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
    # SURGE: one compressed plasma slug. The bass has a slower pitch envelope
    # than the modulated laser head so it remains distinct from the rail crack.
    t = clock(.275)
    p = bend(t,752,92,.036)
    zap = np.sin(p+1.61*np.sin(1.5*p)*np.exp(-t/.058))*env(t,.00048,.046)
    slam = .77*body(t,401,65,.052)+.45*sample(t,"explosionCrunch_000",2.56)*np.exp(-t/.062)
    x = slam+.65*zap+.29*click(t,2090,.009)
    x += .21*later(band(t,2091,205,1450)*env(t,.002,.053),.013)
    save("ShotSURGE",tail(x,2092,.14,.18),.78,1.75)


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

    # Low paired cutoff, then a descending filtered air release. Leave a gap
    # between the pulses so this can't be confused with the three gun tones.
    t = clock(.664)
    x = .39*pulse(585,.080,.18)+.21*pulse(292.5,.094)
    x += later(.38*pulse(390,.114,.12)+.16*pulse(195,.135),.137)
    x += .53*sample(t,"mechanical1",1.46)*np.exp(-t/.064)
    air = .28*band(t,2101,2440,7650)*env(t,.009,.060)
    air += .27*band(t,2102,810,2730)*env(t,.05,.126)
    air += .22*band(t,2103,319,854)*env(t,.068,.153)
    x += later(air,.216)
    save("Vent",tail(x,2104,.137,.12),.62,1.37)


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
